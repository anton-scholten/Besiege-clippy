using System;
using System.Collections.Generic;
using UnityEngine;

namespace ClippyAssistant
{
    /// <summary>
    /// Emotional states the assistant can be drawn in, used as indices into a
    /// pack's animation table.
    ///
    /// These are int constants and not an enum for a hard reason: Besiege's
    /// in-game script compiler segfaults inside Reflection.Emit on *any* enum
    /// declaration, and it takes the whole game down with it before it can report
    /// anything. Do not turn this back into an enum. See docs/MODDING-NOTES.md.
    /// </summary>
    public static class Mood
    {
        public const int Idle = 0;
        public const int Talk = 1;
        public const int Greet = 2;
        public const int Idea = 3;
        public const int Alert = 4;
        public const int Celebrate = 5;
        public const int Sad = 6;
        public const int Think = 7;
        public const int Leave = 8;

        /// <summary>Number of states, i.e. the size of a pack's animation table.</summary>
        public const int Count = 9;
    }

    /// <summary>
    /// A swappable character, loaded at runtime from Characters/&lt;folder&gt;/.
    ///
    /// Two formats are supported, detected by what the folder contains:
    ///
    ///  - <b>character.txt</b> — this mod's own format: sprite sheets laid out on a
    ///    uniform grid, one animation per sheet, fixed frame rate.
    ///  - <b>agent.js / agent.json + map.png</b> — the clippy.js agent format, with
    ///    per-frame durations, multiple overlay layers and weighted branching.
    ///    See <see cref="AgentPack"/>.
    ///
    /// Nothing is declared in Mod.xml on purpose. The mod loader's resource system
    /// needs every texture listed in the manifest up front, which would mean editing
    /// Mod.xml to add a character. Loading through ModIO instead means a pack is
    /// installed by dropping a folder into Characters/.
    /// </summary>
    public class CharacterPack
    {
        public const string CharactersDir = "Characters";

        /// <summary>
        /// The mod's own character: the one pack that is always installed. Its UI
        /// skin is borrowed by packs that ship none of their own, and it is what a
        /// name with no folder behind it falls back to.
        ///
        /// Named "Clippo" rather than "Clippy" so it cannot collide with the
        /// downloaded Clippy agent -- folder names differing only in case are the
        /// same folder on Windows, and the agent fetcher would have written straight
        /// over this pack.
        ///
        /// The folder name is what the options panel lists, so it is capitalised to
        /// match the downloaded agents.
        /// </summary>
        public const string BundledFolder = "Clippo";

        public string Folder;
        public string Name = "Assistant";
        public string Author = "";
        public string Description = "";

        public float DrawWidth = 112f;
        public float DrawHeight = 112f;

        /// <summary>Stacked image layers per frame; clippy.js agents may use several.</summary>
        public int OverlayCount = 1;

        public Texture2D Bubble;
        public int BubbleBorder = 22;
        public Texture2D Tail;
        public Texture2D Button;
        public Texture2D ButtonHover;
        public int ButtonBorder = 10;
        public Texture2D Panel;
        public int PanelBorder = 10;

        // The bubble's three icon buttons. Every pack uses these, including
        // downloaded agents that ship no interface art, so they come from the
        // fallback pack when a folder has none of its own.
        public Texture2D IconOptions;
        public Texture2D IconNext;
        public Texture2D IconDone;
        public Texture2D Preview;

        public Color TextColour = new Color32(34, 38, 46, 255);
        public Color DimTextColour = new Color32(108, 114, 126, 255);

        // Options-panel palette. Defaults follow Besiege's block mapper: a dark
        // slab, near-white capitalised labels, a pale accent for active controls
        // and slider fills, and red for the destructive action.
        public Color PanelColour = new Color32(18, 20, 26, 160);
        public Color PanelTextColour = new Color32(236, 239, 244, 255);
        public Color PanelRowColour = new Color32(92, 99, 112, 190);
        public Color PanelAccentColour = new Color32(226, 232, 240, 255);
        public Color PanelDangerColour = new Color32(168, 62, 56, 220);

        /// <summary>Candidate clips per mood; several means the mood picks at random.</summary>
        private List<AnimationClip>[] _clips = NewTable();

