using Modding;
using UnityEngine;

namespace ClippyAssistant
{
    /// <summary>
    /// Mod entry point. The loader calls OnLoad once, on the main thread, when the
    /// mod is loaded -- at game start, because Mod.xml declares LoadInTitleScreen so
    /// the assistant can also help on the main menu.
    /// </summary>
    public class ClippyMod : ModEntryPoint
    {
        private const string HostName = "ClippyAssistant";

        public override void OnLoad()
        {
            // Guard against a second load (e.g. after a mod reload) leaving two
            // assistants talking over each other.
            if (Assistant.Instance != null)
            {
                Log.Info("Assistant already running.");
                return;
            }

            GameObject host = new GameObject(HostName);
            Object.DontDestroyOnLoad(host);
            host.AddComponent<Assistant>();

            Log.Info("Loaded. Ctrl+J toggles the assistant, Ctrl+L asks for a tip, " +
                     "right-click it for options.");
        }

        /// <summary>
        /// The assistant is pure UI and adds no blocks or entities, so no saved
        /// machine or level ever depends on it. Saying so lets players load their
        /// creations normally when the mod is not installed.
        /// </summary>
        public override bool IsRequiredForMachine(Modding.Blocks.PlayerMachineInfo machine)
        {
            return false;
        }

        public override bool IsRequiredForLevel(Modding.Levels.Level level)
        {
            return false;
        }
    }
}
