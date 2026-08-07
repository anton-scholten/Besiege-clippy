using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ClippyAssistant
{
    /// <summary>
    /// Where the player currently is. Drives which tip pool is used.
    ///
    /// int constants rather than an enum: Besiege's in-game script compiler
    /// segfaults on any enum declaration. See <see cref="Mood"/> and
    /// docs/MODDING-NOTES.md.
    /// </summary>
    public static class Context
    {
        public const int Unknown = 0;
        public const int MainMenu = 1;
        public const int LevelSelect = 2;
        public const int Builder = 3;
        public const int Simulation = 4;
    }

    /// <summary>
    /// Works out the current context from the active scene plus the simulation state.
    ///
    /// Scene names come from Besiege's build settings, e.g. "TITLE SCREEN",
    /// "LevelSelect2", "SANDBOX", "MasterSceneMultiplayer" and numbered campaign
    /// levels. Anything unrecognised is assumed to be a playable level, which is the
    /// right default for custom levels and future scenes.
    /// </summary>
    public static class GameContext
    {
        /// <summary>
        /// Tracked from Modding.Events.OnSimulationToggle rather than polled, because
        /// Modding.Game touches objects that only exist inside a level.
        /// </summary>
        public static bool Simulating;

        public static int Current { get; private set; }

        public static string SceneName { get; private set; }

        /// <summary>
        /// Recomputes the context. Returns true only when the player has actually
        /// gone somewhere else, i.e. the scene changed.
        ///
        /// Starting or stopping the simulation moves between Builder and Simulation
        /// without leaving the scene, and that must not read as a change of place:
        /// the caller treats one as "you are somewhere new", tearing down the bubble,
        /// closing the options panel and resetting the animation. Doing that every
        /// time the player hits simulate makes the assistant look like it restarts.
        /// <see cref="Current"/> still tracks the simulation state, so tips continue
        /// to come from the right pool.
        /// </summary>
        public static bool Refresh()
        {
            string scene = "";
            try
            {
                scene = SceneManager.GetActiveScene().name;
            }
            catch (Exception)
            {
                // Scene manager can be unavailable very early during startup.
            }

            int context = Classify(scene);
            bool sceneChanged = scene != SceneName;
            Current = context;
            SceneName = scene;
            return sceneChanged;
        }

        private static int Classify(string scene)
        {
            string name = (scene == null ? "" : scene).ToUpperInvariant();

            if (name.Length == 0 || name.Contains("TITLE") || name.Contains("INITIALISER"))
            {
                return Context.MainMenu;
            }
            if (name.Contains("LEVELSELECT") || name.Contains("LEVEL SELECT"))
            {
                return Context.LevelSelect;
            }
            return Simulating ? Context.Simulation : Context.Builder;
        }

        /// <summary>Tip pool name for a context, matching the Tips/*.txt file names.</summary>
        public static string PoolFor(int context)
        {
            switch (context)
            {
                case Context.MainMenu: return "mainmenu";
                case Context.LevelSelect: return "levelselect";
                case Context.Builder: return "builder";
                case Context.Simulation: return "simulation";
            }
            return "builder";
        }

        public static string Describe(int context)
        {
            switch (context)
            {
                case Context.MainMenu: return "main menu";
                case Context.LevelSelect: return "level select";
                case Context.Builder: return "building";
                case Context.Simulation: return "simulating";
            }
            return "unknown";
        }

        /// <summary>
        /// Whether the assistant belongs here at all.
        ///
        /// Everywhere the mod can name: menus, the builder and simulation. There
        /// used to be a switch per place, and it went because the bin says the same
        /// thing more plainly -- an assistant is there until it is sent away, and
        /// Ctrl+J brings it back. What is left is the one case that is not a
        /// preference: somewhere the mod does not recognise, which in practice is a
        /// loading screen, where there is nothing to stand in front of.
        /// </summary>
        public static bool VisibleIn(int context)
        {
            switch (context)
            {
                case Context.MainMenu:
                case Context.LevelSelect:
                case Context.Builder:
                case Context.Simulation:
                    return true;
            }
            return false;
        }
    }
}
