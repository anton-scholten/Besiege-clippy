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
    /// Which of Besiege's islands the player is on, so the assistant can remark on
    /// the weather. int constants for the same reason as <see cref="Context"/>.
    /// </summary>
    public static class Island
    {
        public const int Nowhere = 0;
        public const int Ipsilon = 1;
        public const int Tolbrynd = 2;
        public const int Valfross = 3;
        public const int Krolmar = 4;
        public const int SplinteredSea = 5;
        public const int Space = 6;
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

        /// <summary>Which island the current scene belongs to, if any.</summary>
        public static int CurrentIsland { get; private set; }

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
            CurrentIsland = IslandFor(scene);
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

        /// <summary>
        /// Which island a scene is on.
        ///
        /// Campaign scenes are named after their level number and nothing else --
        /// "1" through "70" -- so the island is a matter of which range the number
        /// falls in. The ranges are the game's own: each island's level select
        /// scene holds a button per level of that island, named "ZONE 12", and
        /// reading the four of them out of the game gives 1-15, 16-34, 35-43 and
        /// 45-53 plus 55. The two gaps and the boundaries between them are filled
        /// in here, since a level cannot belong to no island and getting a
        /// boundary level wrong costs one line of weather talk.
        ///
        /// Space levels are the exception to the naming: they carry a title as
        /// well ("71 TakeOff"), so only the number in front is read.
        ///
        /// The level selects are islands too, and say so in their own names.
        /// Anything else -- sandboxes, multiplayer, the title screen, a custom
        /// level -- is nowhere in particular, which is not a failure: it just
        /// means the assistant has no local weather to talk about.
        /// </summary>
        public static int IslandFor(string scene)
        {
            string name = (scene == null ? "" : scene).ToUpperInvariant().Trim();

            if (name.StartsWith("LEVELSELECT"))
            {
                string which = name.Substring("LEVELSELECT".Length);
                switch (which)
                {
                    case "2": return Island.Tolbrynd;
                    case "3": return Island.Valfross;
                    case "4": return Island.Krolmar;
                    case "WATER": return Island.SplinteredSea;
                    case "SPACE": return Island.Space;
                }
                return Island.Ipsilon;
            }

            int level = LeadingNumber(name);
            if (level <= 0)
            {
                return Island.Nowhere;
            }
            if (level <= 15) { return Island.Ipsilon; }
            if (level <= 34) { return Island.Tolbrynd; }
            if (level <= 44) { return Island.Valfross; }
            if (level <= 55) { return Island.Krolmar; }
            if (level <= 70) { return Island.SplinteredSea; }
            return Island.Space;
        }

        /// <summary>
        /// The number a scene name starts with, or 0 if it does not start with one.
        ///
        /// Anything may follow the digits, because the space levels are named "71
        /// TakeOff" and the rest are bare numbers. What must not follow them is
        /// another digit run after a break, which is why this reads the front of
        /// the string rather than searching it: a custom level called "3 SPIRES"
        /// is not level 3, but it is also not something the mod is asked about --
        /// custom levels do not load into a numbered scene.
        /// </summary>
        private static int LeadingNumber(string name)
        {
            int digits = 0;
            while (digits < name.Length && name[digits] >= '0' && name[digits] <= '9')
            {
                digits++;
            }
            if (digits == 0 || digits > 4)
            {
                return 0;
            }
            int value;
            if (!int.TryParse(name.Substring(0, digits), out value))
            {
                return 0;
            }
            return value;
        }

        /// <summary>
        /// Tip pool name for an island, matching the sections in Tips/islands.txt.
        /// Null where the player is not on one.
        /// </summary>
        public static string PoolForIsland(int island)
        {
            switch (island)
            {
                case Island.Ipsilon: return "ipsilon";
                case Island.Tolbrynd: return "tolbrynd";
                case Island.Valfross: return "valfross";
                case Island.Krolmar: return "krolmar";
                case Island.SplinteredSea: return "splinteredsea";
                case Island.Space: return "space";
            }
            return null;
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
