using System;
using System.Collections.Generic;
using UnityEngine;

namespace ClippyAssistant
{
    /// <summary>
    /// Loads a character in the clippy.js agent format.
    ///
    /// A pack in this format is a folder containing the two files clippy.js uses:
    ///
    ///     agent.js  (or agent.json)   animation data
    ///     map.png                     sprite sheet
    ///
    /// The data file may be raw JSON or the JavaScript form clippy.js ships,
    /// <c>clippy.ready('Name', { ... });</c> -- the wrapper is stripped either way.
    ///
    /// Sounds live alongside as sounds/&lt;key&gt;.ogg, decoded from the base64 data
    /// URIs in clippy.js's sounds-ogg.js by tools/fetch_agents.py.
    ///
    /// No agent assets are bundled with this mod; tools/fetch_agents.py downloads
    /// them from the public clippy.js repository onto the player's own machine. The
    /// Office Assistant artwork and sounds are Microsoft's -- only the clippy.js
    /// library code is MIT licensed -- so they are kept out of version control and
    /// should not be redistributed with a published build of this mod.
    ///
    /// Schema consumed (the rest is ignored):
    ///     overlayCount : int          number of stacked image layers
    ///     framesize    : [w, h]       size of one frame in the sheet, in pixels
    ///     animations   : { name: { useExitBranching: bool, frames: [ frame ] } }
    ///     frame        : {
    ///         duration  : int             milliseconds
    ///         images    : [ [x, y], ... ] top-left offsets into map.png, per overlay
    ///         exitBranch: int             frame to jump to when exiting
    ///         sound     : string          key into the pack's sounds/ folder
    ///         branching : { branches: [ { frameIndex: int, weight: int } ] }
    ///     }
    /// </summary>
    public static class AgentPack
    {
        private static readonly string[] DataFileNames = { "agent.json", "agent.js" };

        /// <summary>Default mapping from our moods onto the classic agent animation names.</summary>
        private static readonly string[][] DefaultMapping =
        {
            /* Idle      */ new string[] { "Idle*", "RestPose", "Show" },
            /* Talk      */ new string[] { "Explain", "GestureRight", "Processing", "Idle*" },
            /* Greet     */ new string[] { "Greeting", "Show", "Wave", "Explain" },
            /* Idea      */ new string[] { "GetAttention", "Alert", "Congratulate", "Explain" },
            /* Alert     */ new string[] { "Alert", "GetAttention", "Surprised" },
            /* Celebrate */ new string[] { "Congratulate", "Pleased", "Wave", "GetArtsy" },
            /* Sad       */ new string[] { "Sad", "GetTechy", "Alert" },
            /* Think     */ new string[] { "Thinking", "Processing", "Searching", "CheckingSomething" },
            /* Leave     */ new string[] { "GoodBye", "Hide", "Wave" }
        };

