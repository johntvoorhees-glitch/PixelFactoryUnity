using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using PixelFactory.Core.Data;
using PixelFactory.Core.Grid;
using PixelFactory.Core.Simulation;

namespace PixelFactory.Unity
{
    /// <summary>
    /// Shared dark-industrial pixel-art UI palette, built-in font resolver, SpriteLibrary adapters,
    /// and procedural UnityEngine.UI construction helpers (zero TextMeshPro dependencies).
    /// </summary>
    internal static class FactoryUIStyle
    {
        public static readonly Color BgDark = new Color(0.085f, 0.105f, 0.145f, 0.95f);
        public static readonly Color BgCard = new Color(0.130f, 0.160f, 0.215f, 0.96f);
        public static readonly Color BgRecessed = new Color(0.060f, 0.075f, 0.105f, 0.97f);
        public static readonly Color BorderSteel = new Color(0.28f, 0.34f, 0.44f, 1f);
        public static readonly Color TabActive = new Color(0.22f, 0.27f, 0.36f, 1f);

        public static readonly Color AccentAmber = new Color(0.96f, 0.75f, 0.24f, 1f);
        public static readonly Color AccentAmberDark = new Color(0.46f, 0.33f, 0.08f, 1f);
        public static readonly Color AccentCyan = new Color(0.30f, 0.84f, 0.96f, 1f);
        public static readonly Color AccentCyanDark = new Color(0.11f, 0.38f, 0.48f, 1f);
        public static readonly Color AccentEmerald = new Color(0.32f, 0.88f, 0.54f, 1f);
        public static readonly Color AccentEmeraldDark = new Color(0.12f, 0.44f, 0.24f, 1f);
        public static readonly Color AccentCrimson = new Color(0.90f, 0.32f, 0.34f, 1f);
        public static readonly Color AccentCrimsonDark = new Color(0.48f, 0.14f, 0.16f, 1f);
        public static readonly Color AccentPurple = new Color(0.76f, 0.50f, 0.98f, 1f);

        public static readonly Color TextPrimary = new Color(0.94f, 0.96f, 0.99f, 1f);
        public static readonly Color TextSecondary = new Color(0.70f, 0.76f, 0.84f, 1f);
        public static readonly Color TextMuted = new Color(0.46f, 0.52f, 0.60f, 1f);

        public static readonly Color ButtonNormal = new Color(0.17f, 0.21f, 0.28f, 1f);
        public static readonly Color ButtonActive = new Color(0.26f, 0.31f, 0.42f, 1f);
        public static readonly Color ButtonDisabled = new Color(0.11f, 0.13f, 0.17f, 0.88f);

        private static Font _cachedFont;

        public static Font GetDefaultFont()
        {
            if (_cachedFont != null)
            {
                return _cachedFont;
            }

            _cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_cachedFont == null)
            {
                _cachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            if (_cachedFont == null)
            {
                _cachedFont = Font.CreateDynamicFontFromOSFont("Arial", 14);
            }
            return _cachedFont;
        }

        public static Sprite GetMachineSprite(MachineType type)
        {
            return SpriteLibrary.GetMachineSprite(type, false);
        }

        public static Sprite GetItemSprite(string itemId)
        {
            return SpriteLibrary.GetItemSprite(itemId);
        }

        public static Sprite GetResourceSprite(ResourceType type, bool depleted = false)
        {
            return SpriteLibrary.GetResourceSprite(type, depleted);
        }

        public static GameObject CreatePanel(
            Transform parent,
            string name,
            Color bgColor,
            Color? borderColor = null,
            float borderThickness = 1f)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);

            Image img = go.GetComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = true;

            if (borderColor.HasValue && borderThickness > 0f)
            {
                Outline outline = go.AddComponent<Outline>();
                outline.effectColor = borderColor.Value;
                outline.effectDistance = new Vector2(borderThickness, -borderThickness);
            }

