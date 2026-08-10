using System;
using UnityEngine;
using UnityEngine.UI;

namespace ClippyAssistant
{
    /// <summary>
    /// Makes the assistant look and feel like part of Besiege rather than like a
    /// mod bolted on top.
    ///
    /// The font is taken from the running game rather than guessed at or bundled,
    /// and the capitals rule is Besiege's own. The hover feel and click sound used
    /// to be copied off the game's buttons here too; UI Factory's prefabs bring
    /// their own, so that went when the UI moved onto them.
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

        private static bool _resolved;
        private static Font _font;
        private static bool _fontUsable;
        private static bool _fontHasLowercase;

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
                    Resolve();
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
                    Resolve();
                }
                return (_fontUsable && _fontHasLowercase) ? _font : UIBuilder.FallbackFont;
            }
        }

        /// <summary>
        /// Finds the game's font. Safe to call more than once; only the first pass
        /// does any work.
        /// </summary>
        public static void Resolve()
        {
            if (_resolved)
            {
                return;
            }
            _resolved = true;
            ResolveFont();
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
