using System;
using System.Collections.Generic;
using UnityEngine;

namespace ClippyAssistant
{
    /// <summary>
    /// Tiny "key = value" text parser.
    ///
    /// The mod loader blacklists System.Xml for mod assemblies, and hand-rolling
    /// XML would make character packs and tip files annoying to author anyway, so
    /// every data file in this mod is plain text:
    ///
    ///     # comment
    ///     key = value
    ///     anim idle = idle.png, frames=24, cols=6, fps=12, loop=true
    ///
    /// Keys are lower-cased and trimmed. Repeated keys are kept in order, which is
    /// what lets a pack declare many "anim ..." lines.
    /// </summary>
    public class TextConfig
    {
        private readonly List<string> _keys = new List<string>();
        private readonly List<string> _values = new List<string>();

        public static TextConfig Parse(string content)
        {
            TextConfig cfg = new TextConfig();
            if (content == null)
            {
                return cfg;
            }

            string[] lines = content.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#' || line.StartsWith("//"))
                {
                    continue;
                }

                int eq = line.IndexOf('=');
                if (eq <= 0)
                {
                    continue;
                }

                cfg._keys.Add(line.Substring(0, eq).Trim().ToLowerInvariant());
                cfg._values.Add(line.Substring(eq + 1).Trim());
            }
            return cfg;
        }

        public bool Has(string key)
        {
            return _keys.Contains(key.ToLowerInvariant());
        }

        public string GetString(string key, string fallback)
        {
            string k = key.ToLowerInvariant();
            for (int i = 0; i < _keys.Count; i++)
            {
                if (_keys[i] == k)
                {
                    return _values[i];
                }
            }
            return fallback;
        }

        public float GetFloat(string key, float fallback)
        {
            return ParseFloat(GetString(key, null), fallback);
        }

        public int GetInt(string key, int fallback)
        {
            return Mathf.RoundToInt(GetFloat(key, fallback));
        }

        public bool GetBool(string key, bool fallback)
        {
            return ParseBool(GetString(key, null), fallback);
        }

        public Color GetColour(string key, Color fallback)
        {
            string raw = GetString(key, null);
            if (raw == null)
            {
                return fallback;
            }

            string[] parts = raw.Split(',');
            if (parts.Length < 3)
            {
                return fallback;
            }

            float r = ParseFloat(parts[0], 0f) / 255f;
            float g = ParseFloat(parts[1], 0f) / 255f;
            float b = ParseFloat(parts[2], 0f) / 255f;
            float a = parts.Length > 3 ? ParseFloat(parts[3], 255f) / 255f : 1f;
            return new Color(r, g, b, a);
        }

        /// <summary>All values whose key starts with the given prefix, in file order.</summary>
        public List<KeyValuePair<string, string>> GetAllWithPrefix(string prefix)
        {
            string p = prefix.ToLowerInvariant();
            List<KeyValuePair<string, string>> result = new List<KeyValuePair<string, string>>();
            for (int i = 0; i < _keys.Count; i++)
            {
                if (_keys[i].StartsWith(p))
                {
                    result.Add(new KeyValuePair<string, string>(
                        _keys[i].Substring(p.Length).Trim(), _values[i]));
                }
            }
            return result;
        }

        // -- shared primitive parsing ------------------------------------------------

        /// <summary>
        /// Culture-invariant float parse. Mods run on whatever locale the player has,
        /// and a comma-decimal locale would otherwise mangle every number in a pack.
        /// </summary>
        public static float ParseFloat(string raw, float fallback)
        {
            if (raw == null)
            {
                return fallback;
            }
            float value;
            if (float.TryParse(raw.Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out value))
            {
                return value;
            }
            return fallback;
        }

        public static bool ParseBool(string raw, bool fallback)
        {
            if (raw == null)
            {
                return fallback;
            }
            string v = raw.Trim().ToLowerInvariant();
            if (v == "true" || v == "yes" || v == "1" || v == "on")
            {
                return true;
            }
            if (v == "false" || v == "no" || v == "0" || v == "off")
            {
                return false;
            }
            return fallback;
        }

        /// <summary>
        /// Parses trailing "name=value" attributes from a comma separated list, e.g.
        /// "idle.png, frames=24, cols=6". Returns the first (unnamed) item and fills
        /// <paramref name="attributes"/> with the rest.
        /// </summary>
        public static string ParseAttributeList(string raw, Dictionary<string, string> attributes)
        {
            string head = "";
            if (raw == null)
            {
                return head;
            }

            string[] parts = raw.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i].Trim();
                if (part.Length == 0)
                {
                    continue;
                }

                int eq = part.IndexOf('=');
                if (eq > 0)
                {
                    attributes[part.Substring(0, eq).Trim().ToLowerInvariant()] =
                        part.Substring(eq + 1).Trim();
                }
                else if (head.Length == 0)
                {
                    head = part;
                }
            }
            return head;
        }

        public static string Attribute(Dictionary<string, string> attributes, string key, string fallback)
        {
            string value;
            if (attributes.TryGetValue(key, out value))
            {
                return value;
            }
            return fallback;
        }

        /// <summary>Last path component, tolerating both separator styles.</summary>
        public static string FileName(string path)
        {
            if (path == null)
            {
                return "";
            }
            int slash = Mathf.Max(path.LastIndexOf('/'), path.LastIndexOf('\\'));
            return slash >= 0 ? path.Substring(slash + 1) : path;
        }
    }
}
