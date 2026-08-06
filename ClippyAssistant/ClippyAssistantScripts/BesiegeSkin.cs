using System;
using UnityEngine;
using UnityEngine.UI;

namespace ClippyAssistant
{
    /// <summary>
    /// Makes the assistant look and feel like part of Besiege rather than like a
    /// mod bolted on top.
    ///
    /// Everything here is taken from the running game rather than guessed at or
    /// bundled: the UI font is Besiege's own font asset, and the hover/press
    /// animation and click sound are Besiege's own components
    /// (<c>ScaleOnMouseOverUI</c>, <c>SoundOnClickUI</c>), copied off real game
    /// buttons with the documented <c>ModUtility.CopyComponent</c> API so they
    /// carry the game's exact tuning values.
    ///
    /// Note the trade-off: those two are internal game classes, not part of the
    /// stable Modding namespace, so a Besiege update could rename or remove them.
    /// Every use is guarded and falls back to a built-in approximation, so the
    /// worst case is that the assistant looks slightly less native.
    /// </summary>
    public static class BesiegeSkin
    {
        /// <summary>Besiege's UI fonts, in order of preference.</summary>
        private static readonly string[] FontNames =
        {
            "Berlin Sans FB Demi Bold",
            "Berlin Sans FB Demi",
            "Berlin Sans FB Bold",
            "Berlin Sans FB Regular",
            "Berlin Sans FB",
            "Berlin Sans"
        };

        // Fallbacks used when the game's components cannot be found. Values chosen
        // to sit close to Besiege's own button feel.
        private const float FallbackHoverScale = 1.08f;
        private const float FallbackPressScale = 0.95f;

        private static bool _resolved;
        private static Font _font;
        private static bool _fontUsable;
        private static bool _fontHasLowercase;
        private static ScaleOnMouseOverUI _scalePrototype;
        private static SoundOnClickUI _soundPrototype;
        private static AudioSource _audio;

        /// <summary>
        /// Besiege's UI font, for captions. Captions are always upper-cased, so this
        /// is safe even when the game ships a capitals-only baked atlas.
        /// </summary>
        public static Font Font
        {
            get
            {
                // UIFactory already resolved Besiege's UI font from the running game
                // and hands it out as a dynamic font asset; prefer it, since it is
                // the same font the prefabs are drawn with.
                Font factoryFont = UIF.Font;
                if (factoryFont != null)
                {
                    return factoryFont;
                }
                if (!_resolved)
                {
                    Resolve(null);
                }
                return _fontUsable ? _font : UIBuilder.FallbackFont;
            }
        }

        /// <summary>
        /// Font for mixed-case body text, i.e. tips.
        ///
        /// Besiege writes its UI entirely in capitals, and a non-dynamic font baked
        /// for that has no lowercase glyphs — using it for a sentence renders an
        /// empty box. When the game's font cannot prove it has lowercase, body text
        /// falls back to the stock font so tips stay readable.
        /// </summary>
        public static Font BodyFont
        {
            get
            {
                Font factoryFont = UIF.Font;
                if (factoryFont != null)
                {
                    return factoryFont;
                }
                if (!_resolved)
                {
                    Resolve(null);
                }
                return (_fontUsable && _fontHasLowercase) ? _font : UIBuilder.FallbackFont;
            }
        }

        /// <summary>
        /// Finds the game's font and UI behaviour prototypes. Safe to call more
        /// than once; only the first successful pass does any work.
        /// </summary>
        public static void Resolve(GameObject audioHost)
        {
            if (_resolved)
            {
                EnsureAudio(audioHost);
                return;
            }
            _resolved = true;

            ResolveFont();
            ResolvePrototypes();
            EnsureAudio(audioHost);
        }

