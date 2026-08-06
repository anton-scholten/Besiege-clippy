using System;
using System.Collections.Generic;
using System.Text;

namespace ClippyAssistant
{
    /// <summary>
    /// Where a key cap should be drawn: an index into the text, and how many
    /// characters the key is.
    ///
    /// The index counts every character of the string, rich text markup included,
    /// because that is how Unity's text generator indexes what it lays out -- its
    /// characters array has an entry per character of the input, tags and all, with
    /// the tag entries carrying no width. Counting only visible characters here put
    /// every box a tag's length away from its key.
    /// </summary>
    public class KeyCap
    {
        public int Start;
        public int Length;

        public KeyCap(int start, int length)
        {
            Start = start;
            Length = length;
        }
    }

    /// <summary>Text ready to display, plus the runs inside it that are keys.</summary>
    public class KeyText
    {
        public string Text = "";
        public readonly List<KeyCap> Caps = new List<KeyCap>();
    }

    /// <summary>Resolves a binding name to its keys. See <see cref="Keybinds.Describe"/>.</summary>
    public delegate string KeyLookup(string name, bool allOptions);

    /// <summary>
    /// Turns "[key:Building/Flip]" in a tip into the key that is actually bound, and
    /// records where it landed so the view can draw a key cap around it.
    ///
    ///     [key:Building/Flip]     the first binding          -> F
    ///     [keys:Blocks/Steering]  every alternative          -> Left / Right
    ///
    /// Positions come out as plain indices into the text it returns, markup and all,
    /// which is how the text generator indexes the layout the view has to line the
    /// boxes up with. Splitting the work this way keeps every rule here testable
    /// without Unity -- the view only has to turn spans into rectangles.
    /// </summary>
    public static class KeyMarkup
    {
        /// <summary>
        /// Separates the alternatives of one binding, e.g. "Del / X". Lives here
        /// rather than with the lookup because it is a detail of how a binding is
        /// written down, and this is the only code that has to take it apart again.
        /// </summary>
        public const string OptionSeparator = " / ";

        /// <summary>What a binding the player has deliberately cleared prints as.</summary>
        public const string Unbound = "unbound";

        private const string Single = "[key:";
        private const string Multiple = "[keys:";

