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
        public Mood Emotion = Mood.Talk;

        public Tip(string text, Mood emotion)
        {
            Text = text;
            Emotion = emotion;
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

        private void ParseFile(string fileName, string content)
        {
            string pool = fileName;
            int dot = pool.LastIndexOf('.');
            if (dot > 0)
            {
                pool = pool.Substring(0, dot);
            }

            Mood defaultMood = Mood.Talk;
            string[] lines = content.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#' || line.StartsWith("//"))
                {
                    continue;
                }

                // [section] starts a new pool.
                if (line[0] == '[' && line[line.Length - 1] == ']')
                {
                    pool = line.Substring(1, line.Length - 2).Trim();
                    defaultMood = Mood.Talk;
                    continue;
                }

                // @mood = idea sets the default mood for the rest of the section.
                if (line[0] == '@')
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0 && line.Substring(1, eq - 1).Trim().ToLowerInvariant() == "mood")
                    {
                        defaultMood = CharacterPack.MoodFromString(
                            line.Substring(eq + 1).Trim(), defaultMood);
                    }
                    continue;
                }

                Mood mood = defaultMood;
                string text = line;

                // "mood | text", but only when the prefix really is a mood word --
                // this keeps a stray '|' inside tip text from being misread.
                int bar = line.IndexOf('|');
                if (bar > 0)
                {
                    Mood parsed;
                    if (CharacterPack.TryParseMood(line.Substring(0, bar), out parsed))
                    {
                        mood = parsed;
                        text = line.Substring(bar + 1).Trim();
                    }
                }

                text = text.Replace("\\n", "\n");
                if (text.Length == 0)
                {
                    continue;
                }

                Add(pool, new Tip(text, mood));
            }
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

            int index = bag[bag.Count - 1];
            bag.RemoveAt(bag.Count - 1);
            _lastServed[pool] = index;
            return tips[index];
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
