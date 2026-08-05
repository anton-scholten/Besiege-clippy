using System;
using UnityEngine;

namespace ClippyAssistant
{
    /// <summary>One frame: what to draw on each overlay layer, and for how long.</summary>
    public class AnimationFrame
    {
        /// <summary>UV rect per overlay layer. Layers beyond this length are hidden.</summary>
        public Rect[] Overlays = new Rect[0];

        /// <summary>Seconds to hold this frame.</summary>
        public float Duration = 0.1f;

        /// <summary>Frame to jump to when the animation is asked to finish; -1 for none.</summary>
        public int ExitBranch = -1;

        /// <summary>Weighted jump targets, evaluated in order. Null when the frame just advances.</summary>
        public int[] BranchFrames;
        public int[] BranchWeights;

        /// <summary>Sound key from the agent data. Parsed but not played.</summary>
        public string Sound;

        public bool HasBranches
        {
            get { return BranchFrames != null && BranchFrames.Length > 0; }
        }
    }

    /// <summary>
    /// A named animation: a sprite sheet plus its frames.
    ///
    /// This model is shared by both pack formats. Simple grid packs produce frames
    /// with a uniform duration that advance linearly; clippy.js agents produce
    /// frames with individual durations and branching.
    /// </summary>
    public class AnimationClip
    {
        public string Name;
        public Texture2D Sheet;
        public AnimationFrame[] Frames = new AnimationFrame[0];

        /// <summary>Restart from frame 0 on reaching the end (grid packs).</summary>
        public bool Loop;

        /// <summary>
        /// clippy.js "useExitBranching": on reaching the last frame the animation
        /// holds rather than ending, until something asks it to exit -- which then
        /// routes through the frames' exit branches to finish gracefully.
        /// </summary>
        public bool UseExitBranching;

        public int FrameCount
        {
            get { return Frames.Length; }
        }
    }

    /// <summary>
    /// Plays an <see cref="AnimationClip"/>.
    ///
    /// The stepping rules follow clippy.js's animator so that agents authored for
    /// it behave the way they were designed to:
    ///
    ///  - each frame is held for its own duration;
    ///  - if the animation is exiting and the current frame declares an exit
    ///    branch, jump there;
    ///  - otherwise, if the frame has weighted branches, roll 0-100 and take the
    ///    first branch whose weight covers the roll, subtracting as we go;
    ///  - otherwise advance by one frame;
    ///  - the resulting index is clamped to the last frame;
    ///  - on reaching the last frame, an animation with UseExitBranching waits
    ///    there instead of finishing, so idle loops can be broken off cleanly.
    ///
    /// The weighted branching is what makes the classic agents wander between
    /// several idle behaviours instead of looping one clip.
    /// </summary>
    public class Animator
    {
        private static readonly System.Random Random = new System.Random();

        private AnimationClip _clip;
        private int _index = -1;
        private float _timer;
        private bool _exiting;
        private bool _finished;
        private bool _waiting;

        public AnimationClip Clip
        {
            get { return _clip; }
        }

        /// <summary>True once a non-looping animation has run to its end.</summary>
        public bool Finished
        {
            get { return _finished; }
        }

        /// <summary>True when holding on the last frame, waiting to be exited.</summary>
        public bool Waiting
        {
            get { return _waiting; }
        }

        public AnimationFrame Current
        {
            get
            {
                if (_clip == null || _index < 0 || _index >= _clip.FrameCount)
                {
                    return null;
                }
                return _clip.Frames[_index];
            }
        }

        public void Play(AnimationClip clip)
        {
            _clip = clip;
            _index = -1;
            _timer = 0f;
            _exiting = false;
            _finished = false;
            _waiting = false;
            Step();
        }

        /// <summary>
        /// Asks the animation to finish. With exit branching this plays the
        /// designed way out; otherwise it just ends at the last frame.
        /// </summary>
        public void RequestExit()
        {
            if (_clip == null)
            {
                return;
            }
            _exiting = true;
            if (_waiting)
            {
                // Held on the last frame: move immediately onto the exit path.
                _waiting = false;
                _timer = 0f;
                Step();
            }
        }

        public void Update(float deltaTime)
        {
            if (_clip == null || _finished || _waiting)
            {
                return;
            }

            AnimationFrame frame = Current;
            float duration = frame != null ? frame.Duration : 0.1f;

            _timer += deltaTime;
            // A while loop rather than an if: very short frames must not be
            // stretched to one per game frame, or fast animations play in slow motion.
            int guard = 0;
            while (_timer >= duration && !_finished && !_waiting && guard < 64)
            {
                _timer -= duration;
                Step();
                frame = Current;
                duration = frame != null ? frame.Duration : 0.1f;
                guard++;
            }
        }

        private void Step()
        {
            if (_clip == null || _clip.FrameCount == 0)
            {
                _finished = true;
                return;
            }

            int next = NextFrameIndex();
            bool wasFirst = _index < 0;

            if (next >= _clip.FrameCount)
            {
                if (_clip.Loop && !_exiting)
                {
                    next = 0;
                }
                else
                {
                    next = _clip.FrameCount - 1;
                }
            }
            if (next < 0)
            {
                next = 0;
            }

            bool frameChanged = wasFirst || next != _index;
            _index = next;

            if (!frameChanged)
            {
                // Nothing advanced, so we are sitting on the final frame.
                if (_clip.UseExitBranching && !_exiting)
                {
                    _waiting = true;
                }
                else
                {
                    _finished = true;
                }
                return;
            }

            if (_index == _clip.FrameCount - 1 && !_clip.Loop)
            {
                if (_clip.UseExitBranching && !_exiting)
                {
                    _waiting = true;
                }
                else
                {
                    _finished = true;
                }
            }
        }

        private int NextFrameIndex()
        {
            if (_index < 0)
            {
                return 0;
            }

            AnimationFrame frame = _clip.Frames[_index];

            if (_exiting && frame.ExitBranch >= 0)
            {
                return frame.ExitBranch;
            }

            if (frame.HasBranches)
            {
                double roll = Random.NextDouble() * 100.0;
                for (int i = 0; i < frame.BranchFrames.Length; i++)
                {
                    double weight = frame.BranchWeights[i];
                    if (roll <= weight)
                    {
                        return frame.BranchFrames[i];
                    }
                    roll -= weight;
                }
            }

            return _index + 1;
        }
    }
}
