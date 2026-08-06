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
    /// rather than every frame, only while simulating, and everything is wrapped:
    /// these APIs reach into objects that exist only inside a level, and a campaign
    /// level does not necessarily expose its entities at all.
    /// </summary>
    public class LevelWatch
    {
        /// <summary>Seconds between polls. Fast enough to feel responsive, cheap.</summary>
        private const float Interval = 0.5f;

        /// <summary>Give up on entity polling after this many consecutive failures.</summary>
        private const int FailureLimit = 3;

        private float _nextPollAt;

        private int _burningBlocks;
        private int _burningEntities;
        private int _lastBlockCount = -1;

        // Entities seen alive, so a death can be noticed as a transition rather
        // than re-reported on every poll.
        private readonly HashSet<long> _liveEntities = new HashSet<long>();
        private bool _entitiesUsable = true;
        private int _entityFailures;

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
        public void Poll(float now, bool simulating, TipTopics topics, Action<string> onNotable)
        {
            if (!simulating || topics == null || now < _nextPollAt)
            {
                return;
            }
            _nextPollAt = now + Interval;

            PollMachine(topics, onNotable);
            if (_entitiesUsable)
            {
                PollEntities(topics, onNotable);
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
    }
}
