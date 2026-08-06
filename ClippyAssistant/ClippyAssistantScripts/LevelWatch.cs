using System;
using System.Collections.Generic;
using UnityEngine;

namespace ClippyAssistant
{
    /// <summary>
    /// Watches what is happening in the level and turns it into topics.
    ///
    /// The mod loader raises events for building actions -- blocks placed, machines
    /// loaded, the simulation starting -- but nothing for what happens *during* a
    /// run. There is no "your machine caught fire" or "that villager died" event.
    /// Those states are readable though: Modding.Blocks.Block exposes IsBurning and
    /// Health, and Modding.Levels.Entity exposes IsBurning and IsDestroyed. So the
    /// interesting ones are polled.
    ///
    /// Polling is deliberately cheap and defensive. It runs a few times a second
    /// rather than every frame, everything is wrapped, and the parts that read the
    /// running machine only run while simulating: these APIs reach into objects that
    /// exist only inside a level, and a campaign level does not necessarily expose
    /// its entities at all.
    ///
    /// The same applies to what the player does *to* the level rather than in it --
    /// switching a god tool on, pulling the time slider down, sitting on one level
    /// for half an hour. None of those raise an event either, and all three are
    /// plain static state the game keeps.
    /// </summary>
    public class LevelWatch
    {
        /// <summary>Seconds between polls. Fast enough to feel responsive, cheap.</summary>
        private const float Interval = 0.5f;

        /// <summary>Give up on entity polling after this many consecutive failures.</summary>
        private const int FailureLimit = 3;

        /// <summary>
        /// How often the assistant remarks on something the player did on purpose.
        ///
        /// Fire and casualties happen *to* the player, so they are always worth a
        /// word. Reaching for a god tool or slowing time down is a decision, and an
        /// assistant that pipes up every single time you touch the time slider is
        /// the exact thing people hated about the original. Rolled per occurrence,
        /// so it stays unpredictable rather than every-other-time.
        /// </summary>
        private const float CommentChance = 0.6f;

        /// <summary>
        /// Below this many times normal speed, time counts as slowed. The slider
        /// runs 0 to 2 with 1 in the middle, so this is a deliberate pull towards
        /// slow motion rather than a nudge off centre.
        /// </summary>
        private const float SlowScale = 0.7f;

        /// <summary>At or below this the game is paused, which is not slow motion.</summary>
        private const float PausedScale = 0.05f;

        /// <summary>Polls the time scale has to stay slow before it is remarked on.</summary>
        private const int SlowPollsNeeded = 2;

        /// <summary>Seconds on one campaign level before the assistant says something.</summary>
        private const float DwellSeconds = 600f;

        private float _nextPollAt;

        private int _burningBlocks;
        private int _burningEntities;
        private int _lastBlockCount = -1;

        // Entities seen alive, so a death can be noticed as a transition rather
        // than re-reported on every poll.
        private readonly HashSet<long> _liveEntities = new HashSet<long>();
        private bool _entitiesUsable = true;
        private int _entityFailures;

        // God tools, indexed by the tables at the bottom of this file.
        private readonly bool[] _tools = new bool[ToolCount];
        private bool _toolsKnown;

        private int _slowPolls;
        private bool _slowReported;

        // Time spent on one level. The scene is tracked here rather than handed in
        // on a scene change, so the timer starts itself and cannot be left running
        // against a level the player has already left.
        private string _dwellScene;
        private float _dwellSince;
        private int _dwellNudges;

        public void Reset()
        {
            _burningBlocks = 0;
            _burningEntities = 0;
            _lastBlockCount = -1;
            _liveEntities.Clear();
            _entitiesUsable = true;
            _entityFailures = 0;
            _nextPollAt = 0f;
        }

        /// <summary>
        /// Polls the level and raises topics for anything newly interesting.
        /// <paramref name="onNotable"/> is called for events worth a tip right now,
        /// with an event pool name.
        /// </summary>
        public void Poll(float now, bool simulating, string scene, TipTopics topics,
                         Action<string> onNotable)
        {
            if (topics == null || now < _nextPollAt)
            {
                return;
            }
            _nextPollAt = now + Interval;

            PollDwell(now, scene, onNotable);
            PollGodTools(topics, onNotable);
            PollTimeScale(simulating, topics, onNotable);

            // Everything below reads the machine that is currently running.
            if (!simulating)
            {
                return;
            }

            PollMachine(topics, onNotable);
            if (_entitiesUsable)
            {
                PollEntities(topics, onNotable);
            }
        }

