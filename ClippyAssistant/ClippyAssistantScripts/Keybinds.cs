using System;
using UnityEngine;

namespace ClippyAssistant
{
    /// <summary>
    /// Answers "which key is that, actually?" for the tips.
    ///
    /// A tip that says "press F to flip" is wrong for anyone who rebound flip, and
    /// wrong in a way they cannot correct. Besiege keeps the real answer in
    /// <c>InputManager.Scheme</c>: a <c>ControlScheme</c> of five categories, each an
    /// array of <c>ControlEntry</c> (a name plus one or more <c>ControlOption</c>,
    /// each of which is a chord of KeyCodes). The player's own bindings are loaded
    /// into it at startup, so reading it gives what is actually bound right now.
    ///
    /// This is the one place the mod touches a class outside the Modding namespace,
    /// which the rest of it deliberately avoids because those can change without
    /// notice. The trade is deliberate and contained: every lookup is wrapped, and a
    /// failure falls back to the table of stock bindings below, which is what the
    /// tips would have hardcoded anyway. So the worst case is the old behaviour.
    /// </summary>
    public static class Keybinds
    {
        /// <summary>Names beginning with this resolve through the mod loader's own keys.</summary>
        private const string ModPrefix = "mod/";

        private static bool _warned;

        /// <summary>
        /// The keys bound to <paramref name="name"/>, as "Ctrl+Z" or "Del / X".
        /// <paramref name="allOptions"/> asks for every alternative rather than the
        /// first. Returns null if the name is not a binding at all.
        ///
        /// The name is either "Category/Entry" ("Building/Flip") or just the entry,
        /// in which case categories are searched in the order below.
        /// </summary>
        public static string Describe(string name, bool allOptions)
        {
            if (name == null || name.Trim().Length == 0)
            {
                return null;
            }
            name = name.Trim();

            string found = null;
            try
            {
                found = name.StartsWith(ModPrefix, StringComparison.OrdinalIgnoreCase)
                    ? DescribeModKey(name.Substring(ModPrefix.Length))
                    : DescribeGameKey(name);
            }
            catch (Exception e)
            {
                // Outside a level there may be no InputManager at all, and the class
                // is not part of the modding API, so it is allowed to change. Say so
                // once, then quietly use the stock bindings.
                if (!_warned)
                {
                    _warned = true;
                    Log.Info("Live keybindings are not readable (" + e.Message +
                             "); tips will quote Besiege's defaults.");
                }
            }

            if (found == null)
            {
                found = Stock(name);
            }
            if (found == null)
            {
                return null;
            }
            return allOptions ? found : FirstOption(found);
        }

        public static string FirstOption(string described)
        {
            if (described == null)
            {
                return null;
            }
            int cut = described.IndexOf(KeyMarkup.OptionSeparator, StringComparison.Ordinal);
            return cut < 0 ? described : described.Substring(0, cut);
        }

        // -- the game's own scheme ---------------------------------------------------

        private static string DescribeGameKey(string name)
        {
            ControlScheme scheme = InputManager.Scheme;
            if (scheme == null)
            {
                return null;
            }

            string category = null;
            string entry = name;
            int slash = name.IndexOf('/');
            if (slash > 0)
            {
                category = name.Substring(0, slash);
                entry = name.Substring(slash + 1);
            }

            string result = null;
            if (Matches(category, "General"))
            {
                result = Search(scheme.General, entry);
            }
            if (result == null && Matches(category, "Building"))
            {
                result = Search(scheme.Building, entry);
            }
            if (result == null && Matches(category, "AdvancedBuilding"))
            {
                result = Search(scheme.AdvancedBuilding, entry);
            }
            if (result == null && Matches(category, "Blocks"))
            {
                result = Search(scheme.Blocks, entry);
            }
            if (result == null && Matches(category, "LevelEditor"))
            {
                result = Search(scheme.LevelEditor, entry);
            }
            return result;
        }

