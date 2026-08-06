using System;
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

        public bool Enabled = true;
        public string Character = "Clippo";

        public bool ShowInMenus = true;
        public bool ShowInBuilder = true;
        public bool ShowInSimulation = true;

        /// <summary>Automatic idle tips, as opposed to event-triggered ones.</summary>
        public bool AutoTips = true;

        /// <summary>Play the character's own voice clips, if its pack ships any.</summary>
        public bool Sound = true;
        public float SoundVolume = 0.7f;

        /// <summary>Seconds between idle tips.</summary>
        public float TipInterval = 75f;

        /// <summary>Overall size multiplier for the character and its bubble.</summary>
        public float Scale = 1f;

        /// <summary>Character anchor as a fraction of the screen, so it survives resolution changes.</summary>
        public float AnchorX = 0.9f;
        public float AnchorY = 0.78f;

        private bool _dirty;

        public void MarkDirty()
        {
            _dirty = true;
        }

        public static AssistantSettings Load()
        {
            AssistantSettings s = new AssistantSettings();
            try
            {
                if (Modding.ModIO.ExistsFile(FileName, true))
                {
                    TextConfig cfg = TextConfig.Parse(Modding.ModIO.ReadAllText(FileName, true));
                    s.Enabled = cfg.GetBool("enabled", s.Enabled);
                    s.Character = cfg.GetString("character", s.Character);
                    s.ShowInMenus = cfg.GetBool("show_in_menus", s.ShowInMenus);
                    s.ShowInBuilder = cfg.GetBool("show_in_builder", s.ShowInBuilder);
                    s.ShowInSimulation = cfg.GetBool("show_in_simulation", s.ShowInSimulation);
                    s.AutoTips = cfg.GetBool("auto_tips", s.AutoTips);
                    s.Sound = cfg.GetBool("sound", s.Sound);
                    s.SoundVolume = cfg.GetFloat("sound_volume", s.SoundVolume);
                    s.TipInterval = cfg.GetFloat("tip_interval", s.TipInterval);
                    s.Scale = cfg.GetFloat("scale", s.Scale);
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
                sb.AppendLine("show_in_menus = " + Bool(ShowInMenus));
                sb.AppendLine("show_in_builder = " + Bool(ShowInBuilder));
                sb.AppendLine("show_in_simulation = " + Bool(ShowInSimulation));
                sb.AppendLine();
                sb.AppendLine("auto_tips = " + Bool(AutoTips));
                sb.AppendLine("sound = " + Bool(Sound));
                sb.AppendLine("sound_volume = " + Num(SoundVolume));
                sb.AppendLine("tip_interval = " + Num(TipInterval));
                sb.AppendLine("scale = " + Num(Scale));
                sb.AppendLine("anchor_x = " + Num(AnchorX));
                sb.AppendLine("anchor_y = " + Num(AnchorY));

                if (!Modding.ModIO.ExistsDirectory(DirName, true))
                {
                    Modding.ModIO.CreateDirectory(DirName, true);
                }
                Modding.ModIO.WriteAllText(FileName, sb.ToString(), true);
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
                Character = "Clippo";
            }
            TipInterval = Mathf.Clamp(TipInterval, MinTipInterval, MaxTipInterval);
            Scale = Mathf.Clamp(Scale, MinScale, MaxScale);
            SoundVolume = Mathf.Clamp(SoundVolume, MinVolume, MaxVolume);
            AnchorX = Mathf.Clamp01(AnchorX);
            AnchorY = Mathf.Clamp01(AnchorY);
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