        /// <summary>True if the folder looks like a clippy.js agent.</summary>
        public static bool Detect(string dir)
        {
            for (int i = 0; i < DataFileNames.Length; i++)
            {
                if (Modding.ModIO.ExistsFile(dir + "/" + DataFileNames[i], false))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Fills <paramref name="pack"/> from a clippy.js agent folder.</summary>
        public static bool Load(CharacterPack pack, string dir, string folder)
        {
            string dataPath = null;
            for (int i = 0; i < DataFileNames.Length && dataPath == null; i++)
            {
                string candidate = dir + "/" + DataFileNames[i];
                if (Modding.ModIO.ExistsFile(candidate, false))
                {
                    dataPath = candidate;
                }
            }
            if (dataPath == null)
            {
                return false;
            }

            Texture2D sheet = CharacterPack.LoadTexture(dir, "map.png");
            if (sheet == null)
            {
                Log.Error("Agent '" + folder + "' has no map.png next to its agent data.");
                return false;
            }
            if (sheet.width > 4096 || sheet.height > 4096)
            {
                Log.Warn("Agent '" + folder + "' sprite sheet is " + sheet.width + "x" + sheet.height +
                         "; some GPUs cap textures at 4096 and will rescale it.");
            }

            string error;
            object root = Json.Parse(Json.StripJsWrapper(
                Modding.ModIO.ReadAllText(dataPath, false)), out error);
            if (root == null)
            {
                Log.Error("Agent '" + folder + "': could not parse " + dataPath + " - " + error);
                return false;
            }

            int overlayCount = Mathf.Clamp(Json.Int(Json.Member(root, "overlayCount"), 1), 1, 8);

            List<object> frameSize = Json.AsArray(Json.Member(root, "framesize"));
            if (frameSize == null || frameSize.Count < 2)
            {
                Log.Error("Agent '" + folder + "': missing 'framesize'.");
                return false;
            }
            int frameWidth = Json.Int(frameSize[0], 0);
            int frameHeight = Json.Int(frameSize[1], 0);
            if (frameWidth <= 0 || frameHeight <= 0)
            {
                Log.Error("Agent '" + folder + "': bad 'framesize'.");
                return false;
            }

            Dictionary<string, object> animations = Json.AsObject(Json.Member(root, "animations"));
            if (animations == null || animations.Count == 0)
            {
                Log.Error("Agent '" + folder + "': no 'animations'.");
                return false;
            }

            Dictionary<string, AnimationClip> clips =
                new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, object> entry in animations)
            {
                AnimationClip clip = ParseAnimation(entry.Key, entry.Value, sheet,
                                                    frameWidth, frameHeight, overlayCount);
                if (clip != null && clip.FrameCount > 0)
                {
                    clips[entry.Key] = clip;
                }
            }

            if (clips.Count == 0)
            {
                Log.Error("Agent '" + folder + "': no usable animations.");
                return false;
            }

            pack.Name = Json.Text(Json.Member(root, "name"), folder);
            pack.OverlayCount = overlayCount;
            pack.DrawWidth = frameWidth;
            pack.DrawHeight = frameHeight;
            pack.AssignClips(BuildMoodTable(clips, dir, folder));
            pack.AssignSounds(LoadSounds(dir, folder));

            // Every animation, not just the ones a mood claimed: the options panel
            // lets the player pick any of them by name.
            foreach (KeyValuePair<string, AnimationClip> entry in clips)
            {
                pack.RegisterNamed(entry.Value);
            }

            Log.Info("Loaded clippy.js agent '" + folder + "': " + clips.Count + " animations, " +
                     overlayCount + " overlay(s), frame " + frameWidth + "x" + frameHeight);
            return true;
        }

        /// <summary>
        /// Loads the agent's sound files, keyed by the name frames refer to them by.
        ///
        /// tools/fetch_agents.py decodes clippy.js's base64 data URIs into real
        /// files here, because Unity cannot build an AudioClip from raw compressed
        /// bytes and UnityEngine.WWW is blacklisted for mods. Instead the files go
        /// through the mod loader's own resource system, which handles decoding.
        /// </summary>
        private static Dictionary<string, Modding.ModAudioClip> LoadSounds(string dir, string folder)
        {
            Dictionary<string, Modding.ModAudioClip> sounds =
                new Dictionary<string, Modding.ModAudioClip>(StringComparer.OrdinalIgnoreCase);

            string soundsDir = dir + "/sounds";
            if (!Modding.ModIO.ExistsDirectory(soundsDir, false))
            {
                return sounds;
            }

            try
            {
                string[] files = Modding.ModIO.GetFiles(soundsDir, "*.ogg", false);
                for (int i = 0; i < files.Length; i++)
                {
                    string file = TextConfig.FileName(files[i]);
                    int dot = file.LastIndexOf('.');
                    string key = dot > 0 ? file.Substring(0, dot) : file;
                    if (key.Length == 0 || sounds.ContainsKey(key))
                    {
                        continue;
                    }

                    // Resource names are mod-wide, so qualify them by agent.
                    string resourceName = "clippy-" + folder + "-" + key;
                    Modding.ModAudioClip clip = null;
                    try
                    {
                        clip = Modding.ModResource.GetAudioClip(resourceName);
                    }
                    catch (Exception)
                    {
                        clip = null;
                    }
                    if (clip == null)
                    {
                        clip = Modding.ModResource.CreateAudioClipResource(
                            resourceName, soundsDir + "/" + file, false);
                    }
                    if (clip != null)
                    {
                        sounds[key] = clip;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("Agent '" + folder + "': could not load sounds - " + e.Message);
                return sounds;
            }

            if (sounds.Count > 0)
            {
                Log.Info("Agent '" + folder + "': " + sounds.Count + " sounds");
            }
            return sounds;
        }

        private static AnimationClip ParseAnimation(string name, object value, Texture2D sheet,
                                                    int frameWidth, int frameHeight, int overlayCount)
        {
            List<object> frames = Json.AsArray(Json.Member(value, "frames"));
            if (frames == null || frames.Count == 0)
            {
                return null;
            }

            AnimationClip clip = new AnimationClip();
            clip.Name = name;
            clip.Sheet = sheet;
            clip.Loop = false;
            clip.UseExitBranching = Json.Bool(Json.Member(value, "useExitBranching"), false);

            AnimationFrame[] parsed = new AnimationFrame[frames.Count];
            for (int i = 0; i < frames.Count; i++)
            {
                parsed[i] = ParseFrame(frames[i], sheet, frameWidth, frameHeight, overlayCount);
            }
            clip.Frames = parsed;
            return clip;
        }

        private static AnimationFrame ParseFrame(object value, Texture2D sheet,
                                                 int frameWidth, int frameHeight, int overlayCount)
        {
            AnimationFrame frame = new AnimationFrame();

            // clippy.js durations are milliseconds.
            frame.Duration = Mathf.Max(0.016f, Json.Int(Json.Member(value, "duration"), 100) / 1000f);
            frame.Sound = Json.Text(Json.Member(value, "sound"), null);

            object exitBranch = Json.Member(value, "exitBranch");
            frame.ExitBranch = exitBranch != null ? Json.Int(exitBranch, -1) : -1;

            List<object> images = Json.AsArray(Json.Member(value, "images"));
            if (images != null && images.Count > 0)
            {
                int count = Mathf.Min(images.Count, overlayCount);
                Rect[] rects = new Rect[count];
                for (int i = 0; i < count; i++)
                {
                    List<object> xy = Json.AsArray(images[i]);
                    int x = xy != null && xy.Count > 0 ? Json.Int(xy[0], 0) : 0;
                    int y = xy != null && xy.Count > 1 ? Json.Int(xy[1], 0) : 0;
                    rects[i] = ToUv(x, y, frameWidth, frameHeight, sheet);
                }
                frame.Overlays = rects;
            }

            List<object> branches = Json.AsArray(
                Json.Member(Json.Member(value, "branching"), "branches"));
            if (branches != null && branches.Count > 0)
            {
                int[] targets = new int[branches.Count];
                int[] weights = new int[branches.Count];
                for (int i = 0; i < branches.Count; i++)
                {
                    targets[i] = Json.Int(Json.Member(branches[i], "frameIndex"), 0);
                    weights[i] = Json.Int(Json.Member(branches[i], "weight"), 0);
                }
                frame.BranchFrames = targets;
                frame.BranchWeights = weights;
            }

            return frame;
        }

        /// <summary>
        /// Sprite-sheet pixel offset (top-left origin, as clippy.js stores it) to a
        /// uv rect (bottom-left origin, as Unity wants it).
        /// </summary>
        private static Rect ToUv(int x, int y, int frameWidth, int frameHeight, Texture2D sheet)
        {
            float sw = sheet.width;
            float sh = sheet.height;
            return new Rect(x / sw, 1f - (y + frameHeight) / sh, frameWidth / sw, frameHeight / sh);
        }

        // -- mood mapping ------------------------------------------------------------

        /// <summary>
        /// Chooses which agent animations stand in for each of our moods, honouring
        /// an optional mapping.txt in the pack folder:
        ///
        ///     idle  = IdleRopePile, IdleAtom
        ///     think = Searching
        ///
        /// Names may end in '*' to match a prefix, which is how the classic agents'
        /// several Idle animations get used as a set.
        /// </summary>
        private static List<AnimationClip>[] BuildMoodTable(Dictionary<string, AnimationClip> clips,
                                                            string dir, string folder)
        {
            TextConfig overrides = null;
            string mappingPath = dir + "/mapping.txt";
            if (Modding.ModIO.ExistsFile(mappingPath, false))
            {
                overrides = TextConfig.Parse(Modding.ModIO.ReadAllText(mappingPath, false));
            }

            List<AnimationClip>[] table = new List<AnimationClip>[Mood.Count];
            for (int mood = 0; mood < Mood.Count; mood++)
            {
                List<AnimationClip> matches = new List<AnimationClip>();

                string[] candidates = DefaultMapping[mood];
                if (overrides != null)
                {
                    string custom = overrides.GetString(MoodKey(mood), null);
                    if (custom != null)
                    {
                        candidates = custom.Split(',');
                    }
                }

                // Take the first candidate that matches anything; a '*' suffix can
                // contribute several clips at once.
                for (int c = 0; c < candidates.Length && matches.Count == 0; c++)
                {
                    string candidate = candidates[c].Trim();
                    if (candidate.Length == 0)
                    {
                        continue;
                    }

                    if (candidate.EndsWith("*"))
                    {
                        string prefix = candidate.Substring(0, candidate.Length - 1);
                        foreach (KeyValuePair<string, AnimationClip> entry in clips)
                        {
                            if (entry.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                            {
                                matches.Add(entry.Value);
                            }
                        }
                    }
                    else
                    {
                        AnimationClip clip;
                        if (clips.TryGetValue(candidate, out clip))
                        {
                            matches.Add(clip);
                        }
                    }
                }

                table[mood] = matches;
            }

            // Idle must exist for the pack to be usable: fall back to any animation.
            if (table[Mood.Idle].Count == 0)
            {
                foreach (KeyValuePair<string, AnimationClip> entry in clips)
                {
                    table[Mood.Idle].Add(entry.Value);
                    break;
                }
                Log.Warn("Agent '" + folder + "' has no recognisable idle animation; " +
                         "using '" + table[Mood.Idle][0].Name + "'. Add a mapping.txt to choose.");
            }

            return table;
        }

        private static string MoodKey(int mood)
        {
            switch (mood)
            {
                case Mood.Idle: return "idle";
                case Mood.Talk: return "talk";
                case Mood.Greet: return "greet";
                case Mood.Idea: return "idea";
                case Mood.Alert: return "alert";
                case Mood.Celebrate: return "celebrate";
                case Mood.Sad: return "sad";
                case Mood.Think: return "think";
                case Mood.Leave: return "leave";
            }
            return "idle";
        }
    }
}
