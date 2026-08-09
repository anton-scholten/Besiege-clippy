using System.Collections.Generic;
using UnityEngine;

namespace ClippyAssistant
{
    /// <summary>
    /// The assistants on screen. There is always at least one -- the original, id 0
    /// -- and the player can add more with the "+" in any assistant's options window.
    ///
    /// Each is a separate <see cref="Assistant"/> on its own DontDestroyOnLoad object
    /// with its own canvas, character, tips and settings file, so they are customised
    /// one at a time and none of them knows about the others. This class is the only
    /// place that does: it hands out ids, keeps the list, finds a new one somewhere
    /// to stand, and forwards the two global hotkeys to all of them.
    /// </summary>
    public static class Assistants
    {
        /// <summary>
        /// How many the mod is comfortable running. Past this the "+" asks before it
        /// adds; answer it and it stops asking until the crowd is gone again. See
        /// <see cref="MustAskBeforeAdding"/>.
        ///
        /// This is a judgement, not a constraint: twenty assistants is already more
        /// than anyone means to have, and by then the "+" is much more likely to have
        /// been clicked for fun than on purpose. Nothing breaks above it.
        /// </summary>
        public const int Comfortable = 20;

        /// <summary>
        /// The ceiling proper, which no answer lifts.
        ///
        /// Where the number comes from: every assistant gets a canvas sorting order
        /// of its own, and ids are handed out from a space four times this
        /// (<see cref="NextId"/>) so that stale settings files do not crowd out live
        /// assistants. That space has to fit inside the one
        /// <see cref="UIBuilder.AssistantOrder"/> reserves, or two assistants end up
        /// sharing a layer and the newer one stops reliably drawing in front.
        /// </summary>
        public const int Limit = 60;

        /// <summary>True when the "+" has nothing left to give.</summary>
        public static bool IsFull
        {
            get { return Count >= Limit; }
        }

        /// <summary>
        /// True when the next one should be asked about first: there are already
        /// plenty and the player has not said they know.
        ///
        /// Also the place the answer is forgotten, because the answer was about a
        /// crowd and does not outlive one -- clear the screen back down and the "+"
        /// starts asking again on the way up.
        ///
        /// A method rather than a property because of that: it writes. Asked here,
        /// on a click, rather than watched for as assistants come and go, since the
        /// count is only meaningfully below the threshold when the player has put it
        /// there. It dips below during a restore, which is not a decision, and it
        /// falls to nothing on the way out of the game, which is not one either.
        /// </summary>
        public static bool MustAskBeforeAdding()
        {
            if (Count < Comfortable)
            {
                AssistantSettings.ForgetCrowd();
                return false;
            }
            return !AssistantSettings.CrowdAccepted;
        }

        private static readonly List<Assistant> Live = new List<Assistant>();

        public static int Count
        {
            get
            {
                Compact();
                return Live.Count;
            }
        }

        public static List<Assistant> All
        {
            get
            {
                Compact();
                return Live;
            }
        }

        /// <summary>
        /// Brings back every assistant the player had. Called once, at load: the
        /// settings files are the record of who exists.
        /// </summary>
        public static void RestoreAll()
        {
            List<int> ids = AssistantSettings.Saved();
            for (int i = 0; i < ids.Count && Live.Count < Limit; i++)
            {
                Spawn(AssistantSettings.Load(ids[i]));
            }
        }

        /// <summary>
        /// Adds one beside <paramref name="like"/>, with its settings: the same
        /// character, size, voice and everything else the player has set there.
        /// Position is the exception -- a copy standing exactly where the original
        /// stands looks like nothing happened.
        /// </summary>
        public static Assistant Add(AssistantSettings like)
        {
            Compact();
            if (like == null || Live.Count >= Limit)
            {
                if (Live.Count >= Limit)
                {
                    Log.Console("That is as many assistants as this mod will run (" +
                                Limit + ").");
                }
                return null;
            }

            AssistantSettings settings = like.CopyFor(NextId());
            // Whatever the original was told to say is the original's business.
            settings.CustomText = "";
            settings.Enabled = true;
            Vector2 spot = FreeSpot(settings);
            settings.AnchorX = spot.x;
            settings.AnchorY = spot.y;
            settings.Save();

            Assistant added = Spawn(settings);
            if (added != null)
            {
                Log.Console("Added an assistant (" + Live.Count + " now). The bin in " +
                            "its options window removes it again.");
            }
            return added;
        }

