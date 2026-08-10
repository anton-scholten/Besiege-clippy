using UnityEngine;

namespace ClippyAssistant
{
    /// <summary>
    /// Mod entry point. The loader calls OnLoad once, on the main thread, when the
    /// mod is loaded -- which is when the player first enters a level or joins a
    /// multiplayer session, since Mod.xml does not use LoadInTitleScreen.
    ///
    /// The assistant object is kept alive across scene loads from then on, so it is
    /// also present if the player returns to the main menu.
    /// </summary>
    public class ClippyMod : Modding.ModEntryPoint
    {
        public override void OnLoad()
        {
            // Guard against a second load (e.g. after a mod reload) leaving two
            // assistants talking over each other.
            if (Assistant.Instance != null)
            {
                Log.Info("Assistant already running.");
                return;
            }

            // However many the player had: one to begin with, and any they have
            // added since. Each has its own settings file, and those files are the
            // record of who exists.
            Assistants.RestoreAll();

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