        /// <summary>Cheap test for whether a string needs any of this at all.</summary>
        public static bool HasKeys(string raw)
        {
            return raw != null &&
                   (raw.IndexOf(Single, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    raw.IndexOf(Multiple, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public static KeyText Build(string raw, KeyLookup lookup)
        {
            return Build(raw, lookup, null, null);
        }

        /// <summary>
        /// As above, but wrapping each key's letters in <paramref name="capOpen"/> and
        /// <paramref name="capClose"/> -- rich text tags the caller wants applied to
        /// keys and nothing else, such as a smaller font size.
        ///
        /// They are written into the text without being counted, exactly like the
        /// tags a tip brings with it, so the cap positions still refer to the letters
        /// themselves.
        /// </summary>
        public static KeyText Build(string raw, KeyLookup lookup,
                                    string capOpen, string capClose)
        {
            KeyText result = new KeyText();
            if (raw == null)
            {
                return result;
            }

            StringBuilder text = new StringBuilder(raw.Length + 16);
            int i = 0;

            while (i < raw.Length)
            {
                bool many;
                int close;
                string name = ReadToken(raw, i, out many, out close);
                if (name == null)
                {
                    text.Append(raw[i]);
                    i++;
                    continue;
                }

                string keys = lookup != null ? lookup(name, many) : null;
                if (keys == null || keys.Length == 0)
                {
                    // Not a binding we know. Print the name rather than swallowing
                    // the token, so a typo in a tip file is visible instead of
                    // leaving a sentence with a hole in it.
                    keys = EntryOf(name);
                }
                Pad(text);
                Emit(text, keys, result.Caps, capOpen, capClose);
                i = close + 1;
                // And room on the other side, unless the tip ends or breaks here.
                if (i < raw.Length && raw[i] != '\n')
                {
                    text.Append(' ');
                }
            }

            result.Text = text.ToString();
            return result;
        }

        /// <summary>The same substitution without the cap positions, for logs and tests.</summary>
        public static string Plain(string raw, KeyLookup lookup)
        {
            return Build(raw, lookup).Text;
        }

        // -- parsing -----------------------------------------------------------------

        /// <summary>
        /// Reads "[key:NAME]" at <paramref name="at"/>. Returns the name, or null if
        /// there is no token here.
        /// </summary>
        private static string ReadToken(string raw, int at, out bool many, out int close)
        {
            many = false;
            close = -1;
            if (raw[at] != '[')
            {
                return null;
            }

            string opener;
            if (StartsWith(raw, at, Multiple))
            {
                opener = Multiple;
                many = true;
            }
            else if (StartsWith(raw, at, Single))
            {
                opener = Single;
            }
            else
            {
                return null;
            }

            int end = raw.IndexOf(']', at + opener.Length);
            if (end < 0)
            {
                return null;                  // unterminated; treat as ordinary text
            }
            close = end;
            return raw.Substring(at + opener.Length, end - at - opener.Length).Trim();
        }

        private static bool StartsWith(string raw, int at, string what)
        {
            if (at + what.Length > raw.Length)
            {
                return false;
            }
            return string.Compare(raw, at, what, 0, what.Length,
                                  StringComparison.OrdinalIgnoreCase) == 0;
        }

        /// <summary>"Building/Flip" -> "Flip", for when a name cannot be resolved.</summary>
        private static string EntryOf(string name)
        {
            int slash = name.LastIndexOf('/');
            return slash >= 0 && slash + 1 < name.Length ? name.Substring(slash + 1) : name;
        }

        // -- emitting ----------------------------------------------------------------

        /// <summary>
        /// Writes one binding out, capping each key and leaving the joins as plain
        /// text: "Ctrl+Z" becomes [CTRL] + [Z], "Del / X" becomes [DEL] / [X].
        ///
        /// The spaces are load-bearing. A cap is drawn wider than its letters, so
        /// without room around it the box collides with whatever is beside it -- the
        /// "+", or the next word. Two spaces is what it takes for the box to sit in
        /// a gap rather than on top of a neighbour.
        ///
        /// Key names are upper-cased for the same reason Besiege's own key prompts
        /// are: capitals all reach the same height and none of them drop below the
        /// baseline, so every box in a tip is identically sized and none of them has
        /// a letter hanging out of the bottom.
        /// </summary>
        private static void Emit(StringBuilder text, string keys, List<KeyCap> caps,
                                 string capOpen, string capClose)
        {
            string[] options = keys.Split(new string[] { OptionSeparator },
                                          StringSplitOptions.RemoveEmptyEntries);
            for (int o = 0; o < options.Length; o++)
            {
                if (o > 0)
                {
                    text.Append("  /  ");
                }

                string[] chord = options[o].Split('+');
                for (int k = 0; k < chord.Length; k++)
                {
                    string key = chord[k].Trim();
                    if (key.Length == 0)
                    {
                        continue;
                    }
                    if (k > 0)
                    {
                        text.Append("  +  ");
                    }

                    // A binding the player cleared has no key to draw a box around.
                    if (string.Equals(key, Unbound, StringComparison.OrdinalIgnoreCase))
                    {
                        text.Append(key);
                        continue;
                    }

                    key = key.ToUpperInvariant();
                    if (capOpen != null)
                    {
                        text.Append(capOpen);
                    }
                    caps.Add(new KeyCap(text.Length, key.Length));
                    text.Append(key);
                    if (capClose != null)
                    {
                        text.Append(capClose);
                    }
                }
            }
        }

        /// <summary>
        /// Puts a space beside a key cap, unless there is already room there.
        ///
        /// The tip's own wording supplies one -- "press [key:...] to flip" -- and a
        /// box needs about two spaces of clearance, so this tops up rather than
        /// inserting blindly. At the start of the text, or against a line break,
        /// nothing is added: a cap that opens a line should sit at the margin like
        /// any other word.
        /// </summary>
        private static void Pad(StringBuilder text)
        {
            if (text.Length == 0 || text[text.Length - 1] == '\n')
            {
                return;
            }
            text.Append(' ');
        }
    }
}