        /// <summary>Removes one for good, settings file and all. Never the original.</summary>
        public static void Remove(Assistant assistant)
        {
            if (assistant == null || assistant.IsPrimary)
            {
                return;
            }
            Live.Remove(assistant);
            assistant.DeleteSettings();
            Object.Destroy(assistant.gameObject);
        }

        /// <summary>
        /// Clears out every assistant that was added, leaving the original.
        ///
        /// Each sees itself out the way the bin in its own window would -- goodbye
        /// animation and all -- rather than being deleted where it stands, so a dozen
        /// of them leaving looks like a dozen assistants leaving.
        /// </summary>
        public static void RemoveAdded()
        {
            Compact();
            int going = 0;
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                if (!Live[i].IsPrimary)
                {
                    Live[i].RemoveMe();
                    going++;
                }
            }
            if (going > 0)
            {
                Log.Console("Removing " + going +
                            (going == 1 ? " assistant." : " assistants."));
            }
        }

        /// <summary>
        /// Rolls every assistant: new character, new size, new voice, new place to
        /// stand.
        ///
        /// Positions are scattered here rather than in each assistant, because
        /// "somewhere else" only means anything against where the others are -- and
        /// they are dealt one at a time, each avoiding the ones already placed.
        /// </summary>
        public static void RandomizeAll()
        {
            Compact();
            for (int i = 0; i < Live.Count; i++)
            {
                Live[i].Randomize();

                Vector2 spot = FreeSpot(Live[i].Settings);
                Live[i].Settings.AnchorX = spot.x;
                Live[i].Settings.AnchorY = spot.y;
                Live[i].Settings.MarkDirty();
                Live[i].ApplyAnchor();
            }
            Log.Console("Rolled the dice for " + Live.Count +
                        (Live.Count == 1 ? " assistant." : " assistants."));
        }

        /// <summary>Drops one from the list without touching it; for OnDestroy.</summary>
        public static void Unregister(Assistant assistant)
        {
            Live.Remove(assistant);
        }

        // -- hotkeys, which act on all of them ---------------------------------------