        private static void ResolveFont()
        {
            try
            {
                Font[] fonts = Resources.FindObjectsOfTypeAll<Font>();
                for (int n = 0; n < FontNames.Length && _font == null; n++)
                {
                    for (int i = 0; i < fonts.Length; i++)
                    {
                        if (fonts[i] == null || fonts[i].name == null)
                        {
                            continue;
                        }
                        if (fonts[i].name.IndexOf(FontNames[n], StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            _font = fonts[i];
                            break;
                        }
                    }
                }

                // Last resort: borrow the font off any Text the game has built.
                if (_font == null)
                {
                    Text[] texts = Resources.FindObjectsOfTypeAll<Text>();
                    for (int i = 0; i < texts.Length; i++)
                    {
                        if (texts[i] != null && texts[i].font != null)
                        {
                            _font = texts[i].font;
                            break;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("Could not resolve Besiege's UI font: " + e.Message);
            }

            // A non-dynamic font only renders characters baked into its atlas, and
            // Besiege's UI is entirely capitals -- so check before trusting it.
            if (_font != null)
            {
                try
                {
                    _fontUsable = _font.dynamic || _font.HasCharacter('A');
                    _fontHasLowercase = _font.dynamic ||
                                        (_font.HasCharacter('a') && _font.HasCharacter('e'));
                }
                catch (Exception)
                {
                    _fontUsable = false;
                    _fontHasLowercase = false;
                }
            }

            if (_font == null)
            {
                Log.Warn("Besiege UI font not found; using the default font.");
            }
            else
            {
                Log.Info("Besiege UI font '" + _font.name + "' (dynamic=" + _font.dynamic +
                         ", usable=" + _fontUsable + ", lowercase=" + _fontHasLowercase + ")" +
                         (_fontHasLowercase ? "" : " - body text will use the fallback font."));
            }
        }

        private static void ResolvePrototypes()
        {
            try
            {
                // FindObjectsOfTypeAll rather than FindObjectOfType: menu buttons are
                // frequently on inactive objects, which the latter skips.
                ScaleOnMouseOverUI[] scales = Resources.FindObjectsOfTypeAll<ScaleOnMouseOverUI>();
                for (int i = 0; i < scales.Length; i++)
                {
                    if (scales[i] != null && scales[i].sizeScaler > 0f)
                    {
                        _scalePrototype = scales[i];
                        break;
                    }
                }

                SoundOnClickUI[] sounds = Resources.FindObjectsOfTypeAll<SoundOnClickUI>();
                for (int i = 0; i < sounds.Length; i++)
                {
                    if (sounds[i] != null && sounds[i].audioSource != null &&
                        sounds[i].audioSource.clip != null)
                    {
                        _soundPrototype = sounds[i];
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("Could not resolve Besiege's UI behaviours: " + e.Message);
            }

            Log.Info("Besiege button feel: scale=" + (_scalePrototype != null ? "game" : "fallback") +
                     ", click sound=" + (_soundPrototype != null ? "game" : "none"));
        }

        /// <summary>
        /// Our own AudioSource carrying the game's click clip. Copying the game's
        /// AudioSource reference directly would leave a dangling pointer as soon as
        /// the scene it lives in is unloaded.
        /// </summary>
        private static void EnsureAudio(GameObject audioHost)
        {
            if (_audio != null || audioHost == null || _soundPrototype == null)
            {
                return;
            }

            try
            {
                AudioSource source = _soundPrototype.audioSource;
                _audio = audioHost.AddComponent<AudioSource>();
                _audio.playOnAwake = false;
                _audio.loop = false;
                _audio.clip = source.clip;
                _audio.volume = source.volume;
                _audio.pitch = source.pitch;
                _audio.outputAudioMixerGroup = source.outputAudioMixerGroup;
                _audio.spatialBlend = 0f;   // UI sound: always 2D
            }
            catch (Exception e)
            {
                Log.Warn("Could not set up UI audio: " + e.Message);
                _audio = null;
            }
        }

        /// <summary>
        /// Gives a button Besiege's hover/press scaling and click sound, wired
        /// through the pointer relay on the same object.
        /// </summary>
        public static void ApplyButtonFeel(GameObject button, RectTransform toScale)
        {
            if (button == null || toScale == null)
            {
                return;
            }

            ScaleOnMouseOverUI scale = null;
            try
            {
                if (_scalePrototype != null)
                {
                    scale = Modding.ModUtility.CopyComponent(_scalePrototype, button);
                }
                if (scale == null)
                {
                    scale = button.AddComponent<ScaleOnMouseOverUI>();
                    scale.sizeScaler = FallbackHoverScale;
                    scale.mousePressedScale = FallbackPressScale;
                }
                scale.objToScale = toScale;
            }
            catch (Exception e)
            {
                Log.Warn("Could not apply Besiege hover animation: " + e.Message);
                scale = null;
            }

            SoundOnClickUI sound = null;
            try
            {
                if (_soundPrototype != null && _audio != null)
                {
                    sound = Modding.ModUtility.CopyComponent(_soundPrototype, button);
                    sound.audioSource = _audio;
                }
            }
            catch (Exception e)
            {
                Log.Warn("Could not apply Besiege click sound: " + e.Message);
                sound = null;
            }

            PointerRelay relay = button.GetComponent<PointerRelay>();
            if (relay == null)
            {
                relay = button.AddComponent<PointerRelay>();
            }

            ScaleOnMouseOverUI capturedScale = scale;
            SoundOnClickUI capturedSound = sound;

            relay.PointerEnter = delegate
            {
                if (capturedScale != null) { capturedScale.MouseOver(); }
            };
            relay.PointerExit = delegate
            {
                if (capturedScale != null) { capturedScale.MouseExit(); }
            };
            relay.PointerDown = delegate
            {
                if (capturedScale != null) { capturedScale.MouseDown(); }
            };
            relay.PointerUp = delegate
            {
                if (capturedScale != null) { capturedScale.MouseUp(); }
                if (capturedSound != null) { capturedSound.PlaySound(); }
            };
        }

        /// <summary>
        /// Besiege writes its button and heading text in capitals; matching that is
        /// most of what makes a menu read as native.
        /// </summary>
        public static string Caption(string text)
        {
            return text == null ? "" : text.ToUpperInvariant();
        }
    }
}
