using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ClippyAssistant
{
    /// <summary>
    /// Everything visual: the character sprite, the speech bubble and the options
    /// window. Owns no behaviour of its own -- the controller tells it what to show
    /// and subscribes to the callbacks below.
    ///
    /// The chrome is built out of UI Factory 3's prefabs, which are Besiege's own UI
    /// exported from Unity: the window frame, the top bar with its drag handle and
    /// close button, the buttons, the toggles, the mapper-style selector and the
    /// slider. They arrive already carrying the game's font, colours, blur and
    /// hover/press animations, so nothing here sets a colour or picks a sprite.
    /// Only the character itself is drawn by this mod, because only the character
    /// belongs to it.
    /// </summary>
    public class AssistantView
    {
        // Layout constants, in canvas reference pixels (1920x1080).
        private const float BubblePadding = 22f;
        private const float IconButtonSize = 20f;
        /// <summary>Smallest gap between icons; sets the bubble's minimum height.</summary>
        private const float IconButtonGap = 8f;
        /// <summary>Largest gap, so a tall bubble does not fling the icons apart.</summary>
        private const float IconButtonMaxGap = 22f;
        /// <summary>Clear space between the wrapped text and the icon column.</summary>
        private const float IconTextGap = 14f;
        private const float MinColumnHeight = IconButtonSize * 3f + IconButtonGap * 2f;
        private const float MaxColumnHeight = IconButtonSize * 3f + IconButtonMaxGap * 2f;
        /// <summary>How wide the tail's base is where it leaves the bubble.</summary>
        private const float TailWidth = 26f;
        /// <summary>
        /// And how far its point reaches past the corner, towards the head. A little
        /// under the width of its base: enough to read as pointing at something,
        /// short of the spike that a tail as long as it is wide turns into.
        /// </summary>
        private const float TailPoint = 21f;
        /// <summary>
        /// The tail's whole length: the point, plus the depth of the notch behind
        /// it. The notch is as deep as the base is wide by half, because its two
        /// sides are the bubble's own two edges meeting at a right angle.
        /// </summary>
        private const float TailLength = TailWidth * 0.5f + TailPoint;
        /// <summary>
        /// Where the bubble's corner falls along that length -- the notch, which is
        /// the tail's pivot and the one point of it that touches the bubble.
        /// </summary>
        private const float TailNotch = TailWidth * 0.5f / TailLength;
        /// <summary>
        /// Where the bubble's near corner sits, as a fraction of the character's
        /// drawn size, measured from the character's centre.
        ///
        /// Just inside the corner of the character's own box, which is the part of
        /// that box a drawn figure is least likely to reach into -- so the bubble
        /// clears the artwork while the tail still crosses it to point at the
        /// middle. Pulled further out and the two stop looking joined; pushed in
        /// and the bubble lands on the character rather than beside it.
        /// </summary>
        private const float BubbleOffset = 0.44f;
        /// <summary>Air between a key's letters and the box drawn around them.</summary>
        private const float KeyCapPadding = 5f;
        private const float KeyCapPaddingY = 3f;
        /// <summary>How much of a line of tip text a key's box is allowed to fill.</summary>
        private const float KeyCapLineFraction = 0.78f;
        /// <summary>Below this the lettering stops being readable, box or no box.</summary>
        private const int MinKeyFontSize = 9;
        /// <summary>
        /// The green Besiege titles a block's tooltip in, read off a screenshot of
        /// one. Not UI Factory's C_TEXT_TOOLTIP, which is a duller teal meant for
        /// tooltip body text: sampling the same screenshot's panel background gave
        /// exactly C_BG_TOOLTIP, so the picture is faithful and the title really is
        /// this much brighter.
        /// </summary>
        private const string TermColour = "19F5C8";
        /// <summary>
        /// The same green as a colour, for the two places an assistant's number is
        /// drawn: the badge on its corner and the number in its window's title.
        ///
        /// Derived from the string rather than written out again, because the two
        /// have to stay the same green -- the number is doing what a term in a tip
        /// does, naming the thing being talked about, and it only reads that way
        /// while it is the colour tips name things in.
        /// </summary>
        private static readonly Color TermTint = Hex(TermColour);
        private const int TipFontSize = 21;
        private const int ButtonFontSize = 18;

        /// <summary>Everything in the bubble's width that is not tip text.</summary>
        private const float BubbleChromeWidth =
            BubblePadding * 2f + IconButtonSize + IconTextGap;
        private const float MaxBubbleWidth = 430f;
        private const float MaxTextWidth = MaxBubbleWidth - BubbleChromeWidth;
        /// <summary>A short tip still gets a bubble wide enough to look deliberate.</summary>
        private const float MinTextWidth = 160f;

        private const float WindowWidth = 470f;
        private const float WindowPadding = 16f;
        private const float TopBarHeight = 50f;
        /// <summary>How far each assistant's window opens from the one before it.</summary>
        private const float WindowCascade = 34f;
        /// <summary>The number badge over a numbered assistant.</summary>
        private const float BadgeSize = 34f;
        /// <summary>
        /// How much of the window's shade the badge keeps. Well under half, so it
        /// stays recognisably the same colour without being the same brightness.
        /// </summary>
        private const float BadgeDarkening = 0.25f;
        /// <summary>
        /// And the least see-through it is allowed to be. The window's own alpha is
        /// let through when it is already higher than this, so a fully opaque theme
        /// gives a fully opaque badge.
        /// </summary>
        private const float BadgeOpacity = 0.92f;
        private const int BadgeFontSize = 20;
        /// <summary>
        /// How much of a top-bar button its icon covers. Measured off the close
        /// button: its X stands about 40 pixels tall on a button of 99.
        /// </summary>
        private const float TopBarIconFraction = 0.42f;
        /// <summary>Clear space between one top-bar icon and the next, as a fraction of one.</summary>
        private const float TopBarIconSpacing = 0.5f;
        /// <summary>
        /// Space between a control and the tooltip explaining it. Zero: the point of
        /// the tooltip rests against the edge of the button it belongs to, which is
        /// what says which button that is.
        /// </summary>
        private const float TooltipGap = 0f;
        /// <summary>Space either side of a tooltip's words.</summary>
        private const float TooltipPadding = 16f;
        private const float MaxTooltipWidth = 380f;
        private const int TooltipFontSize = 16;
        /// <summary>How long the "+" holds up its refusal before taking it down.</summary>
        private const float AddWarningSeconds = 2.75f;
        /// <summary>
        /// And how long it holds up its question. Longer, because this one has to be
        /// read and then answered, and a prompt that vanishes as the pointer reaches
        /// it is worse than no prompt. Clicking the "+" again brings it back.
        /// </summary>
        private const float AddQuestionSeconds = 8f;
        /// <summary>The tick in that question, sized like the "?" ring on a row.</summary>
        private const float AddTickSize = 22f;
        /// <summary>
        /// Width kept clear at the right-hand end of that question for the tick.
        ///
        /// Not the tick's width plus a margin either side, which is what it looks
        /// like: the bubble is drawn twenty pixels past the panel this is measured
        /// against (see <see cref="AddPopupTick"/>), so of these thirty-eight the
        /// tick itself only takes the last eighteen. The other twenty are the gap
        /// between the last word and the tick -- near enough the sixteen between
        /// the tick and the bubble's edge, so it sits between the two evenly.
        /// </summary>
        private const float AddTickReserve = AddTickSize + TooltipPadding;
        /// <summary>The "?" ring after a row label: about the height of the label.</summary>
        private const float HelpBadgeSize = 22f;
        private const float HelpBadgeGap = 10f;
        private const int HelpMarkFontSize = 14;
        private const float RowHeight = 38f;
        private const float RowGap = 6f;
        private const float LabelFraction = 0.44f;
        private const int TitleFontSize = 22;

        // -- callbacks ---------------------------------------------------------------

        public Action CharacterClicked;
        public Action CharacterRightClicked;
        public Action<Vector2> CharacterDraggedTo;   // normalised screen anchor
        public Action DragFinished;

        public Action NextTipClicked;
        public Action DismissClicked;
        public Action OptionsClicked;

        public Action<string> CharacterChosen;
        public Action ReloadClicked;

        /// <summary>The four inward arrows: this assistant back to how it started.</summary>
        public Action ResetClicked;

        public Action HideClicked;
        /// <summary>The top bar's "+": another assistant, like this one.</summary>
        public Action AddClicked;

        /// <summary>
        /// The tick in the warning the "+" puts up once there are plenty: add it
        /// anyway, and stop asking.
        /// </summary>
        public Action AddAnywayClicked;

        /// <summary>The red bin: clear out every assistant that was added.</summary>
        public Action RemoveOthersClicked;

        /// <summary>The die: settle every assistant's settings by chance.</summary>
        public Action RandomizeClicked;

        /// <summary>
        /// What the bin says it will do. Set by the assistant before the window is
        /// built, because switching the original off and deleting a copy are not the
        /// same act and should not claim to be.
        /// </summary>
        public string RemoveHint = "Remove assistant\n(Ctrl+J to bring back)";

        /// <summary>
        /// Why the "+" refused, shown over it when it does. Set by the assistant, in
        /// the same way and for the same reason as <see cref="RemoveHint"/>: how many
        /// assistants there may be is not this view's business.
        /// </summary>
        public string AddFullHint = "No room for another one";

        /// <summary>
        /// What the "+" asks before adding another once there are plenty of them.
        /// Set by the assistant, like <see cref="AddFullHint"/>, and phrased as a
        /// question because the tick beside it is the answer.
        /// </summary>
        public string AddManyHint = "That is already plenty.\nAdd more, and stop asking?";

        public Action SettingsChanged;

        // -- hierarchy ---------------------------------------------------------------

        private readonly GameObject _host;
        private CharacterPack _pack;

        private RectTransform _root;
        private RectTransform _character;
        private RawImage[] _overlays = new RawImage[0];

        /// <summary>The assistant's number, while its own options window is open.</summary>
        private RectTransform _numberBadge;
        private Image _badgeBackground;

        private RectTransform _bubble;
        private Text _bubbleText;
        private RectTransform _tail;
        private Image _bubbleImage;
        private RectTransform _buttonRow;
        /// <summary>Height of one line of tip text, measured from the real font.</summary>
        private float _lineHeight;
        /// <summary>Reused boxes for the keys named in a tip; see LayoutKeyCaps.</summary>
        private readonly List<Image> _keyCaps = new List<Image>();
        /// <summary>Top of a capital letter, measured down from the top of its line.</summary>
        private float _capitalTop;
        /// <summary>The baseline, likewise. Together these bound every key name.</summary>
        private float _capitalBottom;
        /// <summary>Point size the key lettering is drawn at; see MeasureKeyCapMetrics.</summary>
        private int _keyFontSize = TipFontSize;
        /// <summary>The same two distances for a key's own smaller lettering.</summary>
        private float _keyCapTop;
        private float _keyCapBottom;
        /// <summary>Whether keys are drawn as labels rather than left in the flow.</summary>
        private bool _keyLabelsUsable;
        /// <summary>Reused labels holding the key letters themselves.</summary>
        private readonly List<Text> _keyLabels = new List<Text>();

        private RectTransform _window;
        private RectTransform _content;

        /// <summary>
        /// The height the window was last laid out at, or zero before the first
        /// pass. Read back off the rect instead and a window whose rows are rebuilt
        /// while it is hidden would measure whatever Unity last left there; keeping
        /// the number means the comparison is between two of this code's own values.
        /// See <see cref="SizeWindow"/>.
        /// </summary>
        private float _windowHeight;

        // The top bar's right-hand group, which re-flows; see LayoutTopBarButtons.
        private Transform _topBar;
        private RectTransform _closeButton;
        private RectTransform _binButton;
        private RectTransform _binAllButton;
        private RectTransform _addButton;
        private bool _hasOthers;

        /// <summary>
        /// The two red notes the "+" can put up over itself: the question it asks
        /// once there are plenty, and the flat refusal at the ceiling. Only ever one
        /// at a time -- you are either past the ceiling or you are not -- so one
        /// field tracks whichever is up and one clock takes it down again.
        /// </summary>
        private RectTransform _addQuestion;
        private RectTransform _addFullNote;
        private RectTransform _addPopup;
        private float _addPopupUntil;

        private Toggle _autoTipsToggle;
        private UnityEngine.UI.Slider _intervalSlider;
        private UnityEngine.UI.Slider _sizeSlider;
        private UnityEngine.UI.Slider _bubbleSizeSlider;
        private UnityEngine.UI.Slider _volumeSlider;
        private UnityEngine.UI.InputField _intervalInput;
        private UnityEngine.UI.InputField _sizeInput;
        private UnityEngine.UI.InputField _bubbleSizeInput;
        private UnityEngine.UI.InputField _volumeInput;
        private UnityEngine.UI.InputField _customTextInput;
        // Each picker row carries both: arrows to step, a list to jump. They are
        // driven together and always say the same thing.
        private Besiege.UI.Bridge.Option _characterOption;
        private UnityEngine.UI.Dropdown _characterDropdown;
        private Besiege.UI.Bridge.Option _animationOption;
        private UnityEngine.UI.Dropdown _animationDropdown;
        /// <summary>The "?" after the Character label, while there is one to give.</summary>
        private GameObject _helpBadge;
        private UnityEngine.UI.Slider _frameSlider;
        private UnityEngine.UI.InputField _frameInput;
        private bool _refreshing;

        /// <summary>First entry of the animation selector: let the mood decide.</summary>
        private const string AutoAnimation = "Auto";

        /// <summary>Gap between a row of a dropdown's list and the edge of its background.</summary>
        private const float DropdownTextInset = 14f;

        /// <summary>
        /// The same gap for the closed control's caption, which needs a larger
        /// number to look like the smaller one.
        ///
        /// A list row's label sits inside an item, inside a viewport, each carrying
        /// padding of its own, and the inset above is added on top of all of it. The
        /// caption has none of that -- its parent starts at the control's edge -- so
        /// an equal inset puts the caption noticeably left of the list that opens
        /// under it. This is the difference measured off the two, so the name of the
        /// animation sits at the same place whether the list is open or shut.
        /// </summary>
        private const float DropdownCaptionInset = 28f;

        /// <summary>"Auto" followed by the current pack's animation names.</summary>
        private readonly List<string> _animationChoices = new List<string>();

        // What the rows currently on screen were built for. The frame row only
        // exists while an animation is pinned, and its slider only reaches as far as
        // that animation has frames, so both have to be watched for.
        private bool _rowsHaveFrame;
        private int _rowsFrameCount;

        private readonly AssistantSettings _settings;
        private List<string> _installedCharacters = new List<string>();

        // Build() is deferred until UIFactory's asset bundle has loaded. This counts
        // build requests so a pending callback from a superseded Build() is dropped
        // rather than constructing a second assistant on top of the first.
        private int _buildGeneration;
        private bool _panelWanted;

        public bool BubbleVisible { get; private set; }
        public bool PanelVisible { get; private set; }

        public AssistantView(GameObject host, AssistantSettings settings)
        {
            _host = host;
            _settings = settings;
        }

        // -- construction ------------------------------------------------------------

        /// <summary>
        /// (Re)builds the character and its speech bubble for a pack.
        ///
        /// Deliberately leaves the options window alone. This runs every time the
        /// player steps through the character selector, and tearing the window down
        /// underneath the arrows they are clicking would shut the menu on them.
        /// Nothing in the window comes from the pack, so there is nothing to
        /// rebuild -- it just gets refreshed so the selector shows the new name.
        /// </summary>
        public void Build(CharacterPack pack)
        {
            DestroyCharacter();
            _pack = pack;
            if (_pack == null)
            {
                return;
            }

            _buildGeneration++;
            int generation = _buildGeneration;
            UIF.WhenReady(delegate
            {
                if (generation == _buildGeneration)
                {
                    BuildNow();
                }
            });
        }

        private void BuildNow()
        {
            try
            {
                _root = UIBuilder.CreateRect("Assistant", _host.transform);
                UIBuilder.SetSize(_root, 0f, 0f);

                BuildCharacter();
                BuildNumberBadge();
                BuildBubble();

                ApplyAnchor();
                ApplyScale();
                SetBubbleVisible(false);

                // Builds the window only if it does not exist yet (the panel may
                // have been asked for before UIFactory was ready); otherwise this
                // just refreshes it, so the selector follows the new character.
                if (_panelWanted)
                {
                    SetPanelVisible(true);
                }
                else if (_window != null)
                {
                    RefreshPanel();
                }

                AuditGraphics("character");
            }
            catch (Exception e)
            {
                Log.Error("Could not build the assistant UI: " + e);
                Destroy();
            }
        }

        /// <summary>
        /// Reports anything of ours that would paint as an unintended white quad.
        ///
        /// A uGUI Image with no sprite, or a RawImage with no texture, does not
        /// draw nothing -- it draws a solid rectangle the size of its
        /// RectTransform. That is a bug when nobody chose it and a feature when
        /// somebody did: UIFactory's own Panel is a spriteless Image tinted
        /// Besiege's translucent dark, which is exactly how the speech bubble and
        /// the options window get their backgrounds.
        ///
        /// So the test is not "has no sprite" -- that hid the bubble background the
        /// first time round -- but "has no sprite AND is still the default opaque
        /// white", which is the signature of a graphic nobody configured. Anything
        /// merely suspicious is logged and left alone.
        /// </summary>
        private void AuditGraphics(string stage)
        {
            try
            {
                // A dropdown's list template is inactive art we did not build and do
                // not own: it is authored to be cloned per row, and second-guessing
                // it would mean disabling parts of somebody else's control.
                Transform animationList = _animationDropdown != null
                    ? _animationDropdown.template
                    : null;
                Transform characterList = _characterDropdown != null
                    ? _characterDropdown.template
                    : null;

                Graphic[] graphics = _host.GetComponentsInChildren<Graphic>(true);
                for (int i = 0; i < graphics.Length; i++)
                {
                    if (graphics[i] != null &&
                        ((animationList != null && graphics[i].transform.IsChildOf(animationList)) ||
                         (characterList != null && graphics[i].transform.IsChildOf(characterList))))
                    {
                        continue;
                    }
                    Graphic g = graphics[i];
                    if (g == null || !g.enabled || g.color.a <= 0.02f)
                    {
                        continue;
                    }

                    Image image = g as Image;
                    RawImage raw = g as RawImage;

                    // A RawImage is only ever used here for character frames, so
                    // one without a texture is always a mistake.
                    bool unintended = raw != null && raw.texture == null;

                    // An Image with no sprite left at default white was never
                    // deliberately styled; a tinted one was.
                    if (!unintended && image != null && image.sprite == null)
                    {
                        Color c = image.color;
                        unintended = c.a > 0.9f && c.r > 0.95f && c.g > 0.95f && c.b > 0.95f;
                    }

                    if (!unintended)
                    {
                        continue;
                    }

                    RectTransform rect = g.rectTransform;
                    Log.Warn("Unstyled graphic would draw as a white rectangle: " +
                             Path(g.transform) + " size " + rect.rect.width + "x" +
                             rect.rect.height + " (" + stage + "). Hiding it.");
                    g.enabled = false;
                }
            }
            catch (Exception e)
            {
                Log.Warn("Could not audit the assistant's graphics: " + e.Message);
            }
        }

        private static string Path(Transform t)
        {
            string path = t.name;
            for (Transform p = t.parent; p != null; p = p.parent)
            {
                path = p.name + "/" + path;
            }
            return path;
        }

        private void BuildCharacter()
        {
            // A container with one RawImage per overlay layer stacked inside it.
            // clippy.js agents composite several layers per frame; simple packs use one.
            _character = UIBuilder.CreateRect("Character", _root);
            UIBuilder.SetSize(_character, _pack.DrawWidth, _pack.DrawHeight);

            int layers = Mathf.Max(1, _pack.OverlayCount);
            _overlays = new RawImage[layers];
            for (int i = 0; i < layers; i++)
            {
                RawImage layer = UIBuilder.CreateRawImage("Overlay" + i, _character);
                UIBuilder.Stretch(layer.rectTransform, 0f, 0f);
                // Only the bottom layer takes pointer input; the rest would just
                // swallow clicks meant for it.
                layer.raycastTarget = i == 0;
                layer.enabled = false;
                _overlays[i] = layer;
            }

            AnimationClip idle = _pack.Get(Mood.Idle);
            if (idle != null && idle.FrameCount > 0)
            {
                SetFrame(idle, idle.Frames[0]);
            }

            PointerRelay relay = _character.gameObject.AddComponent<PointerRelay>();
            relay.Clicked = OnCharacterPointerClick;
            relay.Dragged = OnCharacterDrag;
            relay.DragEnd = delegate
            {
                if (DragFinished != null)
                {
                    DragFinished();
                }
            };
        }

        /// <summary>
        /// The speech bubble: UIFactory's panel for the body, its tooltip triangle
        /// for the tail, and its buttons along the bottom.
        /// </summary>
        private void BuildBubble()
        {
            GameObject bubble = UIF.Spawn(UIF.PanelPrefab, _root);
            if (bubble == null)
            {
                return;
            }
            bubble.name = "Bubble";
            _bubble = UIF.Rect(bubble);
            _bubble.anchorMin = _bubble.anchorMax = new Vector2(0.5f, 0.5f);
            UIBuilder.SetSize(_bubble, MaxBubbleWidth, BubblePadding * 2f + MinColumnHeight);

            // Drawn here rather than taken from UIFactory, which has the triangle
            // Besiege points at what a tooltip describes but nothing notched to sit
            // against a corner. See UIBuilder.TailSprite for why the notch matters.
            Image tail = new GameObject("Tail", typeof(RectTransform)).AddComponent<Image>();
            tail.rectTransform.SetParent(_bubble, false);
            tail.sprite = UIBuilder.TailSprite(TailNotch);
            tail.raycastTarget = false;
            // An Image with no sprite draws an opaque white quad, which is worse
            // than no tail at all -- so if the sprite is missing, draw nothing.
            tail.enabled = tail.sprite != null;
            _bubbleImage = bubble.GetComponent<Image>();
            if (_bubbleImage != null)
            {
                tail.color = _bubbleImage.color;
            }
            _tail = tail.rectTransform;
            UIBuilder.SetSize(_tail, TailWidth, TailLength);

            GameObject text = UIF.Spawn(UIF.TextPrefab, _bubble);
            _bubbleText = UIF.Caption(text, string.Empty, TipFontSize, TextAnchor.UpperLeft);
            if (_bubbleText != null)
            {
                _bubbleText.horizontalOverflow = HorizontalWrapMode.Wrap;
                _bubbleText.verticalOverflow = VerticalWrapMode.Overflow;
                _bubbleText.supportRichText = true;
                _bubbleText.raycastTarget = false;

                RectTransform rect = _bubbleText.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.anchoredPosition = new Vector2(BubblePadding, -BubblePadding);
                UIBuilder.SetSize(rect, MaxTextWidth, 40f);

                // One line's height, asked of the font that will actually draw the
                // tips, so the bubble can grow in whole lines instead of by whatever
                // fraction the last wrapped row happened to need.
                _bubbleText.text = "Ag";
                _lineHeight = _bubbleText.preferredHeight;
                MeasureKeyCapMetrics();
                _bubbleText.text = string.Empty;
                if (_lineHeight <= 1f)
                {
                    _lineHeight = TipFontSize * 1.2f;
                }
            }

            // Three icon buttons down the bubble's right edge, top to bottom:
            // options, next tip, dismiss. The column is centred on the bubble and
            // the buttons sit at its top, middle and bottom, so the gaps between
            // them stay equal whatever height the tip needs.
            _buttonRow = UIBuilder.CreateRect("Buttons", _bubble);
            _buttonRow.anchorMin = _buttonRow.anchorMax = new Vector2(1f, 0.5f);
            _buttonRow.pivot = new Vector2(1f, 0.5f);
            _buttonRow.anchoredPosition = new Vector2(-BubblePadding, 0f);
            UIBuilder.SetSize(_buttonRow, IconButtonSize, MinColumnHeight);

            BuildBubbleButton("Options", _pack.IconOptions, 0, delegate
            {
                if (OptionsClicked != null) { OptionsClicked(); }
            });
            BuildBubbleButton("Next tip", _pack.IconNext, 1, delegate
            {
                if (NextTipClicked != null) { NextTipClicked(); }
            });
            BuildBubbleButton("Got it", _pack.IconDone, 2, delegate
            {
                if (DismissClicked != null) { DismissClicked(); }
            });
        }

        /// <summary>
        /// One icon button at <paramref name="slot"/> down the column.
        ///
        /// Falls back to UIFactory's text button if the pack has no icon for it, so
        /// a pack missing its art still gets a usable control rather than an
        /// invisible one.
        /// </summary>
        private void BuildBubbleButton(string label, Texture2D icon, int slot, Action onClick)
        {
            bool hasIcon = icon != null;
            GameObject button = UIF.Spawn(
                hasIcon ? UIF.IconButtonPrefab : UIF.ButtonPrefab, _buttonRow);
            if (button == null)
            {
                return;
            }
            button.name = label;

            if (hasIcon)
            {
                // Match the tip text rather than the pack's own text colour: the
                // bubble is UIFactory's dark panel, and a pack's colour was chosen
                // for its own light bubble art, so it would be invisible.
                SetIcon(button, UIBuilder.CreateSprite(icon),
                        _bubbleText != null ? _bubbleText.color : Color.white);
            }
            else
            {
                UIF.Caption(button, BesiegeSkin.Caption(label), ButtonFontSize,
                            TextAnchor.MiddleCenter);
            }

            UIF.OnClick(button, onClick);

            // These are the smallest controls the mod has, and their artwork runs
            // to the edge of them, so the band the press animation shrinks away
            // from under the pointer is exactly where the icon is. There is an
            // IconButtonGap between them, so a click target reaching a little past
            // its own edge takes nothing from its neighbours.
            UIF.KeepClickable(button);

            // Anchored to a fraction of the column rather than offset by a fixed
            // number of pixels: top, middle, bottom. Resizing the column then
            // redistributes the three of them evenly on its own.
            RectTransform rect = UIF.Rect(button);
            float fraction = 1f - slot * 0.5f;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, fraction);
            rect.pivot = new Vector2(0.5f, fraction);
            rect.anchoredPosition = Vector2.zero;
            UIBuilder.SetSize(rect, IconButtonSize, IconButtonSize);
        }

        /// <summary>
        /// Puts a sprite on an Icon Button. The face of that prefab is a child named
        /// "Icon"; the fallback is there because the name is UIFactory's to change,
        /// and a button with the wrong Image tinted still works.
        /// </summary>
        private static Image SetIcon(GameObject button, Sprite sprite, Color colour)
        {
            Image image = null;
            Transform child = button.transform.FindChild("Icon");
            if (child != null)
            {
                image = child.GetComponent<Image>();
            }
            if (image == null)
            {
                image = button.GetComponentInChildren<Image>(true);
            }
            if (image == null)
            {
                return null;
            }
            image.sprite = sprite;
            image.color = colour;
            image.preserveAspect = true;
            return image;
        }

        /// <summary>
        /// The assistant's number, over its head, shown only while its own options
        /// window is open.
        ///
        /// With several assistants out and their windows looking alike, the window
        /// says which one it belongs to (its title is numbered) but the assistant
        /// does not -- so opening a window points at the character it will change.
        /// The original has no number and so gets no badge: it is the one that is
        /// left when the numbered ones have identified themselves.
        ///
        /// Dead centre of the character rather than off in a corner: a badge over
        /// the middle of a character reads as belonging to that character even in
        /// a crowd, where one hung off a corner is as close to its neighbour as to
        /// its owner. It covers part of the artwork, which is the point -- it is
        /// only up while that character's window is open, and it is answering
        /// "which one is this window about".
        /// </summary>
        private void BuildNumberBadge()
        {
            if (_settings.Id == 0 || _character == null)
            {
                return;
            }

            RectTransform rect = UIBuilder.CreateRect("Number", _character);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            UIBuilder.SetSize(rect, BadgeSize, BadgeSize);
            rect.anchoredPosition = Vector2.zero;

            // Besiege's own panel, so the badge is made of the same thing the window
            // is. Its colour is taken from the window itself when the badge is shown
            // -- see MatchWindowTint -- and until then the prefab's own is already
            // the right family.
            GameObject panel = UIF.Spawn(UIF.PanelPrefab, rect);
            Image background = panel != null ? panel.GetComponent<Image>() : null;
            if (background == null)
            {
                background = rect.gameObject.AddComponent<Image>();
                background.color = Besiege.UI.Consts.C_BG_BLACK;
            }
            else
            {
                UIF.Stretch(UIF.Rect(panel), 0f, 0f);
            }
            background.raycastTarget = false;
            _badgeBackground = background;

            Text label = UIF.Caption(UIF.Spawn(UIF.TextPrefab, rect),
                                     _settings.Id.ToString(), BadgeFontSize,
                                     TextAnchor.MiddleCenter);
            if (label != null)
            {
                label.raycastTarget = false;
                label.color = TermTint;
                UIF.Stretch(label.rectTransform, 0f, 0f);
            }

            _numberBadge = rect;
            _numberBadge.gameObject.SetActive(PanelVisible);
            MatchWindowTint();
        }

        /// <summary>
        /// Paints the badge a much darker version of the options window's colour.
        ///
        /// The shade is read off the window rather than named as a constant: the
        /// window is a UIFactory prefab, its colour is whatever that prefab was
        /// authored with, and a number copied out of the palette by hand would be a
        /// guess that stops matching the day the prefab changes. The badge is only
        /// ever on screen while the window is, so there is always something to read
        /// it from.
        ///
        /// Darkened rather than copied, and made near-opaque, because of where the
        /// badge sits: over the middle of the character, against artwork that could
        /// be any colour at all. The window's own shade is chosen to sit on a game
        /// scene and is far too light for that -- a green number on it, over a pale
        /// character showing through, is the one combination here that stops being
        /// readable.
        /// </summary>
        private void MatchWindowTint()
        {
            if (_badgeBackground == null || _window == null)
            {
                return;
            }
            Image source = _window.GetComponent<Image>();
            if (source == null)
            {
                // The frame may be a child rather than the window object itself.
                // The top bar is a different shade, so it is not the one to copy.
                Transform topBar = _window.FindChild("TopBar");
                Image[] images = _window.GetComponentsInChildren<Image>(true);
                for (int i = 0; i < images.Length && source == null; i++)
                {
                    Image candidate = images[i];
                    if (candidate == null || candidate.transform == _window ||
                        (topBar != null && candidate.transform.IsChildOf(topBar)))
                    {
                        continue;
                    }
                    source = candidate;
                }
            }
            if (source != null)
            {
                Color tint = source.color;
                _badgeBackground.color = new Color(tint.r * BadgeDarkening,
                                                   tint.g * BadgeDarkening,
                                                   tint.b * BadgeDarkening,
                                                   Mathf.Max(tint.a, BadgeOpacity));
            }
        }

        /// <summary>Tears down everything, including the options window.</summary>
        public void Destroy()
        {
            DestroyCharacter();
            if (_window != null)
            {
                UnityEngine.Object.Destroy(_window.gameObject);
            }
            _window = null;
            _content = null;
            _windowHeight = 0f;
            _addQuestion = null;
            _addFullNote = null;
            _addPopup = null;
            _addPopupUntil = 0f;
            ForgetRowControls();
            PanelVisible = false;
        }

        /// <summary>
        /// Tears down just the character and its bubble, leaving the options window
        /// standing. This is what a character change needs.
        /// </summary>
        private void DestroyCharacter()
        {
            _buildGeneration++;
            if (_root != null)
            {
                UnityEngine.Object.Destroy(_root.gameObject);
            }
            _root = null;
            _character = null;
            _numberBadge = null;
            _badgeBackground = null;
            _overlays = new RawImage[0];
            _bubble = null;
            _bubbleText = null;
            _tail = null;
            _buttonRow = null;
            // Children of the text, so they died with it; the list must not keep
            // pointing at them or the next tip would lay out destroyed objects.
            _keyCaps.Clear();
            _keyLabels.Clear();
            BubbleVisible = false;
        }

        // -- character ---------------------------------------------------------------

        /// <summary>
        /// Draws one frame. Layers the frame does not supply are hidden, which is
        /// how clippy.js agents turn overlay layers on and off mid-animation.
        /// </summary>
        public void SetFrame(AnimationClip clip, AnimationFrame frame)
        {
            if (clip == null || clip.Sheet == null || frame == null)
            {
                return;
            }

            // A frame that draws nothing at all is an end marker, not a picture:
            // agents finish nearly every animation on an empty frame of zero
            // duration. Blanking the character for it makes them flicker out between
            // animations, so the last real frame is left up instead. A frame that
            // supplies *some* layers still hides the rest -- that is how an agent
            // turns an overlay off mid-animation.
            if (frame.Overlays.Length == 0)
            {
                return;
            }

            for (int i = 0; i < _overlays.Length; i++)
            {
                RawImage layer = _overlays[i];
                if (layer == null)
                {
                    continue;
                }

                if (i < frame.Overlays.Length)
                {
                    layer.texture = clip.Sheet;
                    layer.uvRect = frame.Overlays[i];
                    layer.enabled = true;
                }
                else
                {
                    layer.enabled = false;
                }
            }
        }

        public void SetVisible(bool visible)
        {
            if (_root != null && _root.gameObject.activeSelf != visible)
            {
                _root.gameObject.SetActive(visible);
            }
            if (!visible)
            {
                SetPanelVisible(false);
            }
        }

        public void SetAlpha(float alpha)
        {
            for (int i = 0; i < _overlays.Length; i++)
            {
                if (_overlays[i] != null)
                {
                    Color c = _overlays[i].color;
                    c.a = Mathf.Clamp01(alpha);
                    _overlays[i].color = c;
                }
            }
        }

        public void ApplyAnchor()
        {
            if (_root == null)
            {
                return;
            }
            Vector2 anchor = new Vector2(_settings.AnchorX, _settings.AnchorY);
            _root.anchorMin = anchor;
            _root.anchorMax = anchor;
            _root.anchoredPosition = Vector2.zero;
            LayoutBubble();
        }

        public void ApplyScale()
        {
            float character = Mathf.Max(0.1f, _settings.Scale);
            if (_root != null)
            {
                _root.localScale = Vector3.one * character;
            }

            // The bubble hangs off the character, so it has already inherited the
            // character's scale; dividing it back out is what makes the two sizes
            // independent instead of one multiplying the other. The bubble's pivot
            // is the corner nearest the character, so it grows away from it and the
            // tail stays where it was.
            if (_bubble != null)
            {
                _bubble.localScale = Vector3.one * (Mathf.Max(0.1f, _settings.BubbleScale) / character);
                LayoutBubble();
            }

            // Likewise the number: it is a label on the assistant, not part of it,
            // and a small assistant should not come with a number too small to read.
            if (_numberBadge != null)
            {
                _numberBadge.localScale = Vector3.one / character;
            }
        }

        // -- speech bubble -----------------------------------------------------------

        public void ShowText(string text)
        {
            if (_bubble == null || _bubbleText == null)
            {
                return;
            }

            // Bindings are resolved here, at display time, rather than when the tip
            // was read: the player can rebind a key while the assistant is on screen.
            KeyText built = KeyMarkup.Build(text, Keybinds.Describe, TipStyling());
            _bubbleText.text = built.Text;

            // preferredWidth is what the text would take unwrapped, so a tip short
            // enough for one line gets a bubble that fits it instead of a wide,
            // mostly-empty one. Anything longer is capped and wraps as before.
            // The 2px is slack: measured to the pixel, the last glyph occasionally
            // wraps onto a line of its own.
            float textWidth =
                Mathf.Clamp(_bubbleText.preferredWidth + 2f, MinTextWidth, MaxTextWidth);
            if (_lineHeight <= 1f)
            {
                _lineHeight = TipFontSize * 1.2f;
            }

            // Height has to be measured at the final width, since that is what
            // decides where the wrapping falls. Rounding to whole lines keeps the
            // padding above and below the text even.
            UIBuilder.SetSize(_bubbleText.rectTransform, textWidth, _lineHeight);
            float lines = Mathf.Max(1f, Mathf.Round(_bubbleText.preferredHeight / _lineHeight));
            float textHeight = lines * _lineHeight;
            UIBuilder.SetSize(_bubbleText.rectTransform, textWidth, textHeight);

            // The icon column is the floor on height, and is stretched to match a
            // taller bubble up to a point -- past that it stays put and centres,
            // rather than leaving one icon marooned at each end.
            float body = Mathf.Max(textHeight, MinColumnHeight);
            UIBuilder.SetSize(_bubble, textWidth + BubbleChromeWidth, BubblePadding * 2f + body);
            UIBuilder.SetSize(_buttonRow, IconButtonSize,
                              Mathf.Min(body, MaxColumnHeight));

            LayoutKeyCaps(built.Caps);
            LayoutBubble();
            SetBubbleVisible(true);
        }

        /// <summary>
        /// Draws a box around each key named in the tip, the way Besiege boxes the
        /// key in a block's tooltip.
        ///
        /// The keys are ordinary characters in the ordinary text -- they wrap and
        /// align with everything else -- and the box is laid on top afterwards. Where
        /// to put it comes from the text generator, which is the same layout the
        /// component itself renders from, so the box cannot drift away from its
        /// letters. Anything unexpected (a run that wrapped across two lines, an
        /// index past the end of a truncated string) is skipped rather than guessed
        /// at: a missing box still reads correctly, a misplaced one does not.
        /// </summary>
        private void LayoutKeyCaps(List<KeyCap> caps)
        {
            int used = 0;
            try
            {
                if (_bubbleText != null && caps != null && caps.Count > 0)
                {
                    used = DrawKeyCaps(caps);
                }
            }
            catch (Exception e)
            {
                Log.Warn("Could not place key caps: " + e.Message);
            }

            for (int i = used; i < _keyCaps.Count; i++)
            {
                if (_keyCaps[i] != null)
                {
                    _keyCaps[i].gameObject.SetActive(false);
                }
            }
            for (int i = used; i < _keyLabels.Count; i++)
            {
                if (_keyLabels[i] != null)
                {
                    _keyLabels[i].gameObject.SetActive(false);
                }
            }
        }

        private int DrawKeyCaps(List<KeyCap> caps)
        {
            RectTransform textRect = _bubbleText.rectTransform;

            // Generate now, at the size just set. Waiting for Unity's own pass would
            // mean reading last frame's layout for this frame's text.
            TextGenerator gen = _bubbleText.cachedTextGenerator;
            gen.Populate(_bubbleText.text,
                         _bubbleText.GetGenerationSettings(textRect.rect.size));

            IList<UICharInfo> chars = gen.characters;
            IList<UILineInfo> lines = gen.lines;
            float unit = _bubbleText.pixelsPerUnit;
            if (unit <= 0f)
            {
                unit = 1f;
            }

            int used = 0;
            for (int i = 0; i < caps.Count; i++)
            {
                KeyCap cap = caps[i];
                int first = cap.Start;
                int last = cap.Start + cap.Length - 1;
                if (cap.Length <= 0 || last >= chars.Count)
                {
                    continue;
                }

                int line = LineOf(lines, first);
                if (line < 0 || line != LineOf(lines, last))
                {
                    continue;               // the key wrapped; no single box fits it
                }

                float left = chars[first].cursorPos.x / unit;
                float right = (chars[last].cursorPos.x + chars[last].charWidth) / unit;
                float top = lines[line].topY / unit;

                // The box is as tall as the key's own capitals plus its padding, and
                // is centred on the band the *surrounding* capitals occupy. Those are
                // two different measurements on purpose: the first keeps the box
                // clear of the line below, the second is what makes a key look level
                // with the sentence it sits in rather than sunk into it.
                float keyBand = _keyCapBottom - _keyCapTop;
                float width = right - left + KeyCapPadding * 2f;
                float height = keyBand + KeyCapPaddingY * 2f;
                float centreX = (left + right) * 0.5f;
                float centreY = top - (_capitalTop + _capitalBottom) * 0.5f;

                Image box = KeyCapAt(used, textRect);
                if (box == null)
                {
                    continue;
                }
                RectTransform rect = box.rectTransform;
                rect.anchorMin = rect.anchorMax = textRect.pivot;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2(centreX, centreY);
                UIBuilder.SetSize(rect, width, height);
                box.color = KeyCapColour();
                box.gameObject.SetActive(true);

                PlaceKeyLabel(used, textRect, _bubbleText.text.Substring(first, cap.Length),
                              centreX, centreY + keyBand * 0.5f + _keyCapTop, width);
                used++;
            }
            return used;
        }

        /// <summary>
        /// Draws the key's letters inside its box.
        ///
        /// They are drawn rather than left in the flow because the flow puts them on
        /// the sentence's baseline, and a smaller letter on a shared baseline sits
        /// low -- which is exactly what it looked like. Rich text can change their
        /// size but cannot lift them: legacy Unity has no vertical offset tag. So the
        /// letters stay in the text, invisible, purely to reserve the right width,
        /// and a label is placed over them where they ought to be.
        /// </summary>
        private void PlaceKeyLabel(int index, RectTransform parent, string key,
                                   float centreX, float lineTop, float width)
        {
            if (!_keyLabelsUsable)
            {
                return;                        // the letters were left visible in flow
            }

            Text label = KeyLabelAt(index, parent);
            if (label == null)
            {
                return;
            }
            label.text = key;
            label.color = _bubbleText.color;
            label.fontSize = _keyFontSize;

            // Positioned by its own line top, since that is what the measurement
            // above is in terms of, with the rect left tall enough not to clip.
            RectTransform rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = parent.pivot;
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(centreX, lineTop);
            UIBuilder.SetSize(rect, width, _lineHeight * 2f);
            label.gameObject.SetActive(true);
        }

        /// <summary>
        /// Works out how big the key lettering has to be for its box to fit inside
        /// one line of tip text, and where in the line that box then sits.
        ///
        /// A box around letters the same size as the prose is as tall as the line
        /// itself, which is why keys on consecutive lines were touching. Rather than
        /// pick a smaller size by eye, the size is solved for: measure what a capital
        /// occupies, and scale it until the box -- letters plus its padding -- comes
        /// to a set fraction of the line. That holds for any font Besiege ships and
        /// any tip font size, instead of only for the one this was tuned against.
        ///
        /// The measurements come from the text generator's own vertices, which are
        /// the glyph quads it is about to draw, so nothing here is a guess about
        /// font proportions.
        /// </summary>
        private void MeasureKeyCapMetrics()
        {
            // Nominal proportions, in case the measurements below cannot run: most
            // fonts put the cap height around three quarters of the line.
            _capitalTop = _lineHeight * 0.08f;
            _capitalBottom = _lineHeight * 0.80f;
            _keyFontSize = Mathf.RoundToInt(TipFontSize * KeyCapLineFraction);

            float top, bottom;
            if (!MeasureBand("A", 0, out top, out bottom))
            {
                return;
            }

            // Solve for the size: the box wants to be KeyCapLineFraction of a line,
            // and the padding is fixed, so the letters get whatever is left.
            float fullBand = bottom - top;
            float wanted = _lineHeight * KeyCapLineFraction - KeyCapPaddingY * 2f;
            if (fullBand > 1f && wanted > 1f)
            {
                _keyFontSize = Mathf.Clamp(
                    Mathf.RoundToInt(TipFontSize * wanted / fullBand),
                    MinKeyFontSize, TipFontSize);
            }

            _capitalTop = top;
            _capitalBottom = bottom;

            // And the same band for a key's own lettering. Measured with the
            // component actually set to the smaller size rather than with a size tag,
            // so the line being measured is the same shape as the label that will be
            // drawn -- a tagged glyph sits on a line whose height is not necessarily
            // its own, and that difference is the whole point of this measurement.
            float keyTop, keyBottom;
            int wasSize = _bubbleText.fontSize;
            _bubbleText.fontSize = _keyFontSize;
            bool measured = MeasureBand("A", 0, out keyTop, out keyBottom);
            _bubbleText.fontSize = wasSize;
            if (measured)
            {
                _keyCapTop = keyTop;
                _keyCapBottom = keyBottom;
            }
            else
            {
                float scale = _keyFontSize / (float)TipFontSize;
                _keyCapTop = top * scale;
                _keyCapBottom = bottom * scale;
            }
        }

        /// <summary>
        /// How the two non-prose parts of a tip are dressed: keys in the smaller
        /// size worked out from the font, names in the green Besiege puts a block's
        /// name in at the top of its tooltip.
        /// </summary>
        private TipStyle TipStyling()
        {
            // The letters in the flow are made transparent when their labels are
            // going to be drawn over them: they are there to reserve the space, and
            // drawing both would print each key twice, slightly apart. If a label
            // cannot be made, they stay visible and merely sit a little low.
            _keyLabelsUsable = _bubbleText != null && _bubbleText.font != null;

            TipStyle style = new TipStyle();
            style.KeyOpen = SizeTag(_keyFontSize) + (_keyLabelsUsable ? "<color=#00000000>" : "");
            style.KeyClose = (_keyLabelsUsable ? "</color>" : "") + "</size>";
            style.TermOpen = "<color=#" + TermColour + ">";
            style.TermClose = "</color>";
            return style;
        }

        private static string SizeTag(int size)
        {
            return "<size=" + size.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                   ">";
        }

        /// <summary>
        /// Where one glyph of <paramref name="sample"/> sits below the top of its
        /// line, as the distance to the top of the letter and to its baseline.
        /// </summary>
        private bool MeasureBand(string sample, int glyph, out float top, out float bottom)
        {
            top = 0f;
            bottom = 0f;
            try
            {
                TextGenerator gen = _bubbleText.cachedTextGenerator;
                gen.Populate(sample, _bubbleText.GetGenerationSettings(
                                         new Vector2(MaxTextWidth, _lineHeight * 4f)));

                IList<UIVertex> verts = gen.verts;
                IList<UILineInfo> lines = gen.lines;
                int at = glyph * 4;
                if (verts.Count < at + 4 || lines.Count < 1)
                {
                    return false;
                }

                float unit = _bubbleText.pixelsPerUnit;
                if (unit <= 0f)
                {
                    unit = 1f;
                }

                float highest = verts[at].position.y;
                float lowest = verts[at].position.y;
                for (int i = at + 1; i < at + 4; i++)
                {
                    highest = Mathf.Max(highest, verts[i].position.y);
                    lowest = Mathf.Min(lowest, verts[i].position.y);
                }

                float lineTop = lines[0].topY / unit;
                top = lineTop - highest / unit;
                bottom = lineTop - lowest / unit;
                return bottom > top;
            }
            catch (Exception e)
            {
                Log.Warn("Could not measure the font's capitals (" + e.Message +
                         "); key caps will use nominal proportions.");
                return false;
            }
        }

        /// <summary>Which generated line a character landed on, or -1.</summary>
        private static int LineOf(IList<UILineInfo> lines, int character)
        {
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                if (character >= lines[i].startCharIdx)
                {
                    return i;
                }
            }
            return lines.Count > 0 ? 0 : -1;
        }

        /// <summary>A label from the pool, matching the boxes one for one.</summary>
        private Text KeyLabelAt(int index, RectTransform parent)
        {
            while (_keyLabels.Count <= index)
            {
                Text made = new GameObject("KeyLabel", typeof(RectTransform))
                    .AddComponent<Text>();
                made.rectTransform.SetParent(parent, false);
                made.font = _bubbleText.font;
                made.fontSize = _keyFontSize;
                made.fontStyle = _bubbleText.fontStyle;
                made.alignment = TextAnchor.UpperCenter;
                made.horizontalOverflow = HorizontalWrapMode.Overflow;
                made.verticalOverflow = VerticalWrapMode.Overflow;
                made.raycastTarget = false;
                _keyLabels.Add(made);
            }
            return _keyLabels[index];
        }

        /// <summary>A box from the pool, growing it if this tip has more keys than any before.</summary>
        private Image KeyCapAt(int index, RectTransform parent)
        {
            while (_keyCaps.Count <= index)
            {
                Image made = new GameObject("KeyCap", typeof(RectTransform))
                    .AddComponent<Image>();
                made.rectTransform.SetParent(parent, false);
                made.sprite = UIBuilder.KeyCapSprite();
                made.type = Image.Type.Sliced;
                made.raycastTarget = false;
                // A spriteless Image is an opaque white rectangle, which would sit
                // over the text rather than around it.
                made.enabled = made.sprite != null;
                _keyCaps.Add(made);
            }
            return _keyCaps[index];
        }

        /// <summary>Dimmer than the text, so the box frames the key without competing with it.</summary>
        private Color KeyCapColour()
        {
            Color colour = _bubbleText != null ? _bubbleText.color : Color.white;
            colour.a *= 0.7f;
            return colour;
        }

        public void SetBubbleVisible(bool visible)
        {
            BubbleVisible = visible;
            if (_bubble != null)
            {
                _bubble.gameObject.SetActive(visible);
            }
        }

        /// <summary>
        /// Places the bubble diagonally off whichever corner of the character has
        /// room, squares the corner nearest the character, and aims the tail from
        /// that corner at the character's middle.
        ///
        /// Diagonally rather than squarely to one side because the tail leaves from
        /// a corner: a bubble level with the character would need a tail that
        /// leaves sideways and then turns, and a bubble directly above it would
        /// have its corner pointing at empty air beside the head.
        /// </summary>
        private void LayoutBubble()
        {
            if (_bubble == null || _pack == null)
            {
                return;
            }

            bool onLeft = _settings.AnchorX > 0.5f;    // character on the right -> bubble left
            bool above = _settings.AnchorY < 0.72f;

            // The pivot is the corner nearest the character, so positioning the
            // bubble and choosing which corner the tail leaves from are one
            // decision, and the offset below is that corner's own position.
            //
            // The same offset on both axes, taken from the character's longer side
            // so it clears the artwork either way. Equal is what puts the character
            // on the corner's own diagonal, and the tail needs that: its notch is a
            // right angle cut to sit in that corner, which only fits if the tail
            // leaves along the line that bisects it.
            Vector2 corner = new Vector2(onLeft ? 1f : 0f, above ? 0f : 1f);
            float offset = BubbleOffset * Mathf.Max(_pack.DrawWidth, _pack.DrawHeight);
            _bubble.pivot = corner;
            _bubble.anchoredPosition = new Vector2((onLeft ? -offset : offset),
                                                   (above ? offset : -offset));

            if (_bubbleImage != null)
            {
                Sprite shape = UIBuilder.BubbleSprite(onLeft, !above);
                if (shape != null)
                {
                    _bubbleImage.sprite = shape;
                    _bubbleImage.type = Image.Type.Sliced;
                }
            }

            PointTail(corner);
        }

        /// <summary>
        /// Aims the tail out of <paramref name="corner"/> at the character's centre.
        ///
        /// The direction is read off the corner rather than measured back to the
        /// character: the bubble is placed the same distance out on both axes, so
        /// the character's centre is on that corner's diagonal by construction, and
        /// taking the diagonal directly is what guarantees the notch and the corner
        /// it sits in are the same right angle. Measuring instead would let a
        /// rounding difference tilt the tail and open a hairline along one side.
        /// </summary>
        private void PointTail(Vector2 corner)
        {
            if (_tail == null)
            {
                return;
            }

            // A corner of 0 is an edge the character is beyond, so the aim runs
            // negative on that axis; a corner of 1, positive.
            Vector2 aim = new Vector2(corner.x * 2f - 1f, corner.y * 2f - 1f).normalized;

            _tail.anchorMin = _tail.anchorMax = corner;
            // The notch, which is where the tail touches the bubble and so both
            // what it hangs from and what it turns about.
            _tail.pivot = new Vector2(0.5f, TailNotch);
            _tail.anchoredPosition = Vector2.zero;
            _tail.sizeDelta = new Vector2(TailWidth, TailLength);
            _tail.localScale = Vector3.one;
            // The sprite points up, hence the quarter turn taken off the aim.
            _tail.localRotation = Quaternion.Euler(
                0f, 0f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg - 90f);
        }

        // -- pointer handling --------------------------------------------------------

        private void OnCharacterPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Right)
            {
                if (CharacterRightClicked != null)
                {
                    CharacterRightClicked();
                }
            }
            else if (eventData.dragging == false)
            {
                if (CharacterClicked != null)
                {
                    CharacterClicked();
                }
            }
        }

        private void OnCharacterDrag(PointerEventData eventData)
        {
            if (CharacterDraggedTo == null || Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }
            CharacterDraggedTo(new Vector2(
                Mathf.Clamp01(eventData.position.x / Screen.width),
                Mathf.Clamp01(eventData.position.y / Screen.height)));
        }

        // -- options window ----------------------------------------------------------

        public void SetInstalledCharacters(List<string> characters)
        {
            _installedCharacters = characters != null ? characters : new List<string>();
            if (_characterOption != null)
            {
                PopulateCharacterOption();
            }
        }

        public void TogglePanel()
        {
            SetPanelVisible(!PanelVisible);
        }

        public void SetPanelVisible(bool visible)
        {
            _panelWanted = visible;
            if (visible && _window == null)
            {
                if (!UIF.Ready)
                {
                    return;     // built once UIFactory is ready
                }
                BuildWindow();
            }
            PanelVisible = visible && _window != null;
            if (_numberBadge != null)
            {
                _numberBadge.gameObject.SetActive(PanelVisible);
                if (PanelVisible)
                {
                    // The window may only just have been built.
                    MatchWindowTint();
                }
            }
            if (_window != null)
            {
                _window.gameObject.SetActive(PanelVisible);
                if (PanelVisible)
                {
                    RefreshPanel();
                }
                else
                {
                    // Closing the window is walking away from the question the "+"
                    // asked. Left up, it would be waiting there on the next open,
                    // answering a click made minutes ago.
                    DismissAddPopup();
                }
            }
        }

        /// <summary>
        /// Builds the options window from UIFactory's Window prefab: a draggable top
        /// bar with a title and close button over a body of mapper-style rows.
        /// </summary>
        private void BuildWindow()
        {
            GameObject window = UIF.Spawn(UIF.WindowPrefab, _host.transform);
            if (window == null)
            {
                return;
            }
            window.name = "AssistantOptions";

            // A canvas of its own, above every assistant's rather than just this
            // one's. Two things would otherwise draw over it: another assistant's
            // speech bubble, whose canvas may sort higher than this assistant's, and
            // this assistant's own character, which is rebuilt on a change of
            // character and comes back as a later sibling than the window. Sorting
            // order settles both. A nested canvas needs its own raycaster, or the
            // window stops taking clicks.
            Canvas canvas = window.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = UIBuilder.WindowOrder(_settings.Id);
            window.AddComponent<GraphicRaycaster>();

            _window = UIF.Rect(window);
            _window.anchorMin = _window.anchorMax = new Vector2(0.5f, 0.5f);
            _window.pivot = new Vector2(0.5f, 0.5f);

            // Cascaded rather than stacked. Every window opens in the middle of the
            // screen, so with several assistants open at once the one underneath
            // would be invisible and unreachable. They are draggable from here.
            float step = (_settings.Id % 7) * WindowCascade;
            _window.anchoredPosition = new Vector2(step, -step);

            // The prefab's scroll view is not needed -- the window is sized to its
            // contents -- and leaving it in place would clip and scroll the rows.
            Transform scrollView = window.transform.FindChild("ScrollView");
            if (scrollView != null)
            {
                UnityEngine.Object.Destroy(scrollView.gameObject);
            }

            _content = UIBuilder.CreateRect("Content", _window);
            _content.anchorMin = new Vector2(0f, 0f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.offsetMin = new Vector2(WindowPadding, WindowPadding);
            _content.offsetMax = new Vector2(-WindowPadding, -TopBarHeight);

            // After the content, so the bar can put itself last and have its
            // tooltips hang over the rows instead of behind them.
            SetUpTopBar();

            BuildRows();
        }

        /// <summary>
        /// Tears the rows out and lays them out again. Rows are positioned by hand
        /// rather than by a layout group, so a row that comes and going -- the frame
        /// picker -- would otherwise leave a hole and a window sized for it.
        ///
        /// Destroying is deferred by Unity to the end of the frame, so this is safe
        /// to call from a control's own event handler: the control lives out the
        /// callback that is running, and the new rows are built beside it.
        /// </summary>
        private void RebuildRows()
        {
            if (_content == null)
            {
                return;
            }
            for (int i = _content.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(_content.GetChild(i).gameObject);
            }
            ForgetRowControls();
            BuildRows();
        }

        /// <summary>
        /// Lays out the window's rows and sizes the window to them.
        ///
        /// <see cref="_rowsHaveFrame"/> and <see cref="_rowsFrameCount"/> record what
        /// this pass was built for, so a later refresh can tell whether the layout
        /// still matches the settings or has to be done again.
        /// </summary>
        private void BuildRows()
        {
            AnimationClip pinned = PinnedClip();
            _rowsHaveFrame = pinned != null;
            _rowsFrameCount = pinned != null ? pinned.DrawnFrameCount : 0;

            float y = 0f;

            AddPickerRow(ref y, "Character",
                         "Run tools/install.sh\nto add more characters",
                         delegate(int index)
            {
                if (CharacterChosen != null &&
                    index >= 0 && index < _installedCharacters.Count)
                {
                    CharacterChosen(_installedCharacters[index]);
                }
            }, out _characterOption, out _characterDropdown);

            // "Auto" plus every animation the pack has. Picking one holds it on
            // repeat instead of letting the mood choose.
            //
            // Arrows to step through them one at a time, and a list to jump: an agent
            // brings dozens of animations, and reaching the eightieth arrow by arrow
            // is not a way of finding anything -- but stepping is exactly what you
            // want once you are near the one you are after.
            Action<int> chooseAnimation = delegate(int index)
            {
                _settings.Animation = index > 0 && index < _animationChoices.Count
                    ? _animationChoices[index]
                    : "";
                // A newly picked animation should be seen moving before it is
                // frozen, so the frame always starts back at "play".
                _settings.AnimationFrame = 0;
                CommitSettings();
            };
            AddPickerRow(ref y, "Animation", null, chooseAnimation,
                         out _animationOption, out _animationDropdown);

            if (_rowsHaveFrame)
            {
                _frameSlider = AddSliderRow(ref y, "Frame (0 plays)",
                    0f, _rowsFrameCount, 0f, _rowsFrameCount,
                    1f, "0", 1f, _settings.AnimationFrame,
                    out _frameInput, delegate(float v)
                    {
                        _settings.AnimationFrame = Mathf.RoundToInt(v);
                        CommitSettings();
                    });
                if (_frameSlider != null)
                {
                    _frameSlider.wholeNumbers = true;
                }
            }

            _autoTipsToggle = AddToggleRow(ref y, "Automatic tips", delegate(bool on)
            {
                _settings.AutoTips = on;
                CommitSettings();
            });

            // Own message. Given a caption row and the full width beneath it,
            // because a sentence needs more room than a value does.
            AddCaptionRow(ref y, "Say something of your own");
            _customTextInput = AddTextRow(ref y, "Leave empty for tips",
                _settings.CustomText, delegate(string typed)
                {
                    _settings.CustomText = typed == null ? "" : typed;
                    CommitSettings();
                });

            // Each row: slider over the useful range, box for anything up to the
            // setting's hard limits. Units live in the caption so the box holds a
            // bare number and stays unambiguous to type into.
            _intervalSlider = AddSliderRow(ref y, "Tip interval (s)",
                15f, 600f,
                AssistantSettings.MinTipInterval, AssistantSettings.MaxTipInterval,
                5f, "0", 1f, _settings.TipInterval,
                out _intervalInput, delegate(float v)
                {
                    _settings.TipInterval = v;
                    CommitSettings();
                });
            _sizeSlider = AddSliderRow(ref y, "Assistant size",
                0.5f, 2.5f,
                AssistantSettings.MinScale, AssistantSettings.MaxScale,
                0.05f, "0.00", 1f, _settings.Scale,
                out _sizeInput, delegate(float v)
                {
                    _settings.Scale = v;
                    ApplyScale();
                    CommitSettings();
                });
            _bubbleSizeSlider = AddSliderRow(ref y, "Dialogue size",
                0.5f, 2.5f,
                AssistantSettings.MinScale, AssistantSettings.MaxScale,
                0.05f, "0.00", 1f, _settings.BubbleScale,
                out _bubbleSizeInput, delegate(float v)
                {
                    _settings.BubbleScale = v;
                    ApplyScale();
                    CommitSettings();
                });
            _volumeSlider = AddSliderRow(ref y, "Volume (%)",
                0f, 1f,
                AssistantSettings.MinVolume, AssistantSettings.MaxVolume,
                0.05f, "0", 100f, _settings.SoundVolume,
                out _volumeInput, delegate(float v)
                {
                    _settings.SoundVolume = v;
                    CommitSettings();
                });

            // Every button that was down here is an icon in the top bar now: reload,
            // reset, and turning the assistant off. See SetUpTopBar.

            RaiseTooltips();
            SizeWindow(-y + TopBarHeight + WindowPadding);
            AuditGraphics("options window");
        }

        /// <summary>
        /// Sizes the window to its rows, growing downwards.
        ///
        /// The window is pivoted in its middle -- it is dragged by that, and dropped
        /// wherever the player lets go -- so a change of height would move both edges
        /// half of it. That is wrong here: the frame picker appears and disappears as
        /// an animation is pinned and unpinned, and a window whose title bar jumps
        /// upwards while you are working near the top of it is a window that moves
        /// out from under the pointer. The top edge is the one thing the player is
        /// holding still in their head, so the bottom does the moving.
        ///
        /// The first pass is exempt: there is nothing on screen to keep still yet,
        /// and honouring the prefab's own height would drop the window somewhere
        /// other than where it was told to open.
        /// </summary>
        private void SizeWindow(float height)
        {
            float previous = _windowHeight;
            UIBuilder.SetSize(_window, WindowWidth, height);
            _windowHeight = height;
            if (previous > 0f && previous != height)
            {
                _window.anchoredPosition += new Vector2(0f, (previous - height) * 0.5f);
            }
        }

        /// <summary>The animation the player pinned, if this pack has one by that name.</summary>
        private AnimationClip PinnedClip()
        {
            if (_pack == null || !_settings.HasPinnedAnimation)
            {
                return null;
            }
            AnimationClip clip = _pack.GetByName(_settings.Animation.Trim());
            return clip != null && clip.FrameCount > 0 ? clip : null;
        }

        /// <summary>Drops references to row controls that are about to be destroyed.</summary>
        private void ForgetRowControls()
        {
            _characterOption = null;
            _characterDropdown = null;
            _helpBadge = null;
            _animationOption = null;
            _animationDropdown = null;
            _autoTipsToggle = null;
            _customTextInput = null;
            _intervalSlider = null;
            _sizeSlider = null;
            _bubbleSizeSlider = null;
            _volumeSlider = null;
            _frameSlider = null;
            _intervalInput = null;
            _sizeInput = null;
            _bubbleSizeInput = null;
            _volumeInput = null;
            _frameInput = null;
        }

        /// <summary>
        /// Retitles the prefab's top bar and points its close button at us. The bar
        /// already carries UIFactory's Drag behaviour, so the window is draggable
        /// exactly the way Besiege's own windows are.
        /// </summary>
        private void SetUpTopBar()
        {
            Transform topBar = _window.FindChild("TopBar");
            if (topBar == null)
            {
                return;
            }

            // uGUI draws siblings in order, and a tooltip hanging below the bar
            // reaches over the rows. Nothing else in the window overlaps the bar, so
            // moving it to the end changes only that.
            topBar.SetAsLastSibling();

            // Numbered past the first, so that two windows open at once say which
            // assistant each belongs to. The number is green and the word is not,
            // so the digits carry the difference between the two windows and the
            // eye lands on them rather than reading the whole title twice.
            Transform title = topBar.FindChild("Text");
            if (title != null)
            {
                // Markup goes on after the upper-casing, not through it: Unity's
                // rich text tags are lower case only, and a capitalised one is
                // printed rather than obeyed.
                string name = BesiegeSkin.Caption("Assistant");
                if (_settings.Id != 0)
                {
                    name += " " + Green(_settings.Id.ToString(
                        System.Globalization.CultureInfo.InvariantCulture));
                }
                Text titleText = UIF.Caption(title.gameObject, name, TitleFontSize,
                                             TextAnchor.MiddleCenter);
                if (titleText != null)
                {
                    // The prefab's own setting decides whether that tag is text or
                    // markup, and this one is ours to say.
                    titleText.supportRichText = true;
                }
            }

            Transform close = topBar.FindChild("CloseButton");
            if (close == null)
            {
                return;
            }
            RectTransform closeRect = close as RectTransform;
            UIF.OnClick(close.gameObject, delegate { SetPanelVisible(false); });
            AddTooltip(topBar, closeRect, "Close");

            // These live up here beside the close button rather than down among the
            // rows: they act on the assistant as a whole, the way closing does, not
            // on a setting. Slots are counted leftwards from the X and assigned in
            // LayoutTopBarButtons, because the row re-flows -- see there.
            _closeButton = closeRect;
            _topBar = topBar;

            _binButton = AddTopBarButton(topBar, closeRect, 1, "TurnOff",
                                         UIBuilder.TrashSprite(), delegate
            {
                if (HideClicked != null) { HideClicked(); }
            });
            AddTooltip(topBar, _binButton, RemoveHint);

            // The same bin again, in the red the close button letters its X with, for
            // clearing out every assistant that was added. It is only there while
            // there is something for it to clear.
            _binAllButton = AddTopBarButton(topBar, closeRect, 1, "RemoveOthers",
                                            UIBuilder.TrashSprite(), DangerTint(closeRect),
                                            delegate
            {
                if (RemoveOthersClicked != null) { RemoveOthersClicked(); }
            });
            AddTooltip(topBar, _binAllButton, "Remove every assistant\nexcept the original");

            _addButton = AddTopBarButton(topBar, closeRect, 2, "Add",
                                         UIBuilder.PlusSprite(), delegate
            {
                if (AddClicked != null) { AddClicked(); }
            });
            AddTooltip(topBar, _addButton, "Add another assistant\nlike this one");
            BuildAddWarning(topBar);

            LayoutTopBarButtons();

            // The other corner, away from the three that act on the assistant
            // itself: these two act on what it is made of and where it stands.
            RectTransform reload = AddTopBarButton(topBar, closeRect, -1, "Reload",
                                                   UIBuilder.ReloadSprite(), delegate
            {
                if (ReloadClicked != null) { ReloadClicked(); }
            });
            AddTooltip(topBar, reload, "Reload the mod\n(characters and tips)");

            RectTransform recentre = AddTopBarButton(topBar, closeRect, -2, "Reset",
                                                     UIBuilder.RecentreSprite(), delegate
            {
                if (ResetClicked != null) { ResetClicked(); }
            });
            AddTooltip(topBar, recentre, "Reset this assistant\n(settings and position)");

            RectTransform die = AddTopBarButton(topBar, closeRect, -3, "Randomize",
                                                UIBuilder.DieSprite(), delegate
            {
                if (RandomizeClicked != null) { RandomizeClicked(); }
            });
            AddTooltip(topBar, die, "Randomise every\nassistant's settings");
        }

        /// <summary>
        /// Whether this assistant has company. The button that clears the others out
        /// exists only while they do, so this re-flows the right-hand group.
        /// </summary>
        public void SetHasOthers(bool hasOthers)
        {
            if (_hasOthers == hasOthers)
            {
                return;
            }
            _hasOthers = hasOthers;
            LayoutTopBarButtons();
        }

        /// <summary>
        /// Deals out the right-hand group's places, nearest the close button first.
        /// The order is fixed -- clear-all, bin, add -- and only whether the first of
        /// them is dealt in at all changes, so the icons keep their spacing and the
        /// two that stay simply shuffle along one place.
        /// </summary>
        private void LayoutTopBarButtons()
        {
            if (_closeButton == null)
            {
                return;
            }
            int slot = 1;
            if (_binAllButton != null)
            {
                _binAllButton.gameObject.SetActive(_hasOthers);
                if (_hasOthers)
                {
                    PlaceTopBarButton(_topBar, _closeButton, _binAllButton, slot++);
                    FollowWithTooltip(_binAllButton);
                }
            }
            if (_binButton != null)
            {
                PlaceTopBarButton(_topBar, _closeButton, _binButton, slot++);
                FollowWithTooltip(_binButton);
            }
            if (_addButton != null)
            {
                PlaceTopBarButton(_topBar, _closeButton, _addButton, slot++);
                FollowWithTooltip(_addButton);
            }
        }

        /// <summary>Wraps a run of text in the green tips name things in.</summary>
        private static string Green(string text)
        {
            return "<color=#" + TermColour + ">" + text + "</color>";
        }

        /// <summary>
        /// An "RRGGBB" string as a colour, so a shade written once for rich-text
        /// markup can also be handed to a label that has no markup in it.
        /// </summary>
        private static Color Hex(string rrggbb)
        {
            int packed;
            if (!int.TryParse(rrggbb, System.Globalization.NumberStyles.HexNumber,
                              System.Globalization.CultureInfo.InvariantCulture, out packed))
            {
                return Color.white;
            }
            return new Color(((packed >> 16) & 0xFF) / 255f,
                             ((packed >> 8) & 0xFF) / 255f,
                             (packed & 0xFF) / 255f, 1f);
        }

        /// <summary>
        /// The red Besiege letters the close button's X in, read off that X rather
        /// than mixed here: it is the game's own colour for "this one is different",
        /// and one place decides what that is.
        /// </summary>
        private static Color DangerTint(RectTransform close)
        {
            if (close != null)
            {
                Text glyph = close.GetComponentInChildren<Text>(true);
                if (glyph != null)
                {
                    return glyph.color;
                }
            }
            return new Color(0.85f, 0.25f, 0.28f, 1f);
        }

        /// <summary>
        /// Hangs one of Besiege's tooltips off a control.
        ///
        /// UIFactory splits the two halves. `Text Tooltip (Vis Only)` is the panel
        /// alone -- background, label, pointing triangle -- with no behaviour on it;
        /// `Besiege.UI.Bridge.Tooltip` is the handler, and it goes on the control
        /// being hovered, with <c>TooltipParent</c> pointed at the panel.
        ///
        /// The panel is parented to the bar rather than to the button it explains.
        /// A button's hover animation scales the button, and a child would be scaled
        /// with it -- which is exactly when the tooltip is on screen. The handler
        /// only fades and slides the panel from wherever it was authored, so nothing
        /// else depends on whose child it is.
        /// </summary>
        private void AddTooltip(Transform parent, RectTransform target, string text)
        {
            AddTooltip(parent, target, target == null ? Vector2.zero : target.anchorMin, text);
        }

        /// <param name="anchor">
        /// Where in the parent to pin the panel. The target's own anchor is right
        /// when the two are siblings, but not when the target is buried in a row: the
        /// window is resized after this runs, and a panel anchored to the middle of
        /// the content would slide by half of whatever the height changed by. Rows
        /// hang from the top, so anything among them should too.
        /// </param>
        private void AddTooltip(Transform parent, RectTransform target, Vector2 anchor,
                                string text)
        {
            RectTransform rect = BuildTooltipPanel(parent, anchor, text);
            if (target == null || rect == null)
            {
                return;
            }

            Besiege.UI.Bridge.Tooltip tip;
            try
            {
                tip = target.gameObject.AddComponent<Besiege.UI.Bridge.Tooltip>();
            }
            catch (Exception e)
            {
                Log.Warn("Could not attach a tooltip: " + e.Message);
                UnityEngine.Object.Destroy(rect.gameObject);
                return;
            }
            tip.TooltipParent = rect;
            tip.Triangle = FindDeep(rect, "Triangle");
            tip.Direction = Besiege.UI.Bridge.Tooltip.Dir.Down;

            // OnValidate is what applies Direction -- it anchors and rotates the
            // triangle to the side the panel appears on -- and Unity only calls it in
            // the editor, so in a build it has to be called by hand. It also collects
            // the panel's CanvasRenderers and hides it, which is why nothing here
            // dims the panel itself.
            tip.OnValidate();

            PlaceTooltip(rect, target, false);
        }

        /// <summary>
        /// The panel half of a tooltip: background, label and triangle, sized to the
        /// words. Nothing is attached to it and nothing shows it -- that is the
        /// caller's, because not every panel here is driven by hovering.
        /// </summary>
        private RectTransform BuildTooltipPanel(Transform parent, Vector2 anchor, string text)
        {
            return BuildTooltipPanel(parent, anchor, text, 0f);
        }

        /// <param name="reserve">
        /// Width to keep clear at the right-hand end, for a caller that puts a
        /// control there. Done here rather than by widening the panel afterwards
        /// because this is where the panel's width is decided at all, and a width
        /// written over a fitter would not survive the next layout pass.
        ///
        /// Which of the two ways it is done matters. UI Factory's tooltip carries a
        /// VerticalLayoutGroup and a ContentSizeFitter, so it never reaches the
        /// manual branch below and the panel is drawn tight around the words -- ask
        /// it for a clear right-hand end by widening the group's right padding, which
        /// is the only instruction a self-sizing panel takes. Setting the width
        /// instead does nothing at all, which is how the tick ended up on top of the
        /// text.
        /// </param>
        private RectTransform BuildTooltipPanel(Transform parent, Vector2 anchor, string text,
                                                float reserve)
        {
            GameObject visual = UIF.Spawn(UIF.TooltipPrefab, parent);
            if (visual == null)
            {
                return null;
            }
            visual.name = "Tooltip";
            RectTransform rect = UIF.Rect(visual);

            // Anchor the panel where the control is anchored, keeping the size the
            // prefab came with. The window is resized after this runs, and two things
            // anchored to the same corner move together when it is.
            Vector2 size = rect.rect.size;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.sizeDelta = size;

            Text label = UIF.Caption(visual, BesiegeSkin.Caption(text), TooltipFontSize,
                                     TextAnchor.MiddleCenter);

            // Size the panel to the words, unless it sizes itself -- the same
            // fixed-width-label trap as the dropdown, and the same answer: stretch
            // the label to whatever the panel ends up being.
            if (label != null && visual.GetComponent<ContentSizeFitter>() == null)
            {
                // Two ways to get a second line: a break written into the text, for
                // an aside that reads better under the thing it qualifies, and
                // wrapping, for anything too long to sit on one line at all.
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.verticalOverflow = VerticalWrapMode.Overflow;

                float oneLine = LineHeight(label);
                float width = Mathf.Max(rect.sizeDelta.x,
                    Mathf.Min(label.preferredWidth + TooltipPadding * 2f + reserve,
                              MaxTooltipWidth));
                rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);

                // The label is stretched to the panel, so pulling its right edge in
                // re-centres the words in what is left rather than leaving them
                // under whatever the caller is about to put there.
                RectTransform labelRect = UIF.Rect(label.gameObject);
                UIF.Stretch(labelRect, TooltipPadding, 0f);
                if (reserve > 0f)
                {
                    labelRect.offsetMax = new Vector2(-(TooltipPadding + reserve),
                                                      labelRect.offsetMax.y);
                }

                // Only now: how tall the text is depends on how wide the label ended
                // up, which is what decides where a long line wraps.
                float grow = Mathf.Max(0f, label.preferredHeight - oneLine);
                rect.sizeDelta = new Vector2(width, rect.sizeDelta.y + grow);
            }
            else if (reserve > 0f)
            {
                Pad(visual, 0, Mathf.RoundToInt(reserve));
            }

            return rect;
        }

        /// <summary>
        /// Widens a self-sizing panel's layout padding, which both makes it bigger
        /// and keeps its contents out of the space added.
        ///
        /// A new RectOffset rather than an edit of the one that is there: the setter
        /// is what marks the layout dirty, and writing through the existing object
        /// changes the numbers without anything noticing.
        /// </summary>
        private static void Pad(GameObject panel, int vertical, int right)
        {
            LayoutGroup group = panel.GetComponent<LayoutGroup>();
            if (group == null)
            {
                return;
            }
            RectOffset was = group.padding;
            group.padding = new RectOffset(was.left, was.right + right,
                                           was.top + vertical, was.bottom + vertical);
        }

        /// <summary>
        /// The two warnings the "+" hangs over itself: the question asked once there
        /// are plenty of assistants, and the refusal at the ceiling.
        ///
        /// Tooltips rather than something the assistant says, and above the button
        /// rather than below it, because they answer a click on that button and have
        /// to be read as belonging to it -- the row's other tooltips hang below, so
        /// these going the other way is what marks them as answers rather than
        /// labels. Red for the same reason the second bin is red, and read off the
        /// same X.
        ///
        /// Neither is driven by <see cref="Besiege.UI.Bridge.Tooltip"/>: that handler
        /// opens on hover, and these have to open on a click and on nothing else.
        /// Only the triangle needs the handler's arithmetic, which is two lines --
        /// Dir.Up anchors it to the panel's bottom edge and turns it 180 degrees.
        /// </summary>
        private void BuildAddWarning(Transform parent)
        {
            if (_addButton == null)
            {
                return;
            }
            // Only the question is answerable, so only the question leaves room for
            // a tick. The refusal is not a choice, and a tick beside it would be
            // offering to do the thing it has just said it will not do.
            _addQuestion = BuildAddPopup(parent, "AddManyWarning", AddManyHint,
                                         AddTickReserve);
            _addFullNote = BuildAddPopup(parent, "AddFullWarning", AddFullHint, 0f);

            AddPopupTick(_addQuestion, delegate
            {
                if (AddAnywayClicked != null) { AddAnywayClicked(); }
            });
        }

        private RectTransform BuildAddPopup(Transform parent, string name, string text,
                                            float reserve)
        {
            RectTransform panel = BuildTooltipPanel(parent, _addButton.anchorMin, text,
                                                    reserve);
            if (panel == null)
            {
                return null;
            }
            panel.gameObject.name = name;

            Text label = panel.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.color = DangerTint(_closeButton);
            }

            RectTransform triangle = FindDeep(panel, "Triangle");
            if (triangle != null)
            {
                triangle.anchorMin = triangle.anchorMax = new Vector2(0.5f, 0f);
                triangle.localRotation = Quaternion.Euler(0f, 0f, 180f);
            }

            PlaceTooltip(panel, _addButton, true);
            panel.gameObject.SetActive(false);
            return panel;
        }

        /// <summary>
        /// Puts a tick in the space the panel was built with at its right-hand end.
        ///
        /// Placed inside the panel's "Background", not inside the panel itself. The
        /// two are not the same box: the prefab's root is a bare holder, and the
        /// bubble you see is a child of it stretched to (0,0)-(1,1) with a size
        /// delta of 40 by 18 -- so it reaches twenty pixels past the root on each
        /// side, and nine above and below. Anchor to the root and the tick lands
        /// thirty-six pixels short of the bubble's right edge, in a box nine pixels
        /// shorter than the one it looks like it is in. Anchor to the bubble and
        /// "against the right edge, halfway up" means what it says.
        ///
        /// Found by name, the way the triangle already is. The numbers above were
        /// read out of UI Factory's own bundle; see docs/MODDING-NOTES.md.
        ///
        /// White, where the words are red: the red is the warning, and the tick is
        /// the way past it. A red tick would read as the dangerous option when it is
        /// the only option the panel offers.
        /// </summary>
        private void AddPopupTick(RectTransform panel, Action onClick)
        {
            if (panel == null)
            {
                return;
            }
            RectTransform bubble = FindDeep(panel, "Background");
            if (bubble == null)
            {
                bubble = panel;
            }

            GameObject button = UIF.Spawn(UIF.IconButtonPrefab, bubble);
            if (button == null)
            {
                return;
            }
            button.name = "AddAnyway";

            // Height, not width: the tick with clear air above and below it. Two
            // lines of text already give more than this, so it does nothing today
            // and matters if the question ever shortens to one.
            GrowFor(panel, bubble, AddTickSize + TooltipPadding * 2f);

            RectTransform rect = UIF.Rect(button);
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(AddTickSize, AddTickSize);
            rect.anchoredPosition = new Vector2(-TooltipPadding, 0f);

            Image face = SetIcon(button, UIBuilder.TickSprite(), Color.white);
            if (face != null && face.gameObject != button)
            {
                RectTransform faceRect = UIF.Rect(face.gameObject);
                faceRect.anchorMin = faceRect.anchorMax = new Vector2(0.5f, 0.5f);
                faceRect.pivot = new Vector2(0.5f, 0.5f);
                faceRect.anchoredPosition = Vector2.zero;
                faceRect.sizeDelta = new Vector2(AddTickSize, AddTickSize);
            }

            UIF.OnClick(button, onClick);
            // Its press animation shrinks it, and a click landing on the edge of a
            // shrunken button misses the button entirely. See UIFactory.
            UIF.KeepClickable(button);
        }

        /// <summary>
        /// Makes a panel tall enough that <paramref name="box"/> -- the bubble drawn
        /// inside it -- has room for something <paramref name="wanted"/> high.
        ///
        /// The shortfall is measured on the box rather than worked out from the
        /// panel, because the two differ by whatever inset the prefab puts between
        /// them, and it is given to the layout where there is one for the same
        /// reason the width is: a panel that sizes itself ignores a height written
        /// straight onto it.
        /// </summary>
        private static void GrowFor(RectTransform panel, RectTransform box, float wanted)
        {
            if (panel == null || box == null)
            {
                return;
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
            float shortfall = wanted - box.rect.height;
            if (shortfall <= 0f)
            {
                return;
            }

            if (panel.GetComponent<LayoutGroup>() != null)
            {
                // Split, so what is inside stays where it was rather than being
                // pushed off centre by room made under it.
                Pad(panel.gameObject, Mathf.CeilToInt(shortfall * 0.5f), 0);
                LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
                return;
            }
            panel.sizeDelta = new Vector2(panel.sizeDelta.x,
                                          panel.sizeDelta.y + shortfall);
        }

        /// <summary>
        /// Says over the "+" that there is no room for another assistant. Placed
        /// again on the way up: the button shuffles along its row as assistants come
        /// and go, and the panel is not its child.
        /// </summary>
        public void WarnCannotAdd(float now)
        {
            ShowAddPopup(_addFullNote, now, AddWarningSeconds);
        }

        /// <summary>
        /// Asks over the "+" whether to go on adding. Answered by the tick, which is
        /// the only way past it -- letting the warning time out leaves the question
        /// unanswered, and clicking the "+" again asks it again.
        /// </summary>
        public void AskToAddAnyway(float now)
        {
            ShowAddPopup(_addQuestion, now, AddQuestionSeconds);
        }

        /// <summary>Takes down whichever warning is up, an answer having arrived.</summary>
        public void DismissAddPopup()
        {
            _addPopupUntil = 0f;
            if (_addPopup != null)
            {
                _addPopup.gameObject.SetActive(false);
                _addPopup = null;
            }
        }

        private void ShowAddPopup(RectTransform panel, float now, float seconds)
        {
            if (panel == null || _addButton == null)
            {
                return;
            }
            DismissAddPopup();
            PlaceTooltip(panel, _addButton, true);
            panel.SetAsLastSibling();
            panel.gameObject.SetActive(true);
            _addPopup = panel;
            _addPopupUntil = now + seconds;
        }

        /// <summary>
        /// Per-frame housekeeping for anything here that is on a clock. Only the
        /// "+" warnings are, and they take themselves down rather than waiting to be
        /// dismissed: the refusal asks nothing of the player, and the question can
        /// be left unanswered, which is a "no".
        /// </summary>
        public void Tick(float now)
        {
            if (_addPopupUntil > 0f && now >= _addPopupUntil)
            {
                DismissAddPopup();
            }
        }

        /// <summary>
        /// Puts a tooltip panel under the control it explains, by measuring where the
        /// panel actually draws rather than by working it out from its rect.
        ///
        /// Working it out is what failed twice. A prefab's outermost rect is not
        /// necessarily the box you see -- the panel may be a child, offset inside it
        /// -- and the triangle hangs outside the panel besides, so an offset derived
        /// from anchors and pivots lands wherever the prefab's own layout happens to
        /// put it. Bounds are the honest measurement: they cover the panel, its
        /// triangle and any offsets between them, whatever the prefab does inside.
        /// </summary>
        /// <param name="above">
        /// Which side of the control the panel sits on. The measurement is the same
        /// either way -- it is the edge of the panel's own bounds that changes, top
        /// for one and bottom for the other.
        /// </param>
        private static void PlaceTooltip(RectTransform panel, RectTransform target, bool above)
        {
            Transform parent = panel.parent;
            if (parent == null)
            {
                return;
            }

            // The panel is hidden (and deactivated) by now; bring it back for the
            // measurement, since bounds of an inactive hierarchy are not to be
            // trusted. The handler activates it again whenever it opens.
            bool wasActive = panel.gameObject.activeSelf;
            panel.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel);

            Bounds box = RectTransformUtility.CalculateRelativeRectTransformBounds(
                parent, panel);

            Rect targetBox = LocalBox(target, parent);

            // Move it by the difference between where the edge that faces the control
            // is and where it should be: centred on the control, its point on the
            // control's edge.
            Vector2 wanted = new Vector2(
                targetBox.center.x,
                above ? targetBox.yMax + TooltipGap : targetBox.yMin - TooltipGap);
            Vector2 actual = new Vector2(
                box.center.x,
                box.center.y + (above ? -box.extents.y : box.extents.y));
            panel.anchoredPosition += wanted - actual;

            panel.gameObject.SetActive(wasActive);
        }

        /// <summary>
        /// How tall one line is in this label, measured rather than worked out from
        /// the font size: the panel's authored height is a line plus its padding, so
        /// this is what says how much taller a second line makes it.
        /// </summary>
        private static float LineHeight(Text label)
        {
            string text = label.text;
            label.text = "X";
            float height = label.preferredHeight;
            label.text = text;
            return height;
        }

        /// <summary>The first descendant with this name, at any depth.</summary>
        private static RectTransform FindDeep(Transform root, string name)
        {
            if (root == null)
            {
                return null;
            }
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name == name)
                {
                    return child as RectTransform;
                }
                RectTransform found = FindDeep(child, name);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        /// <summary>
        /// Places an icon button in the top bar. A positive <paramref name="slot"/>
        /// counts places left of the close button; a negative one counts places
        /// rightwards from the opposite corner, starting at -1, which is set in from
        /// the left edge by as much as the close button is set in from the right.
        ///
        /// Its geometry is copied from the close button rather than worked out from
        /// the bar's size, so the row stays even if UIFactory ever moves or resizes
        /// that button, and every button in the bar is the same size by construction.
        /// </summary>
        private RectTransform AddTopBarButton(Transform topBar, RectTransform close, int slot,
                                              string name, Sprite icon, Action onClick)
        {
            return AddTopBarButton(topBar, close, slot, name, icon, Color.white, onClick);
        }

        /// <param name="tint">
        /// The icon's colour. White for all but one of them, like the close button
        /// beside them: turning an assistant off is a keypress away from being undone,
        /// and a lone red icon in Besiege's top bar reads as an error rather than as a
        /// warning. The one that clears out every added assistant is the exception --
        /// that one is not undoable, and says so.
        /// </param>
        private RectTransform AddTopBarButton(Transform topBar, RectTransform close, int slot,
                                              string name, Sprite icon, Color tint,
                                              Action onClick)
        {
            if (close == null || icon == null)
            {
                return null;
            }
            GameObject button = UIF.Spawn(UIF.IconButtonPrefab, topBar);
            if (button == null)
            {
                return null;
            }
            button.name = name;
            Image face = SetIcon(button, icon, tint);

            Rect closeBox = LocalBox(close, topBar);
            float side = Mathf.Min(closeBox.width, closeBox.height) * TopBarIconFraction;

            // The prefab's icon fills the whole face. Left at that, these dwarf the
            // "X" next door, which is a letter with a letter's white space around it,
            // so the icon is drawn at the height of that X instead.
            if (face != null && face.gameObject != button)
            {
                RectTransform faceRect = UIF.Rect(face.gameObject);
                faceRect.anchorMin = faceRect.anchorMax = new Vector2(0.5f, 0.5f);
                faceRect.pivot = new Vector2(0.5f, 0.5f);
                faceRect.anchoredPosition = Vector2.zero;
                faceRect.sizeDelta = new Vector2(side, side);
            }
            UIF.OnClick(button, onClick);

            RectTransform rect = UIF.Rect(button);
            PlaceTopBarButton(topBar, close, rect, slot);
            return rect;
        }

        /// <summary>
        /// Puts a top-bar button in its place. Separate from making it, because the
        /// right-hand group re-flows: the button that clears out added assistants is
        /// only there while there are any, and the rest shuffle along when it comes
        /// and goes.
        /// </summary>
        private void PlaceTopBarButton(Transform topBar, RectTransform close,
                                       RectTransform rect, int slot)
        {
            if (rect == null || close == null)
            {
                return;
            }
            Rect closeBox = LocalBox(close, topBar);
            float side = Mathf.Min(closeBox.width, closeBox.height) * TopBarIconFraction;

            // Spaced by the icons rather than by the close button's slot. That slot
            // is generous -- it holds a letter with room around it -- and stepping by
            // its full width left the icons strung out across the bar instead of
            // grouped in the corner. The button is made as wide as the step, so
            // neighbours meet exactly and no two of them want the same click; it
            // keeps the close button's height so that every button has its bottom
            // edge in the same place, and so do the tooltips hanging off them.
            float step = side * (1f + TopBarIconSpacing);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(step, closeBox.height);

            if (slot > 0)
            {
                rect.anchorMin = rect.anchorMax = close.anchorMin;
                CentreAt(rect, closeBox.center - new Vector2(slot * step, 0f));
                return;
            }

            // The other corner. Anchored to the left edge so it stays there when the
            // window is sized to its rows, and set in from that edge by the same
            // margin the close button leaves on the right, so the bar reads as even.
            RectTransform bar = topBar as RectTransform;
            if (bar == null)
            {
                return;
            }
            Rect barBox = bar.rect;

            // Mirror the gap the eye actually sees, which is from the bar's edge to
            // the X *drawn* on the close button -- not to that button's box. The box
            // is a generous slot around a narrow letter, so mirroring it put these
            // icons hard against the window's edge while the X sat well clear of the
            // other one. The letter's width is the only part of this that has to be
            // asked for rather than measured; without it, fall back to mirroring the
            // button's centre, which is the same thing for an icon of our own size.
            float glyphHalf = side * 0.5f;
            Text glyph = close.GetComponentInChildren<Text>(true);
            if (glyph != null && glyph.preferredWidth > 0f)
            {
                glyphHalf = Mathf.Min(glyph.preferredWidth * 0.5f, closeBox.width * 0.5f);
            }
            float inkGap = barBox.xMax - (closeBox.center.x + glyphHalf);

            rect.anchorMin = rect.anchorMax = new Vector2(0f, close.anchorMin.y);
            CentreAt(rect, new Vector2(
                barBox.xMin + inkGap + side * 0.5f + step * (-slot - 1),
                closeBox.center.y));
        }

        /// <summary>
        /// Moves a button's tooltip back under it.
        ///
        /// The panel is not a child of the button -- it cannot be, or the button's
        /// hover animation would scale it -- so it does not follow when the button
        /// moves. Anything that re-places a button has to re-place this too, or the
        /// row shuffles along and the tooltips stay pointing at where things used to
        /// be. The handler on the button knows which panel is its own.
        /// </summary>
        private static void FollowWithTooltip(RectTransform button)
        {
            if (button == null)
            {
                return;
            }
            Besiege.UI.Bridge.Tooltip tip =
                button.GetComponent<Besiege.UI.Bridge.Tooltip>();
            if (tip != null && tip.TooltipParent != null)
            {
                PlaceTooltip(tip.TooltipParent, button, false);
            }
        }

        /// <summary>A rect's box, in some ancestor's local space, ignoring its children.</summary>
        private static Rect LocalBox(RectTransform rect, Transform space)
        {
            Vector3[] corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector3 a = space.InverseTransformPoint(corners[0]);
            Vector3 b = space.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y),
                                   Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        /// <summary>
        /// Moves a rect so its centre lands on a point in its parent's space. For a
        /// rect anchored to a point (anchorMin == anchorMax) and pivoted in the
        /// middle, which is how this file builds anything it places itself.
        /// </summary>
        private static void CentreAt(RectTransform rect, Vector2 point)
        {
            RectTransform parent = rect.parent as RectTransform;
            if (parent == null)
            {
                return;
            }
            Rect area = parent.rect;
            rect.anchoredPosition = point - new Vector2(
                area.xMin + rect.anchorMin.x * area.width,
                area.yMin + rect.anchorMin.y * area.height);
        }

        /// <summary>Creates a full-width row at the current cursor and advances it.</summary>
        private RectTransform NewRow(ref float y, float height)
        {
            RectTransform row = UIBuilder.CreateRect("Row", _content);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.offsetMin = new Vector2(0f, 0f);
            row.offsetMax = new Vector2(0f, 0f);
            row.anchoredPosition = new Vector2(0f, y);
            UIBuilder.SetSize(row, 0f, height);
            y -= height + RowGap;
            return row;
        }

        /// <summary>A caption in the left column of a row.</summary>
        private Text AddRowLabel(RectTransform row, string caption)
        {
            GameObject text = UIF.Spawn(UIF.TextPrefab, row);
            Text label = UIF.Caption(text, BesiegeSkin.Caption(caption), ButtonFontSize,
                                     TextAnchor.MiddleLeft);
            if (label != null)
            {
                label.raycastTarget = false;
                UIF.Span(label.rectTransform, 0f, LabelFraction);
            }
            return label;
        }

        /// <summary>
        /// A "?" in a dashed ring after a row's label, explaining something about the
        /// row that the row itself cannot say.
        ///
        /// Placed after the label's text rather than at a fixed offset, so it sits
        /// against the word however long the word is. The ring is drawn; the mark is
        /// set in the game's font, which puts it in the same hand as the label it
        /// follows.
        /// </summary>
        private void AddHelpBadge(RectTransform row, Text label, string tooltip)
        {
            Sprite ring = UIBuilder.HelpRingSprite();
            if (row == null || label == null || ring == null)
            {
                return;
            }

            RectTransform rect = UIBuilder.CreateRect("Help", row);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(HelpBadgeSize, HelpBadgeSize);
            rect.anchoredPosition = new Vector2(label.preferredWidth + HelpBadgeGap, 0f);

            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = ring;
            image.color = label.color;
            image.preserveAspect = true;
            // The ring is what the pointer has to find: the label beside it is not a
            // raycast target, and neither is the mark inside it.
            image.raycastTarget = true;

            Text mark = UIF.Caption(UIF.Spawn(UIF.TextPrefab, rect), "?",
                                    HelpMarkFontSize, TextAnchor.MiddleCenter);
            if (mark != null)
            {
                mark.color = label.color;
                mark.raycastTarget = false;
                UIF.Stretch(mark.rectTransform, 0f, 0f);
            }

            // Parented to the content rather than to the row: a panel hanging below
            // this row overlaps the next one, and a row built later draws over its
            // own siblings' children. RaiseTooltips puts it in front at the end.
            AddTooltip(_content, rect, new Vector2(0f, 1f), tooltip);

            _helpBadge = rect.gameObject;
            UpdateHelpBadge();
        }

        /// <summary>
        /// Shows the "?" only while there is one character installed.
        ///
        /// It exists to say that more can be had; somebody with a second one has
        /// evidently found that out already, and a hint that stays after it has been
        /// taken is just something else in the way of the word it follows.
        /// </summary>
        private void UpdateHelpBadge()
        {
            if (_helpBadge == null)
            {
                return;
            }
            bool wanted = _installedCharacters == null || _installedCharacters.Count <= 1;
            if (_helpBadge.activeSelf != wanted)
            {
                _helpBadge.SetActive(wanted);
            }
        }

        /// <summary>
        /// Moves every tooltip panel among the rows to the end of the content, so
        /// each is drawn over the rows it hangs across. uGUI draws siblings in order
        /// and the rows are built top down, so a tooltip is otherwise behind
        /// everything built after the row it belongs to.
        /// </summary>
        private void RaiseTooltips()
        {
            if (_content == null)
            {
                return;
            }
            for (int i = _content.childCount - 1; i >= 0; i--)
            {
                Transform child = _content.GetChild(i);
                if (child.name == "Tooltip")
                {
                    child.SetAsLastSibling();
                }
            }
        }

        /// <summary>A full-width caption introducing the row beneath it.</summary>
        private void AddCaptionRow(ref float y, string caption)
        {
            RectTransform row = NewRow(ref y, RowHeight * 0.8f);
            GameObject text = UIF.Spawn(UIF.TextPrefab, row);
            Text label = UIF.Caption(text, BesiegeSkin.Caption(caption), ButtonFontSize,
                                     TextAnchor.MiddleLeft);
            if (label != null)
            {
                label.raycastTarget = false;
                UIF.Span(label.rectTransform, 0f, 1f);
            }
        }

        /// <summary>
        /// A full-width free-text box. Unlike the numeric boxes beside the sliders
        /// this accepts anything, so validation is off and the placeholder explains
        /// what an empty box means.
        /// </summary>
        private UnityEngine.UI.InputField AddTextRow(ref float y, string placeholder,
                                                     string value, Action<string> onChanged)
        {
            RectTransform row = NewRow(ref y, RowHeight);
            GameObject box = UIF.Spawn(UIF.InputFieldPrefab, row);
            if (box == null)
            {
                return null;
            }
            box.name = "CustomText";
            UIF.Span(UIF.Rect(box), 0f, 1f);
            UIF.KeepClickable(box);

            UnityEngine.UI.InputField input = box.GetComponent<UnityEngine.UI.InputField>();
            if (input == null)
            {
                return null;
            }

            input.characterValidation = UnityEngine.UI.InputField.CharacterValidation.None;
            input.lineType = UnityEngine.UI.InputField.LineType.SingleLine;
            input.characterLimit = 240;
            if (input.textComponent != null)
            {
                input.textComponent.alignment = TextAnchor.MiddleLeft;
            }

            Text hint = input.placeholder as Text;
            if (hint != null)
            {
                Besiege.UI.Behaviours.Translator translator =
                    hint.GetComponent<Besiege.UI.Behaviours.Translator>();
                if (translator != null)
                {
                    UnityEngine.Object.Destroy(translator);
                }
                hint.text = placeholder;
                hint.alignment = TextAnchor.MiddleLeft;
            }

            input.text = value == null ? "" : value;

            if (onChanged != null)
            {
                Action<string> captured = onChanged;
                input.onEndEdit.AddListener(delegate(string typed)
                {
                    if (!_refreshing) { captured(typed); }
                });
            }
            return input;
        }

        /// <summary>A full-width Besiege toggle, label included.</summary>
        private Toggle AddToggleRow(ref float y, string caption, Action<bool> onChanged)
        {
            RectTransform row = NewRow(ref y, RowHeight);
            GameObject go = UIF.Spawn(UIF.TogglePrefab, row);
            if (go == null)
            {
                return null;
            }
            go.name = caption;
            UIF.Caption(go, BesiegeSkin.Caption(caption), ButtonFontSize, TextAnchor.MiddleCenter);
            UIF.Span(UIF.Rect(go), 0f, 1f);

            // A toggle is lit artwork across the whole row, so the band its press
            // animation shrinks away from the pointer -- a few percent of the width
            // -- is a good twenty pixels of the thing the player is aiming at. Rows
            // are RowGap apart and nothing sits beside this one.
            UIF.KeepClickable(go);

            // Besiege's toggle is a button that lights up rather than a checkbox in
            // a margin -- its checkmark covers the whole control -- so the label
            // stays centred, and only needs widening from the prefab's fixed 160px
            // so the longer captions here are not clipped.
            Transform label = go.transform.FindChild("Text");
            if (label != null)
            {
                UIF.Stretch(label as RectTransform, 10f, 4f);
            }

            Toggle toggle = go.GetComponent<Toggle>();
            if (toggle != null && onChanged != null)
            {
                Action<bool> captured = onChanged;
                toggle.onValueChanged.AddListener(delegate(bool on)
                {
                    if (!_refreshing) { captured(on); }
                });
            }
            return toggle;
        }

        /// <summary>
        /// Label, Besiege slider, and an editable box showing the value.
        ///
        /// The slider spans <paramref name="sliderMin"/>..<paramref name="sliderMax"/>
        /// -- the range worth having fine control over -- while the box accepts
        /// anything up to the setting's hard limits, which are wider. Typing a value
        /// past the slider's reach is allowed; the slider simply parks at its end and
        /// the real value is kept.
        /// </summary>
        private UnityEngine.UI.Slider AddSliderRow(ref float y, string caption,
                                                   float sliderMin, float sliderMax,
                                                   float hardMin, float hardMax,
                                                   float step, string format, float displayScale,
                                                   float value,
                                                   out UnityEngine.UI.InputField valueInput,
                                                   Action<float> onChanged)
        {
            RectTransform row = NewRow(ref y, RowHeight);
            AddRowLabel(row, caption);
            valueInput = null;

            GameObject go = UIF.Spawn(UIF.SliderPrefab, row);
            UnityEngine.UI.Slider slider = go != null
                ? go.GetComponent<UnityEngine.UI.Slider>()
                : null;
            if (go != null)
            {
                go.name = caption;
                UIF.Span(UIF.Rect(go), LabelFraction + 0.02f, 0.76f);
            }

            GameObject box = UIF.Spawn(UIF.InputFieldPrefab, row);
            UnityEngine.UI.InputField input = box != null
                ? box.GetComponent<UnityEngine.UI.InputField>()
                : null;
            if (box != null)
            {
                box.name = caption + " value";
                UIF.Span(UIF.Rect(box), 0.78f, 1f);

                // The slider beside it stops at 0.76, which leaves more room than
                // this reaches into. The slider itself is left alone: it acts on the
                // press and on dragging, neither of which cares where the pointer is
                // when the button comes back up.
                UIF.KeepClickable(box);
            }

            Action<float> captured = onChanged;

            if (slider != null)
            {
                slider.minValue = sliderMin;
                slider.maxValue = sliderMax;
                slider.wholeNumbers = false;
                slider.value = Mathf.Clamp(value, sliderMin, sliderMax);

                if (captured != null)
                {
                    slider.onValueChanged.AddListener(delegate(float v)
                    {
                        if (_refreshing)
                        {
                            return;
                        }
                        // Snap only what the slider produces. A typed value is taken
                        // as given -- rounding someone's "7" to "5" is obnoxious.
                        float snapped = step > 0f ? Mathf.Round(v / step) * step : v;
                        captured(Mathf.Clamp(snapped, hardMin, hardMax));
                    });
                }
            }

            if (input != null)
            {
                if (input.textComponent != null)
                {
                    input.textComponent.alignment = TextAnchor.MiddleCenter;
                }
                input.characterValidation = UnityEngine.UI.InputField.CharacterValidation.Decimal;
                input.characterLimit = 9;
                input.text = FormatValue(value, format, displayScale);

                if (captured != null)
                {
                    // onEndEdit, not onValueChanged: committing on every keystroke
                    // would apply "1" while someone is still typing "150".
                    input.onEndEdit.AddListener(delegate(string typed)
                    {
                        if (_refreshing)
                        {
                            return;
                        }
                        float parsed;
                        if (TryParseValue(typed, displayScale, out parsed))
                        {
                            captured(Mathf.Clamp(parsed, hardMin, hardMax));
                        }
                        else
                        {
                            RefreshPanel();   // unparseable: put the real value back
                        }
                    });
                }
                valueInput = input;
            }

            return slider;
        }

        private static string FormatValue(float value, string format, float displayScale)
        {
            return (value * displayScale).ToString(format,
                System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Reads a typed value leniently: a stray unit suffix, spaces, or a comma
        /// used as the decimal separator should not lose someone's edit.
        /// </summary>
        private static bool TryParseValue(string typed, float displayScale, out float value)
        {
            value = 0f;
            if (typed == null)
            {
                return false;
            }

            System.Text.StringBuilder cleaned = new System.Text.StringBuilder();
            for (int i = 0; i < typed.Length; i++)
            {
                char c = typed[i];
                if (char.IsDigit(c) || c == '.' || (c == '-' && cleaned.Length == 0))
                {
                    cleaned.Append(c);
                }
                else if (c == ',')
                {
                    cleaned.Append('.');
                }
            }
            if (cleaned.Length == 0)
            {
                return false;
            }

            float parsed;
            if (!float.TryParse(cleaned.ToString(),
                                System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture,
                                out parsed))
            {
                return false;
            }

            value = displayScale != 0f ? parsed / displayScale : parsed;
            return true;
        }


        /// <summary>
        /// Label plus UIFactory's Option control -- the &lt; value &gt; cycler Besiege
        /// uses in the block mapper for a choice between named alternatives.
        /// </summary>
        /// <summary>
        /// Label plus a themed dropdown: the current choice, and a scrollable list
        /// of all of them on a click.
        ///
        /// This is UIFactory's "Text Dropdown", which is a stock
        /// UnityEngine.UI.Dropdown wearing Besiege's skin -- so the list, its
        /// scrolling and its click-outside-to-close all come for free. Returns null
        /// if the prefab is missing or is not a Dropdown, and the caller falls back
        /// to the arrow selector rather than leaving the row empty.
        /// </summary>
        private UnityEngine.UI.Dropdown AddDropdown(Transform parent, string caption,
                                                    Action<int> onChanged)
        {
            GameObject go = UIF.Spawn(UIF.DropdownPrefab, parent);
            if (go == null)
            {
                return null;
            }

            UnityEngine.UI.Dropdown dropdown = go.GetComponent<UnityEngine.UI.Dropdown>();
            if (dropdown == null)
            {
                UnityEngine.Object.Destroy(go);
                return null;
            }

            go.name = caption;

            // The whole control opens the list, and its artwork runs to its edges.
            // Only the closed control: the rows of the open list are cloned from the
            // template by uGUI, and they tile, so a click target reaching past one
            // of them would reach into its neighbours.
            UIF.KeepClickable(go);

            // Two labels to style, not one: the caption showing the current choice,
            // and the item template, which is cloned for every row in the list.
            UIF.Style(dropdown.captionText, ButtonFontSize, TextAnchor.MiddleLeft);
            UIF.Style(dropdown.itemText, ButtonFontSize, TextAnchor.MiddleLeft);

            // Both labels are fixed-width rects authored for the prefab's own width,
            // so once the control is stretched to this row they no longer line up
            // with it -- the caption hangs off the left of its background, and a row
            // in the list loses its first letter to the viewport's edge. Stretching
            // them makes the text follow the control, and the inset keeps it off the
            // edge. The caption leaves the chevron its corner.
            FitLabel(dropdown.captionText, DropdownCaptionInset, RowHeight);
            FitLabel(dropdown.itemText, DropdownTextInset, DropdownTextInset);

            MakeListOpaque(dropdown);
            GrowListRowsRightwards(dropdown);

            Action<int> captured = onChanged;
            if (captured != null)
            {
                dropdown.onValueChanged.AddListener(delegate(int index)
                {
                    if (!_refreshing)
                    {
                        captured(index);
                    }
                });
            }
            return dropdown;
        }

        /// <summary>
        /// A row offering both ways of choosing: arrows to step one at a time, and a
        /// list to jump straight to something.
        ///
        /// The two are one control as far as the player is concerned, and they are
        /// built from the real `Options` prefab plus a dropdown sitting in the slot
        /// its own label occupies. Doing it that way rather than drawing arrows by
        /// hand means the arrows are the genuine article -- right sprite, right size,
        /// right hover -- and every row built this way lines up with every other one
        /// without a single measurement.
        ///
        /// Both controls report the same index and are kept saying the same thing by
        /// the populate pass, so it does not matter which one the player uses.
        /// </summary>
        private void AddPickerRow(ref float y, string caption, string help,
                                  Action<int> onChanged,
                                  out Besiege.UI.Bridge.Option arrows,
                                  out UnityEngine.UI.Dropdown list)
        {
            RectTransform row = NewRow(ref y, RowHeight);
            Text label = AddRowLabel(row, caption);
            if (help != null)
            {
                AddHelpBadge(row, label, help);
            }

            arrows = AddSelector(row, caption, onChanged);
            if (arrows == null)
            {
                // No selector prefab: the list on its own is still a working row.
                list = AddDropdown(row, caption, onChanged);
                if (list != null)
                {
                    UIF.Span(UIF.Rect(list.gameObject), LabelFraction + 0.02f, 1f);
                }
                return;
            }

            list = AddDropdown(arrows.transform, caption, onChanged);
            if (list == null)
            {
                return;
            }

            // Exactly the slot between the two arrows -- the same rect the selector
            // gives its own label.
            RectTransform rect = UIF.Rect(list.gameObject);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(RowHeight, 0f);
            rect.offsetMax = new Vector2(-RowHeight, 0f);

            // Both controls want to print the value in that slot, and only one can.
            // The list's caption is the one that stays: it is the one that has to
            // share the slot with the list's own chevron. The selector's label is
            // hidden rather than removed -- its Index setter writes to it without
            // checking, so taking it away would throw on the next arrow click.
            if (arrows.label != null)
            {
                arrows.label.enabled = false;
            }

            // ...and only one can draw a background there, or the slot is painted
            // twice. The selector's is the one that stays, because it is the one the
            // character row has always had. Transparent rather than disabled: the
            // list still needs something to catch the click that opens it.
            Image background = list.GetComponent<Image>();
            if (background == null)
            {
                background = list.gameObject.AddComponent<Image>();
            }
            background.color = new Color(0f, 0f, 0f, 0f);
            background.raycastTarget = true;
        }

        /// <summary>
        /// Stretches a label across its parent, inset by the given margins.
        ///
        /// Vertically it takes the whole height; the alignment decides where the
        /// text sits within that, and every label here is middle-aligned.
        /// </summary>
        private static void FitLabel(Text label, float left, float right)
        {
            if (label == null)
            {
                return;
            }
            RectTransform rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, 0f);
            rect.offsetMax = new Vector2(-right, 0f);
        }

        /// <summary>
        /// Makes a list row grow to the right when it is picked out, not sideways.
        ///
        /// Besiege swells a control slightly under the pointer -- that is
        /// ScaleAnimation, and it is part of how the game's UI feels. A rect scales
        /// about its pivot, and these are pivoted in the middle, so a row grows both
        /// ways at once and its left-aligned text slides out past the inset and off
        /// the edge of the list. Stretching the labels to the full width of a row
        /// made that worse, not better: the wider the rect, the further the same
        /// scale carries its left edge.
        ///
        /// Pivoting on the left edge keeps the animation and takes the sideways
        /// travel out of it -- the text stays where it is and simply gets bigger.
        /// The offsets are put back afterwards because moving a pivot moves the rect
        /// with it.
        /// </summary>
        private static void GrowListRowsRightwards(UnityEngine.UI.Dropdown dropdown)
        {
            try
            {
                if (dropdown == null || dropdown.template == null)
                {
                    return;
                }

                // The template, not the live list: every row is cloned from it, so
                // this is done once and before there is anything to see.
                Besiege.UI.Bridge.ScaleAnimation[] animations =
                    dropdown.template.GetComponentsInChildren<Besiege.UI.Bridge.ScaleAnimation>(true);
                for (int i = 0; i < animations.Length; i++)
                {
                    RectTransform target = animations[i].Target != null
                        ? animations[i].Target
                        : animations[i].transform as RectTransform;
                    if (target == null || target.pivot.x == 0f)
                    {
                        continue;
                    }

                    Vector2 min = target.offsetMin;
                    Vector2 max = target.offsetMax;
                    target.pivot = new Vector2(0f, target.pivot.y);
                    target.offsetMin = min;
                    target.offsetMax = max;
                }
            }
            catch (Exception e)
            {
                Log.Warn("Could not settle the animation list's hover: " + e.Message);
            }
        }

        /// <summary>
        /// Gives the popup list something solid to sit on.
        ///
        /// Besiege's panels are deliberately translucent -- they are meant to have
        /// the 3D world behind them. A dropdown opening over the options panel puts
        /// one translucent panel on another, and what shows through is not scenery
        /// but the rows underneath: the toggles read straight through the list and
        /// nothing is legible.
        ///
        /// C_BG_TOOLTIP is the game's own answer to this. It is the only opaque
        /// colour in the palette, and it is opaque for exactly this reason -- it
        /// backs tooltips, which float over whatever happens to be behind them.
        ///
        /// The template is what every popup is cloned from, so this is set once and
        /// applies to the list itself.
        /// </summary>
        private static void MakeListOpaque(UnityEngine.UI.Dropdown dropdown)
        {
            try
            {
                if (dropdown == null || dropdown.template == null)
                {
                    return;
                }

                // On the template's own object, so it is behind everything the list
                // draws -- and so it works whether or not the prefab put a
                // background there itself.
                Image background = dropdown.template.GetComponent<Image>();
                if (background == null)
                {
                    background = dropdown.template.gameObject.AddComponent<Image>();
                }
                background.color = Besiege.UI.Consts.C_BG_TOOLTIP;
                background.enabled = true;
            }
            catch (Exception e)
            {
                Log.Warn("Could not back the animation list: " + e.Message);
            }
        }

        private Besiege.UI.Bridge.Option AddSelector(RectTransform row, string caption,
                                                     Action<int> onChanged)
        {
            GameObject go = UIF.Spawn(UIF.OptionPrefab, row);
            if (go == null)
            {
                return null;
            }
            go.name = caption;
            UIF.Span(UIF.Rect(go), LabelFraction + 0.02f, 1f);

            // The clickable parts of an Option are its two arrows, one at each end,
            // each drawn to its own edge. They face the label rather than each
            // other, so widening them takes nothing from anything that wants clicks.
            Button[] arrows = go.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < arrows.Length; i++)
            {
                UIF.KeepClickable(arrows[i].gameObject);
            }

            // The prefab's value label is a fixed width; stretch it between the two
            // arrows so long character names are not clipped.
            Transform label = go.transform.FindChild("Label");
            if (label != null)
            {
                RectTransform rect = label as RectTransform;
                rect.anchorMin = new Vector2(0f, 0f);
                rect.anchorMax = new Vector2(1f, 1f);
                rect.offsetMin = new Vector2(RowHeight, 0f);
                rect.offsetMax = new Vector2(-RowHeight, 0f);
            }

            // The control reports the chosen index, not the string, so the caller
            // looks the name up rather than trusting it from the event.
            Besiege.UI.Bridge.Option option = go.GetComponent<Besiege.UI.Bridge.Option>();
            Action<int> captured = onChanged;
            if (option != null && captured != null)
            {
                option.onValueChanged.AddListener(delegate(int index)
                {
                    if (!_refreshing)
                    {
                        captured(index);
                    }
                });
            }
            return option;
        }

        /// <summary>
        /// Points a selector at a list of choices and one of them.
        ///
        /// <c>options</c> is a plain field on the control: assigning it changes what
        /// the arrows step through and nothing else. Only setting <c>Index</c>
        /// rewrites the label -- so after a new list the index has to be re-asserted
        /// even when it has not moved, or the control goes on showing whatever the
        /// prefab was authored with, which is the placeholder "Option A".
        ///
        /// Beyond that, nothing is written unless it differs. This runs on every
        /// refresh, including the one the player's own click causes, and reassigning
        /// the list and index mid-click makes the control fight the input.
        /// </summary>
        private void SetSelector(Besiege.UI.Bridge.Option option, List<string> choices,
                                 int index, string what)
        {
            if (option == null || choices == null)
            {
                return;
            }
            if (index < 0 || index >= choices.Count)
            {
                index = 0;
            }

            _refreshing = true;
            try
            {
                bool listChanged = !SameStrings(option.options, choices);
                if (listChanged)
                {
                    option.options = new List<string>(choices);
                }
                if (listChanged || option.Index != index)
                {
                    option.Index = index;
                }
            }
            catch (Exception e)
            {
                Log.Warn("Could not fill the " + what + " selector: " + e.Message);
            }
            _refreshing = false;
        }

        /// <summary>
        /// Points a dropdown at a list of choices and one of them.
        ///
        /// The same care as the arrow selector: the list is only rewritten when it
        /// really differs, because refilling a dropdown closes and rebuilds anything
        /// the player has open, and this runs on every refresh.
        /// </summary>
        private void SetDropdown(UnityEngine.UI.Dropdown dropdown, List<string> choices,
                                 int index, string what)
        {
            if (dropdown == null || choices == null)
            {
                return;
            }
            if (index < 0 || index >= choices.Count)
            {
                index = 0;
            }

            _refreshing = true;
            try
            {
                if (!SameOptions(dropdown.options, choices))
                {
                    dropdown.ClearOptions();
                    dropdown.AddOptions(new List<string>(choices));
                }
                if (dropdown.value != index)
                {
                    dropdown.value = index;
                }
                // ClearOptions leaves the caption showing the old choice, and
                // assigning the same value again is a no-op, so say it outright.
                dropdown.RefreshShownValue();
            }
            catch (Exception e)
            {
                Log.Warn("Could not fill the " + what + " list: " + e.Message);
            }
            _refreshing = false;
        }

        private static bool SameOptions(List<UnityEngine.UI.Dropdown.OptionData> a,
                                        List<string> b)
        {
            if (a == null || b == null || a.Count != b.Count)
            {
                return false;
            }
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i] == null || a[i].text != b[i])
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Feeds the installed character folders into the row's two controls.</summary>
        private void PopulateCharacterOption()
        {
            int index = _installedCharacters.IndexOf(_settings.Character);
            SetSelector(_characterOption, _installedCharacters, index, "character");
            SetDropdown(_characterDropdown, _installedCharacters, index, "character");

            // The list is filled after the rows are built and again whenever it is
            // rescanned, so this is where the hint learns it is no longer needed.
            UpdateHelpBadge();
        }

        /// <summary>
        /// Feeds the pack's own animation names into the selector, behind "Auto".
        ///
        /// Index 0 is always automatic, so the chosen index is the name's position
        /// in the list -- and a name from a pack that is no longer loaded simply
        /// lands back on Auto rather than on somebody else's animation.
        /// </summary>
        private void PopulateAnimationOption()
        {
            if (_animationOption == null && _animationDropdown == null)
            {
                return;
            }

            _animationChoices.Clear();
            _animationChoices.Add(AutoAnimation);
            if (_pack != null)
            {
                _animationChoices.AddRange(_pack.AnimationNames);
            }

            // Resolved through the pack rather than matched as text, so a name
            // hand-typed into settings.txt in the wrong case still finds itself.
            AnimationClip pinned = PinnedClip();
            int index = pinned != null ? _animationChoices.IndexOf(pinned.Name) : 0;

            // Whichever control the row ended up with.
            SetDropdown(_animationDropdown, _animationChoices, index, "animation");
            SetSelector(_animationOption, _animationChoices, index, "animation");
        }

        private static bool SameStrings(List<string> a, List<string> b)
        {
            if (a == null || b == null)
            {
                return a == b;
            }
            if (a.Count != b.Count)
            {
                return false;
            }
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }
            return true;
        }

        public void RefreshPanel()
        {
            if (_window == null)
            {
                return;
            }

            // The frame row comes and goes with the animation choice, and its slider
            // is sized to that animation. Both are settled before anything is
            // written into a control, so nothing is written into one about to go.
            AnimationClip pinned = PinnedClip();
            if (_rowsHaveFrame != (pinned != null) ||
                (pinned != null && _rowsFrameCount != pinned.DrawnFrameCount))
            {
                RebuildRows();
            }

            // Guard: assigning to a Toggle or Slider fires its change event, which
            // would call straight back into here and fight the user's input.
            _refreshing = true;

            SetToggle(_autoTipsToggle, _settings.AutoTips);

            if (_customTextInput != null && !_customTextInput.isFocused &&
                _customTextInput.text != _settings.CustomText)
            {
                _customTextInput.text = _settings.CustomText;
            }

            SetInput(_intervalInput, _settings.TipInterval, "0", 1f);
            SetInput(_sizeInput, _settings.Scale, "0.00", 1f);
            SetInput(_bubbleSizeInput, _settings.BubbleScale, "0.00", 1f);
            SetInput(_volumeInput, _settings.SoundVolume, "0", 100f);
            SetInput(_frameInput, _settings.AnimationFrame, "0", 1f);

            SetSlider(_intervalSlider, _settings.TipInterval);
            SetSlider(_sizeSlider, _settings.Scale);
            SetSlider(_bubbleSizeSlider, _settings.BubbleScale);
            SetSlider(_volumeSlider, _settings.SoundVolume);
            SetSlider(_frameSlider, _settings.AnimationFrame);

            _refreshing = false;

            PopulateCharacterOption();
            PopulateAnimationOption();
        }

        /// <summary>
        /// Writes a value into a box, unless the player is currently typing in it.
        /// Refreshes happen for all sorts of reasons -- a character change, another
        /// control being touched -- and overwriting a half-typed number would be
        /// maddening.
        /// </summary>
        private static void SetInput(UnityEngine.UI.InputField input, float value,
                                     string format, float displayScale)
        {
            if (input == null || input.isFocused)
            {
                return;
            }
            string text = FormatValue(value, format, displayScale);
            if (input.text != text)
            {
                input.text = text;
            }
        }

        private static void SetToggle(Toggle toggle, bool on)
        {
            if (toggle != null && toggle.isOn != on)
            {
                toggle.isOn = on;
            }
        }

        private static void SetSlider(UnityEngine.UI.Slider slider, float value)
        {
            if (slider == null)
            {
                return;
            }
            // Compare against what the slider can actually hold: a typed value past
            // its range would otherwise look "different" on every single refresh.
            float shown = Mathf.Clamp(value, slider.minValue, slider.maxValue);
            if (!Mathf.Approximately(slider.value, shown))
            {
                slider.value = shown;
            }
        }

        private void CommitSettings()
        {
            _settings.MarkDirty();
            if (!_refreshing)
            {
                RefreshPanel();
            }
            if (SettingsChanged != null)
            {
                SettingsChanged();
            }
        }
    }
}
