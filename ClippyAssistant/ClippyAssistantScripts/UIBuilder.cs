using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ClippyAssistant
{
    /// <summary>
    /// Small helpers for assembling the assistant's uGUI hierarchy in code.
    ///
    /// The overlay is uGUI rather than OnGUI on purpose: Besiege's own HUD and
    /// menus are Screen Space - Overlay canvases, which Unity draws on top of all
    /// IMGUI output. A canvas with a high sortingOrder is the only way to stay
    /// visible above the game's UI, and it has a useful side effect -- because our
    /// graphics are raycast targets on a canvas with a GraphicRaycaster, the game's
    /// existing "is the pointer over UI" checks see them and stop treating a click
    /// on the assistant as a click in the world.
    /// </summary>
    public static class UIBuilder
    {
        public static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);

        private static Font _font;

        /// <summary>Unity's stock font, used only if Besiege's cannot be found.</summary>
        public static Font FallbackFont
        {
            get
            {
                if (_font == null)
                {
                    try
                    {
                        _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                    }
                    catch (Exception)
                    {
                        _font = null;
                    }
                    if (_font == null)
                    {
                        _font = Font.CreateDynamicFontFromOSFont("Arial", 16);
                    }
                }
                return _font;
            }
        }

        /// <summary>The font every piece of assistant UI is drawn in.</summary>
        public static Font DefaultFont
        {
            get { return BesiegeSkin.Font; }
        }

        // Where the mod's canvases sit, all of them in one place because they have to
        // be read against each other and against one number that is not ours.
        //
        // Above Besiege's own canvases, so the assistant is never covered -- but
        // below 30000, the sorting order UnityEngine.UI.Dropdown hardcodes for the
        // canvas it puts a popup list on. Sitting *at* 30000 means the options
        // window's animation list ties with the window it belongs to and loses:
        // invisible, and unclickable behind it. The blocker that catches clicks
        // outside the list takes 29999, so everything of ours stays below that.
        //
        // Besiege's own UI does not set a sorting order in code at all, so there is
        // nothing between here and there to collide with.
        private const int AssistantBase = 29000;
        private const int WindowBase = 29600;
        // How far an id is allowed to lift a canvas. Far more than the dozen
        // assistants the mod will run, and chosen so that even a hand-edited id
        // cannot push a window up to the 29999 the dropdown's blocker takes.
        private const int MaxAssistants = 300;

        /// <summary>
        /// An assistant's own canvas: its character and speech bubble. A step apart
        /// per assistant, so the newest is the one in front where two overlap.
        /// </summary>
        public static int AssistantOrder(int id)
        {
            return AssistantBase + Mathf.Clamp(id, 0, MaxAssistants);
        }

        /// <summary>
        /// An options window, which sits above every assistant rather than just its
        /// own. With several assistants each on its own canvas, one's speech bubble
        /// would otherwise cover another's window -- and a window is something the
        /// player opened deliberately, where a tip arrives by itself.
        /// </summary>
        public static int WindowOrder(int id)
        {
            return WindowBase + Mathf.Clamp(id, 0, MaxAssistants);
        }

        public static Canvas CreateCanvas(GameObject host, int sortingOrder)
        {
            Canvas canvas = host.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            canvas.pixelPerfect = false;

            CanvasScaler scaler = host.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            // Match on height, exactly as UIFactory scales its own canvas. Its
            // prefabs are authored against 1920x1080, so any other match would
            // render Besiege's own widgets at the wrong size next to the game's.
            scaler.matchWidthOrHeight = 1f;

            host.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform CreateRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.localScale = Vector3.one;
            return rect;
        }

        public static RawImage CreateRawImage(string name, Transform parent)
        {
            RectTransform rect = CreateRect(name, parent);
            RawImage image = rect.gameObject.AddComponent<RawImage>();
            image.raycastTarget = true;
            return image;
        }

        public static Image CreateImage(string name, Transform parent, Sprite sprite)
        {
            RectTransform rect = CreateRect(name, parent);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null && sprite.border.sqrMagnitude > 0f
                ? Image.Type.Sliced
                : Image.Type.Simple;
            image.raycastTarget = true;

            // A uGUI Image with no sprite draws an opaque white quad. Start
            // transparent so a missing texture shows as nothing rather than as a
            // mystery white rectangle; callers that tint it set a colour anyway.
            if (sprite == null)
            {
                image.color = new Color(1f, 1f, 1f, 0f);
            }
            return image;
        }

        public static Text CreateText(string name, Transform parent, int fontSize, Color colour,
                                      TextAnchor alignment)
        {
            return CreateText(name, parent, fontSize, colour, alignment, false);
        }

        /// <summary>
        /// <paramref name="bodyText"/> marks mixed-case prose, which needs a font
        /// that actually has lowercase glyphs. See BesiegeSkin.BodyFont.
        /// </summary>
        public static Text CreateText(string name, Transform parent, int fontSize, Color colour,
                                      TextAnchor alignment, bool bodyText)
        {
            RectTransform rect = CreateRect(name, parent);
            Text text = rect.gameObject.AddComponent<Text>();
            text.font = bodyText ? BesiegeSkin.BodyFont : DefaultFont;
            text.fontSize = fontSize;
            text.color = colour;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = true;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>A text button skinned with the character pack's button textures.</summary>
        public static Button CreateButton(string name, Transform parent, string label,
                                          Sprite normal, Sprite hover, int fontSize,
                                          Color textColour, Action onClick)
        {
            Image background = CreateImage(name, parent, normal);
            Button button = background.gameObject.AddComponent<Button>();
            button.targetGraphic = background;

            if (hover != null)
            {
                button.transition = Selectable.Transition.SpriteSwap;
                SpriteState state = new SpriteState();
                state.highlightedSprite = hover;
                state.pressedSprite = hover;
                button.spriteState = state;
            }
            else
            {
                button.transition = Selectable.Transition.ColorTint;
            }

            Text text = CreateText(name + "Label", background.transform, fontSize, textColour,
                                   TextAnchor.MiddleCenter);
            Stretch(text.rectTransform, 6f, 2f);
            text.text = BesiegeSkin.Caption(label);

            if (onClick != null)
            {
                Action captured = onClick;
                button.onClick.AddListener(delegate { captured(); });
            }

            // Besiege's own hover/press scaling and click sound.
            BesiegeSkin.ApplyButtonFeel(background.gameObject, background.rectTransform);
            return button;
        }

        /// <summary>Makes a child fill its parent, inset by the given padding.</summary>
        public static void Stretch(RectTransform rect, float horizontalPadding, float verticalPadding)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(horizontalPadding, verticalPadding);
            rect.offsetMax = new Vector2(-horizontalPadding, -verticalPadding);
        }

        public static void SetSize(RectTransform rect, float width, float height)
        {
            rect.sizeDelta = new Vector2(width, height);
        }

        /// <summary>
        /// Builds a 9-sliced sprite from a texture. Border is in texture pixels and
        /// is what lets the bubble stretch without distorting its rounded corners.
        /// </summary>
        public static Sprite CreateSlicedSprite(Texture2D texture, int border)
        {
            if (texture == null)
            {
                return null;
            }

            float b = Mathf.Clamp(border, 0, Mathf.Min(texture.width, texture.height) / 2 - 1);
            try
            {
                return Sprite.Create(texture,
                    new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                    new Vector4(b, b, b, b));
            }
            catch (Exception e)
            {
                Log.Warn("Could not build sliced sprite: " + e.Message);
                return null;
            }
        }

        private static Sprite _keyCap;

        /// <summary>
        /// The rounded outline Besiege draws around a key in its block tooltips --
        /// "[F] TO FLIP DIRECTION". Drawn here rather than shipped as art: it is one
        /// rounded rectangle, it has to 9-slice cleanly at any cap width, and a
        /// generated texture cannot go missing from a character pack.
        /// </summary>
        public static Sprite KeyCapSprite()
        {
            if (_keyCap != null)
            {
                return _keyCap;
            }

            const int size = 24;
            const float radius = 4f;       // subtle, like the game's own key prompt
            const float line = 2f;
            const int border = 6;          // > radius + line, so the corners survive slicing

            try
            {
                Texture2D tex = new Texture2D(size, size, TextureFormat.ARGB32, false);
                tex.name = "KeyCap";
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;

                float half = size * 0.5f;
                Color32[] pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        // Signed distance to a rounded rectangle: negative inside,
                        // positive outside, so the outline is the band around zero.
                        float px = Mathf.Abs(x + 0.5f - half) - (half - radius);
                        float py = Mathf.Abs(y + 0.5f - half) - (half - radius);
                        float outside = Mathf.Sqrt(Mathf.Max(px, 0f) * Mathf.Max(px, 0f) +
                                                   Mathf.Max(py, 0f) * Mathf.Max(py, 0f));
                        float inside = Mathf.Min(Mathf.Max(px, py), 0f);
                        float distance = outside + inside - radius;

                        // The half-pixel is the antialiasing: alpha falls off over one
                        // pixel either side of the line rather than stepping.
                        float alpha = Mathf.Clamp01(line * 0.5f - Mathf.Abs(distance) + 0.5f);
                        pixels[y * size + x] =
                            new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                    }
                }
                tex.SetPixels32(pixels);
                tex.Apply();

                _keyCap = CreateSlicedSprite(tex, border);
            }
            catch (Exception e)
            {
                Log.Warn("Could not draw the key cap sprite: " + e.Message);
                _keyCap = null;
            }
            return _keyCap;
        }

        private static readonly Sprite[] Bubbles = new Sprite[4];

        /// <summary>
        /// The speech bubble's body: a filled rectangle with three rounded corners
        /// and one square one, for the corner the tail comes out of.
        ///
        /// Square there on purpose. A tail leaving a rounded corner has to start
        /// inside the curve or it hangs off the bubble with daylight behind its
        /// base; squaring the one corner it uses gives it a right angle to sit in,
        /// and the tail covers that corner anyway, so the bubble still reads as
        /// rounded all round.
        ///
        /// Nine-sliced, so one 48-pixel texture draws a bubble of any size without
        /// the corners stretching. Four of them, one per corner, built as they are
        /// first asked for and kept -- the bubble changes corner whenever the
        /// assistant is dragged across the middle of the screen.
        /// </summary>
        /// <param name="squareRight">The square corner is on the right-hand edge.</param>
        /// <param name="squareTop">The square corner is on the top edge.</param>
        public static Sprite BubbleSprite(bool squareRight, bool squareTop)
        {
            int which = (squareRight ? 1 : 0) + (squareTop ? 2 : 0);
            if (Bubbles[which] != null)
            {
                return Bubbles[which];
            }

            const int size = 48;
            const float radius = 9f;       // slight: a softened corner, not a lozenge
            const int border = 13;         // > radius, so slicing never cuts a curve

            try
            {
                Texture2D tex = new Texture2D(size, size, TextureFormat.ARGB32, false);
                tex.name = "Bubble" + which;
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;

                float half = size * 0.5f;
                Color32[] pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float px = x + 0.5f - half;
                        float py = y + 0.5f - half;

                        // Only the corner this pixel is in decides the radius, and a
                        // pixel is only ever in one, so the four can differ.
                        float r = (px > 0f) == squareRight && (py > 0f) == squareTop
                                      ? 0f : radius;

                        float qx = Mathf.Abs(px) - (half - r);
                        float qy = Mathf.Abs(py) - (half - r);
                        float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) +
                                                   Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                        float distance = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;

                        // Filled, not outlined: alpha is coverage, fading over the
                        // one pixel the edge actually crosses.
                        float alpha = Mathf.Clamp01(0.5f - distance);
                        pixels[y * size + x] =
                            new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                    }
                }
                tex.SetPixels32(pixels);
                tex.Apply();

                Bubbles[which] = CreateSlicedSprite(tex, border);
            }
            catch (Exception e)
            {
                Log.Warn("Could not draw the bubble sprite: " + e.Message);
                Bubbles[which] = null;
            }
            return Bubbles[which];
        }

        private static Sprite _tail;
        private static float _tailNotch = -1f;

        /// <summary>
        /// The speech bubble's tail: a dart with a right-angled notch bitten out of
        /// its base, so it fits against the bubble's square corner exactly.
        ///
        /// The notch is the point. A plain triangle has to be pushed back into the
        /// bubble far enough for its base to reach both edges, and the part that
        /// ends up inside is drawn over the bubble -- two half-transparent layers
        /// of the same colour, which composite darker than either and print the
        /// tail's base on the bubble as a shadow. Cutting the corner out of the
        /// tail instead means the two shapes meet along the bubble's own edges and
        /// never overlap, so the whole bubble is one even wash of colour.
        ///
        /// Drawn pointing up, with the notch on the axis; the caller turns it to
        /// whichever corner it is leaving from.
        /// </summary>
        /// <param name="notch">
        /// Where the notch sits between the base (0) and the point (1) -- which is
        /// also where the bubble's corner is, and so where the tail must pivot.
        /// </param>
        public static Sprite TailSprite(float notch)
        {
            float wanted = Mathf.Clamp(notch, 0.05f, 0.9f);
            if (_tail != null && Mathf.Abs(_tailNotch - wanted) < 0.001f)
            {
                return _tail;
            }

            _tailNotch = wanted;
            _tail = DrawIcon("BubbleTail", delegate(float x, float y)
            {
                // Two triangles either side of the axis rather than one concave
                // outline: the dart is exactly their union, and a point is inside
                // a triangle without any winding rule having to be chosen.
                return InTriangle(x, y, 0.5f, 1f, 1f, 0f, 0.5f, wanted) ||
                       InTriangle(x, y, 0.5f, 1f, 0.5f, wanted, 0f, 0f);
            });
            return _tail;
        }

        /// <summary>Inside the triangle abc, however it is wound.</summary>
        private static bool InTriangle(float x, float y, float ax, float ay,
                                       float bx, float by, float cx, float cy)
        {
            float ab = Side(x, y, ax, ay, bx, by);
            float bc = Side(x, y, bx, by, cx, cy);
            float ca = Side(x, y, cx, cy, ax, ay);
            bool anyLeft = ab < 0f || bc < 0f || ca < 0f;
            bool anyRight = ab > 0f || bc > 0f || ca > 0f;
            return !(anyLeft && anyRight);
        }

        /// <summary>Which side of the line ab the point is on, by sign.</summary>
        private static float Side(float x, float y, float ax, float ay,
                                  float bx, float by)
        {
            return (x - bx) * (ay - by) - (ax - bx) * (y - by);
        }

        private static Sprite _trash;
        private static Sprite _plus;
        private static Sprite _reload;
        private static Sprite _recentre;
        private static Sprite _helpRing;
        private static Sprite _die;
        private static Sprite _tick;

        /// <summary>
        /// The waste bin on the options window's top bar: handle, lid and a tapered
        /// body with two slots, drawn as an outline.
        ///
        /// Drawn here for the same reason as <see cref="KeyCapSprite"/>: UIFactory's
        /// bundle carries only the sprites Besiege itself uses (`Triangle`, `Chevron`,
        /// `Knob`...), none of which is a bin, and an icon shipped as a .png is one
        /// more file a character pack can be missing.
        /// </summary>
        public static Sprite TrashSprite()
        {
            if (_trash == null)
            {
                _trash = DrawIcon("TrashIcon", Trash);
            }
            return _trash;
        }

        /// <summary>The plus beside it: two bars crossing at the centre.</summary>
        public static Sprite PlusSprite()
        {
            if (_plus == null)
            {
                _plus = DrawIcon("PlusIcon", Plus);
            }
            return _plus;
        }

        /// <summary>The tick that answers the "+" when it asks whether you are sure.</summary>
        public static Sprite TickSprite()
        {
            if (_tick == null)
            {
                _tick = DrawIcon("TickIcon", Tick);
            }
            return _tick;
        }

        /// <summary>The reload arrow: a ring with a bite out of it and an arrowhead.</summary>
        public static Sprite ReloadSprite()
        {
            if (_reload == null)
            {
                _reload = DrawIcon("ReloadIcon", Reload);
            }
            return _reload;
        }

        /// <summary>
        /// The dashed ring a question mark sits inside, marking a hint rather than a
        /// control. Only the ring: the "?" is set in the game's own font, which sits
        /// beside the label it belongs to better than a drawn one would.
        /// </summary>
        public static Sprite HelpRingSprite()
        {
            if (_helpRing == null)
            {
                _helpRing = DrawIcon("HelpRingIcon", HelpRing);
            }
            return _helpRing;
        }

        /// <summary>A die, five up: leave it to chance.</summary>
        public static Sprite DieSprite()
        {
            if (_die == null)
            {
                _die = DrawIcon("DieIcon", Die);
            }
            return _die;
        }

        /// <summary>Four arrows drawing in on the middle: put it back where it belongs.</summary>
        public static Sprite RecentreSprite()
        {
            if (_recentre == null)
            {
                _recentre = DrawIcon("RecentreIcon", Recentre);
            }
            return _recentre;
        }

        // Both shapes are written in a unit square with y running up, the way Unity
        // fills a texture, so the drawing below is independent of the size chosen.

        /// <summary>
        /// Stroke width, as a fraction of the icon.
        ///
        /// Both icons are line art rather than silhouettes so that they sit beside
        /// the close button's "X" without outweighing it. That X measures about 5.7
        /// pixels of stroke across 40 of height, which is where this comes from --
        /// with <see cref="AssistantView"/> drawing the icon at much the same size,
        /// the three of them carry the same weight.
        /// </summary>
        private const float Stroke = 0.10f;

        /// <summary>
        /// The bin, drawn to the proportions of the one on Besiege's build menu.
        ///
        /// Those were read off a screenshot of it, pixel by pixel: a hollow handle,
        /// a lid overhanging the body either side, straight walls rather than a
        /// taper, and three slots. The numbers below are that icon's, divided by its
        /// height (58 pixels) -- so this is the same drawing, not an impression of
        /// it. Only the stroke is different: Besiege's works out at 0.086 of the
        /// height, which is wispy at the size the top bar draws this, so it is
        /// carried at the 0.10 that sits between that and the close button's X.
        /// </summary>
        private static bool Trash(float x, float y)
        {
            // Handle: hollow, and open at the bottom where the lid closes it.
            if (Box(x, y, 0.225f, 0.775f, 0.84f, 0.99f) &&
                !Box(x, y, 0.225f + Stroke, 0.775f - Stroke, 0.84f, 0.99f - Stroke * 0.8f))
            {
                return true;
            }

            if (Box(x, y, 0.06f, 0.94f, 0.74f, 0.84f)) return true;    // lid

            // Body: walls and base, as an outline. Open at the top, under the lid.
            if (Box(x, y, 0.155f, 0.845f, 0.01f, 0.74f) &&
                !Box(x, y, 0.155f + Stroke, 0.845f - Stroke, 0.01f + Stroke, 0.74f))
            {
                return true;
            }

            if (y >= 0.21f && y <= 0.64f)                              // three slots
            {
                for (int i = -1; i <= 1; i++)
                {
                    if (Mathf.Abs(x - (0.5f + i * 0.165f)) <= Stroke * 0.5f)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool Plus(float x, float y)
        {
            // A hair heavier than the bin: a plus is two strokes where the bin is a
            // dozen, and matched exactly it reads as the lighter of the two.
            const float arm = 0.115f * 0.5f;
            return Box(x, y, 0.03f, 0.97f, 0.5f - arm, 0.5f + arm) ||
                   Box(x, y, 0.5f - arm, 0.5f + arm, 0.03f, 0.97f);
        }

        private static bool Box(float x, float y, float left, float right,
                                float bottom, float top)
        {
            return x >= left && x <= right && y >= bottom && y <= top;
        }

        /// <summary>
        /// The tick: a short stroke down to the left and a long one up to the right,
        /// meeting low and left of centre the way a written one does.
        ///
        /// Weighted like the plus rather than the bin, and for the same reason --
        /// two strokes matched to a drawing made of a dozen read as the lighter of
        /// the two. Its ends are round because it is drawn as distance from a line,
        /// which is what the plus's square corners would look wrong beside.
        /// </summary>
        private static bool Tick(float x, float y)
        {
            return NearLine(x, y, 0.10f, 0.55f, 0.38f, 0.24f) ||
                   NearLine(x, y, 0.38f, 0.24f, 0.90f, 0.80f);
        }

        /// <summary>Within half a stroke of the segment ab, round ends included.</summary>
        private static bool NearLine(float x, float y, float ax, float ay,
                                     float bx, float by)
        {
            const float half = 0.125f * 0.5f;
            float dx = bx - ax;
            float dy = by - ay;
            float length = dx * dx + dy * dy;
            float along = length <= 0f
                ? 0f
                : Mathf.Clamp01(((x - ax) * dx + (y - ay) * dy) / length);
            float px = x - (ax + dx * along);
            float py = y - (ay + dy * along);
            return px * px + py * py <= half * half;
        }

        // The reload arrow. The ring is centred a little below the middle because
        // the arrowhead overshoots the top of it, and the icon should look centred
        // rather than measure centred.
        private const float RingRadius = 0.375f;
        private const float RingCentreY = 0.465f;
        /// <summary>The arc of ring left out, in degrees, for the arrowhead to sweep into.</summary>
        private const float GapFrom = 35f;
        private const float GapTo = 120f;
        private const float HeadWidth = 0.15f;
        private const float HeadLength = 0.24f;

        private static bool Reload(float x, float y)
        {
            float dx = x - 0.5f;
            float dy = y - RingCentreY;
            if (Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - RingRadius) <= Stroke * 0.5f)
            {
                float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                if (angle < 0f)
                {
                    angle += 360f;
                }
                if (angle <= GapFrom || angle >= GapTo)
                {
                    return true;
                }
            }

            // A triangle standing on the end of the arc, pointing the way the arc
            // was going: base across the stroke, tip one head-length along it.
            float end = GapTo * Mathf.Deg2Rad;
            float px = 0.5f + RingRadius * Mathf.Cos(end);
            float py = RingCentreY + RingRadius * Mathf.Sin(end);
            float tx = Mathf.Sin(end);          // clockwise tangent
            float ty = -Mathf.Cos(end);
            float along = (x - px) * tx + (y - py) * ty;
            float across = Mathf.Abs(-(x - px) * ty + (y - py) * tx);
            return along >= 0f && along <= HeadLength &&
                   across <= HeadWidth * (1f - along / HeadLength);
        }

        // The die: a rounded square, drawn as a stroke turned inwards from its own
        // outline, with the five face on it. Five reads as a die at this size where
        // one or two could be anything.
        private const float DieHalf = 0.44f;
        private const float DieCorner = 0.14f;
        private const float PipRadius = 0.075f;
        private const float PipOffset = 0.19f;      // from the middle, along each axis

        private static bool Die(float x, float y)
        {
            float edge = RoundedEdge(x, y, DieHalf, DieCorner);
            if (edge <= 0f && edge >= -Stroke)
            {
                return true;
            }
            for (int i = -1; i <= 1; i++)
            {
                for (int j = -1; j <= 1; j++)
                {
                    // The five face: the four corners and the middle, and nothing on
                    // the edges between them.
                    if (i * j == 0 && (i != 0 || j != 0))
                    {
                        continue;
                    }
                    float dx = x - (0.5f + i * PipOffset);
                    float dy = y - (0.5f + j * PipOffset);
                    if (dx * dx + dy * dy <= PipRadius * PipRadius)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// Signed distance to a rounded square centred on the icon: negative inside,
        /// positive outside, zero on the outline. The same shape <see cref="KeyCapSprite"/>
        /// draws, as a function rather than a texture.
        /// </summary>
        private static float RoundedEdge(float x, float y, float half, float radius)
        {
            float dx = Mathf.Abs(x - 0.5f) - (half - radius);
            float dy = Mathf.Abs(y - 0.5f) - (half - radius);
            float outside = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) +
                                       Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f));
            float inside = Mathf.Min(Mathf.Max(dx, dy), 0f);
            return outside + inside - radius;
        }

        // The dashed ring: a circle cut into equal sectors, drawn for the first
        // fraction of each and left out for the rest.
        private const float HelpRadius = 0.40f;
        // Lighter than the top-bar icons: this one is a note in the margin, not a
        // control, and it sits beside text rather than standing on its own.
        private const float HelpStroke = 0.075f;
        private const int HelpDashes = 8;
        private const float HelpDuty = 0.58f;

        private static bool HelpRing(float x, float y)
        {
            float dx = x - 0.5f;
            float dy = y - 0.5f;
            if (Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - HelpRadius) > HelpStroke * 0.5f)
            {
                return false;
            }
            float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
            if (angle < 0f)
            {
                angle += 360f;
            }
            float sector = angle / (360f / HelpDashes);
            return sector - Mathf.Floor(sector) < HelpDuty;
        }

        // The four arrows that draw in on the centre. Distances are along a
        // diagonal, from the corner the arrow starts at.
        private const float TailInset = 0.04f;
        private const float TipAt = 0.52f;
        private const float ArrowHead = 0.17f;
        private const float ArrowHalfWidth = 0.145f;
        private const float Diagonal = 0.70710678f;

        private static bool Recentre(float x, float y)
        {
            // The four are mirror images, so fold the point into one quadrant and
            // test a single arrow: the bottom-left one, pointing up and right. Each
            // arrow stops well short of the middle, which is where the gap between
            // the four points comes from.
            float fx = Mathf.Min(x, 1f - x) - TailInset;
            float fy = Mathf.Min(y, 1f - y) - TailInset;
            float along = (fx + fy) * Diagonal;
            float across = Mathf.Abs(fy - fx) * Diagonal;

            if (along < 0f || along > TipAt)
            {
                return false;
            }
            if (along <= TipAt - ArrowHead)
            {
                return across <= Stroke * 0.5f;          // the shaft
            }
            return across <= ArrowHalfWidth * (TipAt - along) / ArrowHead;
        }

        /// <summary>
        /// Rasterises one of the shapes above into a white sprite whose alpha carries
        /// the coverage, so the button's own tint colours it.
        ///
        /// Edges are antialiased by supersampling rather than by a distance field:
        /// the shapes have slanted sides and cut-outs, which a signed distance would
        /// have to be derived for one shape at a time, and at this size a 4x4 grid is
        /// both indistinguishable from exact coverage and paid for once.
        /// </summary>
        private static Sprite DrawIcon(string name, Func<float, float, bool> inside)
        {
            const int size = 64;
            const int samples = 4;

            try
            {
                Texture2D tex = new Texture2D(size, size, TextureFormat.ARGB32, false);
                tex.name = name;
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;

                Color32[] pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        int hits = 0;
                        for (int sy = 0; sy < samples; sy++)
                        {
                            for (int sx = 0; sx < samples; sx++)
                            {
                                float u = (x + (sx + 0.5f) / samples) / size;
                                float v = (y + (sy + 0.5f) / samples) / size;
                                if (inside(u, v))
                                {
                                    hits++;
                                }
                            }
                        }
                        byte alpha = (byte)(hits * 255 / (samples * samples));
                        pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                    }
                }
                tex.SetPixels32(pixels);
                tex.Apply();
                return CreateSprite(tex);
            }
            catch (Exception e)
            {
                Log.Warn("Could not draw the " + name + " sprite: " + e.Message);
                return null;
            }
        }

        public static Sprite CreateSprite(Texture2D texture)
        {
            if (texture == null)
            {
                return null;
            }
            return Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                                 new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Makes sure some EventSystem exists so our buttons receive clicks. Besiege
        /// normally provides one; this only fills a gap if it does not.
        /// </summary>
        public static GameObject EnsureEventSystem(GameObject existing)
        {
            if (EventSystem.current != null)
            {
                // The game has one -- drop ours so there is only a single system.
                if (existing != null && EventSystem.current.gameObject != existing)
                {
                    UnityEngine.Object.Destroy(existing);
                    return null;
                }
                return existing;
            }

            if (existing != null)
            {
                return existing;
            }

            GameObject go = new GameObject("ClippyAssistantEventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
            UnityEngine.Object.DontDestroyOnLoad(go);
            Log.Info("No EventSystem found; created a fallback one.");
            return go;
        }
    }

    /// <summary>
    /// Routes uGUI pointer events back to the controller as plain callbacks, so the
    /// controller does not have to implement the event interfaces itself.
    /// </summary>
    public class PointerRelay : MonoBehaviour,
        IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public Action<PointerEventData> Clicked;
        public Action<PointerEventData> DragBegin;
        public Action<PointerEventData> Dragged;
        public Action<PointerEventData> DragEnd;

        // Hover/press, used to drive Besiege's own button animation components.
        public Action PointerEnter;
        public Action PointerExit;
        public Action PointerDown;
        public Action PointerUp;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (PointerEnter != null)
            {
                PointerEnter();
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (PointerExit != null)
            {
                PointerExit();
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (PointerDown != null)
            {
                PointerDown();
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (PointerUp != null)
            {
                PointerUp();
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (Clicked != null)
            {
                Clicked(eventData);
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (DragBegin != null)
            {
                DragBegin(eventData);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (Dragged != null)
            {
                Dragged(eventData);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (DragEnd != null)
            {
                DragEnd(eventData);
            }
        }
    }
}
