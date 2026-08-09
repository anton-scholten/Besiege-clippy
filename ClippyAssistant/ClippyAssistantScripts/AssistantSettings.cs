using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ClippyAssistant
{
    /// <summary>
    /// User settings, persisted as plain text in the mod's data directory
    /// (Besiege_Data/Mods/Data/ClippyAssistant/settings.txt).
    ///
    /// This uses ModIO with data:true rather than the mod folder itself, because a
    /// Workshop-installed mod folder is not somewhere we should be writing to.
    /// </summary>
    public class AssistantSettings
    {
        // Kept in a subdirectory so that creating it also creates the mod's data
        // root, which does not necessarily exist before a mod first writes to it.
        private const string DirName = "config";
        private const string FileName = DirName + "/settings.txt";
        private const string ExtraPrefix = DirName + "/settings-";

        /// <summary>
        /// Answers that belong to the player rather than to any one assistant, and so
        /// have nowhere sensible to live in a per-assistant file. A file of its own
        /// rather than a corner of the original assistant's, because that assistant
        /// can be reset, and being reset should not un-answer a question.
        /// </summary>
        private const string SharedFileName = DirName + "/shared.txt";

        /// <summary>
        /// Which assistant these settings belong to. Zero is the one that has always
        /// been there and keeps the original file name; every assistant added since
        /// gets a number and a file of its own, so each is customised on its own and
        /// they all come back after a restart.
        /// </summary>
        public int Id;

        private string Path
        {
            get { return Id == 0 ? FileName : ExtraPrefix + Id + ".txt"; }
        }

        // Hard limits, as opposed to the narrower ranges the options panel's
        // sliders span. A slider has to trade reach for precision, so it covers
        // the values people actually want; anything beyond that is reachable by
        // typing into the box beside it, or by editing this file by hand. These
        // are the bounds both routes are held to, so the two cannot disagree.
        public const float MinTipInterval = 1f;
        public const float MaxTipInterval = 86400f;      // a day
        public const float MinScale = 0.1f;
        public const float MaxScale = 10f;
        public const float MinVolume = 0f;
        public const float MaxVolume = 2f;               // 200%, i.e. amplified

        /// <summary>
        /// The character a fresh assistant starts as. Clippy is the one people come
        /// to this mod for, so it is what they get if they have him -- and the mod
        /// does not ship him, so this is a name that may well not resolve. That is
        /// deliberate and handled where characters are loaded: a name with no folder
        /// behind it falls back to the bundled pack rather than failing.
        /// </summary>
        public const string DefaultCharacter = "Clippy";

        public bool Enabled = true;
        public string Character = DefaultCharacter;

        /// <summary>Automatic idle tips, as opposed to event-triggered ones.</summary>
        public bool AutoTips = true;

        /// <summary>
        /// A message the player typed themselves. While this is set the assistant
        /// says nothing else: it holds this text up and keeps the bubble open.
        /// Clearing it hands the assistant back to its normal behaviour.
        /// Use "\n" for a line break.
        /// </summary>
        public string CustomText = "";

        /// <summary>True when the player has pinned a message of their own.</summary>
        public bool HasCustomText
        {
            get { return CustomText != null && CustomText.Trim().Length > 0; }
        }

        /// <summary>The pinned message as it should be displayed.</summary>
        public string CustomTextForDisplay
        {
            get { return HasCustomText ? CustomText.Trim().Replace("\\n", "\n") : ""; }
        }

        /// <summary>
        /// Volume for the character's own voice clips, if its pack ships any.
        /// Zero is off; there is no separate on/off setting, since this says it.
        /// </summary>
        public float SoundVolume = 1f;

        /// <summary>Seconds between idle tips.</summary>
        public float TipInterval = 2f;

        /// <summary>Size multiplier for the character itself.</summary>
        public float Scale = 1f;

        /// <summary>
        /// Size multiplier for the speech bubble. Independent of <see cref="Scale"/>
        /// rather than a multiple of it: a big character with small text, or the
        /// reverse, are both reasonable things to want, and neither is possible if
        /// one size drags the other along with it.
        /// </summary>
        public float BubbleScale = 1f;

        /// <summary>
        /// An animation the player has picked out of the character's own set, held
        /// instead of whatever the assistant's mood would otherwise play. Empty
        /// means automatic, which is the normal behaviour.
        /// </summary>
        public string Animation = "";

        /// <summary>
        /// Which frame of <see cref="Animation"/> to stand still on, counting from
        /// one. Zero means play it on repeat rather than freeze it, so the setting
        /// has a "just show me the animation" position as well as a frame.
        /// </summary>
        public int AnimationFrame;

        /// <summary>True when the player has picked an animation rather than "auto".</summary>
        public bool HasPinnedAnimation
        {
            get { return Animation != null && Animation.Trim().Length > 0; }
        }

        /// <summary>Character anchor as a fraction of the screen, so it survives resolution changes.</summary>
        public float AnchorX = 0.9f;
        public float AnchorY = 0.78f;

        private bool _dirty;

        public void MarkDirty()
        {
            _dirty = true;
        }

        /// <summary>
        /// The ids that have a settings file, lowest first, always including 0.
        ///
        /// The files are the roster: there is no separate list of which assistants
        /// exist, because a list and a set of files can disagree, and then either an
        /// assistant comes back without its settings or settings linger with no
        /// assistant to own them.
        /// </summary>
        // -- shared, mod-wide answers ------------------------------------------------

        private static bool _crowdAccepted;
        private static bool _crowdRead;

        /// <summary>
        /// True once the player has been warned that a crowd of assistants is a lot
        /// and has said to go ahead anyway. While it stands the "+" stops asking, on
        /// every assistant and across restarts -- which is the point: being asked the
        /// same question every time you answer it is worse than never being asked.
        ///
        /// It stands only as long as the crowd does. See
        /// <see cref="Assistants.MustAskBeforeAdding"/>, which is what clears it.
        /// </summary>
        public static bool CrowdAccepted
        {
            get
            {
                if (!_crowdRead)
                {
                    _crowdRead = true;
                    try
                    {
                        if (Modding.ModIO.ExistsFile(SharedFileName, true))
                        {
                            TextConfig cfg = TextConfig.Parse(
                                Modding.ModIO.ReadAllText(SharedFileName, true));
                            _crowdAccepted = cfg.GetBool("crowd_accepted", false);
                        }
                    }
                    catch (Exception e)
                    {
                        // Unreadable reads as unanswered: the cost is being asked
                        // once more, against silently lifting a limit nobody lifted.
                        Log.Warn("Could not read " + SharedFileName + ": " + e.Message);
                    }
                }
                return _crowdAccepted;
            }
        }

        /// <summary>Records the answer, so it is not asked for again.</summary>
        public static void AcceptCrowd()
        {
            if (CrowdAccepted)
            {
                return;
            }
            SaveCrowd(true);
            Log.Console("The \"+\" will not ask again while there are that many. " +
                        "Set crowd_accepted = false in " + SharedFileName +
                        " to bring the question back sooner.");
        }

        /// <summary>
        /// Forgets the answer, so the question comes back. Quiet, unlike accepting:
        /// this happens as a consequence of removing assistants rather than of
        /// anything the player did to the question, and announcing it would be
        /// answering something nobody asked.
        /// </summary>
        public static void ForgetCrowd()
        {
            if (!CrowdAccepted)
            {
                return;
            }
            SaveCrowd(false);
        }

        private static void SaveCrowd(bool accepted)
        {
            _crowdAccepted = accepted;
            _crowdRead = true;
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# ClippyAssistant answers that are not any one assistant's.");
                sb.AppendLine();
                sb.AppendLine("# Whether you have told the \"+\" to stop asking about going");
                sb.AppendLine("# past " + Assistants.Comfortable + " assistants. It asks again by " +
                              "itself once there are");
                sb.AppendLine("# fewer than that again, so this is only worth editing to be");
                sb.AppendLine("# asked sooner.");
                sb.AppendLine("crowd_accepted = " + (accepted ? "true" : "false"));

                if (!Modding.ModIO.ExistsDirectory(DirName, true))
                {
                    Modding.ModIO.CreateDirectory(DirName, true);
                }
                Modding.ModIO.WriteAllText(SharedFileName, sb.ToString(), true);
            }
            catch (Exception e)
            {
                // The answer still stands for this session; it just will not outlive
                // it. Better than refusing the click the player has already made.
                Log.Warn("Could not save " + SharedFileName + ": " + e.Message);
            }
        }

        public static List<int> Saved()
        {
            List<int> ids = new List<int>();
            ids.Add(0);
            try
            {
                if (!Modding.ModIO.ExistsDirectory(DirName, true))
                {
                    return ids;
                }
                string[] files = Modding.ModIO.GetFiles(DirName, "settings-*.txt", true);
                for (int i = 0; i < files.Length; i++)
                {
                    // Whatever the search pattern matched, take only what this wrote:
                    // "settings-<number>.txt", and nothing else in the folder.
                    string name = TextConfig.FileName(files[i]);
                    const string head = "settings-";
                    const string tail = ".txt";
                    if (!name.StartsWith(head) || !name.EndsWith(tail) ||
                        name.Length <= head.Length + tail.Length)
                    {
                        continue;
                    }
                    string digits = name.Substring(
                        head.Length, name.Length - head.Length - tail.Length);
                    int id;
                    if (int.TryParse(digits, out id) && id > 0 && !ids.Contains(id))
                    {
                        ids.Add(id);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("Could not list the assistants' settings: " + e.Message);
            }
            ids.Sort();
            return ids;
        }

        /// <summary>
        /// Puts everything the player can set back the way it comes out of the box.
        ///
        /// The values are read off a new instance rather than written out a second
        /// time here, so a default is stated once, at its field, and cannot drift
        /// apart from what a first run actually gets.
        ///
        /// Two things are left alone, because neither is a preference: which
        /// assistant this is, and whether it is switched on -- resetting an
        /// assistant should not make one that had been sent away reappear.
        /// </summary>
        public void ResetToDefaults()
        {
            AssistantSettings fresh = new AssistantSettings();
            Character = fresh.Character;
            AutoTips = fresh.AutoTips;
            CustomText = fresh.CustomText;
            SoundVolume = fresh.SoundVolume;
            TipInterval = fresh.TipInterval;
            Scale = fresh.Scale;
            BubbleScale = fresh.BubbleScale;
            Animation = fresh.Animation;
            AnimationFrame = fresh.AnimationFrame;
            AnchorX = fresh.AnchorX;
            AnchorY = fresh.AnchorY;
            _dirty = true;
        }

        /// <summary>Everything the player can set, copied onto a new assistant.</summary>
        public AssistantSettings CopyFor(int id)
        {
            AssistantSettings copy = (AssistantSettings)MemberwiseClone();
            copy.Id = id;
            copy._dirty = true;
            return copy;
        }

        /// <summary>Forgets an assistant, so that it does not come back next launch.</summary>
        public void Delete()
        {
            _dirty = false;
            try
            {
                if (Modding.ModIO.ExistsFile(Path, true))
                {
                    Modding.ModIO.DeleteFile(Path, true);
                }
            }
            catch (Exception e)
            {
                Log.Warn("Could not delete " + Path + ": " + e.Message);
            }
        }

        public static AssistantSettings Load(int id)
        {
            AssistantSettings s = new AssistantSettings();
            s.Id = id;
            try
            {
                if (Modding.ModIO.ExistsFile(s.Path, true))
                {
                    TextConfig cfg = TextConfig.Parse(Modding.ModIO.ReadAllText(s.Path, true));
                    s.Enabled = cfg.GetBool("enabled", s.Enabled);
                    s.Character = cfg.GetString("character", s.Character);
                    s.AutoTips = cfg.GetBool("auto_tips", s.AutoTips);
                    s.CustomText = Unescape(cfg.GetString("custom_text", s.CustomText));
                    s.SoundVolume = cfg.GetFloat("sound_volume", s.SoundVolume);
                    s.TipInterval = cfg.GetFloat("tip_interval", s.TipInterval);
                    s.Scale = cfg.GetFloat("scale", s.Scale);
                    s.BubbleScale = cfg.GetFloat("bubble_scale", s.BubbleScale);
                    s.Animation = cfg.GetString("animation", s.Animation);
                    s.AnimationFrame = cfg.GetInt("animation_frame", s.AnimationFrame);
                    s.AnchorX = cfg.GetFloat("anchor_x", s.AnchorX);
                    s.AnchorY = cfg.GetFloat("anchor_y", s.AnchorY);
                }
            }
            catch (Exception e)
            {
                Log.Warn("Could not read settings, using defaults: " + e.Message);
            }

            s.Clamp();
            return s;
        }

        /// <summary>Writes settings if anything changed. Cheap enough to call every frame.</summary>
        public void SaveIfDirty()
        {
            if (!_dirty)
            {
                return;
            }
            _dirty = false;
            Save();
        }

        public void Save()
        {
            Clamp();
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# ClippyAssistant settings. Edited in-game via the assistant's");
                sb.AppendLine("# options panel (right-click the character), but safe to edit by hand.");
                sb.AppendLine();
                sb.AppendLine("enabled = " + Bool(Enabled));
                sb.AppendLine("character = " + Character);
                sb.AppendLine();
                sb.AppendLine("auto_tips = " + Bool(AutoTips));
                sb.AppendLine("# Type a message here (or in the options panel) and the assistant");
                sb.AppendLine("# will hold it up and stay open. Clear it to get tips back.");
                sb.AppendLine("custom_text = " + Escape(CustomText));
                sb.AppendLine("# Zero is silent.");
                sb.AppendLine("sound_volume = " + Num(SoundVolume));
                sb.AppendLine("tip_interval = " + Num(TipInterval));
                sb.AppendLine("scale = " + Num(Scale));
                sb.AppendLine("bubble_scale = " + Num(BubbleScale));
                sb.AppendLine("# Leave empty for the assistant's own choice of animation.");
                sb.AppendLine("# Otherwise the name of one of its animations, held on repeat --");
                sb.AppendLine("# and animation_frame stands it still on that frame, counting from 1.");
                sb.AppendLine("animation = " + (Animation == null ? "" : Animation));
                sb.AppendLine("animation_frame = " + AnimationFrame);
                sb.AppendLine("anchor_x = " + Num(AnchorX));
                sb.AppendLine("anchor_y = " + Num(AnchorY));

                if (!Modding.ModIO.ExistsDirectory(DirName, true))
                {
                    Modding.ModIO.CreateDirectory(DirName, true);
                }
                Modding.ModIO.WriteAllText(Path, sb.ToString(), true);
            }
            catch (Exception e)
            {
                Log.Warn("Could not save settings: " + e.Message);
            }
        }

        private void Clamp()
        {
            if (Character == null || Character.Trim().Length == 0)
            {
                Character = DefaultCharacter;
            }
            if (CustomText == null)
            {
                CustomText = "";
            }
            if (Animation == null)
            {
                Animation = "";
            }
            if (AnimationFrame < 0)
            {
                AnimationFrame = 0;
            }
            TipInterval = Mathf.Clamp(TipInterval, MinTipInterval, MaxTipInterval);
            Scale = Mathf.Clamp(Scale, MinScale, MaxScale);
            BubbleScale = Mathf.Clamp(BubbleScale, MinScale, MaxScale);
            SoundVolume = Mathf.Clamp(SoundVolume, MinVolume, MaxVolume);
            AnchorX = Mathf.Clamp01(AnchorX);
            AnchorY = Mathf.Clamp01(AnchorY);
        }

        /// <summary>
        /// Makes typed text safe for one "key = value" line. Only a line break
        /// actually needs handling: it would end the record early, so it is folded
        /// into a literal "\n" -- the same escape the tip files use, which means a
        /// player can type "\n" by hand and get a line break either way. A '#' or
        /// '=' inside the message is fine, since only a leading '#' starts a
        /// comment and only the first '=' separates key from value.
        /// </summary>
        private static string Escape(string value)
        {
            if (value == null)
            {
                return "";
            }
            return value.Replace("\r", "").Replace("\n", "\\n").Trim();
        }

        private static string Unescape(string value)
        {
            return value == null ? "" : value.Trim();
        }

        private static string Bool(bool value)
        {
            return value ? "true" : "false";
        }

        private static string Num(float value)
        {
            return value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