        /// <summary>Whether the assistant speaks up about a deliberate action this time.</summary>
        private static bool Sometimes()
        {
            return UnityEngine.Random.value < CommentChance;
        }

        // -- how long the player has been here ---------------------------------------

        /// <summary>
        /// Notices a level that is taking a while.
        ///
        /// Only campaign levels count. Their scenes are the numbered ones -- "12",
        /// "71 TakeOff" -- where every sandbox, menu and multiplayer scene is named
        /// in words, so a leading digit is what tells them apart. Sitting in a
        /// sandbox for an hour is not being stuck, it is the point of a sandbox.
        /// </summary>
        private void PollDwell(float now, string scene, Action<string> onNotable)
        {
            string here = scene != null ? scene : "";
            if (here != _dwellScene)
            {
                _dwellScene = here;
                _dwellSince = now;
                _dwellNudges = 0;

                // God tools are reset between levels; re-read them without treating
                // the reset as the player switching anything off and on again.
                _toolsKnown = false;
                _slowPolls = 0;
                _slowReported = false;
                return;
            }

            if (!IsCampaignLevel(here))
            {
                return;
            }

            // Nudges repeat, so a genuinely stubborn level is acknowledged more than
            // once -- but on the same slow clock, not an escalating one.
            if (now - _dwellSince < DwellSeconds * (_dwellNudges + 1))
            {
                return;
            }
            _dwellNudges++;

            if (onNotable != null && Sometimes())
            {
                onNotable("level.long");
            }
        }

        /// <summary>Whether a scene name is one of the numbered campaign levels.</summary>
        public static bool IsCampaignLevel(string scene)
        {
            return !string.IsNullOrEmpty(scene) && scene[0] >= '0' && scene[0] <= '9';
        }

        // -- god tools ---------------------------------------------------------------

        /// <summary>
        /// Notices a god tool being switched on.
        ///
        /// The tools are plain static flags on StatMaster.GodTools, which is what the
        /// toolbar buttons themselves read, so there is nothing to hook -- only a
        /// before-and-after to compare. Bounds are the odd one out: the button is
        /// "disable bounds", so the tool is on when the bounding is off.
        /// </summary>
        private void PollGodTools(TipTopics topics, Action<string> onNotable)
        {
            bool[] now = new bool[ToolCount];
            if (!ReadTools(now))
            {
                return;
            }

            // First read after a level change is the baseline, not news.
            if (!_toolsKnown)
            {
                _toolsKnown = true;
                Array.Copy(now, _tools, ToolCount);
                return;
            }

            for (int i = 0; i < ToolCount; i++)
            {
                bool switchedOn = now[i] && !_tools[i];
                _tools[i] = now[i];
                if (!switchedOn)
                {
                    continue;
                }

                // The interest is raised whether or not a tip follows: even when the
                // assistant keeps quiet, whatever it says next should lean this way.
                topics.Note("godtools", 1.5f);
                topics.Note(ToolTopics[i], 2f);

                if (onNotable != null && Sometimes())
                {
                    onNotable(ToolEvents[i]);
                }
            }
        }