        /// <summary>True if this category should be searched: all of them, or the named one.</summary>
        private static bool Matches(string wanted, string category)
        {
            return wanted == null ||
                   string.Equals(wanted, category, StringComparison.OrdinalIgnoreCase);
        }

        private static string Search(ControlScheme.ControlEntry[] entries, string name)
        {
            if (entries == null)
            {
                return null;
            }
            for (int i = 0; i < entries.Length; i++)
            {
                ControlScheme.ControlEntry entry = entries[i];
                if (entry == null || entry.Name == null ||
                    !string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                return Options(entry);
            }
            return null;
        }

        /// <summary>Every bound alternative of one entry, joined for display.</summary>
        private static string Options(ControlScheme.ControlEntry entry)
        {
            if (entry.Options == null)
            {
                return null;
            }

            string all = "";
            for (int i = 0; i < entry.Options.Length; i++)
            {
                string chord = Chord(entry.Options[i]);
                if (chord.Length == 0)
                {
                    continue;                       // an unbound alternative
                }
                if (all.Length > 0)
                {
                    all += KeyMarkup.OptionSeparator;
                }
                all += chord;
            }
            // An entry that exists but is bound to nothing is not the same as one we
            // could not find: returning "" here would print an empty box, and
            // returning null would quote a default the player has deliberately
            // cleared. Both are wrong, so say it plainly.
            return all.Length > 0 ? all : KeyMarkup.Unbound;
        }

        private static string Chord(ControlScheme.ControlOption option)
        {
            if (option == null || option.Keys == null)
            {
                return "";
            }
            string chord = "";
            for (int i = 0; i < option.Keys.Length; i++)
            {
                string key = KeyName(option.Keys[i]);
                if (key.Length == 0)
                {
                    continue;
                }
                if (chord.Length > 0)
                {
                    chord += "+";
                }
                chord += key;
            }
            return chord;
        }

        // -- the mod loader's own keys -----------------------------------------------

        private static string DescribeModKey(string name)
        {
            // A ModKey will not say which keys it holds -- Trigger and Modifier are
            // not public, and it only offers "is it down right now". The controls
            // screen has the same problem and solves it by asking ControlScheme to
            // turn every mod's keys into ordinary control entries, which do expose
            // theirs. Entries come out named "<Mod name>: <key name>", so the key
            // name alone is enough to find ours.
            ControlScheme.ControlEntry[] ignored;
            ControlScheme.ControlEntry[] modEntries =
                ControlScheme.GenerateModControlList(out ignored);
            if (modEntries == null)
            {
                return null;
            }

            string suffix = ": " + name;
            for (int i = 0; i < modEntries.Length; i++)
            {
                ControlScheme.ControlEntry entry = modEntries[i];
                if (entry == null || entry.Name == null)
                {
                    continue;
                }
                if (entry.Name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return Options(entry);
                }
            }
            return null;
        }

        // -- key names ---------------------------------------------------------------

        /// <summary>
        /// A KeyCode as a player would write it. KeyCode.ToString gives the internal
        /// spelling -- "LeftControl", "Alpha1", "Mouse0" -- which is not what is
        /// printed on anybody's keyboard.
        /// </summary>
        public static string KeyName(KeyCode key)
        {
            if (key == KeyCode.None) { return ""; }

            if (key == KeyCode.LeftControl || key == KeyCode.RightControl) { return "Ctrl"; }
            if (key == KeyCode.LeftShift || key == KeyCode.RightShift) { return "Shift"; }
            if (key == KeyCode.LeftAlt || key == KeyCode.RightAlt) { return "Alt"; }
            if (key == KeyCode.LeftCommand || key == KeyCode.RightCommand) { return "Cmd"; }

            if (key == KeyCode.Mouse0) { return "LMB"; }
            if (key == KeyCode.Mouse1) { return "RMB"; }
            if (key == KeyCode.Mouse2) { return "MMB"; }

            if (key == KeyCode.UpArrow) { return "Up"; }
            if (key == KeyCode.DownArrow) { return "Down"; }
            if (key == KeyCode.LeftArrow) { return "Left"; }
            if (key == KeyCode.RightArrow) { return "Right"; }

            if (key == KeyCode.Return || key == KeyCode.KeypadEnter) { return "Enter"; }
            if (key == KeyCode.Escape) { return "Esc"; }
            if (key == KeyCode.Delete) { return "Del"; }
            if (key == KeyCode.Backspace) { return "Bksp"; }
            if (key == KeyCode.PageUp) { return "PgUp"; }
            if (key == KeyCode.PageDown) { return "PgDn"; }
            if (key == KeyCode.CapsLock) { return "Caps"; }

            string name = key.ToString();

            // "Alpha1" is the 1 key; "Keypad1" is the other one.
            if (name.StartsWith("Alpha", StringComparison.Ordinal) && name.Length > 5)
            {
                return name.Substring(5);
            }
            if (name.StartsWith("Keypad", StringComparison.Ordinal) && name.Length > 6)
            {
                return "Num" + name.Substring(6);
            }
            return name;
        }

        // -- stock bindings ----------------------------------------------------------

        /// <summary>
        /// Besiege's defaults, for when the live scheme cannot be read -- on the title
        /// screen before a level has ever been entered, or if the game's control
        /// classes change under us. Only the bindings the shipped tips actually quote
        /// are listed; anything else simply prints nothing, which is the honest answer.
        /// </summary>
        private static string Stock(string name)
        {
            for (int i = 0; i < Defaults.Length; i += 2)
            {
                if (string.Equals(Defaults[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return Defaults[i + 1];
                }
                // Also match on the entry alone, so "Flip" finds "Building/Flip".
                int slash = Defaults[i].IndexOf('/');
                if (slash > 0 &&
                    string.Equals(Defaults[i].Substring(slash + 1), name,
                                  StringComparison.OrdinalIgnoreCase))
                {
                    return Defaults[i + 1];
                }
            }
            return null;
        }

        private static readonly string[] Defaults =
        {
            "General/Simulation",              "Space",
            "General/ToggleUI",                "Tab",
            "General/Console",                 "Ctrl+K",
            "General/ResetCamera",             "F1",
            "General/ExtendedInfo",            "F2",
            "General/SnapCamera",              "Alt",
            "General/Screenshot",              "F12",
            "General/MoveCamera",              "W / A / S / D",
            "General/RotateCamera",            "RMB",

            "Building/Flip",                   "F",
            "Building/Rotate",                 "R",
            "Building/DeleteBlock",            "Del / X",
            "Building/PickBlock",              "Ctrl+MMB",
            "Building/CopyInformation",        "Ctrl+C",
            "Building/PasteInformation",       "Ctrl+V",
            "Building/Undo",                   "Ctrl+Z",
            "Building/Redo",                   "Ctrl+Y",
            "Building/FindBlock",              "Ctrl+F",

            "AdvancedBuilding/SelectAll",      "Ctrl+A",
            "AdvancedBuilding/SelectInverse",  "Ctrl+I",
            "AdvancedBuilding/Duplicate",      "Ctrl+D",
            "AdvancedBuilding/ToggleGrid",     "Ctrl",
            "AdvancedBuilding/SelectMoreObjects", "Shift",

            "Blocks/Steering",                 "Left / Right",
            "Blocks/Wheels",                   "Up / Down",
            "Blocks/Camera",                   "F",
            "Blocks/Flamethrower",             "Y",
            "Blocks/Cannons",                  "C",
            "Blocks/Piston",                   "H",
            "Blocks/Grenade",                  "K",
            "Blocks/Spring",                   "L",
            "Blocks/Rope",                     "N / M",
            "Blocks/Jaw",                      "X",
            "Blocks/Rocket",                   "T",
            "Blocks/FlyingBlock",              "O",
            "Blocks/Balloon",                  "U / J",
            "Blocks/Detach",                   "V",
            "Blocks/Pin",                      "P",

            "mod/toggle-assistant",            "Ctrl+J",
            "mod/assistant-next-tip",          "Ctrl+L"
        };
    }
}
