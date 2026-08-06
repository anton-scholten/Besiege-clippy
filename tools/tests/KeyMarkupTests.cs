using System;
using System.Collections.Generic;
using ClippyAssistant;

/// <summary>
/// Tests for the key markup in tips: what a "[key:...]" turns into, and where the
/// key caps land in the result.
///
/// The lookup is stubbed rather than real, so these run headless. What they check
/// is the part that has to be right for the caps to be drawn in the right place:
/// a cap's position is a plain index into the text returned, markup included,
/// because that is how Unity's text generator indexes what it lays out.
/// </summary>
static class KeyMarkupTests
{
    static int _passed;
    static int _failed;

    static void Check(bool condition, string what)
    {
        if (condition) { _passed++; Console.WriteLine("  PASS  " + what); }
        else { _failed++; Console.WriteLine("  FAIL  " + what); }
    }

    /// <summary>Stands in for the game's control scheme.</summary>
    static string Stub(string name, bool all)
    {
        if (name == "Building/Flip") { return "F"; }
        if (name == "Building/Undo") { return "Ctrl+Z"; }
        if (name == "Building/DeleteBlock") { return all ? "Del / X" : "Del"; }
        if (name == "AdvancedBuilding/Translate") { return "unbound"; }
        return null;
    }

    public static int Run()
    {
        Console.WriteLine("Key markup");

        KeyText one = KeyMarkup.Build("Press [key:Building/Flip] to flip.", Stub);
        Check(one.Text == "Press  F  to flip.", "a token becomes the key that is bound");
        Check(one.Caps.Count == 1, "one key, one cap");
        Check(one.Caps[0].Start == 7 && one.Caps[0].Length == 1, "the cap covers the key");
        Check(one.Text.Substring(one.Caps[0].Start, one.Caps[0].Length) == "F",
              "the span really is the key");

        KeyText chord = KeyMarkup.Build("[key:Building/Undo] undoes it.", Stub);
        Check(chord.Text == "CTRL  +  Z  undoes it.", "a chord is spaced so the caps clear the +");
        Check(chord.Caps.Count == 2, "each key of a chord gets its own cap");
        Check(chord.Text.Substring(chord.Caps[0].Start, chord.Caps[0].Length) == "CTRL",
              "first cap is the modifier");
        Check(chord.Text.Substring(chord.Caps[1].Start, chord.Caps[1].Length) == "Z",
              "second cap is the trigger");

        KeyText first = KeyMarkup.Build("[key:Building/DeleteBlock] removes it.", Stub);
        Check(first.Text == "DEL  removes it.", "[key:] asks for the first binding only");

        KeyText every = KeyMarkup.Build("[keys:Building/DeleteBlock] removes it.", Stub);
        Check(every.Text == "DEL  /  X  removes it.", "[keys:] asks for every alternative");
        Check(every.Caps.Count == 2, "both alternatives are capped");
        Check(every.Text.Substring(every.Caps[1].Start, every.Caps[1].Length) == "X",
              "the second alternative is placed after the separator");

        KeyText unbound = KeyMarkup.Build("[key:AdvancedBuilding/Translate] moves it.", Stub);
        Check(unbound.Text == "unbound  moves it.", "a cleared binding says so");
        Check(unbound.Caps.Count == 0, "and gets no box, since there is no key in it");

        KeyText unknown = KeyMarkup.Build("[key:Building/Frobnicate] does something.", Stub);
        Check(unknown.Text == "FROBNICATE  does something.",
              "an unresolvable name prints itself rather than vanishing");

        // A tip may carry its own markup. The cap has to be indexed past it, since
        // the generator counts those characters too -- this is the assertion that
        // keeps a box on its key rather than a tag's length to the left of it.
        KeyText rich = KeyMarkup.Build("<b>Press</b> [key:Building/Flip].", Stub);
        Check(rich.Text == "<b>Press</b>  F .", "rich text is passed through");
        Check(rich.Caps.Count == 1 &&
              rich.Text.Substring(rich.Caps[0].Start, rich.Caps[0].Length) == "F",
              "a cap is indexed past the tip's own tags");

        // The view draws keys at a smaller point size by wrapping them in a size
        // tag. That must not move the caps, or every box lands beside its key.
        KeyText tagged = KeyMarkup.Build("Press [key:Building/Undo] now.", Stub,
                                         "<size=15>", "</size>");
        Check(tagged.Text == "Press  <size=15>CTRL</size>  +  <size=15>Z</size>  now.",
              "keys can be wrapped in tags of the caller's choosing");
        Check(tagged.Caps.Count == 2 &&
              tagged.Text.Substring(tagged.Caps[0].Start, tagged.Caps[0].Length) == "CTRL" &&
              tagged.Text.Substring(tagged.Caps[1].Start, tagged.Caps[1].Length) == "Z",
              "a cap is indexed past its own wrapping tag");

        KeyText none = KeyMarkup.Build("Nothing to see here.", Stub);
        Check(none.Text == "Nothing to see here." && none.Caps.Count == 0,
              "text without tokens is untouched");
        Check(!KeyMarkup.HasKeys("Nothing to see here."), "and is recognised as such");
        Check(KeyMarkup.HasKeys("a [key:x] b"), "text with tokens is recognised too");

        KeyText broken = KeyMarkup.Build("An unclosed [key:Building/Flip is just text.", Stub);
        Check(broken.Text == "An unclosed [key:Building/Flip is just text.",
              "an unterminated token is left alone");

        KeyText bare = KeyMarkup.Build("[key:Building/Flip]", Stub);
        Check(bare.Text == "F" && bare.Caps.Count == 1,
              "a tip that is nothing but a key gets no padding it does not need");

        KeyText two = KeyMarkup.Build("[key:Building/Flip] and [key:Building/Flip]", Stub);
        Check(two.Text == "F  and  F", "tokens either side of a word each get their gap");
        Check(two.Caps.Count == 2 && two.Caps[1].Start == 8,
              "a second token is placed after the first substitution, not the token");
        Check(two.Text.Substring(two.Caps[1].Start, two.Caps[1].Length) == "F",
              "and lands on its key");

        // A tip that starts and ends with a token has the shape of a [section]
        // header. The tip parser has to tell them apart.
        TipLibrary lib = new TipLibrary();
        lib.ParseFile("k.txt", "[key:Building/Flip] flips, [key:Building/Rotate] rotates");
        Check(lib.HasPool("k") && lib.TipCount == 1,
              "a tip wrapped in key tokens is a tip, not a section header");

        TipLibrary sections = new TipLibrary();
        sections.ParseFile("s.txt", "[greet]\nhello");
        Check(sections.HasPool("greet"), "a real section header still starts a pool");

        Console.WriteLine();
        Console.WriteLine(_failed == 0
            ? "KEY MARKUP TESTS PASS (" + _passed + " assertions)"
            : "KEY MARKUP TESTS FAILED (" + _failed + " of " + (_passed + _failed) + ")");
        return _failed;
    }
}
