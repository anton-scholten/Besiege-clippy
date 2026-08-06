using System;
using ClippyAssistant;

/// <summary>
/// Tests for context-sensitive tip selection: the decaying interest table, how a
/// tip is matched to a topic, the tip-file tagging syntax, and the bias itself.
/// </summary>
static class TopicTests
{
    static int _passed;
    static int _failed;

    static void Check(bool condition, string what)
    {
        if (condition) { _passed++; Console.WriteLine("  PASS  " + what); }
        else { _failed++; Console.WriteLine("  FAIL  " + what); }
    }

    public static int Run()
    {
        Console.WriteLine("TipTopics");
        TopicWeights();

        Console.WriteLine("Tip matching");
        Matching();

        Console.WriteLine("Tip file tagging");
        Tagging();

        Console.WriteLine("Biased selection");
        Bias();

        Console.WriteLine();
        Console.WriteLine(_failed == 0
            ? "TOPIC TESTS PASS (" + _passed + " assertions)"
            : "TOPIC TESTS FAILED (" + _failed + " of " + (_passed + _failed) + ")");
        return _failed;
    }

    static void TopicWeights()
    {
        TipTopics t = new TipTopics();
        Check(!t.Any, "starts with no interests");

        t.Note("fire", 1f);
        Check(t.Any, "noting a topic registers interest");
        Check(Math.Abs(t.WeightOf("fire") - 1f) < 0.001f, "weight is what was noted");
        Check(t.WeightOf("FIRE") > 0f, "topic lookup is case-insensitive");
        Check(t.WeightOf("water") == 0f, "unrelated topic has no weight");

        for (int i = 0; i < 20; i++) { t.Note("fire", 1f); }
        Check(t.WeightOf("fire") <= 3.001f, "repeated events cannot run away with the weight");

        // One half-life should roughly halve it.
        TipTopics d = new TipTopics();
        d.Note("fire", 2f);
        d.Decay(50f);
        Check(Math.Abs(d.WeightOf("fire") - 1f) < 0.05f, "weight halves over one half-life");

        d.Decay(500f);
        Check(!d.Any, "interest is forgotten once it decays away");
    }

    static void Matching()
    {
        Tip tagged = new Tip("Anything at all.", Mood.Talk);
        tagged.Topics = new string[] { "fire", "npc" };
        Check(tagged.ScoreFor("fire") > 0f, "explicit tag matches");
        Check(tagged.ScoreFor("FIRE") > 0f, "tag match is case-insensitive");
        Check(tagged.ScoreFor("water") == 0f, "untagged topic does not match");

        Tip mentions = new Tip("The FLAMETHROWER sets things alight.", Mood.Talk);
        Check(mentions.ScoreFor("block:Flamethrower") > 0f,
              "a block topic matches a tip that names that block");
        Check(mentions.ScoreFor("block:Wheel") == 0f,
              "a block topic does not match a tip that does not name it");
        Check(tagged.ScoreFor("fire") > mentions.ScoreFor("block:Flamethrower"),
              "an explicit tag outranks an incidental mention");

        Tip plain = new Tip("Braces stop a machine folding in half.", Mood.Talk);
        Check(plain.ScoreFor("fire") == 0f, "an untagged tip matches nothing");
    }

