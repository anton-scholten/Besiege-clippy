using System;
using System.Collections.Generic;
using UnityEngine;

namespace ClippyAssistant
{
    /// <summary>A single thing the assistant can say.</summary>
    public class Tip
    {
        public string Text;

        // Deliberately NOT named "Mood". A member with the same name as its own
        // type is legal C# (the spec's "Color Color" case), but it sends Besiege's
        // in-game Mono compiler into an infinite recursion that takes the whole
        // game down with a SIGABRT before it can report any error.
        public int Emotion = Mood.Talk;

        /// <summary>Topics this tip was explicitly tagged with; never null.</summary>
        public string[] Topics = EmptyTopics;

        private static readonly string[] EmptyTopics = new string[0];

        // An explicit tag is a stronger signal than the text happening to mention
        // something, so the two score differently.
        private const float TaggedScore = 1f;
        private const float MentionedScore = 0.55f;

        public Tip(string text, int emotion)
        {
            Text = text;
            Emotion = emotion;
        }

        /// <summary>
        /// How well this tip answers a topic. Zero means it does not.
        ///
        /// A "block:&lt;name&gt;" topic also matches a tip whose text simply names
        /// that block -- tips already write block names out ("The PIN BLOCK freezes
        /// blocks in place"), so the shipped tips became block-aware without anyone
        /// having to tag a hundred lines by hand.
        /// </summary>
        public float ScoreFor(string topic)
        {
            if (topic == null || topic.Length == 0)
            {
                return 0f;
            }

            for (int i = 0; i < Topics.Length; i++)
            {
                if (string.Equals(Topics[i], topic, StringComparison.OrdinalIgnoreCase))
                {
                    return TaggedScore;
                }
            }

            if (Text != null && topic.Length > 6 &&
                topic.StartsWith("block:", StringComparison.OrdinalIgnoreCase))
            {
                string name = topic.Substring(6);
                if (name.Length >= 3 &&
                    Text.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return MentionedScore;
                }
            }

            return 0f;
        }
    }

    /// <summary>
    /// All tip text, loaded from Tips/*.txt at startup.
    ///
    /// File format (see Tips/README for the user-facing version):
    ///
    ///     # comment
    ///     [pool-name]                  section header, defaults to the file name
    ///     idea | It looks like you're building a catapult.
    ///     A line with no mood prefix uses the pool's default mood.
    ///
    /// Pools are drawn from with a shuffle bag so players see every tip in a pool
    /// before any repeats.
    /// </summary>
    public class TipLibrary
    {
        public const string TipsDir = "Tips";

        private readonly Dictionary<string, List<Tip>> _pools =
            new Dictionary<string, List<Tip>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<int>> _bags =
            new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _lastServed =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        private readonly System.Random _random = new System.Random();

        public int PoolCount
        {
            get { return _pools.Count; }
        }

        public int TipCount
        {
            get
            {
                int n = 0;
                foreach (KeyValuePair<string, List<Tip>> pool in _pools)
                {
                    n += pool.Value.Count;
                }
                return n;
            }
        }

        public bool HasPool(string pool)
        {
            return pool != null && _pools.ContainsKey(pool) && _pools[pool].Count > 0;
        }

        public static TipLibrary Load()
        {
            TipLibrary library = new TipLibrary();
            try
            {
                if (!Modding.ModIO.ExistsDirectory(TipsDir, false))
                {
                    Log.Warn("No Tips directory found - the assistant will have nothing to say.");
                    return library;
                }

                string[] files = Modding.ModIO.GetFiles(TipsDir, "*.txt", false);
                for (int i = 0; i < files.Length; i++)
                {
                    string file = TextConfig.FileName(files[i]);
                    if (file.Length == 0)
                    {
                        continue;
                    }
                    library.ParseFile(file, Modding.ModIO.ReadAllText(TipsDir + "/" + file, false));
                }
            }
            catch (Exception e)
            {
                Log.Error("Failed to load tips: " + e);
            }

            Log.Info("Loaded " + library.TipCount + " tips in " + library.PoolCount + " pools");
            return library;
        }