        public static bool AnyEnabled()
        {
            Compact();
            for (int i = 0; i < Live.Count; i++)
            {
                if (Live[i].IsEnabled)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Turns them all on or all off together, rather than flipping each one --
        /// with some showing and some not, "toggle" has no answer anyone would
        /// predict, whereas "make them all agree" always does.
        /// </summary>
        public static void SetAllEnabled(bool enabled)
        {
            Compact();
            for (int i = 0; i < Live.Count; i++)
            {
                Live[i].SetEnabled(enabled);
            }
        }

        public static void AskAllForTip()
        {
            Compact();
            for (int i = 0; i < Live.Count; i++)
            {
                if (Live[i].IsEnabled)
                {
                    Live[i].NextTip();
                }
            }
        }

        // -- placement ---------------------------------------------------------------

        /// <summary>
        /// Somewhere on screen for a new assistant, preferring somewhere clear.
        ///
        /// Tries random spots and keeps the one that leaves the most room, stopping
        /// early as soon as one is genuinely clear of everybody. With a crowded
        /// screen there may be no clear spot at all, and then the roomiest of the
        /// tries is the answer -- overlapping is allowed, it is just a last resort.
        /// </summary>
        public static Vector2 FreeSpot(AssistantSettings settings)
        {
            const int tries = 48;
            const float clear = 1.15f;          // a little daylight, not just no overlap

            Vector2 size = Footprint(settings);
            Vector2 best = new Vector2(0.5f, 0.5f);
            float bestRoom = -1f;

            for (int i = 0; i < tries; i++)
            {
                // Inset from the edges by half the character, so a new one is never
                // born half off the screen.
                Vector2 spot = new Vector2(
                    Random.Range(Mathf.Min(0.5f, size.x * 0.5f + 0.02f),
                                 Mathf.Max(0.5f, 1f - size.x * 0.5f - 0.02f)),
                    Random.Range(Mathf.Min(0.5f, size.y * 0.5f + 0.05f),
                                 Mathf.Max(0.5f, 1f - size.y * 0.5f - 0.05f)));

                float room = Room(spot, size);
                if (room > bestRoom)
                {
                    bestRoom = room;
                    best = spot;
                }
                if (room >= clear)
                {
                    break;
                }
            }
            return best;
        }

        /// <summary>
        /// How clear a spot is: 1 means the two just touch, more is daylight, less is
        /// overlap. Measured per axis, because two characters side by side do not
        /// overlap however close their centres are vertically.
        /// </summary>
        private static float Room(Vector2 spot, Vector2 size)
        {
            float room = float.MaxValue;
            for (int i = 0; i < Live.Count; i++)
            {
                Assistant other = Live[i];
                if (other == null)
                {
                    continue;
                }
                Vector2 theirs = Footprint(other.Settings);
                float x = Mathf.Abs(spot.x - other.Settings.AnchorX) /
                          Mathf.Max(0.001f, (size.x + theirs.x) * 0.5f);
                float y = Mathf.Abs(spot.y - other.Settings.AnchorY) /
                          Mathf.Max(0.001f, (size.y + theirs.y) * 0.5f);
                room = Mathf.Min(room, Mathf.Max(x, y));
            }
            return room == float.MaxValue ? 99f : room;
        }

        /// <summary>
        /// How much of the screen an assistant covers, as a fraction of each axis.
        ///
        /// Taken from the size the player set rather than the character's own art:
        /// the pack may not be loaded yet for an assistant being created, and the
        /// scale is what actually decides how much room it takes anyway.
        /// </summary>
        private static Vector2 Footprint(AssistantSettings settings)
        {
            const float nominal = 190f;         // a character's drawn size, near enough
            float scale = settings != null ? settings.Scale : 1f;
            float width = Screen.width > 0 ? Screen.width : UIBuilder.ReferenceResolution.x;
            float height = Screen.height > 0 ? Screen.height : UIBuilder.ReferenceResolution.y;
            // The canvas scales with height, so both axes are measured against it.
            float size = nominal * scale / height;
            return new Vector2(Mathf.Clamp(size * height / width, 0.02f, 0.9f),
                               Mathf.Clamp(size, 0.02f, 0.9f));
        }

        // -- plumbing ----------------------------------------------------------------

        private static Assistant Spawn(AssistantSettings settings)
        {
            GameObject host = new GameObject("ClippyAssistant" +
                                             (settings.Id == 0 ? "" : "-" + settings.Id));
            Object.DontDestroyOnLoad(host);
            Assistant assistant = Assistant.CreateOn(host, settings);
            if (assistant == null)
            {
                Object.Destroy(host);
                return null;
            }
            Live.Add(assistant);
            return assistant;
        }

        /// <summary>
        /// An id nobody is using. Checked against the settings files as well as the
        /// assistants on screen, because the two can disagree: files are the roster,
        /// and one can outlive its assistant -- a restore that stopped at
        /// <see cref="Limit"/>, or a spawn that failed. Handing such an id out would
        /// be worse than pointless, since the first thing an added assistant does is
        /// save, which would write straight over settings belonging to someone else.
        /// </summary>
        private static int NextId()
        {
            List<int> saved = AssistantSettings.Saved();
            for (int id = 1; id < Limit * 4; id++)
            {
                if (saved.Contains(id))
                {
                    continue;
                }
                bool taken = false;
                for (int i = 0; i < Live.Count && !taken; i++)
                {
                    taken = Live[i].Settings.Id == id;
                }
                if (!taken)
                {
                    return id;
                }
            }
            return Limit * 4;
        }

        /// <summary>Drops any that Unity has destroyed under us.</summary>
        private static void Compact()
        {
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                if (Live[i] == null)
                {
                    Live.RemoveAt(i);
                }
            }
        }
    }
}
