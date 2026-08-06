using System;
using System.Collections.Generic;
using UnityEngine;

namespace ClippyAssistant
{
    /// <summary>
    /// What the assistant is currently interested in talking about.
    ///
    /// Things that happen in game raise a topic's weight; weight decays with time,
    /// so interest fades rather than sticking forever. Tip selection uses this to
    /// bias -- not force -- what gets said next, which is the difference between an
    /// assistant that seems to be paying attention and one that lectures.
    ///
    /// Topic names are free-form strings. Two conventions:
    ///  - "block:&lt;name&gt;" for a specific block, e.g. "block:Flamethrower".
    ///    These match a tip either by an explicit tag or by the tip's text simply
    ///    mentioning the block, which is why the shipped tips needed no retagging.
    ///  - plain words for situations: "fire", "destruction", "npc", "damage".
    /// </summary>
    public class TipTopics
    {
        /// <summary>Seconds for a topic's weight to halve.</summary>
        private const float HalfLife = 50f;

        /// <summary>Below this a topic is forgotten entirely.</summary>
        private const float Floor = 0.08f;

        /// <summary>
        /// Ceiling on a single topic's weight. Without it, placing forty of the same
        /// block would drown out everything else for the rest of the session.
        /// </summary>
        private const float Ceiling = 3f;

        private readonly Dictionary<string, float> _weights =
            new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        // Rebuilt only when the table changes, since selection reads it far more
        // often than events write to it.
        private List<string> _names = new List<string>();
        private bool _namesStale = true;

        public bool Any
        {
            get { return _weights.Count > 0; }
        }

        /// <summary>Raises interest in a topic.</summary>
        public void Note(string topic, float amount)
        {
            if (topic == null || amount <= 0f)
            {
                return;
            }
            topic = topic.Trim();
            if (topic.Length == 0)
            {
                return;
            }

            float current;
            _weights.TryGetValue(topic, out current);
            _weights[topic] = Mathf.Min(Ceiling, current + amount);
            _namesStale = true;
        }

        /// <summary>Ages every topic. Call once a frame with the frame time.</summary>
        public void Decay(float deltaTime)
        {
            if (_weights.Count == 0 || deltaTime <= 0f)
            {
                return;
            }

            float factor = Mathf.Pow(0.5f, deltaTime / HalfLife);
            List<string> expired = null;

            List<string> keys = Names();
            for (int i = 0; i < keys.Count; i++)
            {
                float w = _weights[keys[i]] * factor;
                if (w < Floor)
                {
                    if (expired == null)
                    {
                        expired = new List<string>();
                    }
                    expired.Add(keys[i]);
                }
                else
                {
                    _weights[keys[i]] = w;
                }
            }

            if (expired != null)
            {
                for (int i = 0; i < expired.Count; i++)
                {
                    _weights.Remove(expired[i]);
                }
                _namesStale = true;
            }
        }

        public float WeightOf(string topic)
        {
            float w;
            return topic != null && _weights.TryGetValue(topic, out w) ? w : 0f;
        }

        /// <summary>Live topic names. The returned list is reused -- do not mutate it.</summary>
        public List<string> Names()
        {
            if (_namesStale)
            {
                _names = new List<string>(_weights.Keys);
                _namesStale = false;
            }
            return _names;
        }

        public void Clear()
        {
            if (_weights.Count > 0)
            {
                _weights.Clear();
                _namesStale = true;
            }
        }

        /// <summary>Heaviest topics first, for the log line and the console command.</summary>
        public string Describe()
        {
            if (_weights.Count == 0)
            {
                return "(nothing in particular)";
            }

            List<string> names = new List<string>(_weights.Keys);
            names.Sort(CompareByWeightDescending);

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < names.Count && i < 6; i++)
            {
                if (sb.Length > 0)
                {
                    sb.Append(", ");
                }
                sb.Append(names[i]);
                sb.Append(' ');
                sb.Append(_weights[names[i]].ToString("0.0",
                    System.Globalization.CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        private int CompareByWeightDescending(string a, string b)
        {
            return _weights[b].CompareTo(_weights[a]);
        }
    }
}