        /// <summary>Reads every god tool into <paramref name="into"/>. False if unavailable.</summary>
        private static bool ReadTools(bool[] into)
        {
            try
            {
                into[0] = StatMaster.GodTools.PyroMode;
                into[1] = StatMaster.GodTools.DragMode;
                into[2] = StatMaster.GodTools.UnbreakableMode;
                into[3] = StatMaster.GodTools.InfiniteAmmoMode;
                into[4] = StatMaster.GodTools.InfiniteFuel;
                into[5] = StatMaster.GodTools.GravityDisabled;
                into[6] = StatMaster.GodTools.ExplodingCannonballs;
                into[7] = StatMaster.GodTools.DisableFire;
                into[8] = StatMaster.GodTools.ExplodeOnClick;
                into[9] = !StatMaster.Bounding.Enabled;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // -- the time slider ---------------------------------------------------------

        /// <summary>
        /// Notices the player putting the game into slow motion.
        ///
        /// Besiege does not touch UnityEngine.Time.timeScale for this: it keeps its
        /// own scale on TimeSlider and multiplies every delta by hand, so the slider
        /// has to be read directly. The scale has to hold for a couple of polls
        /// before anything is said, otherwise dragging the slider past a slow value
        /// on the way somewhere else counts as slowing down.
        /// </summary>
        private void PollTimeScale(bool simulating, TipTopics topics, Action<string> onNotable)
        {
            if (!simulating)
            {
                _slowPolls = 0;
                _slowReported = false;
                return;
            }

            float scale = TimeScale();
            bool slow = scale > PausedScale && scale < SlowScale && !AutoTimeScale();
            if (!slow)
            {
                // Back to speed: the next slowdown is a new one worth noticing.
                _slowPolls = 0;
                _slowReported = false;
                return;
            }

            _slowPolls++;
            if (_slowPolls < SlowPollsNeeded || _slowReported)
            {
                return;
            }
            _slowReported = true;

            topics.Note("slowmotion", 2f);
            if (onNotable != null && Sometimes())
            {
                onNotable("time.slow");
            }
        }

        /// <summary>The game's own time scale, where 1 is normal. 1 when unreadable.</summary>
        private static float TimeScale()
        {
            try
            {
                TimeSlider slider = TimeSlider.Instance;
                return slider != null ? slider.delegateTimeScale : 1f;
            }
            catch (Exception)
            {
                return 1f;
            }
        }

        /// <summary>
        /// Whether the slider is in auto mode, where the game slows itself down to
        /// keep a heavy machine stable. That is the game's decision, not the
        /// player's, so it should not read as "you slowed time down".
        ///
        /// The flag behind it is private. The icon beside the slider is not: auto
        /// mode is exactly what turns it on, in the same method that sets the flag.
        /// </summary>
        private static bool AutoTimeScale()
        {
            try
            {
                TimeSliderView view = TimeSliderView.Instance;
                return view != null && view.autoIcon != null && view.autoIcon.enabled;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Fire and damage on the player's own machine.</summary>
        private void PollMachine(TipTopics topics, Action<string> onNotable)
        {
            try
            {
                Modding.Blocks.PlayerMachine machine = Modding.Blocks.PlayerMachine.GetLocal();
                if (machine == null)
                {
                    return;
                }

                System.Collections.ObjectModel.ReadOnlyCollection<Modding.Blocks.Block> blocks =
                    machine.SimulationBlocks;
                if (blocks == null)
                {
                    return;
                }

                int burning = 0;
                for (int i = 0; i < blocks.Count; i++)
                {
                    Modding.Blocks.Block block = blocks[i];
                    if (block != null && block.IsBurning)
                    {
                        burning++;
                    }
                }

                // Only the moment it catches is worth reacting to; a machine that
                // burns for ten seconds should not raise the topic twenty times.
                if (burning > 0 && _burningBlocks == 0)
                {
                    topics.Note("fire", 2f);
                    topics.Note("machine", 0.5f);
                    if (onNotable != null)
                    {
                        onNotable("machine.fire");
                    }
                }
                else if (burning > _burningBlocks)
                {
                    topics.Note("fire", 0.5f);
                }
                _burningBlocks = burning;

                int count = blocks.Count;
                if (_lastBlockCount >= 0 && count < _lastBlockCount)
                {
                    // Losing blocks mid-run: shedding a couple is a scrape, losing a
                    // quarter of the machine is a catastrophe.
                    int lost = _lastBlockCount - count;
                    topics.Note("damage", lost >= _lastBlockCount / 4 ? 2f : 0.7f);
                }
                _lastBlockCount = count;
            }
            catch (Exception)
            {
                // No machine yet, or not in a level. Nothing to report.
            }
        }

        /// <summary>Fire and deaths among the level's own objects and NPCs.</summary>
        private void PollEntities(TipTopics topics, Action<string> onNotable)
        {
            try
            {
                Modding.Levels.Level level = Modding.Levels.Level.GetCurrentLevel();
                if (level == null)
                {
                    return;
                }

                System.Collections.ObjectModel.ReadOnlyCollection<Modding.Levels.Entity> entities =
                    level.Entities;
                if (entities == null)
                {
                    return;
                }
                _entityFailures = 0;

                int burning = 0;
                for (int i = 0; i < entities.Count; i++)
                {
                    Modding.Levels.Entity entity = entities[i];
                    if (entity == null)
                    {
                        continue;
                    }

                    Modding.Levels.Entity live = entity.SimEntity != null ? entity.SimEntity : entity;
                    long id = entity.Id;

                    if (live.IsBurning)
                    {
                        burning++;
                    }

                    if (live.IsDestroyed)
                    {
                        if (_liveEntities.Remove(id))
                        {
                            NoteDestroyed(entity, topics, onNotable);
                        }
                    }
                    else
                    {
                        _liveEntities.Add(id);
                    }
                }

                if (burning > 0 && _burningEntities == 0)
                {
                    topics.Note("fire", 1.5f);
                    topics.Note("level", 0.5f);
                    if (onNotable != null)
                    {
                        onNotable("level.fire");
                    }
                }
                _burningEntities = burning;
            }
            catch (Exception e)
            {
                // Campaign levels do not necessarily expose a Level object. Try a
                // few times, then stop asking rather than throwing every poll.
                _entityFailures++;
                if (_entityFailures >= FailureLimit)
                {
                    _entitiesUsable = false;
                    // e.GetType().Name would be the natural thing to log, but
                    // Type.Name is System.Reflection.MemberInfo.get_Name, and the
                    // mod loader's scanner rejects the whole assembly for touching
                    // System.Reflection. e.Message says enough.
                    Log.Info("Level entities are not readable here (" + e.Message +
                             "); fire and casualty tips will be machine-only.");
                }
            }
        }

        private void NoteDestroyed(Modding.Levels.Entity entity, TipTopics topics,
                                   Action<string> onNotable)
        {
            topics.Note("destruction", 1.2f);

            string name = SafeName(entity);
            if (name.Length > 0)
            {
                topics.Note("entity:" + name, 1f);
            }

            if (LooksAlive(name))
            {
                topics.Note("npc", 1.5f);
                if (onNotable != null)
                {
                    onNotable("npc.died");
                }
            }
        }

        private static string SafeName(Modding.Levels.Entity entity)
        {
            try
            {
                if (entity.Prefab != null && !string.IsNullOrEmpty(entity.Prefab.Name))
                {
                    return entity.Prefab.Name;
                }
                return entity.Name != null ? entity.Name : "";
            }
            catch (Exception)
            {
                return "";
            }
        }

        /// <summary>
        /// Whether a destroyed entity was something that was alive.
        ///
        /// Besiege has no "is this an NPC" flag, so this goes by prefab name. It is
        /// a heuristic and it will miss modded creatures; the cost of being wrong is
        /// a slightly off-topic tip, so the list stays short and obvious rather than
        /// trying to be exhaustive.
        /// </summary>
        private static bool LooksAlive(string name)
        {
            if (name == null || name.Length == 0)
            {
                return false;
            }
            string n = name.ToLowerInvariant();
            for (int i = 0; i < LivingNames.Length; i++)
            {
                if (n.Contains(LivingNames[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private static readonly string[] LivingNames =
        {
            "peasant", "villager", "soldier", "knight", "archer", "guard", "man",
            "warrior", "spearman", "swordsman", "crossbow", "horse", "cow", "sheep",
            "pig", "chicken", "duck", "bird", "goat", "deer", "wolf", "boar"
        };

        /// <summary>
        /// The god tools, in the order <see cref="ReadTools"/> reads them. Three
        /// parallel arrays rather than one table of objects, because Besiege's
        /// in-game script compiler segfaults on an enum declaration and a struct
        /// array here would buy nothing.
        /// </summary>
        private const int ToolCount = 10;

        /// <summary>Event pool raised when each tool is switched on.</summary>
        private static readonly string[] ToolEvents =
        {
            "godtool.pyro", "godtool.grab", "godtool.invincible", "godtool.ammo",
            "godtool.fuel", "godtool.zerog", "godtool.cannonballs", "godtool.nofire",
            "godtool.explode", "godtool.nobounds"
        };

        /// <summary>Topic raised alongside, so nearby tips lean the same way.</summary>
        private static readonly string[] ToolTopics =
        {
            "pyro", "godhand", "invincible", "ammo",
            "fuel", "gravity", "cannonballs", "fireproof",
            "explode", "bounds"
        };
    }
}
