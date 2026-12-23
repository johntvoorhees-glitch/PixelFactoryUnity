using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using PixelFactory.Core.Data;
using PixelFactory.Core.Grid;
using PixelFactory.Core.Simulation;

namespace PixelFactory.Unity
{
    /// <summary>
    /// Right-side contextual inspector HUD displaying live stats, rotation/bridge controls,
    /// Speed &amp; Efficiency upgrade buttons, buffers, and progress for a selected Machine,
    /// OR hardness tier, HP, regeneration timer, yield info, and manual harvest for a selected ResourceNode.
    /// </summary>
    public class MachineInspectorUI : MonoBehaviour
    {
        private FactorySimulation _sim;
        private ProceduralAudio _audio;
        private Action _onStateChanged;
        private Action _onCloseRequested;

        private GridPos? _selectedTile;
        private bool _initialized;

        private GameObject _panelRoot;
        private Image _headerIcon;
        private Text _titleText;
        private Text _subtitleText;

        // Machine section
        private GameObject _machineSection;
        private Text _machineDescText;
        private Text _facingText;
        private Button _rotateCcwButton;
        private Button _rotateCwButton;

        private GameObject _bridgeRow;
        private Text _bridgeLengthText;
        private Button _bridgeDecButton;
        private Button _bridgeIncButton;

        private Text _speedHeaderText;
        private Text _speedCostText;
        private Button _upgradeSpeedButton;
        private Image _upgradeSpeedImage;
        private Text _upgradeSpeedLabel;

        private Text _effHeaderText;
        private Text _effCostText;
        private Button _upgradeEffButton;
        private Image _upgradeEffImage;
        private Text _upgradeEffLabel;

        private Text _recipeStatusText;
        private Image _progressBarFill;
        private Text _progressBarLabel;
        private Text _bufferContentsText;
        private Text _underNodeText;
        private Button _demolishButton;

        // Resource section
        private GameObject _resourceSection;
        private Image _tierBadgeBg;
        private Text _tierBadgeText;
        private Image _hpBarFill;
        private Text _hpBarLabel;
        private Image _regenBarFill;
        private Text _regenBarLabel;
        private Text _regenInfoText;
        private Image _rawItemIcon;
        private Text _rawItemText;
        private Image _processedItemIcon;
        private Text _processedItemText;
        private Button _manualHarvestButton;
        private Image _manualHarvestImage;
        private Text _manualHarvestLabel;

        private readonly StringBuilder _sb = new StringBuilder(256);

        /// <summary>
        /// True when the inspector panel is currently visible.
        /// </summary>
        public bool IsVisible
        {
            get { return _panelRoot != null && _panelRoot.activeSelf; }
        }

        /// <summary>
        /// Builds the inspector panel under <paramref name="parentCanvas"/> and binds it to simulation/audio.
        /// </summary>
        public void Initialize(
            Transform parentCanvas,
            FactorySimulation sim,
            ProceduralAudio audio,
            Action onStateChanged = null,
            Action onCloseRequested = null)
        {
            _sim = sim;
            _audio = audio;
            _onStateChanged = onStateChanged;
            _onCloseRequested = onCloseRequested;

            if (!_initialized)
            {
                BuildUI(parentCanvas);
                _initialized = true;
            }

            SetSelectedTile(null);
        }

        /// <summary>
        /// Rebinds the inspector to a newly loaded <see cref="FactorySimulation"/>.
        /// </summary>
        public void RebindSimulation(FactorySimulation sim)
        {
            _sim = sim;
            Refresh();
        }

        /// <summary>
        /// Sets the currently inspected grid tile and refreshes visibility/contents.
        /// </summary>
        public void SetSelectedTile(GridPos? tile)
        {
            _selectedTile = tile;
            Refresh();
        }

        /// <summary>
        /// Refreshes all live telemetry, HP/regen bars, upgrade costs, and buffers for the selected tile.
        /// </summary>
        public void Refresh()
        {
            if (!_initialized || _panelRoot == null)
            {
                return;
            }

            if (_sim == null || !_selectedTile.HasValue || !_sim.Grid.InBounds(_selectedTile.Value))
            {
                _panelRoot.SetActive(false);
                return;
            }

            GridPos pos = _selectedTile.Value;
            MachineInstance machine = _sim.GetMachine(pos);
            ResourceNode node = _sim.Grid.GetResource(pos);

            if (machine != null)
            {
                _panelRoot.SetActive(true);
                _machineSection.SetActive(true);
                _resourceSection.SetActive(false);
                RefreshMachineView(machine, node);
            }
            else if (node != null)
            {
                _panelRoot.SetActive(true);
                _machineSection.SetActive(false);
                _resourceSection.SetActive(true);
                RefreshResourceView(node);
            }
            else
            {
                _panelRoot.SetActive(false);
            }
        }