    static void Tagging()
    {
        TipLibrary lib = new TipLibrary();
        lib.ParseFile("t.txt",
            "@mood = idea\n" +
            "@topics = fire\n" +
            "Inherits the section topics.\n" +
            "alert+npc | Mood and a topic.\n" +
            "+damage | Topic only, default mood.\n" +
            "Plain prose | with a pipe in it.\n");

        Check(lib.TipCount == 4, "every line parsed");

        Tip inherited = Find(lib, "Inherits");
        Check(inherited != null && inherited.ScoreFor("fire") > 0f,
              "@topics applies to following lines");
        Check(inherited != null && inherited.Emotion == Mood.Idea,
              "@mood still applies");

        Tip both = Find(lib, "Mood and a topic");
        Check(both != null && both.Emotion == Mood.Alert, "prefix mood parsed");
        Check(both != null && both.ScoreFor("npc") > 0f, "prefix topic parsed");
        Check(both != null && both.ScoreFor("fire") > 0f, "section topics still inherited");

        Tip topicOnly = Find(lib, "Topic only");
        Check(topicOnly != null && topicOnly.ScoreFor("damage") > 0f,
              "'+topic |' works without a mood");
        Check(topicOnly != null && topicOnly.Emotion == Mood.Idea,
              "'+topic |' keeps the default mood");

        Tip prose = Find(lib, "Plain prose");
        Check(prose != null, "a pipe inside ordinary prose is not treated as a prefix");
        Check(prose != null && prose.Text.Contains("with a pipe"),
              "...and the whole line survives as text");
    }

    // One library, sampled over many bag cycles, rather than a fresh library per
    // sample. TipLibrary seeds System.Random the default way -- from the tick
    // count -- so libraries constructed inside the same ~15ms tick shuffle
    // identically, and a loop that builds 400 of them measures a handful of
    // distinct shuffles pretending to be 400. The mod only ever makes one.
    const int Cycles = 400;
    const int PoolSize = 5;

    /// <summary>Fraction of bag cycles whose first tip answers "fire".</summary>
    static int FirstIsRelevant(TipLibrary lib, TipTopics topics)
    {
        int hits = 0;
        for (int cycle = 0; cycle < Cycles; cycle++)
        {
            Tip first = lib.Next("p", topics);
            if (first != null && first.ScoreFor("fire") > 0f) { hits++; }
            // Drain the rest of the bag so the next draw starts a fresh one.
            for (int k = 1; k < PoolSize; k++) { lib.Next("p", topics); }
        }
        return hits;
    }

    static void Bias()
    {
        // With a topic live, the tip that answers it should usually come out first,
        // but not always -- the bias is deliberately probabilistic.
        TipTopics hot = new TipTopics();
        hot.Note("fire", 2f);
        int relevantFirst = FirstIsRelevant(NewPool(), hot);

        Check(relevantFirst > Cycles * 0.6, "a relevant tip usually jumps the queue (" +
              relevantFirst + "/" + Cycles + ")");
        Check(relevantFirst < Cycles, "...but not every single time");

        // With nothing live, the tagged tip is just one of five: expect about a
        // fifth, allow generous slack so this does not fail on an unlucky run.
        int taggedFirst = FirstIsRelevant(NewPool(), new TipTopics());
        Check(taggedFirst < Cycles * 0.35, "with no live topic the tagged tip is not favoured (" +
              taggedFirst + "/" + Cycles + ")");

        // The shuffle bag must still hand out everything before repeating, even
        // with the bias pulling hard at one particular tip.
        TipLibrary bag = NewPool();
        TipTopics insistent = new TipTopics();
        insistent.Note("fire", 3f);
        bool[] seen = new bool[PoolSize];
        for (int i = 0; i < PoolSize; i++)
        {
            Tip t = bag.Next("p", insistent);
            int n = int.Parse(t.Text.Substring(0, 1));
            if (seen[n]) { Check(false, "no repeats before the pool is exhausted"); return; }
            seen[n] = true;
        }
        Check(true, "no repeats before the pool is exhausted");
    }

    /// <summary>Five tips, exactly one of which answers "fire".</summary>
    static TipLibrary NewPool()
    {
        TipLibrary lib = new TipLibrary();
        lib.ParseFile("p.txt",
            "0 nothing to do with it\n" +
            "1 nothing to do with it\n" +
            "+fire | 2 about burning\n" +
            "3 nothing to do with it\n" +
            "4 nothing to do with it\n");
        return lib;
    }

    static Tip Find(TipLibrary lib, string fragment)
    {
        for (int i = 0; i < 50; i++)
        {
            Tip t = lib.Next("t", null);
            if (t != null && t.Text.Contains(fragment)) { return t; }
        }
        return null;
    }
}