        /// <summary>Parses one tip file. Public so it can be exercised without ModIO.</summary>
        public void ParseFile(string fileName, string content)
        {
            string pool = fileName;
            int dot = pool.LastIndexOf('.');
            if (dot > 0)
            {
                pool = pool.Substring(0, dot);
            }

            int defaultMood = Mood.Talk;
            string[] defaultTopics = new string[0];
            string[] lines = content.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#' || line.StartsWith("//"))
                {
                    continue;
                }

                // [section] starts a new pool. A tip may both begin and end with a
                // key token -- "[key:Building/Rotate] rotates, [key:Building/Flip]"
                // -- which has this exact shape, so a colon rules it out: pool names
                // never contain one and every key token does.
                if (line[0] == '[' && line[line.Length - 1] == ']' && line.IndexOf(':') < 0)
                {
                    pool = line.Substring(1, line.Length - 2).Trim();
                    defaultMood = Mood.Talk;
                    defaultTopics = new string[0];
                    continue;
                }

                // @mood = idea       default mood for the lines that follow
                // @topics = fire, npc  default topics for the lines that follow
                if (line[0] == '@')
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0)
                    {
                        string key = line.Substring(1, eq - 1).Trim().ToLowerInvariant();
                        string value = line.Substring(eq + 1).Trim();
                        if (key == "mood")
                        {
                            defaultMood = CharacterPack.MoodFromString(value, defaultMood);
                        }
                        else if (key == "topic" || key == "topics")
                        {
                            defaultTopics = SplitTopics(value);
                        }
                    }
                    continue;
                }

                int mood = defaultMood;
                string[] topics = defaultTopics;
                string text = line;

                // "mood | text", or "mood+topic+topic | text", or "+topic | text".
                // Only treated as a prefix when it really parses as one, so a stray
                // '|' inside tip text is not misread as a separator.
                int bar = line.IndexOf('|');
                if (bar > 0)
                {
                    int parsedMood;
                    string[] parsedTopics;
                    if (TryParsePrefix(line.Substring(0, bar), defaultMood,
                                       out parsedMood, out parsedTopics))
                    {
                        mood = parsedMood;
                        text = line.Substring(bar + 1).Trim();
                        if (parsedTopics.Length > 0)
                        {
                            topics = Merge(defaultTopics, parsedTopics);
                        }
                    }
                }

                text = text.Replace("\\n", "\n");
                if (text.Length == 0)
                {
                    continue;
                }