        private void BuildUI(Transform parentCanvas)
        {
            _panelRoot = FactoryUIStyle.CreatePanel(
                parentCanvas,
                "MachineInspectorPanel",
                FactoryUIStyle.BgDark,
                FactoryUIStyle.BorderSteel,
                2f);

            RectTransform rootRect = _panelRoot.GetComponent<RectTransform>();
            rootRect.anchorMin = new Vector2(1f, 0.5f);
            rootRect.anchorMax = new Vector2(1f, 0.5f);
            rootRect.pivot = new Vector2(1f, 0.5f);
            rootRect.sizeDelta = new Vector2(316f, 515f);
            rootRect.anchoredPosition = new Vector2(-10f, 12f);

            VerticalLayoutGroup rootVlg = _panelRoot.AddComponent<VerticalLayoutGroup>();
            rootVlg.padding = new RectOffset(10, 10, 10, 10);
            rootVlg.spacing = 8f;
            rootVlg.childControlWidth = true;
            rootVlg.childControlHeight = true;
            rootVlg.childForceExpandWidth = true;
            rootVlg.childForceExpandHeight = false;

            // Header bar with Icon + Title + Close button
            GameObject header = FactoryUIStyle.CreatePanel(
                _panelRoot.transform,
                "InspectorHeader",
                FactoryUIStyle.BgRecessed,
                FactoryUIStyle.BorderSteel,
                1f);
            header.AddComponent<LayoutElement>().preferredHeight = 52f;

            HorizontalLayoutGroup headerHlg = header.AddComponent<HorizontalLayoutGroup>();
            headerHlg.padding = new RectOffset(8, 6, 6, 6);
            headerHlg.spacing = 8f;
            headerHlg.childAlignment = TextAnchor.MiddleLeft;
            headerHlg.childControlWidth = true;
            headerHlg.childControlHeight = true;
            headerHlg.childForceExpandWidth = false;
            headerHlg.childForceExpandHeight = false;

            _headerIcon = FactoryUIStyle.CreateIcon(header.transform, "HeaderIcon", null, 36f);
            LayoutElement hIconLe = _headerIcon.gameObject.AddComponent<LayoutElement>();
            hIconLe.preferredWidth = 36f;
            hIconLe.preferredHeight = 36f;
            hIconLe.minWidth = 36f;

            GameObject titleCol = new GameObject("TitleCol", typeof(RectTransform), typeof(VerticalLayoutGroup));
            titleCol.transform.SetParent(header.transform, false);
            titleCol.AddComponent<LayoutElement>().flexibleWidth = 1f;
            VerticalLayoutGroup titleVlg = titleCol.GetComponent<VerticalLayoutGroup>();
            titleVlg.spacing = 1f;
            titleVlg.childControlWidth = true;
            titleVlg.childControlHeight = true;
            titleVlg.childForceExpandWidth = true;
            titleVlg.childForceExpandHeight = false;

            _titleText = FactoryUIStyle.CreateText(
                titleCol.transform,
                "TitleText",
                "Machine",
                14,
                FactoryUIStyle.AccentAmber,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _titleText.gameObject.AddComponent<LayoutElement>().preferredHeight = 20f;

            _subtitleText = FactoryUIStyle.CreateText(
                titleCol.transform,
                "SubtitleText",
                "Category | (0, 0)",
                10,
                FactoryUIStyle.TextSecondary,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            _subtitleText.gameObject.AddComponent<LayoutElement>().preferredHeight = 16f;

            Button closeBtn = FactoryUIStyle.CreateButton(
                header.transform,
                "CloseInspector",
                "X",
                12,
                FactoryUIStyle.ButtonNormal,
                FactoryUIStyle.TextPrimary,
                delegate { _onCloseRequested?.Invoke(); },
                FactoryUIStyle.BorderSteel);
            LayoutElement closeLe = closeBtn.gameObject.AddComponent<LayoutElement>();
            closeLe.preferredWidth = 28f;
            closeLe.preferredHeight = 28f;
            closeLe.minWidth = 28f;

            // Machine Inspector Section
            BuildMachineSection(_panelRoot.transform);

            // Resource Inspector Section
            BuildResourceSection(_panelRoot.transform);
        }

        private void BuildMachineSection(Transform parent)
        {
            _machineSection = new GameObject("MachineSection", typeof(RectTransform), typeof(VerticalLayoutGroup));
            _machineSection.transform.SetParent(parent, false);
            _machineSection.AddComponent<LayoutElement>().flexibleHeight = 1f;

            VerticalLayoutGroup vlg = _machineSection.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 7f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Description
            _machineDescText = FactoryUIStyle.CreateText(
                _machineSection.transform,
                "Desc",
                string.Empty,
                10,
                FactoryUIStyle.TextSecondary,
                TextAnchor.UpperLeft,
                FontStyle.Normal);
            _machineDescText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _machineDescText.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;

            // Facing & Rotate row
            GameObject facingCard = FactoryUIStyle.CreatePanel(
                _machineSection.transform,
                "FacingCard",
                FactoryUIStyle.BgCard,
                FactoryUIStyle.BorderSteel,
                1f);
            facingCard.AddComponent<LayoutElement>().preferredHeight = 36f;

            HorizontalLayoutGroup faceHlg = facingCard.AddComponent<HorizontalLayoutGroup>();
            faceHlg.padding = new RectOffset(8, 8, 4, 4);
            faceHlg.spacing = 6f;
            faceHlg.childAlignment = TextAnchor.MiddleLeft;
            faceHlg.childControlWidth = true;
            faceHlg.childControlHeight = true;
            faceHlg.childForceExpandWidth = false;
            faceHlg.childForceExpandHeight = false;

            _facingText = FactoryUIStyle.CreateText(
                facingCard.transform,
                "FacingLabel",
                "Facing: North",
                12,
                FactoryUIStyle.TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _facingText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            _rotateCcwButton = FactoryUIStyle.CreateButton(
                facingCard.transform,
                "RotateCCW",
                "CCW",
                11,
                FactoryUIStyle.ButtonNormal,
                FactoryUIStyle.TextPrimary,
                delegate { OnRotateClicked(false); },
                FactoryUIStyle.BorderSteel);
            LayoutElement ccwLe = _rotateCcwButton.gameObject.AddComponent<LayoutElement>();
            ccwLe.preferredWidth = 56f;
            ccwLe.preferredHeight = 26f;

            _rotateCwButton = FactoryUIStyle.CreateButton(
                facingCard.transform,
                "RotateCW",
                "CW [R]",
                11,
                FactoryUIStyle.ButtonNormal,
                FactoryUIStyle.TextPrimary,
                delegate { OnRotateClicked(true); },
                FactoryUIStyle.BorderSteel);
            LayoutElement cwLe = _rotateCwButton.gameObject.AddComponent<LayoutElement>();
            cwLe.preferredWidth = 64f;
            cwLe.preferredHeight = 26f;

            // Bridge Length Row (only active for ConveyorBridge)
            _bridgeRow = FactoryUIStyle.CreatePanel(
                _machineSection.transform,
                "BridgeRow",
                FactoryUIStyle.BgCard,
                FactoryUIStyle.AccentCyan,
                1f);
            _bridgeRow.AddComponent<LayoutElement>().preferredHeight = 36f;

            HorizontalLayoutGroup bridgeHlg = _bridgeRow.AddComponent<HorizontalLayoutGroup>();
            bridgeHlg.padding = new RectOffset(8, 8, 4, 4);
            bridgeHlg.spacing = 6f;
            bridgeHlg.childAlignment = TextAnchor.MiddleLeft;
            bridgeHlg.childControlWidth = true;
            bridgeHlg.childControlHeight = true;
            bridgeHlg.childForceExpandWidth = false;
            bridgeHlg.childForceExpandHeight = false;

            _bridgeLengthText = FactoryUIStyle.CreateText(
                _bridgeRow.transform,
                "BridgeLabel",
                "Span: 2 tiles",
                11,
                FactoryUIStyle.AccentCyan,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _bridgeLengthText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            _bridgeDecButton = FactoryUIStyle.CreateButton(
                _bridgeRow.transform,
                "BridgeDec",
                "Len -",
                11,
                FactoryUIStyle.ButtonNormal,
                FactoryUIStyle.TextPrimary,
                delegate { OnBridgeDeltaClicked(-1); },
                FactoryUIStyle.BorderSteel);
            LayoutElement bDecLe = _bridgeDecButton.gameObject.AddComponent<LayoutElement>();
            bDecLe.preferredWidth = 52f;
            bDecLe.preferredHeight = 26f;

            _bridgeIncButton = FactoryUIStyle.CreateButton(
                _bridgeRow.transform,
                "BridgeInc",
                "Len +",
                11,
                FactoryUIStyle.ButtonNormal,
                FactoryUIStyle.TextPrimary,
                delegate { OnBridgeDeltaClicked(1); },
                FactoryUIStyle.BorderSteel);
            LayoutElement bIncLe = _bridgeIncButton.gameObject.AddComponent<LayoutElement>();
            bIncLe.preferredWidth = 52f;
            bIncLe.preferredHeight = 26f;

            // Speed Upgrade Card
            GameObject speedCard = FactoryUIStyle.CreatePanel(
                _machineSection.transform,
                "SpeedUpgradeCard",
                FactoryUIStyle.BgCard,
                FactoryUIStyle.BorderSteel,
                1f);
            speedCard.AddComponent<LayoutElement>().preferredHeight = 82f;
            VerticalLayoutGroup speedVlg = speedCard.AddComponent<VerticalLayoutGroup>();
            speedVlg.padding = new RectOffset(8, 8, 6, 6);
            speedVlg.spacing = 3f;
            speedVlg.childControlWidth = true;
            speedVlg.childControlHeight = true;
            speedVlg.childForceExpandWidth = true;
            speedVlg.childForceExpandHeight = false;

            _speedHeaderText = FactoryUIStyle.CreateText(
                speedCard.transform,
                "SpeedHeader",
                "Speed Lv 1/10  (1.00/s)",
                12,
                FactoryUIStyle.AccentCyan,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _speedHeaderText.gameObject.AddComponent<LayoutElement>().preferredHeight = 18f;

            _speedCostText = FactoryUIStyle.CreateText(
                speedCard.transform,
                "SpeedCost",
                "Cost: ...",
                10,
                FactoryUIStyle.TextSecondary,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            _speedCostText.supportRichText = true;
            _speedCostText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _speedCostText.gameObject.AddComponent<LayoutElement>().preferredHeight = 22f;

            _upgradeSpeedButton = FactoryUIStyle.CreateButton(
                speedCard.transform,
                "UpgradeSpeedBtn",
                "UPGRADE SPEED",
                11,
                FactoryUIStyle.ButtonNormal,
                FactoryUIStyle.TextPrimary,
                delegate { OnUpgradeClicked(UpgradeStat.Speed); },
                FactoryUIStyle.BorderSteel);
            _upgradeSpeedButton.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;
            _upgradeSpeedImage = _upgradeSpeedButton.GetComponent<Image>();
            _upgradeSpeedLabel = _upgradeSpeedButton.GetComponentInChildren<Text>();

            // Efficiency Upgrade Card
            GameObject effCard = FactoryUIStyle.CreatePanel(
                _machineSection.transform,
                "EfficiencyUpgradeCard",
                FactoryUIStyle.BgCard,
                FactoryUIStyle.BorderSteel,
                1f);
            effCard.AddComponent<LayoutElement>().preferredHeight = 82f;
            VerticalLayoutGroup effVlg = effCard.AddComponent<VerticalLayoutGroup>();
            effVlg.padding = new RectOffset(8, 8, 6, 6);
            effVlg.spacing = 3f;
            effVlg.childControlWidth = true;
            effVlg.childControlHeight = true;
            effVlg.childForceExpandWidth = true;
            effVlg.childForceExpandHeight = false;

            _effHeaderText = FactoryUIStyle.CreateText(
                effCard.transform,
                "EffHeader",
                "Efficiency Lv 1/10  (x1.00)",
                12,
                FactoryUIStyle.AccentEmerald,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _effHeaderText.gameObject.AddComponent<LayoutElement>().preferredHeight = 18f;

            _effCostText = FactoryUIStyle.CreateText(
                effCard.transform,
                "EffCost",
                "Cost: ...",
                10,
                FactoryUIStyle.TextSecondary,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            _effCostText.supportRichText = true;
            _effCostText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _effCostText.gameObject.AddComponent<LayoutElement>().preferredHeight = 22f;

            _upgradeEffButton = FactoryUIStyle.CreateButton(
                effCard.transform,
                "UpgradeEffBtn",
                "UPGRADE EFFICIENCY",
                11,
                FactoryUIStyle.ButtonNormal,
                FactoryUIStyle.TextPrimary,
                delegate { OnUpgradeClicked(UpgradeStat.Efficiency); },
                FactoryUIStyle.BorderSteel);
            _upgradeEffButton.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;
            _upgradeEffImage = _upgradeEffButton.GetComponent<Image>();
            _upgradeEffLabel = _upgradeEffButton.GetComponentInChildren<Text>();

            // Live Progress & Buffers Card
            GameObject statusCard = FactoryUIStyle.CreatePanel(
                _machineSection.transform,
                "LiveStatusCard",
                FactoryUIStyle.BgCard,
                FactoryUIStyle.BorderSteel,
                1f);
            LayoutElement statusLe = statusCard.AddComponent<LayoutElement>();
            statusLe.preferredHeight = 104f;
            statusLe.flexibleHeight = 1f;

            VerticalLayoutGroup statusVlg = statusCard.AddComponent<VerticalLayoutGroup>();
            statusVlg.padding = new RectOffset(8, 8, 6, 6);
            statusVlg.spacing = 4f;
            statusVlg.childControlWidth = true;
            statusVlg.childControlHeight = true;
            statusVlg.childForceExpandWidth = true;
            statusVlg.childForceExpandHeight = false;

            _recipeStatusText = FactoryUIStyle.CreateText(
                statusCard.transform,
                "RecipeStatus",
                "Status: Idle",
                11,
                FactoryUIStyle.AccentAmber,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            _recipeStatusText.gameObject.AddComponent<LayoutElement>().preferredHeight = 16f;

            GameObject progBar = FactoryUIStyle.CreateProgressBar(
                statusCard.transform,
                "ActionProgress",
                FactoryUIStyle.BgRecessed,
                FactoryUIStyle.AccentCyan,
                out _progressBarFill,
                out _progressBarLabel);
            progBar.AddComponent<LayoutElement>().preferredHeight = 16f;

            _bufferContentsText = FactoryUIStyle.CreateText(
                statusCard.transform,
                "BufferText",
                "Buffers: Empty",
                10,
                FactoryUIStyle.TextSecondary,
                TextAnchor.UpperLeft,
                FontStyle.Normal);
            _bufferContentsText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _bufferContentsText.verticalOverflow = VerticalWrapMode.Truncate;
            LayoutElement bufLe = _bufferContentsText.gameObject.AddComponent<LayoutElement>();
            bufLe.preferredHeight = 46f;
            bufLe.flexibleHeight = 1f;

            _underNodeText = FactoryUIStyle.CreateText(
                statusCard.transform,
                "UnderNodeText",
                string.Empty,
                10,
                FactoryUIStyle.AccentEmerald,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            _underNodeText.gameObject.AddComponent<LayoutElement>().preferredHeight = 15f;

            // Demolish button
            _demolishButton = FactoryUIStyle.CreateButton(
                _machineSection.transform,
                "DemolishBtn",
                "DEMOLISH MACHINE (Refunds Tile)",
                12,
                FactoryUIStyle.AccentCrimsonDark,
                Color.white,
                OnDemolishClicked,
                FactoryUIStyle.AccentCrimson);
            _demolishButton.gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;
        }

        private void BuildResourceSection(Transform parent)
        {
            _resourceSection = new GameObject("ResourceSection", typeof(RectTransform), typeof(VerticalLayoutGroup));
            _resourceSection.transform.SetParent(parent, false);
            _resourceSection.AddComponent<LayoutElement>().flexibleHeight = 1f;

            VerticalLayoutGroup vlg = _resourceSection.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 9f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Hardness Tier Badge
            GameObject tierCard = FactoryUIStyle.CreatePanel(
                _resourceSection.transform,
                "HardnessTierCard",
                FactoryUIStyle.BgCard,
                FactoryUIStyle.AccentAmber,
                1f);
            tierCard.AddComponent<LayoutElement>().preferredHeight = 34f;
            _tierBadgeBg = tierCard.GetComponent<Image>();

            _tierBadgeText = FactoryUIStyle.CreateText(
                tierCard.transform,
                "TierBadgeText",
                "Hardness Tier 1 / 7",
                12,
                Color.white,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            FactoryUIStyle.StretchFill(_tierBadgeText.GetComponent<RectTransform>(), 6f, 2f);

            // Health & Regeneration Card
            GameObject vitalsCard = FactoryUIStyle.CreatePanel(
                _resourceSection.transform,
                "VitalsCard",
                FactoryUIStyle.BgCard,
                FactoryUIStyle.BorderSteel,
                1f);
            vitalsCard.AddComponent<LayoutElement>().preferredHeight = 118f;

            VerticalLayoutGroup vitVlg = vitalsCard.AddComponent<VerticalLayoutGroup>();
            vitVlg.padding = new RectOffset(8, 8, 8, 8);
            vitVlg.spacing = 6f;
            vitVlg.childControlWidth = true;
            vitVlg.childControlHeight = true;
            vitVlg.childForceExpandWidth = true;
            vitVlg.childForceExpandHeight = false;

            Text hpTitle = FactoryUIStyle.CreateText(
                vitalsCard.transform,
                "HpTitle",
                "NODE INTEGRITY (HP)",
                10,
                FactoryUIStyle.TextSecondary,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            hpTitle.gameObject.AddComponent<LayoutElement>().preferredHeight = 14f;

            GameObject hpBar = FactoryUIStyle.CreateProgressBar(
                vitalsCard.transform,
                "HpBar",
                FactoryUIStyle.BgRecessed,
                FactoryUIStyle.AccentEmerald,
                out _hpBarFill,
                out _hpBarLabel);
            hpBar.AddComponent<LayoutElement>().preferredHeight = 20f;

            Text regenTitle = FactoryUIStyle.CreateText(
                vitalsCard.transform,
                "RegenTitle",
                "REGENERATION (PERMANENT NODE)",
                10,
                FactoryUIStyle.TextSecondary,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            regenTitle.gameObject.AddComponent<LayoutElement>().preferredHeight = 14f;

            GameObject regenBar = FactoryUIStyle.CreateProgressBar(
                vitalsCard.transform,
                "RegenBar",
                FactoryUIStyle.BgRecessed,
                FactoryUIStyle.AccentAmber,
                out _regenBarFill,
                out _regenBarLabel);
            regenBar.AddComponent<LayoutElement>().preferredHeight = 20f;

            _regenInfoText = FactoryUIStyle.CreateText(
                vitalsCard.transform,
                "RegenInfo",
                "Regen: 4.0s  |  Harder materials take longer to regrow",
                10,
                FactoryUIStyle.TextMuted,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            _regenInfoText.gameObject.AddComponent<LayoutElement>().preferredHeight = 16f;

            // Raw & Processed Yield Card
            GameObject itemsCard = FactoryUIStyle.CreatePanel(
                _resourceSection.transform,
                "ItemsCard",
                FactoryUIStyle.BgCard,
                FactoryUIStyle.BorderSteel,
                1f);
            itemsCard.AddComponent<LayoutElement>().preferredHeight = 112f;

            VerticalLayoutGroup itemVlg = itemsCard.AddComponent<VerticalLayoutGroup>();
            itemVlg.padding = new RectOffset(8, 8, 8, 8);
            itemVlg.spacing = 8f;
            itemVlg.childControlWidth = true;
            itemVlg.childControlHeight = true;
            itemVlg.childForceExpandWidth = true;
            itemVlg.childForceExpandHeight = false;

            Text yieldHeader = FactoryUIStyle.CreateText(
                itemsCard.transform,
                "YieldHeader",
                "HARVEST & PROCESSING OUTPUT",
                10,
                FactoryUIStyle.AccentCyan,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            yieldHeader.gameObject.AddComponent<LayoutElement>().preferredHeight = 14f;

            // Raw row
            GameObject rawRow = new GameObject("RawRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rawRow.transform.SetParent(itemsCard.transform, false);
            rawRow.AddComponent<LayoutElement>().preferredHeight = 32f;
            HorizontalLayoutGroup rawHlg = rawRow.GetComponent<HorizontalLayoutGroup>();
            rawHlg.spacing = 8f;
            rawHlg.childAlignment = TextAnchor.MiddleLeft;
            rawHlg.childControlWidth = true;
            rawHlg.childControlHeight = true;
            rawHlg.childForceExpandWidth = false;
            rawHlg.childForceExpandHeight = false;

            _rawItemIcon = FactoryUIStyle.CreateIcon(rawRow.transform, "RawIcon", null, 28f);
            LayoutElement rIconLe = _rawItemIcon.gameObject.AddComponent<LayoutElement>();
            rIconLe.preferredWidth = 28f;
            rIconLe.preferredHeight = 28f;

            _rawItemText = FactoryUIStyle.CreateText(
                rawRow.transform,
                "RawItemText",
                "Raw: ...",
                11,
                FactoryUIStyle.TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            _rawItemText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _rawItemText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            // Processed row
            GameObject procRow = new GameObject("ProcessedRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            procRow.transform.SetParent(itemsCard.transform, false);
            procRow.AddComponent<LayoutElement>().preferredHeight = 32f;
            HorizontalLayoutGroup procHlg = procRow.GetComponent<HorizontalLayoutGroup>();
            procHlg.spacing = 8f;
            procHlg.childAlignment = TextAnchor.MiddleLeft;
            procHlg.childControlWidth = true;
            procHlg.childControlHeight = true;
            procHlg.childForceExpandWidth = false;
            procHlg.childForceExpandHeight = false;

            _processedItemIcon = FactoryUIStyle.CreateIcon(procRow.transform, "ProcIcon", null, 28f);
            LayoutElement pIconLe = _processedItemIcon.gameObject.AddComponent<LayoutElement>();
            pIconLe.preferredWidth = 28f;
            pIconLe.preferredHeight = 28f;

            _processedItemText = FactoryUIStyle.CreateText(
                procRow.transform,
                "ProcessedItemText",
                "Processed: ...",
                11,
                FactoryUIStyle.AccentEmerald,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            _processedItemText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _processedItemText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            // Manual Harvest Button
            _manualHarvestButton = FactoryUIStyle.CreateButton(
                _resourceSection.transform,
                "ManualHarvestBtn",
                "HARVEST RESOURCE",
                13,
                FactoryUIStyle.AccentEmeraldDark,
                Color.white,
                OnManualHarvestClicked,
                FactoryUIStyle.AccentEmerald);
            _manualHarvestButton.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;
            _manualHarvestImage = _manualHarvestButton.GetComponent<Image>();
            _manualHarvestLabel = _manualHarvestButton.GetComponentInChildren<Text>();
        }

        private void RefreshMachineView(MachineInstance machine, ResourceNode underNode)
        {
            MachineDefinition def = machine.Definition;

            _headerIcon.sprite = FactoryUIStyle.GetMachineSprite(machine.Type);
            _headerIcon.color = Color.white;
            _titleText.text = def.DisplayName;
            _subtitleText.text = def.Category + "  |  Tile " + machine.Position + "  |  #" + machine.InstanceId;
            _machineDescText.text = def.Description;

            _facingText.text = "Facing: " + machine.Facing;

            // Bridge controls
            bool isBridge = machine.Type == MachineType.ConveyorBridge;
            _bridgeRow.SetActive(isBridge);
            if (isBridge)
            {
                GridPos exitPos = machine.GetBridgeExitPosition();
                _bridgeLengthText.text = "Span: " + machine.BridgeLength + " tiles -> " + exitPos;
                _bridgeDecButton.interactable = machine.BridgeLength > def.MinBridgeLength;
                _bridgeIncButton.interactable = machine.BridgeLength < def.MaxBridgeLength &&
                    _sim.Grid.InBounds(machine.Position + (machine.Facing.ToDelta() * (machine.BridgeLength + 1)));
            }

            // Speed upgrade telemetry
            float globalSpeed = _sim.GetGlobalSpeedMultiplier();
            float effSpeed = machine.EffectiveSpeed(globalSpeed);
            _speedHeaderText.text =
                "Speed Lv " + machine.SpeedLevel + "/" + def.MaxUpgradeLevel +
                "   (" + effSpeed.ToString("0.00") + "/s)";

            if (machine.SpeedLevel >= def.MaxUpgradeLevel)
            {
                _speedCostText.text = "<color=#66E099>MAX SPEED LEVEL REACHED</color>";
                _upgradeSpeedButton.interactable = false;
                _upgradeSpeedImage.color = FactoryUIStyle.ButtonDisabled;
                _upgradeSpeedLabel.text = "MAXED";
                _upgradeSpeedLabel.color = FactoryUIStyle.AccentEmerald;
            }
            else
            {
                List<Ingredient> speedCost = RecipeCatalog.GetUpgradeCost(machine.Type, UpgradeStat.Speed, machine.SpeedLevel + 1);
                bool canUpgradeSpeed = _sim.CanUpgradeMachine(machine.Position, UpgradeStat.Speed);
                _speedCostText.text = "Cost: " + FormatUpgradeCost(speedCost);
                _upgradeSpeedButton.interactable = canUpgradeSpeed;
                _upgradeSpeedImage.color = canUpgradeSpeed ? FactoryUIStyle.AccentCyanDark : FactoryUIStyle.ButtonDisabled;
                _upgradeSpeedLabel.text = canUpgradeSpeed ? ("UPGRADE SPEED -> Lv " + (machine.SpeedLevel + 1)) : "NEED MATERIALS";
                _upgradeSpeedLabel.color = canUpgradeSpeed ? Color.white : FactoryUIStyle.TextMuted;
            }

            // Efficiency upgrade telemetry
            float globalYield = _sim.GetGlobalYieldMultiplier();
            float effYield = machine.EffectiveEfficiency(globalYield);
            int bufCap = machine.EffectiveBufferCapacity();
            _effHeaderText.text =
                "Efficiency Lv " + machine.EfficiencyLevel + "/" + def.MaxUpgradeLevel +
                "   (x" + effYield.ToString("0.00") + " | Cap " + bufCap + ")";

            if (machine.EfficiencyLevel >= def.MaxUpgradeLevel)
            {
                _effCostText.text = "<color=#66E099>MAX EFFICIENCY LEVEL REACHED</color>";
                _upgradeEffButton.interactable = false;
                _upgradeEffImage.color = FactoryUIStyle.ButtonDisabled;
                _upgradeEffLabel.text = "MAXED";
                _upgradeEffLabel.color = FactoryUIStyle.AccentEmerald;
            }
            else
            {
                List<Ingredient> effCost = RecipeCatalog.GetUpgradeCost(machine.Type, UpgradeStat.Efficiency, machine.EfficiencyLevel + 1);
                bool canUpgradeEff = _sim.CanUpgradeMachine(machine.Position, UpgradeStat.Efficiency);
                _effCostText.text = "Cost: " + FormatUpgradeCost(effCost);
                _upgradeEffButton.interactable = canUpgradeEff;
                _upgradeEffImage.color = canUpgradeEff ? FactoryUIStyle.AccentEmeraldDark : FactoryUIStyle.ButtonDisabled;
                _upgradeEffLabel.text = canUpgradeEff ? ("UPGRADE EFFICIENCY -> Lv " + (machine.EfficiencyLevel + 1)) : "NEED MATERIALS";
                _upgradeEffLabel.color = canUpgradeEff ? Color.white : FactoryUIStyle.TextMuted;
            }

            // Live Recipe / Action Progress & Buffers
            RefreshMachineLiveStatus(machine, underNode, bufCap);
        }

        private void RefreshMachineLiveStatus(MachineInstance machine, ResourceNode underNode, int bufCap)
        {
            if (machine.IsConveyor)
            {
                int count = machine.BeltItems.Count;
                float fill = bufCap > 0 ? Mathf.Clamp01((float)count / bufCap) : 0f;
                _recipeStatusText.text = machine.IsBridge ? "Bridge Transit" : "Conveyor Transit";
                _progressBarFill.fillAmount = fill;
                _progressBarFill.color = FactoryUIStyle.AccentCyan;
                _progressBarLabel.text = "On Belt: " + machine.TotalBeltItemCount() + " (" + count + "/" + bufCap + " slots)";

                _bufferContentsText.text = FormatBeltItems(machine.BeltItems);
            }
            else if (machine.Category == MachineCategory.Storage)
            {
                int stored = machine.TotalInputBufferCount();
                float fill = bufCap > 0 ? Mathf.Clamp01((float)stored / bufCap) : 0f;
                _recipeStatusText.text = "Vault Storage (Global Inventory)";
                _progressBarFill.fillAmount = fill;
                _progressBarFill.color = FactoryUIStyle.AccentAmber;
                _progressBarLabel.text = stored + " / " + bufCap + " items";

                _bufferContentsText.text = "Stored: " + FormatBufferDictionary(machine.InputBuffer);
            }
            else
            {
                ProcessingRecipe recipe = RecipeCatalog.GetProcessingRecipeById(machine.ActiveRecipeId);
                if (recipe != null)
                {
                    string outName = FactoryUIStyle.GetItemDisplayName(recipe.OutputItemId);
                    _recipeStatusText.text = "Processing -> " + outName;
                }
                else if (machine.Category == MachineCategory.Harvester)
                {
                    _recipeStatusText.text = "Harvester Cycle";
                }
                else
                {
                    _recipeStatusText.text = "Waiting for raw input...";
                }

                float prog = Mathf.Clamp01(machine.ActionProgress);
                _progressBarFill.fillAmount = prog;
                _progressBarFill.color = FactoryUIStyle.AccentEmerald;
                _progressBarLabel.text = Mathf.RoundToInt(prog * 100f) + "%";

                _sb.Length = 0;
                _sb.Append("In (").Append(machine.TotalInputBufferCount()).Append('/').Append(bufCap).Append("): ")
                   .Append(FormatBufferDictionary(machine.InputBuffer)).Append('\n')
                   .Append("Out (").Append(machine.TotalOutputBufferCount()).Append('/').Append(bufCap).Append("): ")
                   .Append(FormatBufferDictionary(machine.OutputBuffer));
                _bufferContentsText.text = _sb.ToString();
            }

            if (underNode != null)
            {
                ResourceDefinition rDef = ResourceCatalog.Get(underNode.ResourceType);
                _underNodeText.gameObject.SetActive(true);
                if (underNode.IsDepleted)
                {
                    float rem = Mathf.Max(0f, underNode.RegenDuration - underNode.RegenTimer);
                    _underNodeText.text = "Node Below: " + rDef.DisplayName + " (Regen " + rem.ToString("0.1") + "s)";
                    _underNodeText.color = FactoryUIStyle.AccentAmber;
                }
                else
                {
                    _underNodeText.text = "Node Below: " + rDef.DisplayName + " (" + underNode.CurrentHp.ToString("0") + "/" + underNode.MaxHp.ToString("0") + " HP)";
                    _underNodeText.color = FactoryUIStyle.AccentEmerald;
                }
            }
            else
            {
                _underNodeText.gameObject.SetActive(false);
            }
        }

        private void RefreshResourceView(ResourceNode node)
        {
            ResourceDefinition def = ResourceCatalog.Get(node.ResourceType);
            ItemDefinition rawDef = ItemCatalog.Get(def.RawItemId);
            ItemDefinition procDef = ItemCatalog.Get(def.ProcessedItemId);

            _headerIcon.sprite = FactoryUIStyle.GetResourceSprite(node.ResourceType, node.IsDepleted);
            _headerIcon.color = Color.white;
            _titleText.text = def.DisplayName + " Node";
            _subtitleText.text = def.Category + " Resource  |  Tile " + node.Position;

            Color tierColor = FactoryUIStyle.ParseHexColor(def.PrimaryHexColor, FactoryUIStyle.AccentAmber);
            _tierBadgeBg.color = new Color(tierColor.r * 0.35f, tierColor.g * 0.35f, tierColor.b * 0.35f, 0.98f);
            _tierBadgeText.text = "Hardness Tier " + def.HardnessTier + " / 7   (" + def.Category + ")";

            // HP bar
            _hpBarFill.fillAmount = node.HpProgress;
            _hpBarFill.color = node.IsDepleted ? FactoryUIStyle.AccentCrimson : FactoryUIStyle.AccentEmerald;
            _hpBarLabel.text = node.CurrentHp.ToString("0") + " / " + node.MaxHp.ToString("0") + " HP";

            // Regen timer & progress
            if (node.IsDepleted)
            {
                float remaining = Mathf.Max(0f, node.RegenDuration - node.RegenTimer);
                _regenBarFill.fillAmount = node.RegenProgress;
                _regenBarFill.color = FactoryUIStyle.AccentAmber;
                _regenBarLabel.text = "Regen: " + remaining.ToString("0.1") + "s left (" + Mathf.RoundToInt(node.RegenProgress * 100f) + "%)";
            }
            else
            {
                _regenBarFill.fillAmount = 1f;
                _regenBarFill.color = FactoryUIStyle.AccentEmerald;
                _regenBarLabel.text = "Full & Harvestable  (Regen: " + node.RegenDuration.ToString("0.0") + "s)";
            }

            _regenInfoText.text =
                "Full Regrowth: " + node.RegenDuration.ToString("0.0") + "s  |  Base Yield: " +
                def.BaseYield + "x  (Global x" + _sim.GetGlobalYieldMultiplier().ToString("0.00") + ")";

            // Raw & Processed details
            int rawOwned = _sim.GetTotalItemCount(def.RawItemId);
            int procOwned = _sim.GetTotalItemCount(def.ProcessedItemId);

            string processorName;
            switch (def.Category)
            {
                case ResourceCategory.Wood:
                    processorName = "Sawmill";
                    break;
                case ResourceCategory.Gem:
                    processorName = "Gem Polisher";
                    break;
                default:
                    processorName = "Ore Refiner";
                    break;
            }

            _rawItemIcon.sprite = FactoryUIStyle.GetItemSprite(def.RawItemId);
            _rawItemText.text = "Raw: " + rawDef.DisplayName + "\nOwned: " + FactoryUIStyle.FormatCount(rawOwned);

            _processedItemIcon.sprite = FactoryUIStyle.GetItemSprite(def.ProcessedItemId);
            _processedItemText.text = "Processed (" + processorName + "): " + procDef.DisplayName + "\nOwned: " + FactoryUIStyle.FormatCount(procOwned);

            // Manual harvest button
            bool canHarvest = !node.IsDepleted;
            _manualHarvestButton.interactable = canHarvest;
            _manualHarvestImage.color = canHarvest ? FactoryUIStyle.AccentEmeraldDark : FactoryUIStyle.ButtonDisabled;
            _manualHarvestLabel.text = canHarvest ? "MANUAL HARVEST" : "REGENERATING...";
            _manualHarvestLabel.color = canHarvest ? Color.white : FactoryUIStyle.TextMuted;
        }

        private string FormatUpgradeCost(IReadOnlyList<Ingredient> cost)
        {
            if (cost == null || cost.Count == 0)
            {
                return "None";
            }

            _sb.Length = 0;
            for (int i = 0; i < cost.Count; i++)
            {
                if (i > 0)
                {
                    _sb.Append(", ");
                }

                Ingredient ing = cost[i];
                int have = _sim.GetTotalItemCount(ing.ItemId);
                string colorHex = have >= ing.Amount ? "#66E099" : "#F07070";
                _sb.Append("<color=").Append(colorHex).Append('>')
                   .Append(FactoryUIStyle.GetItemDisplayName(ing.ItemId)).Append(' ')
                   .Append(FactoryUIStyle.FormatCount(have)).Append('/')
                   .Append(FactoryUIStyle.FormatCount(ing.Amount))
                   .Append("</color>");
            }

            return _sb.ToString();
        }

        private string FormatBufferDictionary(Dictionary<string, int> buffer)
        {
            if (buffer == null || buffer.Count == 0)
            {
                return "Empty";
            }

            _sb.Length = 0;
            int shown = 0;
            foreach (KeyValuePair<string, int> kvp in buffer)
            {
                if (kvp.Value <= 0)
                {
                    continue;
                }

                if (shown > 0)
                {
                    _sb.Append(", ");
                }

                if (shown >= 5)
                {
                    _sb.Append("...");
                    break;
                }

                _sb.Append(FactoryUIStyle.GetItemDisplayName(kvp.Key))
                   .Append(" x")
                   .Append(kvp.Value);
                shown++;
            }

            return shown == 0 ? "Empty" : _sb.ToString();
        }

        private string FormatBeltItems(List<ConveyorItem> beltItems)
        {
            if (beltItems == null || beltItems.Count == 0)
            {
                return "Belt Empty";
            }

            _sb.Length = 0;
            _sb.Append("Riding: ");
            int shown = Math.Min(beltItems.Count, 5);
            for (int i = 0; i < shown; i++)
            {
                if (i > 0)
                {
                    _sb.Append(", ");
                }

                ConveyorItem item = beltItems[i];
                _sb.Append(FactoryUIStyle.GetItemDisplayName(item.ItemId));
                if (item.StackCount > 1)
                {
                    _sb.Append(" x").Append(item.StackCount);
                }
            }

            if (beltItems.Count > shown)
            {
                _sb.Append(" (+").Append(beltItems.Count - shown).Append(" more)");
            }

            return _sb.ToString();
        }

        private void OnRotateClicked(bool clockwise)
        {
            if (_sim == null || !_selectedTile.HasValue)
            {
                return;
            }

            if (_sim.RotateMachine(_selectedTile.Value, clockwise))
            {
                if (_audio != null)
                {
                    _audio.PlayRotate();
                }

                Refresh();
                _onStateChanged?.Invoke();
            }
        }

        private void OnBridgeDeltaClicked(int delta)
        {
            if (_sim == null || !_selectedTile.HasValue)
            {
                return;
            }

            MachineInstance machine = _sim.GetMachine(_selectedTile.Value);
            if (machine == null || machine.Type != MachineType.ConveyorBridge)
            {
                return;
            }

            if (_sim.SetBridgeLength(_selectedTile.Value, machine.BridgeLength + delta))
            {
                if (_audio != null)
                {
                    _audio.PlayRotate();
                }

                Refresh();
                _onStateChanged?.Invoke();
            }
        }

        private void OnUpgradeClicked(UpgradeStat stat)
        {
            if (_sim == null || !_selectedTile.HasValue)
            {
                return;
            }

            if (_sim.UpgradeMachine(_selectedTile.Value, stat))
            {
                if (_audio != null)
                {
                    _audio.PlayUpgrade();
                }

                Refresh();
                _onStateChanged?.Invoke();
            }
        }

        private void OnDemolishClicked()
        {
            if (_sim == null || !_selectedTile.HasValue)
            {
                return;
            }

            GridPos pos = _selectedTile.Value;
            if (_sim.RemoveMachine(pos, refundToInventory: true))
            {
                if (_audio != null)
                {
                    _audio.PlayDemolish();
                }

                Refresh();
                _onStateChanged?.Invoke();
            }
        }

        private void OnManualHarvestClicked()
        {
            if (_sim == null || !_selectedTile.HasValue)
            {
                return;
            }

            GridPos pos = _selectedTile.Value;
            ResourceNode node = _sim.Grid.GetResource(pos);
            if (node == null || node.IsDepleted)
            {
                return;
            }

            ResourceCategory category = ResourceCatalog.Get(node.ResourceType).Category;
            if (_sim.ManualHarvest(pos, out _, out _))
            {
                if (_audio != null)
                {
                    switch (category)
                    {
                        case ResourceCategory.Wood:
                            _audio.PlayChop();
                            break;
                        case ResourceCategory.Gem:
                            _audio.PlayGemChime();
                            break;
                        default:
                            _audio.PlayMine();
                            break;
                    }
                }

                Refresh();
                _onStateChanged?.Invoke();
            }
        }
    }
}
