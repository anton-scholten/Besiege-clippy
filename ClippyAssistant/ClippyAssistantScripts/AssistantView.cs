using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ClippyAssistant
{
    /// <summary>
    /// Everything visual: the character sprite, the speech bubble and the options
    /// panel. Owns no behaviour of its own -- the controller tells it what to show
    /// and subscribes to the callbacks below.
    /// </summary>
    public class AssistantView
    {
        // Layout constants, in canvas reference pixels (1920x1080).
        private const float BubbleWidth = 420f;
        private const float BubblePadding = 26f;
        private const float ButtonRowHeight = 46f;
        private const float ButtonGap = 8f;
        private const float TailSize = 34f;
        private const int TipFontSize = 24;
        private const int ButtonFontSize = 20;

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
        public Action ResetPositionClicked;
        public Action HideClicked;
        public Action SettingsChanged;

        // -- hierarchy ---------------------------------------------------------------

        private readonly GameObject _host;
        private CharacterPack _pack;

        private RectTransform _root;
        private RectTransform _character;
        private RawImage[] _overlays = new RawImage[0];

        private RectTransform _bubble;
        private Image _bubbleImage;
        private Text _bubbleText;
        private RectTransform _tail;
        private Image _tailImage;
        private RectTransform _buttonRow;

        private RectTransform _panel;
        private Image _panelImage;
        private Image _menusToggle;
        private Image _builderToggle;
        private Image _simulationToggle;
        private Image _autoTipsToggle;
        private UnityEngine.UI.Slider _intervalSlider;
        private UnityEngine.UI.Slider _sizeSlider;
        private UnityEngine.UI.Slider _volumeSlider;
        private Image _soundToggle;
        private Text _volumeLabel;
        private Text _characterLabel;
        private Text _intervalLabel;
        private Text _sizeLabel;
        private bool _refreshing;

        private Sprite _bubbleSprite;
        private Sprite _buttonSprite;
        private Sprite _buttonHoverSprite;
        private Sprite _panelSprite;
        private Sprite _tailSprite;

        private AssistantSettings _settings;
        private List<string> _installedCharacters = new List<string>();

        public bool BubbleVisible { get; private set; }
        public bool PanelVisible { get; private set; }

        public AssistantView(GameObject host, AssistantSettings settings)
        {
            _host = host;
            _settings = settings;
        }

        // -- construction ------------------------------------------------------------

        public void Build(CharacterPack pack)
        {
            Destroy();
            _pack = pack;
            if (_pack == null)
            {
                return;
            }

            _bubbleSprite = UIBuilder.CreateSlicedSprite(_pack.Bubble, _pack.BubbleBorder);
            _buttonSprite = UIBuilder.CreateSlicedSprite(_pack.Button, _pack.ButtonBorder);
            _buttonHoverSprite = UIBuilder.CreateSlicedSprite(_pack.ButtonHover, _pack.ButtonBorder);
            _panelSprite = UIBuilder.CreateSlicedSprite(_pack.Panel, _pack.PanelBorder);
            _tailSprite = UIBuilder.CreateSprite(_pack.Tail);

            _root = UIBuilder.CreateRect("Assistant", _host.transform);
            UIBuilder.SetSize(_root, 0f, 0f);

            BuildCharacter();
            BuildBubble();

            ApplyAnchor();
            ApplyScale();
            SetBubbleVisible(false);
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

        private void BuildBubble()
        {
            _bubbleImage = UIBuilder.CreateImage("Bubble", _root, _bubbleSprite);
            _bubble = _bubbleImage.rectTransform;
            UIBuilder.SetSize(_bubble, BubbleWidth, 120f);

            _tailImage = UIBuilder.CreateImage("Tail", _bubble, _tailSprite);
            _tail = _tailImage.rectTransform;
            UIBuilder.SetSize(_tail, TailSize, TailSize);
            _tailImage.raycastTarget = false;

            _bubbleText = UIBuilder.CreateText("Text", _bubble, TipFontSize, _pack.TextColour,
                                               TextAnchor.UpperLeft, true);
            _bubbleText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _bubbleText.rectTransform.anchorMax = new Vector2(0f, 1f);
            _bubbleText.rectTransform.pivot = new Vector2(0f, 1f);
            _bubbleText.rectTransform.anchoredPosition = new Vector2(BubblePadding, -BubblePadding);
            UIBuilder.SetSize(_bubbleText.rectTransform, BubbleWidth - BubblePadding * 2f, 40f);

            _buttonRow = UIBuilder.CreateRect("Buttons", _bubble);
            _buttonRow.anchorMin = new Vector2(0f, 0f);
            _buttonRow.anchorMax = new Vector2(1f, 0f);
            _buttonRow.pivot = new Vector2(0.5f, 0f);
            _buttonRow.offsetMin = new Vector2(BubblePadding, BubblePadding * 0.6f);
            _buttonRow.offsetMax = new Vector2(-BubblePadding, BubblePadding * 0.6f + ButtonRowHeight);

            BuildBubbleButton("Options", "Options", 0f, 0.28f, delegate
            {
                if (OptionsClicked != null) { OptionsClicked(); }
            });
            BuildBubbleButton("NextTip", "Next tip", 0.36f, 0.64f, delegate
            {
                if (NextTipClicked != null) { NextTipClicked(); }
            });
            BuildBubbleButton("Dismiss", "Got it", 0.72f, 1f, delegate
            {
                if (DismissClicked != null) { DismissClicked(); }
            });
        }

        private void BuildBubbleButton(string name, string label, float minX, float maxX, Action onClick)
        {
            Button button = UIBuilder.CreateButton(name, _buttonRow, label, _buttonSprite,
                _buttonHoverSprite, ButtonFontSize, _pack.TextColour, onClick);
            RectTransform rect = button.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(minX, 0f);
            rect.anchorMax = new Vector2(maxX, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(ButtonGap * 0.5f, 0f);
            rect.offsetMax = new Vector2(-ButtonGap * 0.5f, 0f);
        }

        public void Destroy()
        {
            if (_root != null)
            {
                UnityEngine.Object.Destroy(_root.gameObject);
            }
            if (_panel != null)
            {
                UnityEngine.Object.Destroy(_panel.gameObject);
            }
            _root = null;
            _panel = null;
            _character = null;
            _overlays = new RawImage[0];
            _bubble = null;
            BubbleVisible = false;
            PanelVisible = false;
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
            if (_root != null)
            {
                _root.localScale = Vector3.one * Mathf.Max(0.1f, _settings.Scale);
            }
        }

        // -- speech bubble -----------------------------------------------------------

        public void ShowText(string text)
        {
            if (_bubble == null)
            {
                return;
            }

            _bubbleText.text = text;

            float textWidth = BubbleWidth - BubblePadding * 2f;
            UIBuilder.SetSize(_bubbleText.rectTransform, textWidth, 40f);
            float textHeight = Mathf.Max(28f, _bubbleText.preferredHeight);
            UIBuilder.SetSize(_bubbleText.rectTransform, textWidth, textHeight);

            float height = BubblePadding * 2f + textHeight + ButtonRowHeight + BubblePadding * 0.6f;
            UIBuilder.SetSize(_bubble, BubbleWidth, height);

            LayoutBubble();
            SetBubbleVisible(true);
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
        /// Places the bubble on whichever side of the character has room, and points
        /// the tail back at the character.
        /// </summary>
        private void LayoutBubble()
        {
            if (_bubble == null || _pack == null)
            {
                return;
            }

            bool onLeft = _settings.AnchorX > 0.5f;    // character on the right -> bubble left
            bool above = _settings.AnchorY < 0.72f;

            float offsetX = _pack.DrawWidth * 0.30f;
            float offsetY = _pack.DrawHeight * 0.32f;

            _bubble.pivot = new Vector2(onLeft ? 1f : 0f, above ? 0f : 1f);
            _bubble.anchoredPosition = new Vector2(onLeft ? -offsetX : offsetX,
                                                   above ? offsetY : -offsetY);

            // Tail sits in the bubble corner nearest the character.
            _tail.anchorMin = _tail.anchorMax = new Vector2(onLeft ? 1f : 0f, above ? 0f : 1f);
            _tail.pivot = new Vector2(0.5f, 0.5f);
            _tail.anchoredPosition = new Vector2(onLeft ? -TailSize * 1.1f : TailSize * 1.1f,
                                                 above ? TailSize * 0.30f : -TailSize * 0.30f);
            // The tail art points down-left; mirror it to face the character.
            _tail.localScale = new Vector3(onLeft ? -1f : 1f, above ? 1f : -1f, 1f);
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

        // -- options panel -----------------------------------------------------------

        public void SetInstalledCharacters(List<string> characters)
        {
            _installedCharacters = characters != null ? characters : new List<string>();
        }

        public void TogglePanel()
        {
            SetPanelVisible(!PanelVisible);
        }

        public void SetPanelVisible(bool visible)
        {
            if (visible && _panel == null)
            {
                BuildPanel();
            }
            PanelVisible = visible;
            if (_panel != null)
            {
                _panel.gameObject.SetActive(visible);
                if (visible)
                {
                    RefreshPanel();
                }
            }
        }

        // Layout constants for the options panel, mirroring Besiege's block mapper:
        // a dark slab, a caption row per setting with its control on the right.
        private const float PanelWidth = 460f;
        private const float PanelPadding = 16f;
        private const float MapperRowHeight = 38f;
        private const float MapperRowGap = 4f;
        private const float LabelFraction = 0.52f;   // label column width

        /// <summary>
        /// Builds the options panel in the idiom of Besiege's block mapper: a dark
        /// panel, a title bar with a close button, then one row per setting with a
        /// capitalised label on the left and its control on the right.
        /// </summary>
        private void BuildPanel()
        {
            _panel = UIBuilder.CreateImage("Options", _host.transform, _panelSprite).rectTransform;
            _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.pivot = new Vector2(0.5f, 0.5f);
            _panelImage = _panel.GetComponent<Image>();
            _panelImage.color = _pack.PanelColour;

            float y = -PanelPadding;

            // -- title bar: name on the left, close on the right ----------------------
            RectTransform titleRow = NewRow(ref y, MapperRowHeight);
            Text title = UIBuilder.CreateText("Title", titleRow, 24, _pack.PanelTextColour,
                                              TextAnchor.MiddleLeft);
            SpanRow(title.rectTransform, 0f, 0.78f);
            title.text = BesiegeSkin.Caption("Assistant");

            Button close = UIBuilder.CreateButton("Close", titleRow, "X", _buttonSprite,
                _buttonHoverSprite, 20, _pack.TextColour, delegate { SetPanelVisible(false); });
            SpanRow(close.GetComponent<RectTransform>(), 0.86f, 1f);

            AddSeparator(ref y);

            // -- character selector ---------------------------------------------------
            _characterLabel = AddSelectorRow(ref y, "Character",
                delegate { CycleCharacter(-1); }, delegate { CycleCharacter(1); });

            // -- toggles --------------------------------------------------------------
            _menusToggle = AddToggleRow(ref y, "Show in menus", delegate
            {
                _settings.ShowInMenus = !_settings.ShowInMenus;
                CommitSettings();
            });
            _builderToggle = AddToggleRow(ref y, "Show while building", delegate
            {
                _settings.ShowInBuilder = !_settings.ShowInBuilder;
                CommitSettings();
            });
            _simulationToggle = AddToggleRow(ref y, "Show while simulating", delegate
            {
                _settings.ShowInSimulation = !_settings.ShowInSimulation;
                CommitSettings();
            });
            _autoTipsToggle = AddToggleRow(ref y, "Automatic tips", delegate
            {
                _settings.AutoTips = !_settings.AutoTips;
                CommitSettings();
            });
            _soundToggle = AddToggleRow(ref y, "Character sounds", delegate
            {
                _settings.Sound = !_settings.Sound;
                CommitSettings();
            });

            // -- sliders --------------------------------------------------------------
            _intervalSlider = AddSliderRow(ref y, "Tip interval", 15f, 600f, _settings.TipInterval,
                out _intervalLabel, delegate(float v)
                {
                    _settings.TipInterval = Mathf.Round(v / 5f) * 5f;
                    CommitSettings();
                });
            _sizeSlider = AddSliderRow(ref y, "Size", 0.5f, 2.5f, _settings.Scale,
                out _sizeLabel, delegate(float v)
                {
                    _settings.Scale = Mathf.Round(v * 20f) / 20f;
                    ApplyScale();
                    CommitSettings();
                });
            _volumeSlider = AddSliderRow(ref y, "Volume", 0f, 1f, _settings.SoundVolume,
                out _volumeLabel, delegate(float v)
                {
                    _settings.SoundVolume = Mathf.Round(v * 20f) / 20f;
                    CommitSettings();
                });

            AddSeparator(ref y);

            // -- actions --------------------------------------------------------------
            AddActionRow(ref y,
                "Reset position", delegate
                {
                    if (ResetPositionClicked != null) { ResetPositionClicked(); }
                },
                "Reload", delegate
                {
                    if (ReloadClicked != null) { ReloadClicked(); }
                });

            RectTransform offRow = NewRow(ref y, MapperRowHeight);
            Button off = UIBuilder.CreateButton("TurnOff", offRow, "Turn assistant off",
                _buttonSprite, _buttonHoverSprite, ButtonFontSize, _pack.TextColour,
                delegate
                {
                    if (HideClicked != null) { HideClicked(); }
                });
            SpanRow(off.GetComponent<RectTransform>(), 0f, 1f);
            Image offImage = off.GetComponent<Image>();
            if (offImage != null)
            {
                offImage.color = _pack.PanelDangerColour;
            }

            UIBuilder.SetSize(_panel, PanelWidth, -y + PanelPadding);
        }

        /// <summary>Creates a full-width row at the current cursor and advances it.</summary>
        private RectTransform NewRow(ref float y, float height)
        {
            RectTransform row = UIBuilder.CreateRect("Row", _panel);
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.anchoredPosition = new Vector2(0f, y);
            UIBuilder.SetSize(row, PanelWidth - PanelPadding * 2f, height);
            y -= height + MapperRowGap;
            return row;
        }

        /// <summary>Anchors a control across a horizontal fraction of its row.</summary>
        private static void SpanRow(RectTransform rect, float minX, float maxX)
        {
            rect.anchorMin = new Vector2(minX, 0f);
            rect.anchorMax = new Vector2(maxX, 1f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private Text AddRowLabel(RectTransform row, string caption)
        {
            Text label = UIBuilder.CreateText("Label", row, ButtonFontSize,
                                              _pack.PanelTextColour, TextAnchor.MiddleLeft);
            SpanRow(label.rectTransform, 0f, LabelFraction);
            label.text = BesiegeSkin.Caption(caption);
            return label;
        }

        private void AddSeparator(ref float y)
        {
            RectTransform row = NewRow(ref y, 3f);
            Image line = UIBuilder.CreateImage("Separator", row, null);
            SpanRow(line.rectTransform, 0f, 1f);
            line.color = _pack.PanelRowColour;
            line.raycastTarget = false;
        }

        /// <summary>Label plus a mapper-style toggle box on the right.</summary>
        private Image AddToggleRow(ref float y, string caption, Action onClick)
        {
            RectTransform row = NewRow(ref y, MapperRowHeight);
            AddRowLabel(row, caption);

            Button button = UIBuilder.CreateButton("Toggle", row, "", _buttonSprite,
                _buttonHoverSprite, ButtonFontSize, _pack.TextColour, onClick);
            RectTransform rect = button.GetComponent<RectTransform>();
            SpanRow(rect, LabelFraction + 0.02f, LabelFraction + 0.14f);

            // The fill is what reads as on/off, the way the mapper's toggles do.
            Image fill = UIBuilder.CreateImage("Fill", rect, null);
            fill.rectTransform.anchorMin = new Vector2(0f, 0f);
            fill.rectTransform.anchorMax = new Vector2(1f, 1f);
            fill.rectTransform.offsetMin = new Vector2(7f, 7f);
            fill.rectTransform.offsetMax = new Vector2(-7f, -7f);
            fill.raycastTarget = false;
            return fill;
        }

        /// <summary>Label, slider, and the live value on the right.</summary>
        private UnityEngine.UI.Slider AddSliderRow(ref float y, string caption, float min, float max,
                                    float value, out Text valueLabel, Action<float> onChanged)
        {
            RectTransform row = NewRow(ref y, MapperRowHeight);
            AddRowLabel(row, caption);

            RectTransform holder = UIBuilder.CreateRect("Slider", row);
            SpanRow(holder, LabelFraction + 0.02f, 0.84f);

            UnityEngine.UI.Slider slider = holder.gameObject.AddComponent<UnityEngine.UI.Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = false;

            // Background bar.
            Image background = UIBuilder.CreateImage("Background", holder, _buttonSprite);
            background.rectTransform.anchorMin = new Vector2(0f, 0.28f);
            background.rectTransform.anchorMax = new Vector2(1f, 0.72f);
            background.rectTransform.offsetMin = Vector2.zero;
            background.rectTransform.offsetMax = Vector2.zero;
            background.color = _pack.PanelRowColour;

            // Filled portion.
            RectTransform fillArea = UIBuilder.CreateRect("FillArea", holder);
            fillArea.anchorMin = new Vector2(0f, 0.28f);
            fillArea.anchorMax = new Vector2(1f, 0.72f);
            fillArea.offsetMin = Vector2.zero;
            fillArea.offsetMax = Vector2.zero;
            Image fill = UIBuilder.CreateImage("Fill", fillArea, _buttonSprite);
            fill.color = _pack.PanelAccentColour;
            fill.raycastTarget = false;
            slider.fillRect = fill.rectTransform;

            // Handle.
            RectTransform handleArea = UIBuilder.CreateRect("HandleArea", holder);
            handleArea.anchorMin = new Vector2(0f, 0f);
            handleArea.anchorMax = new Vector2(1f, 1f);
            handleArea.offsetMin = Vector2.zero;
            handleArea.offsetMax = Vector2.zero;
            Image handle = UIBuilder.CreateImage("Handle", handleArea, _buttonSprite);
            UIBuilder.SetSize(handle.rectTransform, 16f, MapperRowHeight - 10f);
            handle.color = _pack.PanelTextColour;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;

            slider.value = Mathf.Clamp(value, min, max);

            Action<float> captured = onChanged;
            slider.onValueChanged.AddListener(delegate(float v) { captured(v); });

            valueLabel = UIBuilder.CreateText("Value", row, ButtonFontSize,
                                              _pack.PanelTextColour, TextAnchor.MiddleRight);
            SpanRow(valueLabel.rectTransform, 0.86f, 1f);
            return slider;
        }

        private void AddActionRow(ref float y, string leftLabel, Action onLeft,
                                  string rightLabel, Action onRight)
        {
            RectTransform row = NewRow(ref y, MapperRowHeight);

            Button left = UIBuilder.CreateButton("Left", row, leftLabel, _buttonSprite,
                _buttonHoverSprite, ButtonFontSize, _pack.TextColour, onLeft);
            SpanRow(left.GetComponent<RectTransform>(), 0f, 0.49f);

            Button right = UIBuilder.CreateButton("Right", row, rightLabel, _buttonSprite,
                _buttonHoverSprite, ButtonFontSize, _pack.TextColour, onRight);
            SpanRow(right.GetComponent<RectTransform>(), 0.51f, 1f);
        }

        /// <summary>Label plus a &lt; value &gt; cycler, as the mapper uses for choices.</summary>
        private Text AddSelectorRow(ref float y, string caption, Action onPrev, Action onNext)
        {
            RectTransform row = NewRow(ref y, MapperRowHeight);
            AddRowLabel(row, caption);

            Button prev = UIBuilder.CreateButton("Prev", row, "<", _buttonSprite,
                _buttonHoverSprite, ButtonFontSize, _pack.TextColour, onPrev);
            SpanRow(prev.GetComponent<RectTransform>(), LabelFraction + 0.02f, LabelFraction + 0.12f);

            Button next = UIBuilder.CreateButton("Next", row, ">", _buttonSprite,
                _buttonHoverSprite, ButtonFontSize, _pack.TextColour, onNext);
            SpanRow(next.GetComponent<RectTransform>(), 0.9f, 1f);

            Text label = UIBuilder.CreateText("Value", row, ButtonFontSize,
                                              _pack.PanelTextColour, TextAnchor.MiddleCenter);
            SpanRow(label.rectTransform, LabelFraction + 0.14f, 0.88f);
            return label;
        }

        public void RefreshPanel()
        {
            if (_panel == null)
            {
                return;
            }

            // Guard: setting a Slider's value fires onValueChanged, which would call
            // straight back into here and fight the user's drag.
            _refreshing = true;

            SetToggle(_menusToggle, _settings.ShowInMenus);
            SetToggle(_builderToggle, _settings.ShowInBuilder);
            SetToggle(_simulationToggle, _settings.ShowInSimulation);
            SetToggle(_autoTipsToggle, _settings.AutoTips);
            SetToggle(_soundToggle, _settings.Sound);

            if (_characterLabel != null)
            {
                _characterLabel.text = BesiegeSkin.Caption(
                    _pack != null ? _pack.Name : _settings.Character);
            }
            if (_intervalLabel != null)
            {
                _intervalLabel.text = Mathf.RoundToInt(_settings.TipInterval) + "s";
            }
            if (_sizeLabel != null)
            {
                _sizeLabel.text = _settings.Scale.ToString("0.00",
                    System.Globalization.CultureInfo.InvariantCulture) + "x";
            }
            if (_intervalSlider != null && !Mathf.Approximately(_intervalSlider.value, _settings.TipInterval))
            {
                _intervalSlider.value = _settings.TipInterval;
            }
            if (_sizeSlider != null && !Mathf.Approximately(_sizeSlider.value, _settings.Scale))
            {
                _sizeSlider.value = _settings.Scale;
            }
            if (_volumeLabel != null)
            {
                _volumeLabel.text = Mathf.RoundToInt(_settings.SoundVolume * 100f) + "%";
            }
            if (_volumeSlider != null && !Mathf.Approximately(_volumeSlider.value, _settings.SoundVolume))
            {
                _volumeSlider.value = _settings.SoundVolume;
            }

            _refreshing = false;
        }

        /// <summary>A mapper toggle reads as on/off by its fill, not by a glyph.</summary>
        private void SetToggle(Image fill, bool on)
        {
            if (fill != null)
            {
                fill.color = on ? _pack.PanelAccentColour : _pack.PanelRowColour;
            }
        }

        private void CycleCharacter(int direction)
        {
            if (_installedCharacters.Count == 0)
            {
                return;
            }

            int index = _installedCharacters.IndexOf(_settings.Character);
            if (index < 0)
            {
                index = 0;
            }
            index = (index + direction + _installedCharacters.Count) % _installedCharacters.Count;

            if (CharacterChosen != null)
            {
                CharacterChosen(_installedCharacters[index]);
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