                Tip tip = new Tip(text, mood);
                tip.Topics = topics;
                Add(pool, tip);
            }
        }

        /// <summary>
        /// Reads a "mood+topic+topic" prefix. Succeeds only if every part is either
        /// a mood word (the first part, optionally empty) or a bare topic token, so
        /// ordinary prose before a '|' is left alone as tip text.
        /// </summary>
        private static bool TryParsePrefix(string prefix, int defaultMood,
                                           out int mood, out string[] topics)
        {
            mood = defaultMood;
            topics = new string[0];

            prefix = prefix.Trim();
            if (prefix.Length == 0)
            {
                return false;
            }

            string[] parts = prefix.Split('+');
            List<string> found = new List<string>();

            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i].Trim();
                if (i == 0)
                {
                    // First part is the mood, and may be empty as in "+fire | ...".
                    if (part.Length == 0)
                    {
                        if (parts.Length == 1)
                        {
                            return false;
                        }
                        continue;
                    }
                    int parsed;
                    if (!CharacterPack.TryParseMood(part, out parsed))
                    {
                        return false;
                    }
                    mood = parsed;
                    continue;
                }

                if (!IsTopicToken(part))
                {
                    return false;
                }
                found.Add(part);
            }

            topics = found.ToArray();
            return true;
        }

        /// <summary>A topic is one word: letters, digits, ':', '-' or '_'.</summary>
        private static bool IsTopicToken(string s)
        {
            if (s == null || s.Length == 0)
            {
                return false;
            }
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (!char.IsLetterOrDigit(c) && c != ':' && c != '-' && c != '_')
                {
                    return false;
                }
            }
            return true;
        }

        private static string[] SplitTopics(string value)
        {
            if (value == null || value.Trim().Length == 0)
            {
                return new string[0];
            }
            string[] parts = value.Split(',');
            List<string> topics = new List<string>();
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i].Trim();
                if (part.Length > 0)
                {
                    topics.Add(part);
                }
            }
            return topics.ToArray();
        }

        private static string[] Merge(string[] a, string[] b)
        {
            if (a.Length == 0)
            {
                return b;
            }
            List<string> all = new List<string>(a);
            for (int i = 0; i < b.Length; i++)
            {
                if (!all.Contains(b[i]))
                {
                    all.Add(b[i]);
                }
            }
            return all.ToArray();
        }

        private void Add(string pool, Tip tip)
        {
            List<Tip> tips;
            if (!_pools.TryGetValue(pool, out tips))
            {
                tips = new List<Tip>();
                _pools[pool] = tips;
            }
            tips.Add(tip);
        }

        /// <summary>
        /// Next tip from a pool, cycling through the whole pool before repeating.
        /// Returns null when the pool is empty or unknown.
        /// </summary>
        public Tip Next(string pool)
        {
            return Next(pool, null);
        }

        /// <summary>
        /// Next tip from a pool, biased towards whatever is currently interesting.
        ///
        /// The shuffle bag still decides the running order, so every tip is seen
        /// before any repeats. What <paramref name="topics"/> does is let a relevant
        /// tip jump the queue: if something in the bag speaks to what just happened,
        /// it is usually pulled out early. Usually, not always -- an assistant that
        /// comments on every single event is worse than one that sometimes does.
        /// </summary>
        public Tip Next(string pool, TipTopics topics)
        {
            List<Tip> tips;
            if (pool == null || !_pools.TryGetValue(pool, out tips) || tips.Count == 0)
            {
                return null;
            }

            if (tips.Count == 1)
            {
                return tips[0];
            }

            List<int> bag;
            if (!_bags.TryGetValue(pool, out bag) || bag.Count == 0)
            {
                bag = new List<int>(tips.Count);
                for (int i = 0; i < tips.Count; i++)
                {
                    bag.Add(i);
                }
                Shuffle(bag);

                // Avoid showing the same tip twice across a bag boundary.
                int last;
                if (bag.Count > 1 && _lastServed.TryGetValue(pool, out last) && bag[bag.Count - 1] == last)
                {
                    int swap = bag[bag.Count - 1];
                    bag[bag.Count - 1] = bag[0];
                    bag[0] = swap;
                }
                _bags[pool] = bag;
            }

            int slot = bag.Count - 1;

            int relevant = BestMatch(tips, bag, topics);
            if (relevant >= 0 && _random.NextDouble() < BiasChance)
            {
                slot = relevant;
            }

            int index = bag[slot];
            bag.RemoveAt(slot);
            _lastServed[pool] = index;
            return tips[index];
        }

        /// <summary>
        /// How often a relevant tip is allowed to jump the queue. Not 1.0 on
        /// purpose: an assistant that pounces on every event is exhausting.
        /// </summary>
        private const double BiasChance = 0.75;

        /// <summary>
        /// Position in the bag of the tip that best answers the live topics, or -1
        /// when nothing in the bag is relevant. Ties go to the tip the bag would
        /// have reached soonest anyway.
        /// </summary>
        private static int BestMatch(List<Tip> tips, List<int> bag, TipTopics topics)
        {
            if (topics == null || !topics.Any)
            {
                return -1;
            }

            List<string> names = topics.Names();
            int bestSlot = -1;
            float bestScore = 0f;

            for (int slot = bag.Count - 1; slot >= 0; slot--)
            {
                Tip tip = tips[bag[slot]];
                float score = 0f;
                for (int i = 0; i < names.Count; i++)
                {
                    float match = tip.ScoreFor(names[i]);
                    if (match > 0f)
                    {
                        score += match * topics.WeightOf(names[i]);
                    }
                }
                if (score > bestScore)
                {
                    bestScore = score;
                    bestSlot = slot;
                }
            }

            return bestSlot;
        }

        private void Shuffle(List<int> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _random.Next(i + 1);
                int tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
