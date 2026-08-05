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
    /// One animation: a sprite sheet plus its grid layout and playback settings.
    /// </summary>
    public class SpriteAnimation
    {
        public string Name;
        public Texture2D Sheet;
        public int Frames = 1;
        public int Columns = 1;
        public int Rows = 1;
        public float Fps = 12f;
        public bool Loop = true;

        public float Duration
        {
            get { return Fps > 0f ? Frames / Fps : 0f; }
        }

        /// <summary>UV rect of one frame, ready to assign to RawImage.uvRect.</summary>
        public Rect FrameCoords(int index)
        {
            if (Frames <= 0)
            {
                return new Rect(0f, 0f, 1f, 1f);
            }

            int i = Mathf.Clamp(index, 0, Frames - 1);
            int col = i % Columns;
            int row = i / Columns;
            float w = 1f / Columns;
            float h = 1f / Rows;
            // Sheets are authored top-left first; GUI texture coords start bottom-left.
            return new Rect(col * w, 1f - (row + 1) * h, w, h);
        }
    }

    /// <summary>
    /// A swappable character: sprite sheets, speech-bubble skin and metadata, all
    /// loaded at runtime from Characters/&lt;folder&gt;/character.txt.
    ///
    /// Nothing here is declared in Mod.xml on purpose. The mod loader's resource
    /// system needs every texture listed in the manifest up front, which would mean
    /// editing Mod.xml to add a character. Loading through ModIO instead means a
    /// pack is installed by dropping a folder into Characters/.
    /// </summary>
    public class CharacterPack
    {
        public const string CharactersDir = "Characters";

        public string Folder;
        public string Name = "Assistant";
        public string Author = "";
        public string Description = "";

        public float DrawWidth = 112f;
        public float DrawHeight = 112f;

        public Texture2D Bubble;
        public int BubbleBorder = 22;
        public Texture2D Tail;
        public Texture2D Button;
        public Texture2D ButtonHover;
        public int ButtonBorder = 10;
        public Texture2D Panel;
        public int PanelBorder = 10;
        public Texture2D Preview;

        public Color TextColour = new Color32(34, 38, 46, 255);
        public Color DimTextColour = new Color32(108, 114, 126, 255);

        private readonly SpriteAnimation[] _animations = new SpriteAnimation[Mood.Count];
        private int _animationCount;

        public bool IsUsable
        {
            get { return Get(Mood.Idle) != null; }
        }

        /// <summary>Animation for a mood, falling back to Idle when a pack omits it.</summary>
        public SpriteAnimation Get(int mood)
        {
            if (mood >= 0 && mood < _animations.Length)
            {
                SpriteAnimation anim = _animations[mood];
                if (anim != null && anim.Sheet != null)
                {
                    return anim;
                }
            }

            if (mood != Mood.Idle)
            {
                SpriteAnimation idle = _animations[Mood.Idle];
                if (idle != null && idle.Sheet != null)
                {
                    return idle;
                }
            }
            return null;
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
                    if (Modding.ModIO.ExistsFile(CharactersDir + "/" + folder + "/character.txt", false))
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

        public static CharacterPack Load(string folder)
        {
            string dir = CharactersDir + "/" + folder;
            string manifestPath = dir + "/character.txt";

            if (!Modding.ModIO.ExistsFile(manifestPath, false))
            {
                Log.Warn("Character pack '" + folder + "' has no character.txt");
                return null;
            }

            CharacterPack pack = new CharacterPack();
            pack.Folder = folder;

            try
            {
                TextConfig cfg = TextConfig.Parse(Modding.ModIO.ReadAllText(manifestPath, false));

                pack.Name = cfg.GetString("name", folder);
                pack.Author = cfg.GetString("author", "");
                pack.Description = cfg.GetString("description", "");
                pack.DrawWidth = cfg.GetFloat("draw_width", 112f);
                pack.DrawHeight = cfg.GetFloat("draw_height", 112f);
                pack.BubbleBorder = cfg.GetInt("bubble_border", 22);
                pack.ButtonBorder = cfg.GetInt("button_border", 10);
                pack.PanelBorder = cfg.GetInt("panel_border", 10);
                pack.TextColour = cfg.GetColour("text_colour", pack.TextColour);
                pack.DimTextColour = cfg.GetColour("dim_text_colour", pack.DimTextColour);

                pack.Bubble = LoadTexture(dir, cfg.GetString("bubble", "bubble.png"));
                pack.Tail = LoadTexture(dir, cfg.GetString("tail", "tail.png"));
                pack.Button = LoadTexture(dir, cfg.GetString("button", "button.png"));
                pack.ButtonHover = LoadTexture(dir, cfg.GetString("button_hover", "button_hover.png"));
                pack.Panel = LoadTexture(dir, cfg.GetString("panel", "panel.png"));
                pack.Preview = LoadTexture(dir, cfg.GetString("preview", "preview.png"));

                List<KeyValuePair<string, string>> anims = cfg.GetAllWithPrefix("anim ");
                for (int i = 0; i < anims.Count; i++)
                {
                    int mood;
                    if (!TryParseMood(anims[i].Key, out mood))
                    {
                        Log.Warn("Pack '" + folder + "' declares unknown animation '" + anims[i].Key + "'");
                        continue;
                    }

                    SpriteAnimation anim = ParseAnimation(dir, anims[i].Key, anims[i].Value);
                    if (anim != null)
                    {
                        if (pack._animations[mood] == null)
                        {
                            pack._animationCount++;
                        }
                        pack._animations[mood] = anim;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("Failed to load character pack '" + folder + "': " + e);
                return null;
            }

            if (!pack.IsUsable)
            {
                Log.Warn("Character pack '" + folder + "' has no usable 'idle' animation");
                return null;
            }

            Log.Info("Loaded character '" + pack.Name + "' (" + pack._animationCount + " animations)");
            return pack;
        }

        private static SpriteAnimation ParseAnimation(string dir, string name, string spec)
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

            SpriteAnimation anim = new SpriteAnimation();
            anim.Name = name;
            anim.Sheet = sheet;
            anim.Frames = Mathf.Max(1, Mathf.RoundToInt(
                TextConfig.ParseFloat(TextConfig.Attribute(attrs, "frames", "1"), 1f)));
            anim.Columns = Mathf.Max(1, Mathf.RoundToInt(
                TextConfig.ParseFloat(TextConfig.Attribute(attrs, "cols", "0"), 0f)));
            anim.Fps = Mathf.Max(0.1f,
                TextConfig.ParseFloat(TextConfig.Attribute(attrs, "fps", "12"), 12f));
            anim.Loop = TextConfig.ParseBool(TextConfig.Attribute(attrs, "loop", "true"), true);

            if (anim.Columns <= 0)
            {
                anim.Columns = anim.Frames;   // single horizontal strip
            }
            anim.Columns = Mathf.Min(anim.Columns, anim.Frames);
            anim.Rows = Mathf.CeilToInt(anim.Frames / (float)anim.Columns);
            return anim;
        }

        private static Texture2D LoadTexture(string dir, string file)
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
                return tex;
            }
            catch (Exception e)
            {
                Log.Warn("Could not read image " + path + ": " + e.Message);
                return null;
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

        /// <summary>Maps a mood name written in a tip file onto a Mood.</summary>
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
