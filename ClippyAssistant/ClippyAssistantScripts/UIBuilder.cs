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