        /// <summary>Frame sound key -> clip, for packs that ship audio.</summary>
        private Dictionary<string, Modding.ModAudioClip> _sounds =
            new Dictionary<string, Modding.ModAudioClip>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Every animation the pack has, by name, whether or not a mood uses it.
        ///
        /// The mood table is a selection: an agent with eighty animations might have
        /// twenty of them mapped, and the rest are just as real. This is what the
        /// options panel offers when the player wants to pick one by hand.
        /// </summary>
        private readonly Dictionary<string, AnimationClip> _byName =
            new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);

        private readonly List<string> _names = new List<string>();

        private static readonly System.Random Random = new System.Random();

        private static List<AnimationClip>[] NewTable()
        {
            List<AnimationClip>[] table = new List<AnimationClip>[Mood.Count];
            for (int i = 0; i < table.Length; i++)
            {
                table[i] = new List<AnimationClip>();
            }
            return table;
        }

        public bool IsUsable
        {
            get { return _clips[Mood.Idle].Count > 0; }
        }

        public int ClipCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _clips.Length; i++)
                {
                    n += _clips[i].Count;
                }
                return n;
            }
        }

        public bool HasSounds
        {
            get { return _sounds.Count > 0; }
        }

        /// <summary>Adds the sounds an agent's frames refer to by key.</summary>
        public void AssignSounds(Dictionary<string, Modding.ModAudioClip> sounds)
        {
            _sounds = sounds != null
                ? sounds
                : new Dictionary<string, Modding.ModAudioClip>(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// The clip for a frame's sound key, or null when there is none or the mod
        /// loader has not finished loading it yet.
        ///
        /// A key may name several sounds separated by <c>|</c>, and then one of them
        /// is picked at random each time. That is how a character says the same
        /// thing differently twice: the sheep has four bleats and no reason to
        /// choose between them, and one animation cannot hold four sound keys.
        /// </summary>
        public AudioClip GetSound(string key)
        {
            if (key == null || _sounds.Count == 0)
            {
                return null;
            }

            key = PickSoundKey(key);

            Modding.ModAudioClip resource;
            if (!_sounds.TryGetValue(key, out resource) || resource == null)
            {
                return null;
            }

            try
            {
                return resource.Loaded && !resource.HasError ? resource.AudioClip : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// One sound key out of what a frame asked for: the key itself, or one of
        /// several separated by <c>|</c>, chosen at random.
        /// </summary>
        public static string PickSoundKey(string key)
        {
            if (key == null || key.IndexOf('|') < 0)
            {
                return key;
            }
            string[] choices = key.Split('|');
            return choices[Random.Next(choices.Length)].Trim();
        }

        /// <summary>Replaces the whole animation table (used by the agent loader).</summary>
        public void AssignClips(List<AnimationClip>[] table)
        {
            _clips = table != null ? table : NewTable();
        }

        /// <summary>
        /// Records a clip under its own name, so it can be asked for directly.
        /// Ignores a name already taken: two animations with one name would be
        /// indistinguishable in the picker anyway.
        /// </summary>
        public void RegisterNamed(AnimationClip clip)
        {
            if (clip == null || string.IsNullOrEmpty(clip.Name) || clip.FrameCount == 0 ||
                _byName.ContainsKey(clip.Name))
            {
                return;
            }
            _byName[clip.Name] = clip;
            _names.Add(clip.Name);
            _names.Sort(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Every animation name the pack offers, in alphabetical order. The list is
        /// reused between calls -- do not mutate it.
        /// </summary>
        public List<string> AnimationNames
        {
            get { return _names; }
        }

        /// <summary>One named animation, or null if the pack has no such thing.</summary>
        public AnimationClip GetByName(string name)
        {
            AnimationClip clip;
            return !string.IsNullOrEmpty(name) && _byName.TryGetValue(name, out clip)
                ? clip
                : null;
        }

        /// <summary>
        /// An animation for a mood, falling back to Idle when a pack omits it. When
        /// a mood has several candidates one is chosen at random, which is how the
        /// classic agents cycle through their various idle behaviours.
        /// </summary>
        /// <summary>
        /// True if the pack has an animation of its own for this mood.
        ///
        /// <see cref="Get"/> falls back to Idle, which is right when a mood is only
        /// a flavour of standing there -- but not for the arrival and departure,
        /// where an idle would play in place of the goodbye and hold the assistant
        /// on screen for a beat with nothing happening. Ask first, and skip the
        /// ceremony for a pack that has no animation for it.
        /// </summary>
        public bool Has(int mood)
        {
            return mood >= 0 && mood < _clips.Length && _clips[mood].Count > 0;
        }

        public AnimationClip Get(int mood)
        {
            AnimationClip clip = Pick(mood);
            if (clip != null)
            {
                return clip;
            }
            return mood != Mood.Idle ? Pick(Mood.Idle) : null;
        }

        private AnimationClip Pick(int mood)
        {
            if (mood < 0 || mood >= _clips.Length)
            {
                return null;
            }
            List<AnimationClip> candidates = _clips[mood];
            if (candidates.Count == 0)
            {
                return null;
            }
            if (candidates.Count == 1)
            {
                return candidates[0];
            }
            return candidates[Random.Next(candidates.Count)];
        }

        // -- discovery ---------------------------------------------------------------

        /// <summary>Folder names of every character pack currently installed.</summary>
        public static List<string> ListInstalled()
        {
            List<string> names = new List<string>();
            try
            {
                if (!Modding.ModIO.ExistsDirectory(CharactersDir, false))
                {
                    return names;
                }

                string[] dirs = Modding.ModIO.GetDirectories(CharactersDir, false);
                for (int i = 0; i < dirs.Length; i++)
                {
                    string folder = TextConfig.FileName(dirs[i].TrimEnd('/', '\\'));
                    if (folder.Length == 0)
                    {
                        continue;
                    }

                    string dir = CharactersDir + "/" + folder;
                    if (Modding.ModIO.ExistsFile(dir + "/character.txt", false) ||
                        AgentPack.Detect(dir))
                    {
                        names.Add(folder);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("Could not list character packs: " + e.Message);
            }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        // -- loading -----------------------------------------------------------------

        /// <summary>
        /// Packs already read from disk, by folder name.
        ///
        /// Two assistants wearing the same character should not mean two copies of
        /// the same sprite sheet: Clippy's is over a megabyte, and the transparent-
        /// pixel repaint it needs takes the best part of a tenth of a second. A pack
        /// is only read here and never written to after loading, so one is safely
        /// shared by however many assistants want it. <see cref="ClearCache"/>
        /// empties it, which is what makes the reload button reload anything.
        /// </summary>
        private static readonly Dictionary<string, CharacterPack> Cache =
            new Dictionary<string, CharacterPack>();

        /// <summary>Drops the cache, so the next load comes off disk again.</summary>
        public static void ClearCache()
        {
            Cache.Clear();
        }

        public static CharacterPack Load(string folder)
        {
            if (folder == null)
            {
                return null;
            }
            CharacterPack cached;
            if (Cache.TryGetValue(folder, out cached))
            {
                return cached;
            }

            CharacterPack loaded = Read(folder);
            if (loaded != null)
            {
                Cache[folder] = loaded;
            }
            return loaded;
        }

        private static CharacterPack Read(string folder)
        {
            string dir = CharactersDir + "/" + folder;

            CharacterPack pack = new CharacterPack();
            pack.Folder = folder;
            pack.Name = folder;

            try
            {
                bool isAgent = AgentPack.Detect(dir);
                pack.LoadSkin(dir);
                pack.AssignSounds(LoadSounds(dir, folder));

                bool loaded = isAgent
                    ? AgentPack.Load(pack, dir, folder)
                    : pack.LoadGrid(dir, folder);
                if (!loaded)
                {
                    return null;
                }
            }
            catch (Exception e)
            {
                Log.Error("Failed to load character pack '" + folder + "': " + e);
                return null;
            }

            if (!pack.IsUsable)
            {
                Log.Warn("Character pack '" + folder + "' has no usable idle animation");
                return null;
            }

            Log.Info("Loaded character '" + pack.Name + "' (" + pack.ClipCount + " animations)");
            return pack;
        }

        /// <summary>
        /// Speech bubble, buttons and panel, borrowing anything the pack does not
        /// ship from the bundled one.
        ///
        /// Every pack, not only the clippy.js agents. A pack is allowed to be
        /// nothing but animations -- that is what the format says, and what both
        /// the agents and the packs built out of the game's own art are -- and the
        /// three little icons in the speech bubble are not something a character
        /// author should have to draw before their character works. Without this,
        /// a pack missing them gets buttons lettered "OPTIONS" and "NEXT TIP"
        /// instead, which is not a design, it is a fallback showing through.
        /// </summary>
        private void LoadSkin(string dir)
        {
            string fallbackDir = CharactersDir + "/" + BundledFolder;
            bool useFallback = dir != fallbackDir;

            Bubble = LoadSkinTexture(dir, fallbackDir, useFallback, "bubble.png");
            Tail = LoadSkinTexture(dir, fallbackDir, useFallback, "tail.png");
            Button = LoadSkinTexture(dir, fallbackDir, useFallback, "button.png");
            ButtonHover = LoadSkinTexture(dir, fallbackDir, useFallback, "button_hover.png");
            Panel = LoadSkinTexture(dir, fallbackDir, useFallback, "panel.png");
            IconOptions = LoadSkinTexture(dir, fallbackDir, useFallback, "icon_options.png");
            IconNext = LoadSkinTexture(dir, fallbackDir, useFallback, "icon_next.png");
            IconDone = LoadSkinTexture(dir, fallbackDir, useFallback, "icon_done.png");
            Preview = LoadTexture(dir, "preview.png");
        }

        /// <summary>
        /// Everything in the pack's sounds/ folder, keyed by file name without the
        /// extension -- which is the name an animation refers to a sound by.
        ///
        /// Both formats get this. A clippy.js agent names its sounds in its frame
        /// data; a grid pack names them on its <c>anim</c> lines. Neither has any
        /// business caring how the file got there.
        ///
        /// The files are real files rather than bytes in memory because Unity cannot
        /// build an AudioClip from raw compressed bytes and UnityEngine.WWW is
        /// blacklisted for mods. The mod loader's own resource system does the
        /// decoding, and it works out the format from the extension -- .ogg and .wav
        /// both play, which is why the agents can ship Vorbis and the packs built
        /// from Besiege's own audio can ship the PCM they were stored as.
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
                for (int p = 0; p < SoundPatterns.Length; p++)
                {
                    string[] files = Modding.ModIO.GetFiles(soundsDir, SoundPatterns[p], false);
                    for (int i = 0; i < files.Length; i++)
                    {
                        string file = TextConfig.FileName(files[i]);
                        int dot = file.LastIndexOf('.');
                        string key = dot > 0 ? file.Substring(0, dot) : file;
                        if (key.Length == 0 || sounds.ContainsKey(key))
                        {
                            continue;
                        }

                        // Resource names are mod-wide, so qualify them by pack.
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
            }
            catch (Exception e)
            {
                Log.Warn("Character pack '" + folder + "': could not load sounds - " + e.Message);
                return sounds;
            }

            if (sounds.Count > 0)
            {
                Log.Info("Character pack '" + folder + "': " + sounds.Count + " sounds");
            }
            return sounds;
        }

        private static readonly string[] SoundPatterns = { "*.ogg", "*.wav" };

        private static Texture2D LoadSkinTexture(string dir, string fallbackDir,
                                                 bool useFallback, string file)
        {
            Texture2D texture = LoadTexture(dir, file);
            if (texture == null && useFallback)
            {
                texture = LoadTexture(fallbackDir, file);
            }
            return texture;
        }

        /// <summary>Loads this mod's own grid-based format from character.txt.</summary>
        private bool LoadGrid(string dir, string folder)
        {
            string manifestPath = dir + "/character.txt";
            if (!Modding.ModIO.ExistsFile(manifestPath, false))
            {
                Log.Warn("Character pack '" + folder + "' has neither character.txt nor agent data");
                return false;
            }

            TextConfig cfg = TextConfig.Parse(Modding.ModIO.ReadAllText(manifestPath, false));

            Name = cfg.GetString("name", folder);
            Author = cfg.GetString("author", "");
            Description = cfg.GetString("description", "");
            DrawWidth = cfg.GetFloat("draw_width", 112f);
            DrawHeight = cfg.GetFloat("draw_height", 112f);
            BubbleBorder = cfg.GetInt("bubble_border", 22);
            ButtonBorder = cfg.GetInt("button_border", 10);
            PanelBorder = cfg.GetInt("panel_border", 10);
            TextColour = cfg.GetColour("text_colour", TextColour);
            DimTextColour = cfg.GetColour("dim_text_colour", DimTextColour);
            PanelColour = cfg.GetColour("panel_colour", PanelColour);
            PanelTextColour = cfg.GetColour("panel_text_colour", PanelTextColour);
            PanelRowColour = cfg.GetColour("panel_row_colour", PanelRowColour);
            PanelAccentColour = cfg.GetColour("panel_accent_colour", PanelAccentColour);
            PanelDangerColour = cfg.GetColour("panel_danger_colour", PanelDangerColour);

            // character.txt may name its own skin files; re-read them by name.
            Bubble = LoadTexture(dir, cfg.GetString("bubble", "bubble.png")) ?? Bubble;
            Tail = LoadTexture(dir, cfg.GetString("tail", "tail.png")) ?? Tail;
            Button = LoadTexture(dir, cfg.GetString("button", "button.png")) ?? Button;
            ButtonHover = LoadTexture(dir, cfg.GetString("button_hover", "button_hover.png")) ?? ButtonHover;
            Panel = LoadTexture(dir, cfg.GetString("panel", "panel.png")) ?? Panel;
            Preview = LoadTexture(dir, cfg.GetString("preview", "preview.png")) ?? Preview;

            List<KeyValuePair<string, string>> anims = cfg.GetAllWithPrefix("anim ");
            for (int i = 0; i < anims.Count; i++)
            {
                int mood;
                if (!TryParseMood(anims[i].Key, out mood))
                {
                    Log.Warn("Pack '" + folder + "' declares unknown animation '" + anims[i].Key + "'");
                    continue;
                }

                AnimationClip clip = ParseGridAnimation(dir, anims[i].Key, anims[i].Value);
                if (clip != null)
                {
                    _clips[mood].Add(clip);
                    RegisterNamed(clip);
                }
            }
            return true;
        }

        /// <summary>
        /// Builds a clip from a uniform sprite-sheet grid:
        /// <c>anim idle = idle.png, frames=24, cols=6, fps=12, loop=true</c>
        ///
        /// A clip may also name a sound, played as one nominated frame comes up:
        /// <c>sound=bleet1|bleet2, sound_frame=3</c>. Frames are counted from 1, as
        /// they are everywhere else the player can see; the default is the first.
        /// </summary>
        private static AnimationClip ParseGridAnimation(string dir, string name, string spec)
        {
            Dictionary<string, string> attrs = new Dictionary<string, string>();
            string file = TextConfig.ParseAttributeList(spec, attrs);
            if (file.Length == 0)
            {
                return null;
            }

            Texture2D sheet = LoadTexture(dir, file);
            if (sheet == null)
            {
                return null;
            }

            int frames = Mathf.Max(1, Mathf.RoundToInt(
                TextConfig.ParseFloat(TextConfig.Attribute(attrs, "frames", "1"), 1f)));
            int columns = Mathf.Max(0, Mathf.RoundToInt(
                TextConfig.ParseFloat(TextConfig.Attribute(attrs, "cols", "0"), 0f)));
            float fps = Mathf.Max(0.1f,
                TextConfig.ParseFloat(TextConfig.Attribute(attrs, "fps", "12"), 12f));
            bool loop = TextConfig.ParseBool(TextConfig.Attribute(attrs, "loop", "true"), true);
            string sound = TextConfig.Attribute(attrs, "sound", "");
            int soundFrame = Mathf.RoundToInt(
                TextConfig.ParseFloat(TextConfig.Attribute(attrs, "sound_frame", "1"), 1f));

            if (columns <= 0)
            {
                columns = frames;      // a single horizontal strip
            }
            columns = Mathf.Min(columns, frames);
            int rows = Mathf.CeilToInt(frames / (float)columns);

            AnimationClip clip = new AnimationClip();
            clip.Name = name;
            clip.Sheet = sheet;
            clip.Loop = loop;
            clip.UseExitBranching = false;

            float duration = 1f / fps;
            float w = 1f / columns;
            float h = 1f / rows;

            AnimationFrame[] parsed = new AnimationFrame[frames];
            for (int i = 0; i < frames; i++)
            {
                int col = i % columns;
                int row = i / columns;
                AnimationFrame frame = new AnimationFrame();
                frame.Duration = duration;
                // Sheets are authored top-left first; uv coords start bottom-left.
                frame.Overlays = new Rect[] { new Rect(col * w, 1f - (row + 1) * h, w, h) };
                parsed[i] = frame;
            }

            // Clamped rather than rejected: a sound_frame past the end of the clip
            // is a manifest that was edited without recounting, and a sound on the
            // last frame is much closer to what it meant than silence.
            if (sound.Length > 0)
            {
                parsed[Mathf.Clamp(soundFrame, 1, frames) - 1].Sound = sound;
            }

            clip.Frames = parsed;
            return clip;
        }

        internal static Texture2D LoadTexture(string dir, string file)
        {
            if (file == null || file.Length == 0)
            {
                return null;
            }

            string path = dir + "/" + file;
            try
            {
                if (!Modding.ModIO.ExistsFile(path, false))
                {
                    return null;
                }

                byte[] bytes = Modding.ModIO.ReadAllBytes(path, false);
                Texture2D tex = new Texture2D(2, 2, TextureFormat.ARGB32, false);
                if (!tex.LoadImage(bytes))
                {
                    Log.Warn("Could not decode image: " + path);
                    return null;
                }
                tex.name = file;
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.anisoLevel = 1;
                BleedEdges(tex);
                return tex;
            }
            catch (Exception e)
            {
                Log.Warn("Could not read image " + path + ": " + e.Message);
                return null;
            }
        }

        /// <summary>
        /// Spreads the colour of every visible pixel into the transparent ones beside
        /// it, so the sprite has no fringe.
        ///
        /// The Office Assistant sheets keep their see-through pixels as magenta with
        /// zero alpha. Zero alpha hides the pixel but not its colour: bilinear
        /// filtering mixes the four texels around a sample, so along the edge of a
        /// character the magenta is mixed in with it and comes out as a pink outline.
        /// Alpha is not the sprite's outline, it is only its coverage.
        ///
        /// The cure is to make the invisible pixels agree with their visible
        /// neighbours -- then there is nothing wrong to blend towards. Their alpha
        /// stays zero, so nothing new is drawn; only the colour that was already
        /// being blended in changes.
        ///
        /// One pixel is enough for bilinear, which never reaches further than the
        /// texels either side of a sample.
        /// </summary>
        private static void BleedEdges(Texture2D tex)
        {
            try
            {
                int width = tex.width;
                int height = tex.height;
                if (width < 2 || height < 2)
                {
                    return;
                }

                Color32[] pixels = tex.GetPixels32();
                bool changed = false;

                // Walked from the visible pixels outwards rather than from the
                // transparent ones inwards. Sheets are mostly empty space, and this
                // way the work is proportional to the character rather than to the
                // sheet -- which for Clippy is three million pixels instead of ten.
                for (int y = 0; y < height; y++)
                {
                    int row = y * width;
                    for (int x = 0; x < width; x++)
                    {
                        Color32 lit = pixels[row + x];
                        if (lit.a == 0)
                        {
                            continue;
                        }

                        for (int dy = -1; dy <= 1; dy++)
                        {
                            int ny = y + dy;
                            if (ny < 0 || ny >= height)
                            {
                                continue;
                            }
                            int neighbourRow = ny * width;
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx;
                                if (nx < 0 || nx >= width || (dx == 0 && dy == 0))
                                {
                                    continue;
                                }

                                int at = neighbourRow + nx;
                                if (pixels[at].a != 0)
                                {
                                    continue;
                                }
                                pixels[at].r = lit.r;
                                pixels[at].g = lit.g;
                                pixels[at].b = lit.b;
                                changed = true;
                            }
                        }
                    }
                }

                if (changed)
                {
                    tex.SetPixels32(pixels);
                    tex.Apply();
                }
            }
            catch (Exception e)
            {
                // A sheet too large to copy is still perfectly usable, fringe and all.
                Log.Warn("Could not clean the edges of " + tex.name + ": " + e.Message);
            }
        }

        public static bool TryParseMood(string name, out int mood)
        {
            mood = Mood.Idle;
            if (name == null)
            {
                return false;
            }

            switch (name.Trim().ToLowerInvariant())
            {
                case "idle": mood = Mood.Idle; return true;
                case "talk": mood = Mood.Talk; return true;
                case "greet": mood = Mood.Greet; return true;
                case "idea": mood = Mood.Idea; return true;
                case "alert": mood = Mood.Alert; return true;
                case "celebrate": mood = Mood.Celebrate; return true;
                case "sad": mood = Mood.Sad; return true;
                case "think": mood = Mood.Think; return true;
                case "leave": mood = Mood.Leave; return true;
            }
            return false;
        }

        /// <summary>Maps a mood name written in a tip file onto a mood constant.</summary>
        public static int MoodFromString(string name, int fallback)
        {
            int mood;
            if (TryParseMood(name, out mood))
            {
                return mood;
            }
            return fallback;
        }
    }
}
