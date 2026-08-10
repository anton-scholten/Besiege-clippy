using System;
using System.Collections.Generic;
using UnityEngine;

namespace ClippyAssistant
{
    /// <summary>
    /// The assistant itself: decides what to say and when, drives the animation
    /// state machine, and forwards user interaction to the view.
    ///
    /// Lives on a DontDestroyOnLoad object created by <see cref="ClippyMod"/>, so it
    /// survives every scene change from the title screen through to simulation.
    /// </summary>
    public class Assistant : MonoBehaviour
    {
        public static Assistant Instance { get; private set; }

        private const float GreetDelay = 2.5f;
        private const float EventTipDelay = 1.2f;
        private const float EventCooldown = 30f;
        private const float MinGapBetweenTips = 6f;

        private AssistantSettings _settings;
        private CharacterPack _pack;
        private TipLibrary _tips;
        private AssistantView _view;
        private GameObject _fallbackEventSystem;

        // Animation state.
        private readonly Animator _animator = new Animator();
        private AnimationFrame _lastDrawnFrame;

        /// <summary>The clip the player pinned in the options panel, or null.</summary>
        private AnimationClip _pinnedClip;

        private AudioSource _voice;
        private int _mood = Mood.Idle;
        private bool _moodIsOneShot;

        // Coming and going. The assistant does not blink out when it is switched
        // off: it says goodbye first, and waves before it starts talking again.
        private const int Settled = 0;
        private const int Arriving = 1;
        private const int Leaving = 2;
        private int _transition = Settled;
        /// <summary>Whether the assistant was wanted on screen last frame.</summary>
        private bool _wasWanted;
        private bool _wantedKnown;
        /// <summary>Set by the bin on an added assistant: go once the goodbye is done.</summary>
        private bool _removeWhenGone;

        /// <summary>The scene this assistant last caught up with; see Update.</summary>
        private string _knownScene;

        // Tip scheduling. All times are unscaled: the game pauses time, we should not.
        private float _bubbleHideAt;
        private float _nextAutoTipAt;
        private float _lastTipAt = -999f;
        private bool _hasGreeted;

        private string _queuedPool;
        private float _queuedAt;

        /// <summary>The pinned message currently on screen, or null when not pinned.</summary>
        private string _pinnedText;

        /// <summary>What the assistant is currently interested in talking about.</summary>
        private readonly TipTopics _topics = new TipTopics();
        private readonly LevelWatch _watch = new LevelWatch();

        private readonly Dictionary<string, float> _eventCooldown =
            new Dictionary<string, float>();

        private int _blocksPlaced;
        private bool _eventsHooked;

        private static float Now
        {
            get { return Time.unscaledTime; }
        }

        // -- lifecycle ---------------------------------------------------------------

        /// <summary>
        /// Puts an assistant on a host object. The settings have to be handed over
        /// before Awake runs -- AddComponent runs it there and then -- which is why
        /// this exists rather than a plain AddComponent at the call site.
        /// </summary>
        public static Assistant CreateOn(GameObject host, AssistantSettings settings)
        {
            _pending = settings;
            Assistant assistant = host.AddComponent<Assistant>();
            _pending = null;
            return assistant;
        }

        private static AssistantSettings _pending;

        /// <summary>Its settings, and so its id. Never null once Awake has run.</summary>
        public AssistantSettings Settings
        {
            get { return _settings; }
        }

        /// <summary>
        /// The one that has always been there. It cannot be removed -- switched off,
        /// but not deleted -- so there is always something for Ctrl+J to bring back.
        /// </summary>
        public bool IsPrimary
        {
            get { return _settings == null || _settings.Id == 0; }
        }

        public bool IsEnabled
        {
            get { return _settings != null && _settings.Enabled; }
        }

        private void Awake()
        {
            _settings = _pending != null ? _pending : AssistantSettings.Load(0);
            if (IsPrimary)
            {
                Instance = this;
            }
            _tips = TipLibrary.Load();

            // Pick up Besiege's font, button animation and click sound before any
            // UI is built, so the assistant matches the game's own menus.
            BesiegeSkin.Resolve(gameObject);

            // Separate from the UI click source so character voice and button
            // clicks can be mixed independently.
            _voice = gameObject.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
            _voice.loop = false;
            _voice.spatialBlend = 0f;

            // One canvas each, a step apart so that the newest assistant is the one
            // in front when two of them are made to overlap.
            UIBuilder.CreateCanvas(gameObject, UIBuilder.AssistantOrder(_settings.Id));
            _view = new AssistantView(gameObject, _settings);
            _view.RemoveHint = IsPrimary
                ? "Remove assistant\n(Ctrl+J to bring back)"
                : "Remove this assistant\n(for good)";
            _view.AddFullHint = "That's as many assistants\nas this mod will run (" +
                                Assistants.Limit + ")";
            _view.AddManyHint = "That's " + Assistants.Comfortable + " assistants already.\n" +
                                "Add more, and stop asking?";
            HookViewCallbacks();

            LoadCharacter(_settings.Character);
            HookGameEvents();

            GameContext.Refresh();
            _nextAutoTipAt = Now + GreetDelay;

            Log.Info("Assistant ready (" + GameContext.Describe(GameContext.Current) + ")");
        }

