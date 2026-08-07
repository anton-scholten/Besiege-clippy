using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ClippyAssistant
{
    /// <summary>
    /// Thin wrapper over UI Factory 3 (https://gitlab.com/dagriefaa/ui-factory-3).
    ///
    /// UIFactory ships Besiege's real UI as Unity prefabs -- the window frame, the
    /// buttons, the toggles, the mapper-style selector, the slider -- along with the
    /// game's font and its hover/press animations. Instantiating those is the only
    /// way to look exactly like Besiege without guessing at colours and sprites,
    /// which is what the hand-drawn skin in earlier versions of this mod was doing.
    ///
    /// Every call is funnelled through here so that one file knows the package name
    /// and the prefab names, and so a failure surfaces as a log line rather than an
    /// exception thrown halfway through building a panel.
    /// </summary>
    public static class UIF
    {
        /// <summary>The name UIFactory registers its own prefabs under.</summary>
        public const string Package = "UIFactory3";

        // Prefab names, as registered by UIFactory's Mod.OnAllResourcesLoaded.
        public const string PanelPrefab = "Panel";
        public const string WindowPrefab = "Window";
        public const string TextPrefab = "Text";
        public const string ButtonPrefab = "Text Button";
        /// <summary>Button whose whole face is an icon; its child is named "Icon".</summary>
        public const string IconButtonPrefab = "Icon Button";
        public const string TogglePrefab = "Text Toggle";
        public const string SliderPrefab = "Slider";
        // Carries StopsHotkeysWhenInputFieldFocused, so typing in it does not also
        // fire Besiege's own keyboard shortcuts.
        public const string InputFieldPrefab = "Input Field";
        public const string OptionPrefab = "Options";
        /// <summary>A themed UnityEngine.UI.Dropdown: a scrollable list of choices.</summary>
        public const string DropdownPrefab = "Text Dropdown";
        public const string BlurPrefab = "Blur";
        /// <summary>
        /// The tooltip panel on its own -- label, background and pointing triangle,
        /// with no behaviour attached. "Vis Only" is UIFactory's name for it: the
        /// half that shows is separate from the half that decides when to show it,
        /// which is Besiege.UI.Bridge.Tooltip, and that goes on the hovered control.
        /// </summary>
        public const string TooltipPrefab = "Text Tooltip (Vis Only)";

        /// <summary>
        /// Instantiates one of UIFactory's prefabs. Returns null (and says why) if
        /// UIFactory is not ready, rather than throwing into the caller.
        /// </summary>
        public static GameObject Spawn(string prefab, Transform parent)
        {
            try
            {
                return Besiege.UI.Make.Prefab(Package, prefab, parent);
            }
            catch (Exception e)
            {
                Log.Warn("UIFactory could not supply prefab '" + prefab + "': " + e.Message);
                return null;
            }
        }

        /// <summary>A sprite from UIFactory's registry, e.g. the tooltip triangle.</summary>
        public static Sprite Sprite(string name)
        {
            try
            {
                return Besiege.UI.Make.Sprite(Package, name);
            }
            catch (Exception e)
            {
                Log.Warn("UIFactory could not supply sprite '" + name + "': " + e.Message);
                return null;
            }
        }

        /// <summary>Besiege's own UI font, as UIFactory resolved it from the game.</summary>
        public static Font Font
        {
            get
            {
                try
                {
                    return Besiege.UI.Make.Font;
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        /// <summary>
        /// True once UIFactory has loaded its asset bundle. Building UI before this
        /// throws inside UIFactory, so the assistant waits for it.
        /// </summary>
        public static bool Ready
        {
            get
            {
                try
                {
                    return Besiege.UI.Make.Instance != null && Modding.ModResource.AllResourcesLoaded;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>
        /// Runs <paramref name="action"/> as soon as UIFactory's resources exist.
        /// Falls back to running it immediately if the callback cannot be registered,
        /// which is better than never showing the assistant at all.
        /// </summary>
        public static void WhenReady(Action action)
        {
            if (action == null)
            {
                return;
            }
            try
            {
                Besiege.UI.Make.OnReady(Package, action);
            }
            catch (Exception e)
            {
                Log.Warn("UIFactory readiness callback failed (" + e.Message + "); building now.");
                action();
            }
        }

        // -- small helpers shared by the view ----------------------------------------

        public static RectTransform Rect(GameObject go)
        {
            return go == null ? null : go.transform as RectTransform;
        }

        /// <summary>Makes a child fill its parent, inset by the given padding.</summary>
        public static void Stretch(RectTransform rect, float horizontal, float vertical)
        {
            if (rect == null)
            {
                return;
            }
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(horizontal, vertical);
            rect.offsetMax = new Vector2(-horizontal, -vertical);
        }

        /// <summary>Anchors a control across a horizontal fraction of its row.</summary>
        public static void Span(RectTransform rect, float minX, float maxX)
        {
            if (rect == null)
            {
                return;
            }
            rect.anchorMin = new Vector2(minX, 0f);
            rect.anchorMax = new Vector2(maxX, 1f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public static void SetSize(RectTransform rect, float width, float height)
        {
            if (rect != null)
            {
                rect.sizeDelta = new Vector2(width, height);
            }
        }

        /// <summary>
        /// Sets the caption on a UIFactory prefab. Their text lives on a child, and
        /// carries a Translator that would overwrite whatever we assign the next time
        /// the language changes -- so that gets removed for text we own.
        /// </summary>
        public static Text Caption(GameObject go, string text, int fontSize, TextAnchor alignment)
        {
            if (go == null)
            {
                return null;
            }
            Text label = Style(go.GetComponentInChildren<Text>(true), fontSize, alignment);
            if (label != null)
            {
                label.text = text;
            }
            return label;
        }

        /// <summary>
        /// Sizes and aligns a label we own, and takes its Translator off.
        ///
        /// Separate from <see cref="Caption"/> for controls where the label to style
        /// is not the first Text in the hierarchy -- a Dropdown has its caption, and
        /// the item template it clones for every row, and both need doing.
        /// </summary>
        public static Text Style(Text label, int fontSize, TextAnchor alignment)
        {
            if (label == null)
            {
                return null;
            }

            Besiege.UI.Behaviours.Translator translator =
                label.GetComponent<Besiege.UI.Behaviours.Translator>();
            if (translator != null)
            {
                UnityEngine.Object.Destroy(translator);
            }

            if (fontSize > 0)
            {
                label.fontSize = fontSize;
                label.resizeTextForBestFit = false;
            }
            label.alignment = alignment;
            return label;
        }

        /// <summary>Wires a UIFactory button prefab to a plain callback.</summary>
        public static Button OnClick(GameObject go, Action handler)
        {
            if (go == null)
            {
                return null;
            }
            Button button = go.GetComponent<Button>();
            if (button == null || handler == null)
            {
                return button;
            }
            Action captured = handler;
            button.onClick.AddListener(delegate { captured(); });
            return button;
        }

        /// <summary>
        /// The most a press animation shrinks a control to.
        ///
        /// UIFactory keeps the real figure private and serialises it into the
        /// prefab, and reflection is on the mod loader's blacklist, so it cannot be
        /// read. This is a floor rather than a guess: assuming a deeper press than
        /// the prefab actually uses costs a slightly generous click target, whereas
        /// assuming a shallower one would leave part of the bug in place.
        /// </summary>
        private const float DeepestPress = 0.9f;

        private const string HitAreaName = "HitArea";

        /// <summary>
        /// Keeps a control clickable right up to its own edge.
        ///
        /// <c>ScaleAnimation</c> animates the control's own RectTransform, and that
        /// same rect is what the raycaster tests -- so pressing shrinks the click
        /// target out from under the pointer. Press near an edge and the control
        /// plays its whole press animation and then never fires, because uGUI only
        /// turns a press into a click when the pointer is still over the same
        /// control as the button comes back up. The band that is lost is the outer
        /// few percent, which only matters where the artwork reaches that far: a
        /// glyph sitting well inside a generous box never puts the player's pointer
        /// there, and a 20px icon button drawn to its own edge always does.
        ///
        /// The fix is a transparent child sized so that, at the pressed scale, it
        /// still covers the control's resting bounds. Anchors outside 0..1 make that
        /// proportional, so it survives every later resize, and a hit on a child is
        /// dispatched to the first handler above it -- the control itself -- so
        /// nothing else has to know this is here.
        ///
        /// Does nothing unless the control really does scale itself, which keeps it
        /// safe to call on anything. It is not safe to call on controls that sit
        /// edge to edge, though: the child reaches past its parent, and two of them
        /// meeting would argue over the clicks along the seam.
        /// </summary>
        public static void KeepClickable(GameObject control)
        {
            if (control == null)
            {
                return;
            }
            RectTransform rect = control.transform as RectTransform;
            if (rect == null || rect.FindChild(HitAreaName) != null)
            {
                return;
            }

            try
            {
                Besiege.UI.Bridge.ScaleAnimation scale =
                    control.GetComponent<Besiege.UI.Bridge.ScaleAnimation>();
                if (scale == null || scale.Target != rect)
                {
                    return;
                }
            }
            catch (Exception e)
            {
                Log.Warn("Could not check " + control.name + "'s press animation: " +
                         e.Message);
                return;
            }

            // Half the excess, because it is added on both sides of each axis.
            float margin = (1f / DeepestPress - 1f) * 0.5f;

            GameObject hit = new GameObject(HitAreaName, typeof(RectTransform));
            RectTransform hitRect = hit.GetComponent<RectTransform>();
            hitRect.SetParent(rect, false);
            hitRect.localScale = Vector3.one;
            hitRect.anchorMin = new Vector2(-margin, -margin);
            hitRect.anchorMax = new Vector2(1f + margin, 1f + margin);
            hitRect.offsetMin = Vector2.zero;
            hitRect.offsetMax = Vector2.zero;
            hitRect.SetAsFirstSibling();

            // Invisible, but still raycast: uGUI tests the rect, not the pixels,
            // unless a sprite is given an alpha threshold. Fully transparent also
            // keeps it out of the way of the white-rectangle audit.
            Image catcher = hit.AddComponent<Image>();
            catcher.color = new Color(1f, 1f, 1f, 0f);
            catcher.raycastTarget = true;
        }
    }
}