            return go;
        }

        public static Text CreateText(
            Transform parent,
            string name,
            string content,
            int fontSize,
            Color color,
            TextAnchor alignment = TextAnchor.MiddleLeft,
            FontStyle style = FontStyle.Normal)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);

            Text txt = go.GetComponent<Text>();
            txt.font = GetDefaultFont();
            txt.text = content ?? string.Empty;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = alignment;
            txt.fontStyle = style;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }

        public static Button CreateButton(
            Transform parent,
            string name,
            string label,
            int fontSize,
            Color bgColor,
            Color textColor,
            UnityEngine.Events.UnityAction onClick,
            Color? borderColor = null)
        {
            GameObject go = CreatePanel(parent, name, bgColor, borderColor, 1f);
            Button btn = go.AddComponent<Button>();

            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            colors.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.72f, 0.72f, 0.72f, 0.85f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.06f;
            btn.colors = colors;
            btn.targetGraphic = go.GetComponent<Image>();

            if (onClick != null)
            {
                btn.onClick.AddListener(onClick);
            }

            Text txt = CreateText(go.transform, "Label", label, fontSize, textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            StretchFill(txt.GetComponent<RectTransform>(), 4f, 2f);

            return btn;
        }

        public static Image CreateIcon(Transform parent, string name, Sprite sprite, float size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);

            RectTransform rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(size, size);

            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.color = sprite != null ? Color.white : new Color(1f, 1f, 1f, 0.15f);
            return img;
        }

        public static GameObject CreateProgressBar(
            Transform parent,
            string name,
            Color bgColor,
            Color fillColor,
            out Image fillImage,
            out Text labelText)
        {
            GameObject bg = CreatePanel(parent, name, bgColor, BorderSteel, 1f);

            GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillObj.transform.SetParent(bg.transform, false);
            RectTransform fillRect = fillObj.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = new Vector2(1f, 1f);
            fillRect.offsetMax = new Vector2(-1f, -1f);

            fillImage = fillObj.GetComponent<Image>();
            fillImage.sprite = SpriteLibrary.GetSolidPixelSprite();
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImage.fillAmount = 0f;
            fillImage.color = fillColor;
            fillImage.raycastTarget = false;

            labelText = CreateText(bg.transform, "BarLabel", string.Empty, 10, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            StretchFill(labelText.GetComponent<RectTransform>(), 4f, 0f);

            return bg;
        }

        public static Scrollbar CreateVerticalScrollbar(Transform parent)
        {
            GameObject sbObj = CreatePanel(parent, "VerticalScrollbar", BgDark, BorderSteel, 1f);
            Scrollbar sb = sbObj.AddComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;

            GameObject slidingArea = new GameObject("SlidingArea", typeof(RectTransform));
            slidingArea.transform.SetParent(sbObj.transform, false);
            StretchFill(slidingArea.GetComponent<RectTransform>(), 2f, 2f);

            GameObject handle = CreatePanel(slidingArea.transform, "Handle", new Color(0.36f, 0.44f, 0.56f, 1f), null, 0f);
            RectTransform handleRect = handle.GetComponent<RectTransform>();
            handleRect.anchorMin = Vector2.zero;
            handleRect.anchorMax = Vector2.one;
            handleRect.offsetMin = Vector2.zero;
            handleRect.offsetMax = Vector2.zero;

            sb.handleRect = handleRect;
            sb.targetGraphic = handle.GetComponent<Image>();
            return sb;
        }

        public static void StretchFill(RectTransform rect, float padX = 0f, float padY = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(padX, padY);
            rect.offsetMax = new Vector2(-padX, -padY);
        }

        public static string GetItemDisplayName(string itemId)
        {
            if (ItemCatalog.TryGet(itemId, out ItemDefinition def))
            {
                return def.DisplayName;
            }
            return itemId ?? string.Empty;
        }

        public static Color ParseHexColor(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color parsed))
            {
                return parsed;
            }
            return fallback;
        }

        public static string FormatCount(int value)
        {
            if (value >= 1000000)
            {
                return (value / 1000000.0).ToString("0.00") + "M";
            }
            if (value >= 10000)
            {
                return (value / 1000.0).ToString("0.0") + "K";
            }
            return value.ToString();
        }

        public static string FormatNumber(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return "MAX";
            }
            if (value >= 1e12)
            {
                return (value / 1e12).ToString("0.00") + "T";
            }
            if (value >= 1e9)
            {
                return (value / 1e9).ToString("0.00") + "B";
            }
            if (value >= 1e6)
            {
                return (value / 1e6).ToString("0.00") + "M";
            }
            if (value >= 1e4)
            {
                return (value / 1e3).ToString("0.0") + "K";
            }
            return Math.Floor(value).ToString("N0");
        }
    }

    /// <summary>
    /// Master procedural Canvas HUD manager for Pixel Factory Unity.
    /// Builds and maintains the Top Status Bar, Bottom Category-Grouped 13-Machine Hotbar,
    /// Rotation &amp; Bridge Length quick controls, Controls Hint Strip,
    /// right-side <see cref="MachineInspectorUI"/>, and tabbed <see cref="CraftingPanelUI"/>.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        private const float RefreshIntervalSeconds = 0.12f;

        private FactorySimulation _sim;
        private InputController _input;
        private ProceduralAudio _audio;
        private GameBootstrap _bootstrap;

        private bool _built;
        private float _refreshTimer;

        private Canvas _canvas;
        private MachineInspectorUI _inspector;
        private CraftingPanelUI _craftingPanel;

        // Top bar widgets
        private Text _throughputText;
        private Text _scoreText;
        private Text _multipliersText;
        private Button _milestoneButton;
        private Image _milestoneButtonImage;
        private Outline _milestoneButtonOutline;
        private Text _milestoneButtonLabel;
        private Button _craftToggleButton;
        private Image _craftToggleImage;
        private Button _muteButton;
        private Text _muteButtonLabel;

        // Bottom hotbar widgets
        private Button _inspectButton;
        private Image _inspectBg;
        private Outline _inspectOutline;
        private Button _demolishButton;
        private Image _demolishBg;
        private Outline _demolishOutline;

        private readonly Dictionary<MachineType, HotbarMachineSlot> _machineSlots =
            new Dictionary<MachineType, HotbarMachineSlot>(13);

        // Context controls (Rotation + Bridge Length)
        private Text _rotationIndicatorText;
        private GameObject _bridgeControlsGroup;
        private Text _bridgeLengthIndicatorText;
        private Button _bridgeDecBtn;
        private Button _bridgeIncBtn;

        // Controls hint + hover status
        private Text _hoverInfoText;

        private sealed class HotbarMachineSlot
        {
            public MachineType Type;
            public Button Button;
            public Image Background;
            public Outline Outline;
            public Text CountText;
            public Image IconImage;
        }

        public MachineInspectorUI Inspector { get { return _inspector; } }
        public CraftingPanelUI CraftingPanel { get { return _craftingPanel; } }

        /// <summary>
        /// Initializes (or cleanly rebinds) the procedural HUD Canvas and all child panels.
        /// Idempotent: calling Initialize again after LoadGame rebinds cleanly without duplicating UI.
        /// </summary>
        public void Initialize(
            FactorySimulation sim,
            InputController input,
            ProceduralAudio audio,
            GameBootstrap bootstrap = null)
        {
            UnsubscribeEvents();

            _sim = sim;
            _input = input;
            _audio = audio;
            _bootstrap = bootstrap;

            EnsureEventSystem();

            if (!_built)
            {
                BuildCanvasAndHud();
                _built = true;
            }

            if (_inspector != null)
            {
                _inspector.RebindSimulation(_sim);
                _inspector.SetSelectedTile(_input != null ? _input.SelectedTile : null);
            }

            if (_craftingPanel != null)
            {
                _craftingPanel.RebindSimulation(_sim);
            }

            SubscribeEvents();
            RefreshAll();
        }

        /// <summary>
        /// Rebinds the HUD and sub-panels to a new <see cref="FactorySimulation"/> instance (e.g., after LoadGame).
        /// </summary>
        public void RebindSimulation(FactorySimulation sim)
        {
            UnsubscribeSimulationEvents(_sim);
            _sim = sim;
            SubscribeSimulationEvents(_sim);

            if (_inspector != null)
            {
                _inspector.RebindSimulation(_sim);
                _inspector.SetSelectedTile(_input != null ? _input.SelectedTile : null);
            }

            if (_craftingPanel != null)
            {
                _craftingPanel.RebindSimulation(_sim);
            }

            RefreshAll();
        }

        /// <summary>
        /// Toggles the tabbed Crafting, Hand Processing &amp; Exponential Milestones modal panel.
        /// </summary>
        public void ToggleCraftingPanel()
        {
            if (_craftingPanel == null)
            {
                return;
            }

            _craftingPanel.Toggle();
            UpdateCraftingButtonHighlight();
        }

        private void Update()
        {
            if (!_built)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.C))
            {
                ToggleCraftingPanel();
            }
            else if (Input.GetKeyDown(KeyCode.Escape) && _craftingPanel != null && _craftingPanel.IsOpen)
            {
                _craftingPanel.SetOpen(false);
                UpdateCraftingButtonHighlight();
            }

            _refreshTimer += Time.unscaledDeltaTime;
            if (_refreshTimer >= RefreshIntervalSeconds)
            {
                _refreshTimer = 0f;
                RefreshDynamicHud();
            }
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
        }

        private void SubscribeEvents()
        {
            SubscribeSimulationEvents(_sim);

            if (_input != null)
            {
                _input.OnSelectionChanged += HandleSelectionChanged;
                _input.OnToolChanged += HandleToolChanged;
            }
        }

        private void UnsubscribeEvents()
        {
            UnsubscribeSimulationEvents(_sim);

            if (_input != null)
            {
                _input.OnSelectionChanged -= HandleSelectionChanged;
                _input.OnToolChanged -= HandleToolChanged;
            }
        }

        private void SubscribeSimulationEvents(FactorySimulation sim)
        {
            if (sim == null)
            {
                return;
            }

            sim.OnMachinePlaced += HandleMachinePlaced;
            sim.OnMachineRemoved += HandleMachineRemoved;
            sim.OnMachineUpgraded += HandleMachineUpgraded;
            sim.OnMilestoneUnlocked += HandleMilestoneUnlocked;
        }

        private void UnsubscribeSimulationEvents(FactorySimulation sim)
        {
            if (sim == null)
            {
                return;
            }

            sim.OnMachinePlaced -= HandleMachinePlaced;
            sim.OnMachineRemoved -= HandleMachineRemoved;
            sim.OnMachineUpgraded -= HandleMachineUpgraded;
            sim.OnMilestoneUnlocked -= HandleMilestoneUnlocked;
        }

        private void HandleSelectionChanged(GridPos? selectedTile)
        {
            if (_inspector != null)
            {
                _inspector.SetSelectedTile(selectedTile);
            }

            RefreshContextControls();
        }

        private void HandleToolChanged()
        {
            RefreshHotbarHighlights();
            RefreshContextControls();
        }

        private void HandleMachinePlaced(MachineInstance instance)
        {
            RefreshHotbarCounts();
            if (_inspector != null)
            {
                _inspector.Refresh();
            }
        }

        private void HandleMachineRemoved(GridPos pos, MachineType type)
        {
            RefreshHotbarCounts();
            if (_inspector != null)
            {
                _inspector.Refresh();
            }
        }

        private void HandleMachineUpgraded(MachineInstance machine, UpgradeStat stat)
        {
            RefreshTopBar();
            if (_inspector != null)
            {
                _inspector.Refresh();
            }
        }

        private void HandleMilestoneUnlocked(ProgressionMilestone milestone)
        {
            RefreshAll();
        }

        private void BuildCanvasAndHud()
        {
            GameObject canvasObj = new GameObject("FactoryHUDCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObj.transform.SetParent(transform, false);

            _canvas = canvasObj.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            BuildTopStatusBar(canvasObj.transform);
            BuildControlsHintStrip(canvasObj.transform);
            BuildBottomHotbar(canvasObj.transform);

            // Right-side Inspector Panel
            GameObject inspectorHost = new GameObject("MachineInspectorHost");
            inspectorHost.transform.SetParent(canvasObj.transform, false);
            _inspector = inspectorHost.AddComponent<MachineInspectorUI>();
            _inspector.Initialize(
                canvasObj.transform,
                _sim,
                _audio,
                onStateChanged: RefreshAll,
                onCloseRequested: delegate { _input?.ClearSelection(); });

            // Centered Modal Crafting / Resource / Milestone Panel (rendered last so it overlays HUD)
            GameObject craftingHost = new GameObject("CraftingPanelHost");
            craftingHost.transform.SetParent(canvasObj.transform, false);
            _craftingPanel = craftingHost.AddComponent<CraftingPanelUI>();
            _craftingPanel.Initialize(
                canvasObj.transform,
                _sim,
                _audio,
                onStateChanged: RefreshAll);
        }

        private void BuildTopStatusBar(Transform parent)
        {
            GameObject bar = FactoryUIStyle.CreatePanel(
                parent,
                "TopStatusBar",
                FactoryUIStyle.BgDark,
                FactoryUIStyle.BorderSteel,
                1.5f);
            RectTransform barRect = bar.GetComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0f, 1f);
            barRect.anchorMax = new Vector2(1f, 1f);
            barRect.pivot = new Vector2(0.5f, 1f);
            barRect.sizeDelta = new Vector2(0f, 44f);
            barRect.anchoredPosition = Vector2.zero;

            HorizontalLayoutGroup hlg = bar.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(10, 10, 5, 5);
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            // Title badge
            GameObject brand = FactoryUIStyle.CreatePanel(bar.transform, "BrandBadge", FactoryUIStyle.BgRecessed, FactoryUIStyle.AccentAmber, 1f);
            brand.AddComponent<LayoutElement>().preferredWidth = 128f;
            Text brandText = FactoryUIStyle.CreateText(brand.transform, "BrandText", "PIXEL FACTORY", 12, FactoryUIStyle.AccentAmber, TextAnchor.MiddleCenter, FontStyle.Bold);
            FactoryUIStyle.StretchFill(brandText.GetComponent<RectTransform>(), 4f, 0f);

            // Throughput metric
            GameObject rateBox = FactoryUIStyle.CreatePanel(bar.transform, "ThroughputBox", FactoryUIStyle.BgCard, FactoryUIStyle.BorderSteel, 1f);
            rateBox.AddComponent<LayoutElement>().preferredWidth = 126f;
            _throughputText = FactoryUIStyle.CreateText(rateBox.transform, "ThroughputText", "0.0 items/s", 12, FactoryUIStyle.AccentCyan, TextAnchor.MiddleCenter, FontStyle.Bold);
            FactoryUIStyle.StretchFill(_throughputText.GetComponent<RectTransform>(), 4f, 0f);

            // Exponential Score metric
            GameObject scoreBox = FactoryUIStyle.CreatePanel(bar.transform, "ScoreBox", FactoryUIStyle.BgCard, FactoryUIStyle.BorderSteel, 1f);
            scoreBox.AddComponent<LayoutElement>().preferredWidth = 148f;
            _scoreText = FactoryUIStyle.CreateText(scoreBox.transform, "ScoreText", "SCORE: 0", 12, FactoryUIStyle.AccentAmber, TextAnchor.MiddleCenter, FontStyle.Bold);
            FactoryUIStyle.StretchFill(_scoreText.GetComponent<RectTransform>(), 4f, 0f);

            // Global Multipliers metric
            GameObject multBox = FactoryUIStyle.CreatePanel(bar.transform, "MultipliersBox", FactoryUIStyle.BgCard, FactoryUIStyle.BorderSteel, 1f);
            multBox.AddComponent<LayoutElement>().preferredWidth = 186f;
            _multipliersText = FactoryUIStyle.CreateText(multBox.transform, "MultipliersText", "Speed x1.00 | Yield x1.00", 11, FactoryUIStyle.AccentEmerald, TextAnchor.MiddleCenter, FontStyle.Bold);
            FactoryUIStyle.StretchFill(_multipliersText.GetComponent<RectTransform>(), 4f, 0f);

            // Milestone Progress & Claim Button
            _milestoneButton = FactoryUIStyle.CreateButton(
                bar.transform,
                "MilestoneButton",
                "M1: 0%",
                11,
                FactoryUIStyle.ButtonNormal,
                FactoryUIStyle.AccentAmber,
                OnTopMilestoneClicked,
                FactoryUIStyle.BorderSteel);
            LayoutElement msLe = _milestoneButton.gameObject.AddComponent<LayoutElement>();
            msLe.preferredWidth = 196f;
            msLe.flexibleWidth = 1f;
            _milestoneButtonImage = _milestoneButton.GetComponent<Image>();
            _milestoneButtonOutline = _milestoneButton.GetComponent<Outline>();
            _milestoneButtonLabel = _milestoneButton.GetComponentInChildren<Text>();

            // Crafting / Inventory Toggle [C]
            _craftToggleButton = FactoryUIStyle.CreateButton(
                bar.transform,
                "CraftToggleButton",
                "CRAFT / INV [C]",
                11,
                FactoryUIStyle.AccentCyanDark,
                Color.white,
                ToggleCraftingPanel,
                FactoryUIStyle.AccentCyan);
            _craftToggleButton.gameObject.AddComponent<LayoutElement>().preferredWidth = 132f;
            _craftToggleImage = _craftToggleButton.GetComponent<Image>();

            // Save Button
            Button saveBtn = FactoryUIStyle.CreateButton(
                bar.transform,
                "SaveButton",
                "SAVE",
                11,
                FactoryUIStyle.ButtonNormal,
                FactoryUIStyle.TextPrimary,
                OnSaveClicked,
                FactoryUIStyle.BorderSteel);
            saveBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 62f;

            // Load Button
            Button loadBtn = FactoryUIStyle.CreateButton(
                bar.transform,
                "LoadButton",
                "LOAD",
                11,
                FactoryUIStyle.ButtonNormal,
                FactoryUIStyle.TextPrimary,
                OnLoadClicked,
                FactoryUIStyle.BorderSteel);
            loadBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 62f;

            // Mute Button
            _muteButton = FactoryUIStyle.CreateButton(
                bar.transform,
                "MuteButton",
                "SFX: ON",
                11,
                FactoryUIStyle.ButtonNormal,
                FactoryUIStyle.TextPrimary,
                OnMuteClicked,
                FactoryUIStyle.BorderSteel);
            _muteButton.gameObject.AddComponent<LayoutElement>().preferredWidth = 74f;
            _muteButtonLabel = _muteButton.GetComponentInChildren<Text>();
        }

        private void BuildControlsHintStrip(Transform parent)
        {
            GameObject strip = FactoryUIStyle.CreatePanel(
                parent,
                "ControlsHintStrip",
                new Color(0.055f, 0.070f, 0.100f, 0.90f),
                FactoryUIStyle.BorderSteel,
                1f);
            RectTransform stripRect = strip.GetComponent<RectTransform>();
            stripRect.anchorMin = new Vector2(0f, 0f);
            stripRect.anchorMax = new Vector2(1f, 0f);
            stripRect.pivot = new Vector2(0.5f, 0f);
            stripRect.sizeDelta = new Vector2(0f, 22f);
            stripRect.anchoredPosition = Vector2.zero;

            Text hintText = FactoryUIStyle.CreateText(
                strip.transform,
                "HintText",
                "WASD Pan | Scroll Zoom | Click Harvest/Place | R Rotate | [/] Bridge Len | U Upgrade | C Craft & Milestones | F5/F9 Save/Load",
                10,
                FactoryUIStyle.TextSecondary,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            RectTransform hintRect = hintText.GetComponent<RectTransform>();
            hintRect.anchorMin = new Vector2(0f, 0f);
            hintRect.anchorMax = new Vector2(0.76f, 1f);
            hintRect.offsetMin = new Vector2(10f, 0f);
            hintRect.offsetMax = Vector2.zero;

            _hoverInfoText = FactoryUIStyle.CreateText(
                strip.transform,
                "HoverInfo",
                string.Empty,
                10,
                FactoryUIStyle.AccentCyan,
                TextAnchor.MiddleRight,
                FontStyle.Bold);
            RectTransform hoverRect = _hoverInfoText.GetComponent<RectTransform>();
            hoverRect.anchorMin = new Vector2(0.76f, 0f);
            hoverRect.anchorMax = new Vector2(1f, 1f);
            hoverRect.offsetMin = Vector2.zero;
            hoverRect.offsetMax = new Vector2(-10f, 0f);
        }

        private void BuildBottomHotbar(Transform parent)
        {
            GameObject hotbar = FactoryUIStyle.CreatePanel(
                parent,
                "BottomHotbar",
                FactoryUIStyle.BgDark,
                FactoryUIStyle.BorderSteel,
                1.5f);
            RectTransform hbRect = hotbar.GetComponent<RectTransform>();
            hbRect.anchorMin = new Vector2(0.5f, 0f);
            hbRect.anchorMax = new Vector2(0.5f, 0f);
            hbRect.pivot = new Vector2(0.5f, 0f);
            hbRect.sizeDelta = new Vector2(1260f, 76f);
            hbRect.anchoredPosition = new Vector2(0f, 24f);

            HorizontalLayoutGroup hlg = hotbar.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(8, 8, 6, 6);
            hlg.spacing = 4f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            // Tools: Harvest/Inspect & Demolish
            _inspectButton = BuildToolSlot(
                hotbar.transform,
                "Tool_Inspect",
                "INSPECT",
                "Harvest",
                "Esc",
                FactoryUIStyle.AccentEmerald,
                delegate { _input?.SetToolHarvestInspect(); },
                out _inspectBg,
                out _inspectOutline);

            _demolishButton = BuildToolSlot(
                hotbar.transform,
                "Tool_Demolish",
                "DEMO",
                "Remove",
                "X",
                FactoryUIStyle.AccentCrimson,
                delegate { _input?.SetToolDemolish(); },
                out _demolishBg,
                out _demolishOutline);

            AddHotbarDivider(hotbar.transform);

            // Category 1: Conveyors (6)
            BuildMachineSlot(hotbar.transform, MachineType.ConveyorNormal, "Belt", "1");
            BuildMachineSlot(hotbar.transform, MachineType.ConveyorSplitter, "Split", "4");
            BuildMachineSlot(hotbar.transform, MachineType.ConveyorCombiner, "Comb", "5");
            BuildMachineSlot(hotbar.transform, MachineType.ConveyorCurveLeft, "CurveL", "2");
            BuildMachineSlot(hotbar.transform, MachineType.ConveyorCurveRight, "CurveR", "3");
            BuildMachineSlot(hotbar.transform, MachineType.ConveyorBridge, "Bridge", "6");

            AddHotbarDivider(hotbar.transform);

            // Category 2: Processors (3)
            BuildMachineSlot(hotbar.transform, MachineType.Sawmill, "Sawmill", "9");
            BuildMachineSlot(hotbar.transform, MachineType.Polisher, "Polisher", string.Empty);
            BuildMachineSlot(hotbar.transform, MachineType.Refiner, "Refiner", string.Empty);

            AddHotbarDivider(hotbar.transform);

            // Category 3: Harvesters (3)
            BuildMachineSlot(hotbar.transform, MachineType.Drill, "Drill", "8");
            BuildMachineSlot(hotbar.transform, MachineType.Sawblade, "Sawblade", "7");
            BuildMachineSlot(hotbar.transform, MachineType.RoboticArm, "Arm", string.Empty);

            AddHotbarDivider(hotbar.transform);

            // Category 4: Storage (1)
            BuildMachineSlot(hotbar.transform, MachineType.Storage, "Storage", "0");

            AddHotbarDivider(hotbar.transform);

            // Right-side Quick Controls: Rotation (R) + Bridge Length (-/+)
            BuildQuickControlsCluster(hotbar.transform);
        }

        private Button BuildToolSlot(
            Transform parent,
            string name,
            string topText,
            string bottomText,
            string hotkey,
            Color accentColor,
            UnityEngine.Events.UnityAction onClick,
            out Image bgImage,
            out Outline outline)
        {
            GameObject go = FactoryUIStyle.CreatePanel(parent, name, FactoryUIStyle.ButtonNormal, FactoryUIStyle.BorderSteel, 1.5f);
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredWidth = 58f;
            le.minWidth = 54f;

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            btn.onClick.AddListener(onClick);

            bgImage = go.GetComponent<Image>();
            outline = go.GetComponent<Outline>();

            if (!string.IsNullOrEmpty(hotkey))
            {
                Text hk = FactoryUIStyle.CreateText(go.transform, "Hotkey", hotkey, 9, FactoryUIStyle.TextMuted, TextAnchor.UpperLeft, FontStyle.Bold);
                RectTransform hkRect = hk.GetComponent<RectTransform>();
                hkRect.anchorMin = new Vector2(0f, 1f);
                hkRect.anchorMax = new Vector2(1f, 1f);
                hkRect.pivot = new Vector2(0f, 1f);
                hkRect.sizeDelta = new Vector2(-4f, 14f);
                hkRect.anchoredPosition = new Vector2(3f, -2f);
            }

            Text main = FactoryUIStyle.CreateText(go.transform, "Main", topText, 10, accentColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            RectTransform mainRect = main.GetComponent<RectTransform>();
            mainRect.anchorMin = new Vector2(0f, 0.30f);
            mainRect.anchorMax = new Vector2(1f, 0.85f);
            mainRect.offsetMin = Vector2.zero;
            mainRect.offsetMax = Vector2.zero;

            Text sub = FactoryUIStyle.CreateText(go.transform, "Sub", bottomText, 9, FactoryUIStyle.TextSecondary, TextAnchor.LowerCenter, FontStyle.Normal);
            RectTransform subRect = sub.GetComponent<RectTransform>();
            subRect.anchorMin = new Vector2(0f, 0f);
            subRect.anchorMax = new Vector2(1f, 0.34f);
            subRect.offsetMin = new Vector2(1f, 2f);
            subRect.offsetMax = new Vector2(-1f, 0f);

            return btn;
        }

        private void BuildMachineSlot(Transform parent, MachineType type, string shortName, string hotkey)
        {
            GameObject go = FactoryUIStyle.CreatePanel(parent, "Slot_" + type, FactoryUIStyle.ButtonNormal, FactoryUIStyle.BorderSteel, 1.5f);
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredWidth = 60f;
            le.minWidth = 56f;

            MachineType capturedType = type;
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            btn.onClick.AddListener(delegate { _input?.SetToolPlaceMachine(capturedType); });

            // Hotkey top-left
            if (!string.IsNullOrEmpty(hotkey))
            {
                Text hk = FactoryUIStyle.CreateText(go.transform, "Hotkey", hotkey, 9, FactoryUIStyle.TextMuted, TextAnchor.UpperLeft, FontStyle.Bold);
                RectTransform hkRect = hk.GetComponent<RectTransform>();
                hkRect.anchorMin = new Vector2(0f, 1f);
                hkRect.anchorMax = new Vector2(0.5f, 1f);
                hkRect.pivot = new Vector2(0f, 1f);
                hkRect.sizeDelta = new Vector2(0f, 14f);
                hkRect.anchoredPosition = new Vector2(3f, -2f);
            }

            // Owned count top-right
            Text countText = FactoryUIStyle.CreateText(go.transform, "Count", "0", 10, FactoryUIStyle.AccentCyan, TextAnchor.UpperRight, FontStyle.Bold);
            RectTransform countRect = countText.GetComponent<RectTransform>();
            countRect.anchorMin = new Vector2(0.35f, 1f);
            countRect.anchorMax = new Vector2(1f, 1f);
            countRect.pivot = new Vector2(1f, 1f);
            countRect.sizeDelta = new Vector2(0f, 15f);
            countRect.anchoredPosition = new Vector2(-3f, -2f);

            // Crisp machine pixel sprite center
            Image iconImg = FactoryUIStyle.CreateIcon(go.transform, "Icon", FactoryUIStyle.GetMachineSprite(type), 28f);
            RectTransform iconRect = iconImg.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0.5f, 0.56f);
            iconRect.anchorMax = new Vector2(0.5f, 0.56f);
            iconRect.sizeDelta = new Vector2(28f, 28f);

            // Short label bottom
            Text label = FactoryUIStyle.CreateText(go.transform, "Label", shortName, 9, FactoryUIStyle.TextPrimary, TextAnchor.LowerCenter, FontStyle.Normal);
            RectTransform labelRect = label.GetComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(1f, 0.30f);
            labelRect.offsetMin = new Vector2(1f, 2f);
            labelRect.offsetMax = new Vector2(-1f, 0f);

            _machineSlots[type] = new HotbarMachineSlot
            {
                Type = type,
                Button = btn,
                Background = go.GetComponent<Image>(),
                Outline = go.GetComponent<Outline>(),
                CountText = countText,
                IconImage = iconImg
            };
        }

        private void AddHotbarDivider(Transform parent)
        {
            GameObject div = new GameObject("Divider", typeof(RectTransform), typeof(Image));
            div.transform.SetParent(parent, false);
            div.GetComponent<Image>().color = FactoryUIStyle.BorderSteel;
            div.GetComponent<Image>().raycastTarget = false;
            LayoutElement le = div.AddComponent<LayoutElement>();
            le.preferredWidth = 2f;
            le.minWidth = 2f;
        }

        private void BuildQuickControlsCluster(Transform parent)
        {
            GameObject cluster = FactoryUIStyle.CreatePanel(parent, "QuickControls", FactoryUIStyle.BgRecessed, FactoryUIStyle.BorderSteel, 1f);
            LayoutElement le = cluster.AddComponent<LayoutElement>();
            le.preferredWidth = 248f;
            le.flexibleWidth = 1f;

            VerticalLayoutGroup vlg = cluster.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(6, 6, 4, 4);
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = true;

            // Row 1: Rotation indicator + CCW / CW [R]
            GameObject rotRow = new GameObject("RotationRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rotRow.transform.SetParent(cluster.transform, false);
            HorizontalLayoutGroup rotHlg = rotRow.GetComponent<HorizontalLayoutGroup>();
            rotHlg.spacing = 4f;
            rotHlg.childControlWidth = true;
            rotHlg.childControlHeight = true;
            rotHlg.childForceExpandWidth = false;
            rotHlg.childForceExpandHeight = true;

            _rotationIndicatorText = FactoryUIStyle.CreateText(rotRow.transform, "RotLabel", "Dir: North", 11, FactoryUIStyle.AccentAmber, TextAnchor.MiddleLeft, FontStyle.Bold);
            _rotationIndicatorText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            Button ccwBtn = FactoryUIStyle.CreateButton(
                rotRow.transform,
                "QuickRotCCW",
                "CCW",
                10,
                FactoryUIStyle.ButtonNormal,
                FactoryUIStyle.TextPrimary,
                delegate { _input?.RotatePlacementOrSelected(false); },
                FactoryUIStyle.BorderSteel);
            ccwBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 44f;

            Button cwBtn = FactoryUIStyle.CreateButton(
                rotRow.transform,
                "QuickRotCW",
                "Rot [R]",
                10,
                FactoryUIStyle.ButtonNormal,
                FactoryUIStyle.TextPrimary,
                delegate { _input?.RotatePlacementOrSelected(true); },
                FactoryUIStyle.BorderSteel);
            cwBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 58f;

            // Row 2: Bridge Length indicator + - / + buttons (highlighted when Bridge active/selected)
            _bridgeControlsGroup = new GameObject("BridgeRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            _bridgeControlsGroup.transform.SetParent(cluster.transform, false);
            HorizontalLayoutGroup brHlg = _bridgeControlsGroup.GetComponent<HorizontalLayoutGroup>();
            brHlg.spacing = 4f;
            brHlg.childControlWidth = true;
            brHlg.childControlHeight = true;
            brHlg.childForceExpandWidth = false;
            brHlg.childForceExpandHeight = true;

            _bridgeLengthIndicatorText = FactoryUIStyle.CreateText(_bridgeControlsGroup.transform, "BridgeLenLabel", "Bridge: 2 tiles", 10, FactoryUIStyle.AccentCyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            _bridgeLengthIndicatorText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            _bridgeDecBtn = FactoryUIStyle.CreateButton(
                _bridgeControlsGroup.transform,
                "BridgeLenMinus",
                "- [",
                10,
                FactoryUIStyle.ButtonNormal,
                FactoryUIStyle.TextPrimary,
                delegate { _input?.AdjustBridgeLength(-1); },
                FactoryUIStyle.BorderSteel);
            _bridgeDecBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 44f;

            _bridgeIncBtn = FactoryUIStyle.CreateButton(
                _bridgeControlsGroup.transform,
                "BridgeLenPlus",
                "+ ]",
                10,
                FactoryUIStyle.ButtonNormal,
                FactoryUIStyle.TextPrimary,
                delegate { _input?.AdjustBridgeLength(1); },
                FactoryUIStyle.BorderSteel);
            _bridgeIncBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 58f;
        }

        private void RefreshAll()
        {
            RefreshTopBar();
            RefreshHotbarCounts();
            RefreshHotbarHighlights();
            RefreshContextControls();
            RefreshHoverInfo();
            UpdateCraftingButtonHighlight();

            if (_inspector != null)
            {
                _inspector.Refresh();
            }

            if (_craftingPanel != null && _craftingPanel.IsOpen)
            {
                _craftingPanel.Refresh();
            }
        }

        private void RefreshDynamicHud()
        {
            RefreshTopBar();
            RefreshHotbarCounts();
            RefreshContextControls();
            RefreshHoverInfo();
            UpdateCraftingButtonHighlight();

            if (_inspector != null && _inspector.IsVisible)
            {
                _inspector.Refresh();
            }

            if (_craftingPanel != null && _craftingPanel.IsOpen)
            {
                _craftingPanel.Refresh();
            }
        }

        private void RefreshTopBar()
        {
            if (_sim == null)
            {
                return;
            }

            _throughputText.text = _sim.Metrics.ItemsPerSecond.ToString("0.0") + " items/s";
            _scoreText.text = "SCORE: " + FactoryUIStyle.FormatNumber(_sim.Metrics.ExponentialAutomationScore);
            _multipliersText.text =
                "Speed x" + _sim.GetGlobalSpeedMultiplier().ToString("0.00") +
                " | Yield x" + _sim.GetGlobalYieldMultiplier().ToString("0.00");

            ProgressionMilestone next = _sim.GetNextMilestone();
            if (next == null)
            {
                _milestoneButtonLabel.text = "ALL 7 MILESTONES CLAIMED!";
                _milestoneButtonLabel.color = FactoryUIStyle.AccentEmerald;
                _milestoneButtonImage.color = FactoryUIStyle.AccentEmeraldDark;
                _milestoneButtonOutline.effectColor = FactoryUIStyle.AccentEmerald;
            }
            else
            {
                bool ready = _sim.CanClaimNextMilestone();
                if (ready)
                {
                    _milestoneButtonLabel.text = "CLAIM TIER " + next.Tier + ": " + next.Name + "!";
                    _milestoneButtonLabel.color = Color.white;
                    _milestoneButtonImage.color = FactoryUIStyle.AccentEmeraldDark;
                    _milestoneButtonOutline.effectColor = FactoryUIStyle.AccentEmerald;
                }
                else
                {
                    int pct = Mathf.RoundToInt(ComputeMilestoneProgress(next) * 100f);
                    _milestoneButtonLabel.text = "M" + next.Tier + " (" + pct + "%): " + next.Name;
                    _milestoneButtonLabel.color = FactoryUIStyle.AccentAmber;
                    _milestoneButtonImage.color = FactoryUIStyle.ButtonNormal;
                    _milestoneButtonOutline.effectColor = FactoryUIStyle.BorderSteel;
                }
            }

            if (_muteButtonLabel != null && _audio != null)
            {
                _muteButtonLabel.text = _audio.Muted ? "SFX: OFF" : "SFX: ON";
                _muteButtonLabel.color = _audio.Muted ? FactoryUIStyle.AccentCrimson : FactoryUIStyle.TextPrimary;
            }
        }

        private void RefreshHotbarCounts()
        {
            if (_sim == null)
            {
                return;
            }

            foreach (KeyValuePair<MachineType, HotbarMachineSlot> kvp in _machineSlots)
            {
                HotbarMachineSlot slot = kvp.Value;
                int count = _sim.GetMachineInventoryCount(kvp.Key);
                slot.CountText.text = FactoryUIStyle.FormatCount(count);
                slot.CountText.color = count > 0 ? FactoryUIStyle.AccentCyan : FactoryUIStyle.TextMuted;
                slot.IconImage.color = count > 0 ? Color.white : new Color(0.65f, 0.65f, 0.70f, 0.65f);
            }
        }

        private void RefreshHotbarHighlights()
        {
            ToolMode tool = _input != null ? _input.CurrentTool : ToolMode.HarvestInspect;
            MachineType selectedMachine = _input != null ? _input.SelectedMachineType : MachineType.ConveyorNormal;

            bool isInspect = tool == ToolMode.HarvestInspect;
            _inspectBg.color = isInspect ? FactoryUIStyle.ButtonActive : FactoryUIStyle.ButtonNormal;
            _inspectOutline.effectColor = isInspect ? FactoryUIStyle.AccentEmerald : FactoryUIStyle.BorderSteel;

            bool isDemo = tool == ToolMode.Demolish;
            _demolishBg.color = isDemo ? FactoryUIStyle.AccentCrimsonDark : FactoryUIStyle.ButtonNormal;
            _demolishOutline.effectColor = isDemo ? FactoryUIStyle.AccentCrimson : FactoryUIStyle.BorderSteel;

            foreach (KeyValuePair<MachineType, HotbarMachineSlot> kvp in _machineSlots)
            {
                bool active = tool == ToolMode.PlaceMachine && selectedMachine == kvp.Key;
                kvp.Value.Background.color = active ? FactoryUIStyle.ButtonActive : FactoryUIStyle.ButtonNormal;
                kvp.Value.Outline.effectColor = active ? FactoryUIStyle.AccentAmber : FactoryUIStyle.BorderSteel;
            }
        }

        private void RefreshContextControls()
        {
            if (_input == null)
            {
                return;
            }

            Direction displayDir = _input.PlacementFacing;
            bool bridgeContext = _input.CurrentTool == ToolMode.PlaceMachine &&
                                 _input.SelectedMachineType == MachineType.ConveyorBridge;
            int bridgeLen = _input.PlacementBridgeLength;

            if (_input.CurrentTool != ToolMode.PlaceMachine && _sim != null && _input.SelectedTile.HasValue)
            {
                MachineInstance selected = _sim.GetMachine(_input.SelectedTile.Value);
                if (selected != null)
                {
                    displayDir = selected.Facing;
                    if (selected.Type == MachineType.ConveyorBridge)
                    {
                        bridgeContext = true;
                        bridgeLen = selected.BridgeLength;
                    }
                }
            }

            _rotationIndicatorText.text = "Facing: " + displayDir;

            if (_bridgeControlsGroup != null)
            {
                _bridgeControlsGroup.SetActive(bridgeContext);
                if (bridgeContext)
                {
                    _bridgeLengthIndicatorText.text = "Bridge: " + bridgeLen + " tiles";
                    _bridgeDecBtn.interactable = bridgeLen > MachineCatalog.BridgeMinLength;
                    _bridgeIncBtn.interactable = bridgeLen < MachineCatalog.BridgeMaxLength;
                }
            }
        }

        private void RefreshHoverInfo()
        {
            if (_hoverInfoText == null)
            {
                return;
            }

            if (_sim == null || _input == null || !_input.HoveredTile.HasValue)
            {
                _hoverInfoText.text = string.Empty;
                return;
            }

            GridPos pos = _input.HoveredTile.Value;
            MachineInstance machine = _sim.GetMachine(pos);
            ResourceNode node = _sim.Grid.GetResource(pos);

            if (machine != null)
            {
                _hoverInfoText.text = pos + " " + machine.Definition.DisplayName + " (Spd " + machine.SpeedLevel + " / Eff " + machine.EfficiencyLevel + ")";
            }
            else if (node != null)
            {
                ResourceDefinition rDef = ResourceCatalog.Get(node.ResourceType);
                string state = node.IsDepleted
                    ? ("Regen " + Mathf.Max(0f, node.RegenDuration - node.RegenTimer).ToString("0.0") + "s")
                    : ("HP " + node.CurrentHp.ToString("0") + "/" + node.MaxHp.ToString("0"));
                _hoverInfoText.text = pos + " " + rDef.DisplayName + " T" + rDef.HardnessTier + " (" + state + ")";
            }
            else
            {
                _hoverInfoText.text = "Tile " + pos;
            }
        }

        private void UpdateCraftingButtonHighlight()
        {
            if (_craftToggleImage == null || _craftingPanel == null)
            {
                return;
            }

            _craftToggleImage.color = _craftingPanel.IsOpen
                ? FactoryUIStyle.AccentAmberDark
                : FactoryUIStyle.AccentCyanDark;
        }

        private float ComputeMilestoneProgress(ProgressionMilestone milestone)
        {
            if (_sim == null || milestone == null || milestone.Requirements.Count == 0)
            {
                return 0f;
            }

            float sum = 0f;
            for (int i = 0; i < milestone.Requirements.Count; i++)
            {
                Ingredient ing = milestone.Requirements[i];
                int have = _sim.GetTotalItemCount(ing.ItemId);
                sum += ing.Amount > 0 ? Mathf.Clamp01((float)have / ing.Amount) : 1f;
            }
            return sum / milestone.Requirements.Count;
        }

        private void OnTopMilestoneClicked()
        {
            if (_sim == null)
            {
                return;
            }

            if (_sim.CanClaimNextMilestone())
            {
                if (_sim.ClaimNextMilestone())
                {
                    _audio?.PlayMilestone();
                    RefreshAll();
                }
            }
            else if (_craftingPanel != null)
            {
                _craftingPanel.SetOpen(true);
                _craftingPanel.SelectTab(CraftingPanelUI.TabMilestones);
                UpdateCraftingButtonHighlight();
            }
        }

        private void OnSaveClicked()
        {
            if (_bootstrap != null)
            {
                _bootstrap.SaveGame();
            }
        }

        private void OnLoadClicked()
        {
            if (_bootstrap != null)
            {
                _bootstrap.LoadGame();
            }
        }

        private void OnMuteClicked()
        {
            if (_audio != null)
            {
                _audio.ToggleMute();
                RefreshTopBar();
            }
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindObjectOfType<EventSystem>() != null)
            {
                return;
            }

            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<StandaloneInputModule>();
        }
    }
}