        private void OnDestroy()
        {
            UnhookGameEvents();
            if (_view != null)
            {
                _view.Destroy();
            }
            Assistants.Unregister(this);
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Wipes this assistant's saved settings, so it does not come back. Called
        /// on the way out; anything left dirty is deliberately not written.
        /// </summary>
        public void DeleteSettings()
        {
            if (_settings != null)
            {
                _settings.Delete();
            }
        }

        /// <summary>
        /// Sees this assistant out: it waves goodbye, and is gone for good once it
        /// has. Does nothing to the original, which is switched off instead.
        /// </summary>
        public void RemoveMe()
        {
            if (IsPrimary)
            {
                return;
            }
            _removeWhenGone = true;
            SetEnabled(false);
        }

        /// <summary>
        /// Rolls this assistant's settings: a different character, a different size,
        /// a different voice, a different way of animating.
        ///
        /// Not everything is rolled. The message the player typed themselves is left
        /// alone -- that is theirs, not chance's.
        /// </summary>
        public void Randomize()
        {
            List<string> installed = CharacterPack.ListInstalled();
            if (installed.Count > 0)
            {
                _settings.Character = installed[UnityEngine.Random.Range(0, installed.Count)];
            }

            // Bands rather than the settings' hard limits: the limits reach sizes
            // that fill the screen and intervals measured in hours, and a roll that
            // can land there is a roll that mostly ruins the assistant.
            _settings.Scale = UnityEngine.Random.Range(0.55f, 1.8f);
            _settings.BubbleScale = UnityEngine.Random.Range(0.7f, 1.6f);
            _settings.SoundVolume = UnityEngine.Random.Range(0f, 1f);
            _settings.TipInterval = UnityEngine.Random.Range(20f, 240f);
            _settings.AutoTips = UnityEngine.Random.value < 0.85f;
            _settings.Animation = "";
            _settings.AnimationFrame = 0;
            _settings.MarkDirty();

            // The new pack first: an animation is picked from the character that is
            // actually going to play it.
            LoadCharacter(_settings.Character);

            if (_pack != null && UnityEngine.Random.value < 0.25f)
            {
                List<string> names = _pack.AnimationNames;
                if (names.Count > 0)
                {
                    // Frame zero: held on repeat, never frozen. A single frame from a
                    // random animation is usually a character mid-blink.
                    _settings.Animation = names[UnityEngine.Random.Range(0, names.Count)];
                }
            }

            _view.ApplyScale();
            _view.ApplyAnchor();
            _view.RefreshPanel();
        }

        /// <summary>
        /// The "+" in this assistant's own window: another one beside it, with its
        /// settings. Every assistant can do this, added ones included -- an added
        /// assistant is an ordinary assistant with a number, and nothing about
        /// adding asks which it is.
        ///
        /// What it will not do quietly is the part worth handling, and chaining adds
        /// is exactly how a player gets there -- so it is reached from a window
        /// belonging to an added assistant more often than not. A line in a console
        /// nobody has open reads as a dead button, so the "+" answers over itself:
        /// a question once there are plenty, and a flat refusal at the ceiling.
        /// </summary>
        private void AddAnother()
        {
            // Only while there is any point asking: at the ceiling the answer
            // changes nothing, and being asked to agree to something that is then
            // refused anyway is worse than being refused outright.
            if (!Assistants.IsFull && Assistants.MustAskBeforeAdding())
            {
                _view.AskToAddAnyway(Now);
                return;
            }
            Add();
        }

        /// <summary>
        /// The tick in that question: yes, and stop asking. Recorded before the add
        /// so that the answer stands even if this particular add fails, and so that
        /// every other assistant's "+" is already through asking by the time the
        /// player gets to it.
        /// </summary>
        private void AddAnyway()
        {
            AssistantSettings.AcceptCrowd();
            _view.DismissAddPopup();
            Add();
        }

        /// <summary>
        /// The add itself, and the one place that decides what a refusal meant.
        ///
        /// The ceiling is re-checked here rather than trusted from the caller: with
        /// two windows open, the other one can fill the last place between the
        /// question being asked and the tick being clicked.
        /// </summary>
        private void Add()
        {
            if (Assistants.Add(_settings) != null)
            {
                return;
            }
            if (Assistants.IsFull)
            {
                _view.WarnCannotAdd(Now);
                return;
            }
            // Anything else is a fault rather than a limit, and the console is the
            // right place for it: it needs the detail the warning has no room for.
            Log.Console("Could not add another assistant.");
        }

        /// <summary>
        /// Puts this assistant back the way it starts out: its corner, its
        /// character, its size, its voice, its tips, and no message of its own.
        ///
        /// The opposite number to <see cref="Randomize"/>, and it goes about it the
        /// same way -- settings first, then the character they name, then the view,
        /// because the panel has to be refreshed against what actually loaded.
        /// </summary>
        public void Reset()
        {
            _settings.ResetToDefaults();
            LoadCharacter(_settings.Character);
            _view.ApplyScale();
            _view.ApplyAnchor();
            _view.RefreshPanel();
        }

        /// <summary>Puts the character where its settings say, after a move.</summary>
        public void ApplyAnchor()
        {
            if (_view != null)
            {
                _view.ApplyAnchor();
            }
        }

        /// <summary>Switches it on or off, the way the hotkey and the bin do.</summary>
        public void SetEnabled(bool enabled)
        {
            if (_settings == null || _settings.Enabled == enabled)
            {
                return;
            }
            _settings.Enabled = enabled;
            _settings.MarkDirty();
            if (!enabled && _view != null)
            {
                _view.SetPanelVisible(false);
            }
        }

        private void HookViewCallbacks()
        {
            _view.CharacterClicked = delegate { NextTip(); };
            _view.CharacterRightClicked = delegate { _view.TogglePanel(); };
            _view.CharacterDraggedTo = delegate(Vector2 anchor)
            {
                _settings.AnchorX = Mathf.Clamp(anchor.x, 0.05f, 0.95f);
                _settings.AnchorY = Mathf.Clamp(anchor.y, 0.08f, 0.92f);
                _view.ApplyAnchor();
            };
            _view.DragFinished = delegate { _settings.MarkDirty(); };

            _view.NextTipClicked = delegate { NextTip(); };
            _view.DismissClicked = delegate { DismissBubble(); };
            _view.OptionsClicked = delegate { _view.TogglePanel(); };

            _view.CharacterChosen = delegate(string folder)
            {
                _settings.Character = folder;
                _settings.MarkDirty();
                LoadCharacter(folder);
            };
            _view.ReloadClicked = delegate { Reload(); };
            _view.ResetClicked = delegate { Reset(); };
            _view.AddClicked = delegate { AddAnother(); };
            _view.AddAnywayClicked = delegate { AddAnyway(); };
            _view.RemoveOthersClicked = delegate { Assistants.RemoveAdded(); };
            _view.RandomizeClicked = delegate { Assistants.RandomizeAll(); };

            // The bin means two different things, because the two cases are not the
            // same thing. Switching the original off leaves it recoverable with
            // Ctrl+J -- there has to be a way back to an assistant. An added one has
            // no such duty: the bin is how you undo having added it, and if it only
            // hid, the settings file would sit there and it would be back next
            // launch. It still says goodbye on the way out.
            _view.HideClicked = delegate
            {
                _view.SetPanelVisible(false);
                if (IsPrimary)
                {
                    SetEnabled(false);
                    Log.Console("Assistant turned off. Press Ctrl+J to bring it back.");
                    return;
                }
                RemoveMe();
            };
        }

        // -- character / content loading ---------------------------------------------

        private void LoadCharacter(string folder)
        {
            CharacterPack pack = CharacterPack.Load(folder);

            // Fall back to any installed pack rather than showing nothing at all,
            // trying the bundled one first. The default character is Clippy, who is
            // not shipped with the mod, so this is the ordinary path on an install
            // where nobody has run the fetch script -- and landing on the mod's own
            // character is a better answer there than the first folder in the list.
            if (pack == null)
            {
                List<string> installed = CharacterPack.ListInstalled();
                installed.Remove(CharacterPack.BundledFolder);
                installed.Insert(0, CharacterPack.BundledFolder);
                for (int i = 0; i < installed.Count && pack == null; i++)
                {
                    if (installed[i] != folder)
                    {
                        pack = CharacterPack.Load(installed[i]);
                        if (pack != null)
                        {
                            Log.Warn("Character '" + folder + "' unavailable; using '" +
                                     installed[i] + "' instead.");
                            _settings.Character = installed[i];
                            _settings.MarkDirty();
                        }
                    }
                }
            }

            if (pack == null)
            {
                Log.Error("No usable character pack found in " + CharacterPack.CharactersDir + "/");
                // Keep whatever is already on screen rather than dropping to null.
                // A null pack hides the assistant, and hiding the assistant closes
                // the options panel -- which is the one thing the player needs in
                // order to pick a character that does load.
                return;
            }

            _pack = pack;

            // A pinned animation belongs to the character it was picked from.
            // Clippy's animations are not Bonzi's, so a name the new pack does not
            // have goes back to automatic rather than sitting there doing nothing.
            _pinnedClip = null;
            if (_settings.HasPinnedAnimation &&
                _pack.GetByName(_settings.Animation.Trim()) == null)
            {
                _settings.Animation = "";
                _settings.AnimationFrame = 0;
                _settings.MarkDirty();
            }

            _view.Build(_pack);
            _view.SetInstalledCharacters(CharacterPack.ListInstalled());
            SetMood(Mood.Idle, false);
        }

        /// <summary>Re-reads tips and the current character pack from disk.</summary>
        public void Reload()
        {
            _tips = TipLibrary.Load();
            // Off disk, not out of the cache -- re-reading it is the whole point.
            // Other assistants keep the pack they are holding until they reload too.
            CharacterPack.ClearCache();
            LoadCharacter(_settings.Character);
            _view.SetPanelVisible(false);
            Log.Console("Reloaded character pack and tips.");
        }

        // -- game events -------------------------------------------------------------

        private void HookGameEvents()
        {
            if (_eventsHooked)
            {
                return;
            }

            try
            {
                Modding.Events.OnSimulationToggle += HandleSimulationToggle;
                Modding.Events.OnMachineDestroyed += HandleMachineDestroyed;
                Modding.Events.OnBlockPlaced += HandleBlockPlaced;
                Modding.Events.OnMachineLoaded += HandleMachineLoaded;
                Modding.Events.OnMachineSave += HandleMachineSave;
                Modding.Events.OnSceneWithModsLoaded += HandleSceneLoaded;
                Modding.Events.OnPlayerJoin += HandlePlayerJoin;
                Modding.Events.OnPlayerLeave += HandlePlayerLeave;
                _eventsHooked = true;
            }
            catch (Exception e)
            {
                Log.Warn("Could not subscribe to all game events: " + e.Message);
            }
        }

        private void UnhookGameEvents()
        {
            if (!_eventsHooked)
            {
                return;
            }

            try
            {
                Modding.Events.OnSimulationToggle -= HandleSimulationToggle;
                Modding.Events.OnMachineDestroyed -= HandleMachineDestroyed;
                Modding.Events.OnBlockPlaced -= HandleBlockPlaced;
                Modding.Events.OnMachineLoaded -= HandleMachineLoaded;
                Modding.Events.OnMachineSave -= HandleMachineSave;
                Modding.Events.OnSceneWithModsLoaded -= HandleSceneLoaded;
                Modding.Events.OnPlayerJoin -= HandlePlayerJoin;
                Modding.Events.OnPlayerLeave -= HandlePlayerLeave;
            }
            catch (Exception)
            {
                // Nothing useful to do if the game is already tearing down.
            }
            _eventsHooked = false;
        }

        private void HandleSimulationToggle(bool simulating)
        {
            GameContext.Simulating = simulating;
            _watch.Reset();
            QueueEventTip(simulating ? "simulation.start" : "simulation.stop");
        }

        private void HandleMachineDestroyed()
        {
            _topics.Note("destruction", 2f);
            _topics.Note("machine", 1f);
            QueueEventTip("machine.destroyed");
        }

        /// <summary>Raises interest in the kind of block this is.</summary>
        private void NoteBlock(Modding.Blocks.Block block, float weight)
        {
            try
            {
                if (block != null && block.Prefab != null &&
                    !string.IsNullOrEmpty(block.Prefab.Name))
                {
                    _topics.Note("block:" + block.Prefab.Name, weight);
                }
            }
            catch (Exception)
            {
                // Prefab info is not always reachable; a missing topic is harmless.
            }
        }

        private void HandleBlockPlaced(Modding.Blocks.Block block)
        {
            if (GameContext.Simulating)
            {
                return;
            }

            // Whatever the player just reached for is what they are thinking about,
            // so a tip about that block becomes likelier for the next minute or so.
            NoteBlock(block, 1f);

            _blocksPlaced++;
            if (_blocksPlaced == 1)
            {
                QueueEventTip("block.first");
            }
            else if (_blocksPlaced % 75 == 0)
            {
                QueueEventTip("block.milestone");
            }
        }

        private void HandleMachineLoaded(Modding.Blocks.PlayerMachineInfo machine)
        {
            _blocksPlaced = 0;
            QueueEventTip("machine.loaded");
        }

        private void HandleMachineSave(Modding.Blocks.PlayerMachineInfo machine)
        {
            QueueEventTip("machine.saved");
        }

        private void HandleSceneLoaded()
        {
            _blocksPlaced = 0;
            QueueEventTip("level.enter");
        }

        private void HandlePlayerJoin(Modding.Common.Player player)
        {
            QueueEventTip("player.join");
        }

        private void HandlePlayerLeave(Modding.Common.Player player)
        {
            QueueEventTip("player.leave");
        }

        // -- tip flow ----------------------------------------------------------------

        /// <summary>
        /// Schedules an event-driven tip. Delayed slightly so it lands after the
        /// thing it is commenting on, and rate limited so repeated events (a machine
        /// exploding over and over) do not turn into nagging.
        /// </summary>
        private void QueueEventTip(string pool)
        {
            if (pool == null || !_tips.HasPool(pool) || _settings.HasCustomText)
            {
                return;
            }

            float until;
            if (_eventCooldown.TryGetValue(pool, out until) && Now < until)
            {
                return;
            }
            _eventCooldown[pool] = Now + EventCooldown;

            _queuedPool = pool;
            _queuedAt = Now + EventTipDelay;
        }

        /// <summary>Shows the next tip for wherever the player currently is.</summary>
        public void NextTip()
        {
            if (_settings.HasCustomText)
            {
                // The player has pinned their own message; asking for a tip
                // re-asserts it rather than talking over it.
                ShowCustomText();
                return;
            }
            ShowFromPool(PoolForNextTip());
        }

        /// <summary>
        /// How often a tip is about where the player is rather than what they are
        /// doing.
        ///
        /// A minority on purpose. Remarks on the weather are what makes the
        /// assistant feel like it is somewhere rather than floating over a menu,
        /// and they stop being that the moment they crowd out the tips that are
        /// actually useful. Rolled per tip, so it stays unpredictable.
        /// </summary>
        private const float IslandTipChance = 0.25f;

        /// <summary>
        /// Which pool the next tip comes from: usually the one for what the player
        /// is doing, occasionally the one for the island they are on.
        ///
        /// Falls straight through when there is no island pool -- the title screen,
        /// a sandbox, a custom level -- or when the player has deleted it from
        /// Tips/islands.txt, which is a supported way of turning this off.
        /// </summary>
        private string PoolForNextTip()
        {
            string here = GameContext.PoolFor(GameContext.Current);
            string island = GameContext.PoolForIsland(GameContext.CurrentIsland);
            if (island != null && _tips.HasPool(island) &&
                UnityEngine.Random.value < IslandTipChance)
            {
                return island;
            }
            return here;
        }

        /// <summary>
        /// Holds up the player's own message and keeps it up.
        ///
        /// Re-showing costs a text relayout, so it only happens when the message
        /// changed or the bubble is not currently up -- this is called every frame.
        /// </summary>
        private void ShowCustomText()
        {
            string text = _settings.CustomTextForDisplay;
            if (_pinnedText != text || !_view.BubbleVisible)
            {
                _view.ShowText(text);
                _pinnedText = text;
                _lastTipAt = Now;
                SetMood(Mood.Talk, false);
            }
            // Never expires.
            _bubbleHideAt = float.MaxValue;
        }

        /// <summary>
        /// Hands the assistant back to its normal behaviour once the player clears
        /// their message.
        /// </summary>
        private void ReleaseCustomText()
        {
            _pinnedText = null;
            _view.SetBubbleVisible(false);
            SetMood(Mood.Idle, false);
            _bubbleHideAt = 0f;
            _nextAutoTipAt = Now + EventTipDelay;
        }

        private void ShowFromPool(string pool)
        {
            Tip tip = _tips.Next(pool, _topics);
            if (tip == null && pool != GameContext.PoolFor(GameContext.Current))
            {
                tip = _tips.Next(GameContext.PoolFor(GameContext.Current), _topics);
            }
            if (tip != null)
            {
                Show(tip);
            }
        }

        public void Show(Tip tip)
        {
            if (tip == null || _pack == null)
            {
                return;
            }

            _view.ShowText(tip.Text);
            _bubbleHideAt = Now + DisplayDuration(tip.Text);
            _lastTipAt = Now;
            _nextAutoTipAt = Now + _settings.TipInterval;

            // The very first thing the assistant says gets the full entrance.
            SetMood(_hasGreeted ? tip.Emotion : Mood.Greet, true);
            _hasGreeted = true;
        }

        public void DismissBubble()
        {
            if (_settings.HasCustomText)
            {
                // "Got it" cannot dismiss the player's own message -- the whole
                // point of pinning one is that it stays put.
                ShowCustomText();
                return;
            }

            _view.SetBubbleVisible(false);
            _nextAutoTipAt = Now + _settings.TipInterval;
            if (!_moodIsOneShot)
            {
                SetMood(Mood.Idle, false);
            }
        }

        private static float DisplayDuration(string text)
        {
            return Mathf.Clamp(4.5f + text.Length * 0.05f, 7f, 22f);
        }

        // -- animation ---------------------------------------------------------------

        /// <summary>
        /// Starts a mood. A one-shot plays through and then settles back to the
        /// resting mood; a looping mood keeps going until something replaces it.
        /// </summary>
        private void SetMood(int mood, bool oneShot)
        {
            _mood = mood;
            _moodIsOneShot = oneShot;

            AnimationClip clip = _pack != null ? _pack.Get(mood) : null;
            if (clip == null)
            {
                return;
            }
            _lastDrawnFrame = null;
            _animator.Play(clip);
        }

        private int BaseMood
        {
            get { return _view.BubbleVisible ? Mood.Talk : Mood.Idle; }
        }

        /// <summary>
        /// Plays the clip a frame asks for, the way clippy.js does: the sound is
        /// tied to the frame, so it fires as that frame comes up.
        /// </summary>
        private void PlayFrameSound(AnimationFrame frame)
        {
            // Not Clamp01: volume can be typed above 100% in the options panel, and
            // PlayOneShot's scale genuinely amplifies past 1.
            float volume = Mathf.Clamp(_settings.SoundVolume,
                                       AssistantSettings.MinVolume,
                                       AssistantSettings.MaxVolume);

            // Silence is the volume being zero. There is no separate switch, because
            // a switch and a slider that both mean "no sound" can disagree, and then
            // turning the volume up does nothing for reasons the player cannot see.
            if (volume <= 0f || frame.Sound == null || _voice == null || _pack == null)
            {
                return;
            }

            AudioClip clip = _pack.GetSound(frame.Sound);
            if (clip != null)
            {
                _voice.PlayOneShot(clip, volume);
            }
        }

        /// <summary>
        /// Drives the animation the player picked in the options panel, in place of
        /// the mood machine. Returns false when nothing is pinned, or when the pack
        /// has no animation by that name -- a pinned name outlives a change of
        /// character, and Clippy's animations are not Bonzi's.
        ///
        /// Everything else carries on as normal: tips still arrive, the bubble still
        /// opens. Only which pictures are drawn is taken over.
        /// </summary>
        private bool UpdatePinnedAnimation()
        {
            AnimationClip clip = _settings.HasPinnedAnimation && _pack != null
                ? _pack.GetByName(_settings.Animation.Trim())
                : null;
            if (clip == null)
            {
                // Coming back to automatic: the mood on screen is whatever was
                // frozen, so restart the one that actually applies now.
                if (_pinnedClip != null)
                {
                    _pinnedClip = null;
                    SetMood(BaseMood, false);
                }
                return false;
            }

            // Against the animator's clip, not the remembered one: a tip arriving
            // still calls SetMood, which starts the mood's animation underneath us.
            // Taking the animator back every time keeps what is stepping and what is
            // being drawn the same clip.
            _pinnedClip = clip;
            if (_animator.Clip != clip)
            {
                _lastDrawnFrame = null;
                _animator.Play(clip);
            }

            // A frame chosen by hand is held still. The animator is left alone
            // rather than stepped and ignored, so that going back to repeat picks up
            // from a sensible place instead of wherever it wandered to unseen.
            int frame = _settings.AnimationFrame;
            if (frame > 0)
            {
                AnimationFrame held = clip.Frames[Mathf.Min(frame, clip.FrameCount) - 1];
                if (held != _lastDrawnFrame)
                {
                    _lastDrawnFrame = held;
                    _view.SetFrame(clip, held);
                }
                return true;
            }

            _animator.Update(Time.unscaledDeltaTime);

            AnimationFrame current = _animator.Current;
            if (current != null && current != _lastDrawnFrame)
            {
                _lastDrawnFrame = current;
                _view.SetFrame(clip, current);
                PlayFrameSound(current);
            }

            // On repeat. An agent animation that waits on its last frame is asked to
            // exit so it plays its designed way out, then starts again.
            if (_animator.Waiting)
            {
                _animator.RequestExit();
            }
            else if (_animator.Finished)
            {
                _animator.Play(clip);
            }
            return true;
        }

        private void UpdateAnimation()
        {
            // A pinned animation holds the assistant still on one clip, which is not
            // something to do to it half way through arriving or leaving. The pin is
            // picked up again by the next frame after the transition ends.
            if (_transition == Settled && UpdatePinnedAnimation())
            {
                return;
            }

            if (_animator.Clip == null)
            {
                SetMood(_mood, _moodIsOneShot);
                if (_animator.Clip == null)
                {
                    return;
                }
            }

            _animator.Update(Time.unscaledDeltaTime);

            AnimationFrame frame = _animator.Current;
            if (frame != null && frame != _lastDrawnFrame)
            {
                _lastDrawnFrame = frame;
                _view.SetFrame(_animator.Clip, frame);
                PlayFrameSound(frame);
            }

            // An animation that holds on its last frame waiting to be exited is how
            // clippy.js agents idle. Ask it to exit once the mood no longer applies,
            // so it plays its designed way out instead of cutting.
            if (_animator.Waiting)
            {
                int resting = BaseMood;
                // Always exit during a transition, whatever is playing. Something
                // else replacing the mood mid-goodbye would otherwise leave a
                // looping clip waiting to be exited by a condition that never comes,
                // and an assistant that was told to leave and then just stood there.
                if (_transition != Settled || _moodIsOneShot || _mood != resting)
                {
                    _animator.RequestExit();
                }
                return;
            }

            if (_animator.Finished)
            {
                // The goodbye or the greeting has played out. Leaving hands over to
                // Update, which stops drawing the assistant the moment this clears.
                if (_transition != Settled)
                {
                    _transition = Settled;
                    SetMood(BaseMood, false);
                    return;
                }

                int next = BaseMood;
                if (_moodIsOneShot || next != _mood)
                {
                    SetMood(next, false);
                }
                else
                {
                    // Resting mood that ran out of frames: pick a fresh take on it,
                    // which lets a pack with several idle animations vary them.
                    SetMood(_mood, false);
                }
            }
        }

        // -- per-frame ---------------------------------------------------------------

        private void Update()
        {
            if (_view == null)
            {
                return;
            }

            _fallbackEventSystem = UIBuilder.EnsureEventSystem(_fallbackEventSystem);

            // One assistant asks the question for all of them -- GameContext reports
            // a change only to the first caller after it happens, so several of them
            // asking would mean all but one never hearing about it. Each then decides
            // for itself whether it has caught up, which is also what makes an
            // assistant created mid-level start out already up to date.
            //
            // Starting the simulation is not a change of place, so the assistant
            // carries on across it untouched.
            if (IsPrimary)
            {
                GameContext.Refresh();
            }
            if (_knownScene != GameContext.SceneName)
            {
                _knownScene = GameContext.SceneName;
                OnSceneChanged();
            }

            // Interest fades, so a block placed a minute ago stops steering what
            // gets said. Runs whether or not the assistant is on screen, so it does
            // not come back from a hidden stretch still fixated on old news.
            _topics.Decay(Time.unscaledDeltaTime);
            _watch.Poll(Now, GameContext.Simulating, GameContext.SceneName, _topics, QueueEventTip);

            if (IsPrimary)
            {
                HandleHotkeys();
            }

            bool wanted = _settings.Enabled && _pack != null &&
                          GameContext.VisibleIn(GameContext.Current);
            UpdateTransition(wanted);

            // An added assistant that has been binned leaves once it has finished
            // waving. Nothing below this line will run again for it.
            if (_removeWhenGone && !wanted && _transition == Settled)
            {
                Assistants.Remove(this);
                return;
            }

            // Still drawn while it is leaving: that is the whole point of a goodbye.
            _view.SetVisible(wanted || _transition == Leaving);

            // Cheap, and it early-outs unless the answer changed: the count moves
            // when any assistant is added or removed, including by another
            // assistant's window, and this one's top bar has to keep up.
            _view.SetHasOthers(Assistants.Count > 1);

            // Anything in the window that is on a clock rather than on an event --
            // at present only the "+" taking its refusal back down.
            _view.Tick(Now);

            if (wanted || _transition == Leaving)
            {
                UpdateAnimation();
            }

            // Nothing is said while it is coming or going. Arriving is the case that
            // matters: a tip that opened during the wave would be talking before the
            // assistant had finished arriving.
            if (wanted && _transition == Settled)
            {
                UpdateTipSchedule();
            }

            _settings.SaveIfDirty();
        }

        /// <summary>
        /// Starts the goodbye or the greeting when the assistant is switched off or
        /// on, and lets a transition already running finish.
        ///
        /// Only the switch does this -- the trash button, Ctrl+J. Being hidden
        /// because of where the player is (the menus, the builder) stays instant:
        /// those change with the scene, and a goodbye played into a scene load is a
        /// goodbye nobody sees.
        /// </summary>
        private void UpdateTransition(bool wanted)
        {
            // However the assistant starts is how it starts: an assistant switched
            // off when the game was last played should not wave goodbye on load.
            if (!_wantedKnown)
            {
                _wantedKnown = true;
                _wasWanted = wanted;
            }

            if (wanted != _wasWanted)
            {
                _wasWanted = wanted;
                // Only where there is something to see it. Ctrl+J during a loading
                // screen has nothing to animate, and should not queue up a wave for
                // whenever the next scene finishes arriving either.
                bool onScreen = _pack != null &&
                                GameContext.VisibleIn(GameContext.Current);
                if (onScreen)
                {
                    Begin(wanted ? Arriving : Leaving);
                    return;
                }
                _transition = Settled;
            }

            if (_transition == Settled)
            {
                return;
            }

            // The animation itself is driven by UpdateAnimation, which reports back
            // by clearing the transition when the clip runs out.
            if (_pack == null)
            {
                _transition = Settled;
            }
        }

        /// <summary>
        /// Puts the assistant into its arrival or departure animation. Falls straight
        /// through for a pack with no animation for it, rather than standing there
        /// idling for a second on the way out.
        /// </summary>
        private void Begin(int transition)
        {
            int mood = transition == Leaving ? Mood.Leave : Mood.Greet;
            if (_pack == null || !_pack.Has(mood))
            {
                _transition = Settled;
                if (transition == Leaving)
                {
                    _view.SetBubbleVisible(false);
                }
                return;
            }

            // The bubble goes first either way: on the way out because a goodbye
            // delivered around a speech bubble is not a goodbye, and on the way in
            // because whatever it was saying belongs to before it left.
            _view.SetBubbleVisible(false);
            _pinnedText = null;
            _bubbleHideAt = 0f;
            _queuedPool = null;

            _transition = transition;
            SetMood(mood, true);

            // An arrival is a greeting, so the first thing said afterwards should be
            // said normally rather than greeting all over again.
            _hasGreeted = true;

            // Nothing until it has arrived and had a moment to settle.
            _nextAutoTipAt = Now + GreetDelay;
        }

        /// <summary>
        /// The player has gone somewhere else: drop whatever was being said, put the
        /// options panel away, and give the new place a moment before speaking up.
        /// Deliberately not called for a simulation toggle -- see GameContext.Refresh.
        /// </summary>
        private void OnSceneChanged()
        {
            _view.SetBubbleVisible(false);
            _view.SetPanelVisible(false);
            // A goodbye interrupted by a level loading is a goodbye nobody is going
            // to see the end of. Dropped here rather than left running, so the mood
            // set below cannot strand the transition it was in the middle of.
            _transition = Settled;
            SetMood(Mood.Idle, false);

            // Settle before saying anything about the new place.
            _nextAutoTipAt = Now + GreetDelay + 3f;
            _queuedPool = null;
        }

        private void UpdateTipSchedule()
        {
            // A pinned message replaces the whole tip schedule: nothing is queued,
            // nothing expires, nothing talks over it.
            if (_settings.HasCustomText)
            {
                ShowCustomText();
                return;
            }
            if (_pinnedText != null)
            {
                ReleaseCustomText();
                return;
            }

            // An event tip that has waited out its delay wins over the idle timer.
            if (_queuedPool != null && Now >= _queuedAt)
            {
                string pool = _queuedPool;
                _queuedPool = null;
                if (Now - _lastTipAt >= MinGapBetweenTips || !_view.BubbleVisible)
                {
                    ShowFromPool(pool);
                    return;
                }
            }

            if (_view.BubbleVisible)
            {
                if (Now >= _bubbleHideAt)
                {
                    DismissBubble();
                }
                return;
            }

            if (_settings.AutoTips && Now >= _nextAutoTipAt)
            {
                NextTip();
            }
        }

        /// <summary>
        /// The hotkeys are the game's, not one assistant's, so the primary reads them
        /// once on everybody's behalf and acts on the whole lot. Several assistants
        /// each reading the same key would each act on themselves, which for the
        /// toggle means inverting whatever pattern of on and off happened to exist.
        /// </summary>
        private void HandleHotkeys()
        {
            if (ModKeyBindings.TogglePressed())
            {
                bool enable = !Assistants.AnyEnabled();
                Assistants.SetAllEnabled(enable);
                Log.Console("Assistant" + (Assistants.Count == 1 ? " " : "s ") +
                            (enable ? "enabled." : "disabled."));
            }

            if (ModKeyBindings.NextTipPressed())
            {
                Assistants.AskAllForTip();
            }
        }
    }

    /// <summary>
    /// Wrapper around the mod loader's rebindable keys. Keys are declared in Mod.xml
    /// and can be remapped by the player in Besiege's own controls screen.
    /// </summary>
    public static class ModKeyBindings
    {
        private static Modding.ModKey _toggle;
        private static Modding.ModKey _nextTip;
        private static bool _resolved;

        private static void Resolve()
        {
            if (_resolved)
            {
                return;
            }
            _resolved = true;
            try
            {
                _toggle = Modding.ModKeys.GetKey("toggle-assistant");
                _nextTip = Modding.ModKeys.GetKey("assistant-next-tip");
            }
            catch (Exception e)
            {
                Log.Warn("Key bindings unavailable: " + e.Message);
            }
        }

        public static bool TogglePressed()
        {
            Resolve();
            return _toggle != null && _toggle.IsPressed;
        }

        public static bool NextTipPressed()
        {
            Resolve();
            return _nextTip != null && _nextTip.IsPressed;
        }
    }
}
