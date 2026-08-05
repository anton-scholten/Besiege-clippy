using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ClippyAssistant
{
    /// <summary>
    /// A small recursive-descent JSON reader, used to parse clippy.js agent files.
    ///
    /// Written by hand rather than pulled from a library because the mod loader
    /// blacklists System.Xml and mods should not take a hard dependency on whatever
    /// JSON assembly the game happens to ship.
    ///
    /// Values map to: Dictionary&lt;string, object&gt;, List&lt;object&gt;, string,
    /// double, bool, and null.
    /// </summary>
    public static class Json
    {
        /// <summary>
        /// Parses a JSON document. Returns null if the text is not valid JSON;
        /// <paramref name="error"/> then describes the problem.
        /// </summary>
        public static object Parse(string text, out string error)
        {
            error = null;
            if (text == null)
            {
                error = "no content";
                return null;
            }

            int index = 0;
            try
            {
                object value = ParseValue(text, ref index);
                return value;
            }
            catch (Exception e)
            {
                error = e.Message + " (at offset " + index + ")";
                return null;
            }
        }

        /// <summary>
        /// clippy.js ships agent data as JavaScript: <c>clippy.ready('Name', { ... });</c>
        /// This trims any such wrapper down to the outermost JSON object so the same
        /// file works whether it is named agent.js or agent.json.
        /// </summary>
        public static string StripJsWrapper(string text)
        {
            if (text == null)
            {
                return null;
            }

            int open = text.IndexOf('{');
            int close = text.LastIndexOf('}');
            if (open >= 0 && close > open)
            {
                return text.Substring(open, close - open + 1);
            }
            return text;
        }

        // -- typed accessors ---------------------------------------------------------

        public static Dictionary<string, object> AsObject(object value)
        {
            return value as Dictionary<string, object>;
        }

        public static List<object> AsArray(object value)
        {
            return value as List<object>;
        }

        public static object Member(object value, string key)
        {
            Dictionary<string, object> obj = AsObject(value);
            object result;
            if (obj != null && obj.TryGetValue(key, out result))
            {
                return result;
            }
            return null;
        }

        public static double Number(object value, double fallback)
        {
            if (value is double)
            {
                return (double)value;
            }
            return fallback;
        }

        public static int Int(object value, int fallback)
        {
            if (value is double)
            {
                return (int)Math.Round((double)value);
            }
            return fallback;
        }

        public static string Text(object value, string fallback)
        {
            string s = value as string;
            return s != null ? s : fallback;
        }

        public static bool Bool(object value, bool fallback)
        {
            if (value is bool)
            {
                return (bool)value;
            }
            return fallback;
        }

        // -- parsing -----------------------------------------------------------------

        private static void SkipWhitespace(string s, ref int i)
        {
            while (i < s.Length)
            {
                char c = s[i];
                if (c == ' ' || c == '\t' || c == '\n' || c == '\r')
                {
                    i++;
                }
                else
                {
                    break;
                }
            }
        }

        private static object ParseValue(string s, ref int i)
        {
            SkipWhitespace(s, ref i);
            if (i >= s.Length)
            {
                throw new Exception("unexpected end of input");
            }

            char c = s[i];
            switch (c)
            {
                case '{': return ParseObject(s, ref i);
                case '[': return ParseArray(s, ref i);
                case '"':
                case '\'': return ParseString(s, ref i);
            }

            if (Match(s, ref i, "true")) { return true; }
            if (Match(s, ref i, "false")) { return false; }
            if (Match(s, ref i, "null")) { return null; }

            return ParseNumber(s, ref i);
        }

        private static bool Match(string s, ref int i, string literal)
        {
            if (i + literal.Length <= s.Length &&
                string.CompareOrdinal(s, i, literal, 0, literal.Length) == 0)
            {
                i += literal.Length;
                return true;
            }
            return false;
        }

        private static Dictionary<string, object> ParseObject(string s, ref int i)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            i++;   // '{'
            SkipWhitespace(s, ref i);
            if (i < s.Length && s[i] == '}')
            {
                i++;
                return result;
            }

            while (i < s.Length)
            {
                SkipWhitespace(s, ref i);
                string key = ParseKey(s, ref i);
                SkipWhitespace(s, ref i);
                if (i >= s.Length || s[i] != ':')
                {
                    throw new Exception("expected ':' after object key");
                }
                i++;
                result[key] = ParseValue(s, ref i);
                SkipWhitespace(s, ref i);
                if (i < s.Length && s[i] == ',')
                {
                    i++;
                    continue;
                }
                if (i < s.Length && s[i] == '}')
                {
                    i++;
                    return result;
                }
                throw new Exception("expected ',' or '}' in object");
            }
            throw new Exception("unterminated object");
        }

        /// <summary>Object keys may be unquoted in the JavaScript-flavoured files.</summary>
        private static string ParseKey(string s, ref int i)
        {
            if (i < s.Length && (s[i] == '"' || s[i] == '\''))
            {
                return ParseString(s, ref i);
            }

            int start = i;
            while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '_' || s[i] == '$'))
            {
                i++;
            }
            if (i == start)
            {
                throw new Exception("expected an object key");
            }
            return s.Substring(start, i - start);
        }

        private static List<object> ParseArray(string s, ref int i)
        {
            List<object> result = new List<object>();
            i++;   // '['
            SkipWhitespace(s, ref i);
            if (i < s.Length && s[i] == ']')
            {
                i++;
                return result;
            }

            while (i < s.Length)
            {
                result.Add(ParseValue(s, ref i));
                SkipWhitespace(s, ref i);
                if (i < s.Length && s[i] == ',')
                {
                    i++;
                    continue;
                }
                if (i < s.Length && s[i] == ']')
                {
                    i++;
                    return result;
                }
                throw new Exception("expected ',' or ']' in array");
            }
            throw new Exception("unterminated array");
        }

        private static string ParseString(string s, ref int i)
        {
            char quote = s[i];
            i++;
            StringBuilder sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == quote)
                {
                    return sb.ToString();
                }
                if (c != '\\')
                {
                    sb.Append(c);
                    continue;
                }

                if (i >= s.Length)
                {
                    break;
                }
                char esc = s[i++];
                switch (esc)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case '/': sb.Append('/'); break;
                    case '\\': sb.Append('\\'); break;
                    case '"': sb.Append('"'); break;
                    case '\'': sb.Append('\''); break;
                    case 'u':
                        if (i + 4 <= s.Length)
                        {
                            int code = int.Parse(s.Substring(i, 4), NumberStyles.HexNumber,
                                                 CultureInfo.InvariantCulture);
                            sb.Append((char)code);
                            i += 4;
                        }
                        break;
                    default: sb.Append(esc); break;
                }
            }
            throw new Exception("unterminated string");
        }

        private static object ParseNumber(string s, ref int i)
        {
            int start = i;
            while (i < s.Length)
            {
                char c = s[i];
                if ((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.' ||
                    c == 'e' || c == 'E')
                {
                    i++;
                }
                else
                {
                    break;
                }
            }

            if (i == start)
            {
                throw new Exception("unexpected character '" + s[i] + "'");
            }

            double value;
            if (double.TryParse(s.Substring(start, i - start), NumberStyles.Float,
                                CultureInfo.InvariantCulture, out value))
            {
                return value;
            }
            throw new Exception("malformed number");
        }
    }
}
