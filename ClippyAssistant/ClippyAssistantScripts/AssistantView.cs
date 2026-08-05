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
        private RawImage _character;

        private RectTransform _bubble;
        private Image _bubbleImage;
        private Text _bubbleText;
        private RectTransform _tail;
        private Image _tailImage;
        private RectTransform _buttonRow;

        private RectTransform _panel;
        private readonly List<Text> _toggleLabels = new List<Text>();
        private Text _characterLabel;
        private Text _intervalLabel;
        private Text _sizeLabel;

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
            _character = UIBuilder.CreateRawImage("Character", _root);
            UIBuilder.SetSize(_character.rectTransform, _pack.DrawWidth, _pack.DrawHeight);

            SpriteAnimation idle = _pack.Get(Mood.Idle);
            if (idle != null)
            {
                _character.texture = idle.Sheet;
                _character.uvRect = idle.FrameCoords(0);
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
                                               TextAnchor.UpperLeft);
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
            _bubble = null;
            _toggleLabels.Clear();
            BubbleVisible = false;
            PanelVisible = false;
        }

        // -- character ---------------------------------------------------------------

        public void SetFrame(SpriteAnimation animation, int frame)
        {
            if (_character == null || animation == null || animation.Sheet == null)
            {
                return;
            }
            _character.texture = animation.Sheet;
            _character.uvRect = animation.FrameCoords(frame);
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
            if (_character != null)
            {
                Color c = _character.color;
                c.a = Mathf.Clamp01(alpha);
                _character.color = c;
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

        private void BuildPanel()
        {
            const float width = 430f;
            const float rowHeight = 40f;
            const float gap = 8f;

            _panel = UIBuilder.CreateImage("Options", _host.transform, _panelSprite).rectTransform;
            _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.pivot = new Vector2(0.5f, 0.5f);

            float y = -18f;
            Text title = UIBuilder.CreateText("Title", _panel, 26, Color.white, TextAnchor.UpperCenter);
            PlaceRow(title.rectTransform, width, 32f, ref y, gap);
            title.text = BesiegeSkin.Caption("Assistant options");

            _characterLabel = AddStepperRow(_panel, width, rowHeight, ref y, gap,
                delegate { CycleCharacter(-1); }, delegate { CycleCharacter(1); });

            AddToggleRow(_panel, width, rowHeight, ref y, gap, delegate
            {
                _settings.ShowInMenus = !_settings.ShowInMenus;
                CommitSettings();
            });
            AddToggleRow(_panel, width, rowHeight, ref y, gap, delegate
            {
                _settings.ShowInBuilder = !_settings.ShowInBuilder;
                CommitSettings();
            });
            AddToggleRow(_panel, width, rowHeight, ref y, gap, delegate
            {
                _settings.ShowInSimulation = !_settings.ShowInSimulation;
                CommitSettings();
            });
            AddToggleRow(_panel, width, rowHeight, ref y, gap, delegate
            {
                _settings.AutoTips = !_settings.AutoTips;
                CommitSettings();
            });

            _intervalLabel = AddStepperRow(_panel, width, rowHeight, ref y, gap,
                delegate { StepInterval(-15f); }, delegate { StepInterval(15f); });
            _sizeLabel = AddStepperRow(_panel, width, rowHeight, ref y, gap,
                delegate { StepScale(-0.1f); }, delegate { StepScale(0.1f); });

            AddButtonRow(_panel, width, rowHeight, ref y, gap,
                "Reset position", delegate
                {
                    if (ResetPositionClicked != null) { ResetPositionClicked(); }
                },
                "Reload pack + tips", delegate
                {
                    if (ReloadClicked != null) { ReloadClicked(); }
                });

            AddButtonRow(_panel, width, rowHeight, ref y, gap,
                "Turn assistant off", delegate
                {
                    if (HideClicked != null) { HideClicked(); }
                },
                "Close", delegate { SetPanelVisible(false); });

            UIBuilder.SetSize(_panel, width, -y + 18f);
        }

        private void PlaceRow(RectTransform rect, float width, float height, ref float y, float gap)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, y);
            UIBuilder.SetSize(rect, width - 36f, height);
            y -= height + gap;
        }

        private Text AddToggleRow(RectTransform parent, float width, float height, ref float y,
                                  float gap, Action onClick)
        {
            Button button = UIBuilder.CreateButton("Toggle", parent, "", _buttonSprite,
                _buttonHoverSprite, ButtonFontSize, _pack.TextColour, onClick);
            RectTransform rect = button.GetComponent<RectTransform>();
            PlaceRow(rect, width, height, ref y, gap);
            Text label = button.GetComponentInChildren<Text>();
            _toggleLabels.Add(label);
            return label;
        }

        private Text AddStepperRow(RectTransform parent, float width, float height, ref float y,
                                   float gap, Action onDown, Action onUp)
        {
            RectTransform row = UIBuilder.CreateRect("Stepper", parent);
            PlaceRow(row, width, height, ref y, gap);

            Button down = UIBuilder.CreateButton("Down", row, "<", _buttonSprite, _buttonHoverSprite,
                ButtonFontSize, _pack.TextColour, onDown);
            RectTransform downRect = down.GetComponent<RectTransform>();
            downRect.anchorMin = new Vector2(0f, 0f);
            downRect.anchorMax = new Vector2(0.16f, 1f);
            downRect.offsetMin = Vector2.zero;
            downRect.offsetMax = Vector2.zero;

            Button up = UIBuilder.CreateButton("Up", row, ">", _buttonSprite, _buttonHoverSprite,
                ButtonFontSize, _pack.TextColour, onUp);
            RectTransform upRect = up.GetComponent<RectTransform>();
            upRect.anchorMin = new Vector2(0.84f, 0f);
            upRect.anchorMax = new Vector2(1f, 1f);
            upRect.offsetMin = Vector2.zero;
            upRect.offsetMax = Vector2.zero;

            Text label = UIBuilder.CreateText("Value", row, ButtonFontSize, Color.white,
                                              TextAnchor.MiddleCenter);
            UIBuilder.Stretch(label.rectTransform, 0f, 0f);
            label.rectTransform.anchorMin = new Vector2(0.16f, 0f);
            label.rectTransform.anchorMax = new Vector2(0.84f, 1f);
            label.rectTransform.offsetMin = Vector2.zero;
            label.rectTransform.offsetMax = Vector2.zero;
            return label;
        }

        private void AddButtonRow(RectTransform parent, float width, float height, ref float y,
                                  float gap, string leftLabel, Action onLeft,
                                  string rightLabel, Action onRight)
        {
            RectTransform row = UIBuilder.CreateRect("Row", parent);
            PlaceRow(row, width, height, ref y, gap);

            Button left = UIBuilder.CreateButton("Left", row, leftLabel, _buttonSprite,
                _buttonHoverSprite, ButtonFontSize, _pack.TextColour, onLeft);
            RectTransform leftRect = left.GetComponent<RectTransform>();
            leftRect.anchorMin = new Vector2(0f, 0f);
            leftRect.anchorMax = new Vector2(0.49f, 1f);
            leftRect.offsetMin = Vector2.zero;
            leftRect.offsetMax = Vector2.zero;

            Button right = UIBuilder.CreateButton("Right", row, rightLabel, _buttonSprite,
                _buttonHoverSprite, ButtonFontSize, _pack.TextColour, onRight);
            RectTransform rightRect = right.GetComponent<RectTransform>();
            rightRect.anchorMin = new Vector2(0.51f, 0f);
            rightRect.anchorMax = new Vector2(1f, 1f);
            rightRect.offsetMin = Vector2.zero;
            rightRect.offsetMax = Vector2.zero;
        }

        public void RefreshPanel()
        {
            if (_panel == null)
            {
                return;
            }

            if (_toggleLabels.Count >= 4)
            {
                _toggleLabels[0].text = Check(_settings.ShowInMenus) + "  " + BesiegeSkin.Caption("Show in menus");
                _toggleLabels[1].text = Check(_settings.ShowInBuilder) + "  " + BesiegeSkin.Caption("Show while building");
                _toggleLabels[2].text = Check(_settings.ShowInSimulation) + "  " + BesiegeSkin.Caption("Show while simulating");
                _toggleLabels[3].text = Check(_settings.AutoTips) + "  " + BesiegeSkin.Caption("Offer tips automatically");
            }
            if (_characterLabel != null)
            {
                string name = _pack != null ? _pack.Name : _settings.Character;
                _characterLabel.text = name + "  (" + _settings.Character + ")";
            }
            if (_intervalLabel != null)
            {
                _intervalLabel.text = BesiegeSkin.Caption("Tip every " + Mathf.RoundToInt(_settings.TipInterval) + "s");
            }
            if (_sizeLabel != null)
            {
                _sizeLabel.text = "Size " + _settings.Scale.ToString("0.0",
                    System.Globalization.CultureInfo.InvariantCulture) + "x";
            }
        }

        private static string Check(bool on)
        {
            return on ? "[x]" : "[  ]";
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

        private void StepInterval(float delta)
        {
            _settings.TipInterval = Mathf.Clamp(_settings.TipInterval + delta, 15f, 600f);
            CommitSettings();
        }

        private void StepScale(float delta)
        {
            _settings.Scale = Mathf.Clamp(_settings.Scale + delta, 0.5f, 2.5f);
            ApplyScale();
            CommitSettings();
        }

        private void CommitSettings()
        {
            _settings.MarkDirty();
            RefreshPanel();
            if (SettingsChanged != null)
            {
                SettingsChanged();
            }
        }
    }
}
