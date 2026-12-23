using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using PixelFactory.Core.Data;
using PixelFactory.Core.Simulation;

namespace PixelFactory.Unity
{
    /// <summary>
    /// Tabbed factory workbench modal panel toggled with [C]:
    /// Tab 0: Craft all 13 machines (Craft 1 / Craft 5)
    /// Tab 1: All 21 resources grouped by Trees, Gems, Ores with raw/processed counts and Hand Process
    /// Tab 2: All 7 exponential progression milestones with requirements, compounding multipliers, and Claim button.
    /// </summary>
    public class CraftingPanelUI : MonoBehaviour
    {
        public const int TabMachines = 0;
        public const int TabResources = 1;
        public const int TabMilestones = 2;

        private FactorySimulation _sim;
        private ProceduralAudio _audio;
        private Action _onStateChanged;

        private GameObject _modalRoot;
        private Text _headerSummaryText;

        private readonly Button[] _tabButtons = new Button[3];
        private readonly Image[] _tabButtonImages = new Image[3];
        private readonly Outline[] _tabOutlines = new Outline[3];
        private readonly GameObject[] _tabContentRoots = new GameObject[3];

        private ScrollRect _scrollRect;
        private int _activeTab = TabMachines;
        private bool _initialized;

        // Tab 0: Machine crafting row bindings
        private readonly List<MachineCraftRow> _machineRows = new List<MachineCraftRow>();

        // Tab 1: Resource & Hand Process row bindings
        private readonly List<ResourceRow> _resourceRows = new List<ResourceRow>();

        // Tab 2: Milestone card bindings
        private Text _milestoneBannerText;
        private readonly List<MilestoneCard> _milestoneCards = new List<MilestoneCard>();

        private readonly StringBuilder _sb = new StringBuilder(256);

        private sealed class MachineCraftRow
        {
            public MachineType Type;
            public MachineCraftingRecipe Recipe;
            public Text OwnedText;
            public Text IngredientsText;
            public Button Craft1Button;
            public Image Craft1Image;
            public Text Craft1Label;
            public Button Craft5Button;
            public Image Craft5Image;
            public Text Craft5Label;
        }

        private sealed class ResourceRow
        {
            public ResourceDefinition Definition;
            public Text RawCountText;
            public Text ProcessedCountText;
            public Button Process1Button;
            public Image Process1Image;
            public Button Process5Button;
            public Image Process5Image;
        }

        private sealed class MilestoneCard
        {
            public ProgressionMilestone Milestone;
            public Image CardBorderTarget;
            public Outline CardOutline;
            public Text StatusBadgeText;
            public Image StatusBadgeImage;
            public Text RequirementsText;
            public Image ProgressFill;
            public Text ProgressLabel;
            public Button ClaimButton;
            public Image ClaimButtonImage;
            public Text ClaimButtonLabel;
        }

        /// <summary>
        /// True while the crafting/progression modal overlay is visible.
        /// </summary>
        public bool IsOpen
        {
            get { return _modalRoot != null && _modalRoot.activeSelf; }
        }

        /// <summary>
        /// Builds the modal hierarchy under <paramref name="parentCanvas"/> and binds it to the simulation.
        /// </summary>
        public void Initialize(
            Transform parentCanvas,
            FactorySimulation sim,
            ProceduralAudio audio,
            Action onStateChanged = null)
        {
            _sim = sim;
            _audio = audio;
            _onStateChanged = onStateChanged;

            if (!_initialized)
            {
                BuildUI(parentCanvas);
                _initialized = true;
            }

            SelectTab(TabMachines);
            SetOpen(false);
            Refresh();
        }

        /// <summary>
        /// Rebinds this panel to a newly loaded <see cref="FactorySimulation"/> instance.
        /// </summary>
        public void RebindSimulation(FactorySimulation sim)
        {
            _sim = sim;
            Refresh();
        }

        /// <summary>
        /// Shows or hides the crafting modal overlay.
        /// </summary>
        public void SetOpen(bool open)
        {
            if (_modalRoot == null)
            {
                return;
            }

            _modalRoot.SetActive(open);
            if (open)
            {
                Refresh();
            }
        }

        /// <summary>
        /// Toggles visibility of the crafting modal overlay.
        /// </summary>
        public void Toggle()
        {
            SetOpen(!IsOpen);
        }

        /// <summary>
        /// Activates one of the three modal tabs: 0 = Machines, 1 = Resources, 2 = Milestones.
        /// </summary>
        public void SelectTab(int tabIndex)
        {
            int clamped = Mathf.Clamp(tabIndex, 0, 2);
            _activeTab = clamped;

            for (int i = 0; i < 3; i++)
            {
                bool active = i == clamped;
                if (_tabContentRoots[i] != null)
                {
                    _tabContentRoots[i].SetActive(active);
                }

                if (_tabButtonImages[i] != null)
                {
                    _tabButtonImages[i].color = active ? FactoryUIStyle.TabActive : FactoryUIStyle.ButtonNormal;
                }

                if (_tabOutlines[i] != null)
                {
                    _tabOutlines[i].effectColor = active ? FactoryUIStyle.AccentAmber : FactoryUIStyle.BorderSteel;
                }
            }

            if (_scrollRect != null && _tabContentRoots[clamped] != null)
            {
                RectTransform contentRect = _tabContentRoots[clamped].GetComponent<RectTransform>();
                _scrollRect.content = contentRect;
                _scrollRect.verticalNormalizedPosition = 1f;
            }

            Refresh();
        }

        /// <summary>
        /// Refreshes all visible counts, ingredient affordability highlights, and milestone states.
        /// </summary>
        public void Refresh()
        {
            if (!_initialized || _sim == null)
            {
                return;
            }

            float globalSpeed = _sim.GetGlobalSpeedMultiplier();
            float globalYield = _sim.GetGlobalYieldMultiplier();
            int totalMilestones = RecipeCatalog.Milestones.Count;

            if (_headerSummaryText != null)
            {
                _headerSummaryText.text =
                    "Milestone " + _sim.CurrentMilestoneTier + "/" + totalMilestones +
                    "   |   Global Speed x" + globalSpeed.ToString("0.00") +
                    "   |   Global Yield x" + globalYield.ToString("0.00");
            }

            if (!IsOpen)
            {
                return;
            }

            if (_activeTab == TabMachines)
            {
                RefreshMachinesTab();
            }
            else if (_activeTab == TabResources)
            {
                RefreshResourcesTab();
            }
            else
            {
                RefreshMilestonesTab();
            }
        }

        private void BuildUI(Transform parentCanvas)
        {
            // Fullscreen modal container
            _modalRoot = new GameObject("CraftingModalOverlay", typeof(RectTransform));
            _modalRoot.transform.SetParent(parentCanvas, false);
            RectTransform modalRootRect = _modalRoot.GetComponent<RectTransform>();
            modalRootRect.anchorMin = Vector2.zero;
            modalRootRect.anchorMax = Vector2.one;
            modalRootRect.offsetMin = Vector2.zero;
            modalRootRect.offsetMax = Vector2.zero;

            // Clickable dimmed backdrop sibling behind CraftingWindow (prevents click bubbling from inside window)
            GameObject backdrop = new GameObject("ModalBackdrop", typeof(RectTransform), typeof(Image), typeof(Button));
            backdrop.transform.SetParent(_modalRoot.transform, false);
            RectTransform backdropRect = backdrop.GetComponent<RectTransform>();
            backdropRect.anchorMin = Vector2.zero;
            backdropRect.anchorMax = Vector2.one;
            backdropRect.offsetMin = Vector2.zero;
            backdropRect.offsetMax = Vector2.zero;

            Image backdropImg = backdrop.GetComponent<Image>();
            backdropImg.color = new Color(0.02f, 0.03f, 0.05f, 0.74f);

            Button backdropBtn = backdrop.GetComponent<Button>();
            backdropBtn.transition = Selectable.Transition.None;
            backdropBtn.onClick.AddListener(delegate { SetOpen(false); });

            // Centered modal card (980 x 585)
            GameObject window = FactoryUIStyle.CreatePanel(
                _modalRoot.transform,
                "CraftingWindow",
                FactoryUIStyle.BgDark,
                FactoryUIStyle.BorderSteel,
                2f);
            RectTransform windowRect = window.GetComponent<RectTransform>();
            windowRect.anchorMin = new Vector2(0.5f, 0.5f);
            windowRect.anchorMax = new Vector2(0.5f, 0.5f);
            windowRect.pivot = new Vector2(0.5f, 0.5f);
            windowRect.sizeDelta = new Vector2(980f, 585f);
            windowRect.anchoredPosition = new Vector2(0f, 8f);

            // Header bar
            GameObject header = FactoryUIStyle.CreatePanel(
                window.transform,
                "Header",
                FactoryUIStyle.BgRecessed,
                FactoryUIStyle.BorderSteel,
                1f);
            RectTransform headerRect = header.GetComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.sizeDelta = new Vector2(0f, 48f);
            headerRect.anchoredPosition = Vector2.zero;

            Text titleText = FactoryUIStyle.CreateText(
                header.transform,
                "Title",
                "FACTORY WORKBENCH & PROGRESSION",
                16,
                FactoryUIStyle.AccentAmber,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            RectTransform titleRect = titleText.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 0f);
            titleRect.anchorMax = new Vector2(0.45f, 1f);
            titleRect.offsetMin = new Vector2(14f, 0f);
            titleRect.offsetMax = new Vector2(0f, 0f);

            _headerSummaryText = FactoryUIStyle.CreateText(
                header.transform,
                "Summary",
                "Milestone 0/7  |  Global Speed x1.00  |  Global Yield x1.00",
                12,
                FactoryUIStyle.AccentCyan,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            RectTransform summaryRect = _headerSummaryText.GetComponent<RectTransform>();
            summaryRect.anchorMin = new Vector2(0.42f, 0f);
            summaryRect.anchorMax = new Vector2(0.84f, 1f);
            summaryRect.offsetMin = Vector2.zero;
            summaryRect.offsetMax = Vector2.zero;

            Button closeBtn = FactoryUIStyle.CreateButton(
                header.transform,
                "CloseButton",
                "CLOSE [C]",
                12,
                FactoryUIStyle.AccentCrimsonDark,
                FactoryUIStyle.TextPrimary,
                delegate { SetOpen(false); },
                FactoryUIStyle.AccentCrimson);
            RectTransform closeRect = closeBtn.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1f, 0.5f);
            closeRect.anchorMax = new Vector2(1f, 0.5f);
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.sizeDelta = new Vector2(102f, 30f);
            closeRect.anchoredPosition = new Vector2(-10f, 0f);

            // Tab Strip
            GameObject tabStrip = new GameObject("TabStrip", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            tabStrip.transform.SetParent(window.transform, false);
            RectTransform tabStripRect = tabStrip.GetComponent<RectTransform>();
            tabStripRect.anchorMin = new Vector2(0f, 1f);
            tabStripRect.anchorMax = new Vector2(1f, 1f);
            tabStripRect.pivot = new Vector2(0.5f, 1f);
            tabStripRect.sizeDelta = new Vector2(-20f, 36f);
            tabStripRect.anchoredPosition = new Vector2(0f, -56f);

            HorizontalLayoutGroup tabHlg = tabStrip.GetComponent<HorizontalLayoutGroup>();
            tabHlg.spacing = 8f;
            tabHlg.childControlWidth = true;
            tabHlg.childControlHeight = true;
            tabHlg.childForceExpandWidth = true;
            tabHlg.childForceExpandHeight = true;

            string[] tabLabels = new string[]
            {
                "1. CRAFT MACHINES (13)",
                "2. RESOURCES & HAND PROCESS (21)",
                "3. EXPONENTIAL MILESTONES (7)"
            };

            for (int i = 0; i < 3; i++)
            {
                int tabIndex = i;
                Button tabBtn = FactoryUIStyle.CreateButton(
                    tabStrip.transform,
                    "Tab_" + i,
                    tabLabels[i],
                    13,
                    FactoryUIStyle.ButtonNormal,
                    FactoryUIStyle.TextPrimary,
                    delegate { SelectTab(tabIndex); },
                    FactoryUIStyle.BorderSteel);
                _tabButtons[i] = tabBtn;
                _tabButtonImages[i] = tabBtn.GetComponent<Image>();
                _tabOutlines[i] = tabBtn.GetComponent<Outline>();
            }

            // ScrollRect container
            GameObject scrollObj = FactoryUIStyle.CreatePanel(
                window.transform,
                "ScrollArea",
                FactoryUIStyle.BgRecessed,
                FactoryUIStyle.BorderSteel,
                1f);
            RectTransform scrollRectTransform = scrollObj.GetComponent<RectTransform>();
            scrollRectTransform.anchorMin = new Vector2(0f, 0f);
            scrollRectTransform.anchorMax = new Vector2(1f, 1f);
            scrollRectTransform.offsetMin = new Vector2(10f, 10f);
            scrollRectTransform.offsetMax = new Vector2(-10f, -100f);

            _scrollRect = scrollObj.AddComponent<ScrollRect>();
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.movementType = ScrollRect.MovementType.Clamped;
            _scrollRect.scrollSensitivity = 36f;

            // Viewport with RectMask2D
            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(scrollObj.transform, false);
            RectTransform vpRect = viewport.GetComponent<RectTransform>();
            vpRect.anchorMin = Vector2.zero;
            vpRect.anchorMax = Vector2.one;
            vpRect.offsetMin = new Vector2(6f, 6f);
            vpRect.offsetMax = new Vector2(-20f, -6f);
            _scrollRect.viewport = vpRect;

            // Vertical Scrollbar
            Scrollbar scrollbar = FactoryUIStyle.CreateVerticalScrollbar(scrollObj.transform);
            RectTransform sbRect = scrollbar.GetComponent<RectTransform>();
            sbRect.anchorMin = new Vector2(1f, 0f);
            sbRect.anchorMax = new Vector2(1f, 1f);
            sbRect.pivot = new Vector2(1f, 0.5f);
            sbRect.sizeDelta = new Vector2(14f, -12f);
            sbRect.anchoredPosition = new Vector2(-3f, 0f);
            _scrollRect.verticalScrollbar = scrollbar;
            _scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            // Build the 3 tab content roots inside Viewport
            _tabContentRoots[TabMachines] = BuildMachinesTab(viewport.transform);
            _tabContentRoots[TabResources] = BuildResourcesTab(viewport.transform);
            _tabContentRoots[TabMilestones] = BuildMilestonesTab(viewport.transform);
        }

        private GameObject CreateScrollContentRoot(Transform viewport, string name)
        {
            GameObject content = new GameObject(
                name,
                typeof(RectTransform),
                typeof(VerticalLayoutGroup),
                typeof(ContentSizeFitter));
            content.transform.SetParent(viewport, false);

            RectTransform rect = content.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.padding = new RectOffset(4, 4, 4, 10);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter fitter = content.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            return content;
        }

        private GameObject BuildMachinesTab(Transform viewport)
        {
            GameObject root = CreateScrollContentRoot(viewport, "TabMachinesContent");

            MachineCategory[] categories = new MachineCategory[]
            {
                MachineCategory.Conveyor,
                MachineCategory.Processor,
                MachineCategory.Harvester,
                MachineCategory.Storage
            };

            string[] categoryTitles = new string[]
            {
                "CONVEYOR LOGISTICS (6) — Belts, Splitters, Combiners, Curves & Bridges",
                "MATERIAL PROCESSORS (3) — Sawmill, Gem Polisher & Ore Refiner",
                "AUTOMATED HARVESTERS (3) — Drill, Auto Sawblade & Robotic Arm",
                "FACTORY STORAGE (1) — Global Inventory Vault & Belt Feeder"
            };

            for (int c = 0; c < categories.Length; c++)
            {
                CreateSectionBanner(root.transform, categoryTitles[c], FactoryUIStyle.AccentCyan);
                IReadOnlyList<MachineDefinition> machines = MachineCatalog.GetByCategory(categories[c]);

                for (int i = 0; i < machines.Count; i++)
                {
                    MachineDefinition def = machines[i];
                    MachineCraftingRecipe recipe = RecipeCatalog.GetMachineRecipe(def.Type);
                    BuildMachineCraftRow(root.transform, def, recipe);
                }
            }

            return root;
        }

        private void BuildMachineCraftRow(Transform parent, MachineDefinition def, MachineCraftingRecipe recipe)
        {
            GameObject rowObj = FactoryUIStyle.CreatePanel(
                parent,
                "MachineRow_" + def.Type,
                FactoryUIStyle.BgCard,
                FactoryUIStyle.BorderSteel,
                1f);
            LayoutElement rowLayout = rowObj.AddComponent<LayoutElement>();
            rowLayout.preferredHeight = 62f;
            rowLayout.minHeight = 62f;

            HorizontalLayoutGroup hlg = rowObj.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(8, 8, 6, 6);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            // Icon frame
            GameObject iconBg = FactoryUIStyle.CreatePanel(
                rowObj.transform,
                "IconFrame",
                FactoryUIStyle.BgRecessed,
                FactoryUIStyle.BorderSteel,
                1f);
            LayoutElement iconLayout = iconBg.AddComponent<LayoutElement>();
            iconLayout.preferredWidth = 44f;
            iconLayout.preferredHeight = 44f;
            iconLayout.minWidth = 44f;

            Image iconImg = FactoryUIStyle.CreateIcon(
                iconBg.transform,
                "Icon",
                FactoryUIStyle.GetMachineSprite(def.Type),
                36f);
            RectTransform iconImgRect = iconImg.GetComponent<RectTransform>();
            iconImgRect.anchorMin = new Vector2(0.5f, 0.5f);
            iconImgRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconImgRect.sizeDelta = new Vector2(36f, 36f);

            // Name & Description column
            GameObject infoCol = new GameObject("InfoCol", typeof(RectTransform), typeof(VerticalLayoutGroup));
            infoCol.transform.SetParent(rowObj.transform, false);
            LayoutElement infoLayout = infoCol.AddComponent<LayoutElement>();
            infoLayout.preferredWidth = 270f;
            infoLayout.flexibleWidth = 0.5f;

            VerticalLayoutGroup infoVlg = infoCol.GetComponent<VerticalLayoutGroup>();
            infoVlg.spacing = 2f;
            infoVlg.childControlWidth = true;
            infoVlg.childControlHeight = true;
            infoVlg.childForceExpandWidth = true;
            infoVlg.childForceExpandHeight = false;

            string batchLabel = recipe.OutputCount > 1 ? ("  (x" + recipe.OutputCount + "/craft)") : string.Empty;
            Text nameText = FactoryUIStyle.CreateText(
                infoCol.transform,
                "Name",
                def.DisplayName + batchLabel,
                13,
                FactoryUIStyle.TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            nameText.gameObject.AddComponent<LayoutElement>().preferredHeight = 20f;

            Text descText = FactoryUIStyle.CreateText(
                infoCol.transform,
                "Desc",
                def.Description,
                10,
                FactoryUIStyle.TextSecondary,
                TextAnchor.UpperLeft,
                FontStyle.Normal);
            descText.horizontalOverflow = HorizontalWrapMode.Wrap;
            descText.verticalOverflow = VerticalWrapMode.Truncate;
            descText.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;

            // Owned count badge
            Text ownedText = FactoryUIStyle.CreateText(
                rowObj.transform,
                "Owned",
                "Owned: 0",
                12,
                FactoryUIStyle.AccentCyan,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            LayoutElement ownedLayout = ownedText.gameObject.AddComponent<LayoutElement>();
            ownedLayout.preferredWidth = 76f;
            ownedLayout.minWidth = 76f;

            // Ingredients column
            Text ingText = FactoryUIStyle.CreateText(
                rowObj.transform,
                "Ingredients",
                string.Empty,
                11,
                FactoryUIStyle.TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            ingText.supportRichText = true;
            ingText.horizontalOverflow = HorizontalWrapMode.Wrap;
            LayoutElement ingLayout = ingText.gameObject.AddComponent<LayoutElement>();
            ingLayout.preferredWidth = 280f;
            ingLayout.flexibleWidth = 1f;
            ingLayout.preferredHeight = 48f;

            // Craft 1 & Craft 5 buttons
            MachineType capturedType = def.Type;
            Button craft1Btn = FactoryUIStyle.CreateButton(
                rowObj.transform,
                "Craft1",
                "Craft 1",
                12,
                FactoryUIStyle.ButtonNormal,
                FactoryUIStyle.TextPrimary,
                delegate { OnCraftMachineClicked(capturedType, 1); },
                FactoryUIStyle.BorderSteel);
            LayoutElement c1Layout = craft1Btn.gameObject.AddComponent<LayoutElement>();
            c1Layout.preferredWidth = 82f;
            c1Layout.preferredHeight = 36f;
            c1Layout.minWidth = 82f;

            Button craft5Btn = FactoryUIStyle.CreateButton(
                rowObj.transform,
                "Craft5",
                "Craft 5",
                12,
                FactoryUIStyle.ButtonNormal,
                FactoryUIStyle.TextPrimary,
                delegate { OnCraftMachineClicked(capturedType, 5); },
                FactoryUIStyle.BorderSteel);
            LayoutElement c5Layout = craft5Btn.gameObject.AddComponent<LayoutElement>();
            c5Layout.preferredWidth = 82f;
            c5Layout.preferredHeight = 36f;
            c5Layout.minWidth = 82f;

            _machineRows.Add(new MachineCraftRow
            {
                Type = def.Type,
                Recipe = recipe,
                OwnedText = ownedText,
                IngredientsText = ingText,
                Craft1Button = craft1Btn,
                Craft1Image = craft1Btn.GetComponent<Image>(),
                Craft1Label = craft1Btn.GetComponentInChildren<Text>(),
                Craft5Button = craft5Btn,
                Craft5Image = craft5Btn.GetComponent<Image>(),
                Craft5Label = craft5Btn.GetComponentInChildren<Text>()
            });
        }

        private GameObject BuildResourcesTab(Transform viewport)
        {
            GameObject root = CreateScrollContentRoot(viewport, "TabResourcesContent");

            // Early-game tip strip
            GameObject tipPanel = FactoryUIStyle.CreatePanel(
                root.transform,
                "HandProcessTip",
                new Color(0.11f, 0.16f, 0.22f, 0.95f),
                FactoryUIStyle.AccentCyan,
                1f);
            tipPanel.AddComponent<LayoutElement>().preferredHeight = 32f;
            Text tipText = FactoryUIStyle.CreateText(
                tipPanel.transform,
                "TipText",
                "Hand Processing converts 1 Raw -> 1 Processed (Plank / Polished Gem / Refined Ingot) using Player + Storage inventory.",
                11,
                FactoryUIStyle.AccentCyan,
                TextAnchor.MiddleCenter,
                FontStyle.Normal);
            FactoryUIStyle.StretchFill(tipText.GetComponent<RectTransform>(), 8f, 2f);

            ResourceCategory[] categories = new ResourceCategory[]
            {
                ResourceCategory.Wood,
                ResourceCategory.Gem,
                ResourceCategory.Ore
            };

            string[] headers = new string[]
            {
                "TREES / WOOD (7) — Softest (Aspen T1) to Hardest (Ebony T7)  |  Sawmill -> Planks",
                "GEMS (7) — Softest (Amethyst T1) to Hardest (Diamond T7)  |  Polisher -> Cut & Polished Gems",
                "ORES (7) — Softest (Galena T1) to Hardest (Chromite T7)  |  Refiner -> Refined Ingots"
            };

            Color[] headerColors = new Color[]
            {
                new Color(0.56f, 0.84f, 0.44f, 1f),
                FactoryUIStyle.AccentPurple,
                FactoryUIStyle.AccentAmber
            };

            for (int c = 0; c < categories.Length; c++)
            {
                CreateSectionBanner(root.transform, headers[c], headerColors[c]);
                IReadOnlyList<ResourceDefinition> resources = ResourceCatalog.GetByCategory(categories[c]);

                for (int i = 0; i < resources.Count; i++)
                {
                    BuildResourceRow(root.transform, resources[i]);
                }
            }

            return root;
        }

        private void BuildResourceRow(Transform parent, ResourceDefinition res)
        {
            GameObject rowObj = FactoryUIStyle.CreatePanel(
                parent,
                "ResourceRow_" + res.Type,
                FactoryUIStyle.BgCard,
                FactoryUIStyle.BorderSteel,
                1f);
            LayoutElement rowLayout = rowObj.AddComponent<LayoutElement>();
            rowLayout.preferredHeight = 46f;
            rowLayout.minHeight = 46f;

            HorizontalLayoutGroup hlg = rowObj.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(8, 8, 4, 4);
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            // Tier badge tinted by resource color
            Color resColor = FactoryUIStyle.ParseHexColor(res.PrimaryHexColor, FactoryUIStyle.AccentAmber);
            GameObject tierBadge = FactoryUIStyle.CreatePanel(
                rowObj.transform,
                "TierBadge",
                new Color(resColor.r * 0.35f, resColor.g * 0.35f, resColor.b * 0.35f, 1f),
                resColor,
                1f);
            LayoutElement tierLayout = tierBadge.AddComponent<LayoutElement>();
            tierLayout.preferredWidth = 34f;
            tierLayout.preferredHeight = 28f;
            tierLayout.minWidth = 34f;

            Text tierText = FactoryUIStyle.CreateText(
                tierBadge.transform,
                "TierText",
                "T" + res.HardnessTier,
                12,
                Color.white,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            FactoryUIStyle.StretchFill(tierText.GetComponent<RectTransform>());

            // Resource node sprite
            Image resIcon = FactoryUIStyle.CreateIcon(
                rowObj.transform,
                "ResIcon",
                FactoryUIStyle.GetResourceSprite(res.Type, false),
                30f);
            LayoutElement resIconLayout = resIcon.gameObject.AddComponent<LayoutElement>();
            resIconLayout.preferredWidth = 30f;
            resIconLayout.preferredHeight = 30f;
            resIconLayout.minWidth = 30f;

            // Resource name + HP / Regen
            GameObject nameCol = new GameObject("NameCol", typeof(RectTransform), typeof(VerticalLayoutGroup));
            nameCol.transform.SetParent(rowObj.transform, false);
            LayoutElement nameColLayout = nameCol.AddComponent<LayoutElement>();
            nameColLayout.preferredWidth = 155f;
            nameColLayout.minWidth = 140f;

            VerticalLayoutGroup nameVlg = nameCol.GetComponent<VerticalLayoutGroup>();
            nameVlg.spacing = 1f;
            nameVlg.childControlWidth = true;
            nameVlg.childControlHeight = true;
            nameVlg.childForceExpandWidth = true;
            nameVlg.childForceExpandHeight = false;

            Text nameText = FactoryUIStyle.CreateText(
                nameCol.transform,
                "ResName",
                res.DisplayName,
                12,
                FactoryUIStyle.TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            nameText.gameObject.AddComponent<LayoutElement>().preferredHeight = 18f;

            Text metaText = FactoryUIStyle.CreateText(
                nameCol.transform,
                "ResMeta",
                "HP " + res.MaxHp.ToString("0") + " | Regen " + res.RegenDurationSeconds.ToString("0") + "s",
                10,
                FactoryUIStyle.TextMuted,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            metaText.gameObject.AddComponent<LayoutElement>().preferredHeight = 15f;

            // Raw Item Icon + Count
            Image rawIcon = FactoryUIStyle.CreateIcon(
                rowObj.transform,
                "RawIcon",
                FactoryUIStyle.GetItemSprite(res.RawItemId),
                24f);
            LayoutElement rawIconLayout = rawIcon.gameObject.AddComponent<LayoutElement>();
            rawIconLayout.preferredWidth = 24f;
            rawIconLayout.preferredHeight = 24f;
            rawIconLayout.minWidth = 24f;

            ItemDefinition rawDef = ItemCatalog.Get(res.RawItemId);
            Text rawCountText = FactoryUIStyle.CreateText(
                rowObj.transform,
                "RawCount",
                rawDef.DisplayName + ": 0",
                11,
                FactoryUIStyle.TextSecondary,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            LayoutElement rawCountLayout = rawCountText.gameObject.AddComponent<LayoutElement>();
            rawCountLayout.preferredWidth = 190f;
            rawCountLayout.flexibleWidth = 0.5f;

            // Arrow
            Text arrowText = FactoryUIStyle.CreateText(
                rowObj.transform,
                "Arrow",
                "->",
                12,
                FactoryUIStyle.AccentAmber,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            LayoutElement arrowLayout = arrowText.gameObject.AddComponent<LayoutElement>();
            arrowLayout.preferredWidth = 24f;
            arrowLayout.minWidth = 24f;

            // Processed Item Icon + Count
            Image procIcon = FactoryUIStyle.CreateIcon(
                rowObj.transform,
                "ProcIcon",
                FactoryUIStyle.GetItemSprite(res.ProcessedItemId),
                24f);
            LayoutElement procIconLayout = procIcon.gameObject.AddComponent<LayoutElement>();
            procIconLayout.preferredWidth = 24f;
            procIconLayout.preferredHeight = 24f;
            procIconLayout.minWidth = 24f;

            ItemDefinition procDef = ItemCatalog.Get(res.ProcessedItemId);
            Text procCountText = FactoryUIStyle.CreateText(
                rowObj.transform,
                "ProcCount",
                procDef.DisplayName + ": 0",
                11,
                FactoryUIStyle.TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            LayoutElement procCountLayout = procCountText.gameObject.AddComponent<LayoutElement>();
            procCountLayout.preferredWidth = 200f;
            procCountLayout.flexibleWidth = 0.5f;

            // Hand Process buttons
            string capturedRawId = res.RawItemId;
            Button proc1Btn = FactoryUIStyle.CreateButton(
                rowObj.transform,
                "HandProcess1",
                "Hand x1",
                11,
                FactoryUIStyle.ButtonNormal,
                FactoryUIStyle.TextPrimary,
                delegate { OnHandProcessClicked(capturedRawId, 1); },
                FactoryUIStyle.BorderSteel);
            LayoutElement p1Layout = proc1Btn.gameObject.AddComponent<LayoutElement>();
            p1Layout.preferredWidth = 74f;
            p1Layout.preferredHeight = 30f;
            p1Layout.minWidth = 74f;

            Button proc5Btn = FactoryUIStyle.CreateButton(
                rowObj.transform,
                "HandProcess5",
                "Hand x5",
                11,
                FactoryUIStyle.ButtonNormal,
                FactoryUIStyle.TextPrimary,
                delegate { OnHandProcessClicked(capturedRawId, 5); },
                FactoryUIStyle.BorderSteel);
            LayoutElement p5Layout = proc5Btn.gameObject.AddComponent<LayoutElement>();
            p5Layout.preferredWidth = 74f;
            p5Layout.preferredHeight = 30f;
            p5Layout.minWidth = 74f;

            _resourceRows.Add(new ResourceRow
            {
                Definition = res,
                RawCountText = rawCountText,
                ProcessedCountText = procCountText,
                Process1Button = proc1Btn,
                Process1Image = proc1Btn.GetComponent<Image>(),
                Process5Button = proc5Btn,
                Process5Image = proc5Btn.GetComponent<Image>()
            });
        }

        private GameObject BuildMilestonesTab(Transform viewport)
        {
            GameObject root = CreateScrollContentRoot(viewport, "TabMilestonesContent");

            // Compounding summary banner
            GameObject banner = FactoryUIStyle.CreatePanel(
                root.transform,
                "MilestoneBanner",
                new Color(0.14f, 0.13f, 0.08f, 0.96f),
                FactoryUIStyle.AccentAmber,
                1f);
            banner.AddComponent<LayoutElement>().preferredHeight = 40f;

            _milestoneBannerText = FactoryUIStyle.CreateText(
                banner.transform,
                "BannerText",
                "Exponential Milestones compound globally across ALL harvesters, conveyors, and processors!",
                12,
                FactoryUIStyle.AccentAmber,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            FactoryUIStyle.StretchFill(_milestoneBannerText.GetComponent<RectTransform>(), 10f, 4f);

            IReadOnlyList<ProgressionMilestone> milestones = RecipeCatalog.Milestones;
            for (int i = 0; i < milestones.Count; i++)
            {
                BuildMilestoneCard(root.transform, milestones[i]);
            }

            return root;
        }

        private void BuildMilestoneCard(Transform parent, ProgressionMilestone milestone)
        {
            GameObject cardObj = FactoryUIStyle.CreatePanel(
                parent,
                "MilestoneCard_T" + milestone.Tier,
                FactoryUIStyle.BgCard,
                FactoryUIStyle.BorderSteel,
                1.5f);
            LayoutElement cardLayout = cardObj.AddComponent<LayoutElement>();
            cardLayout.preferredHeight = 96f;
            cardLayout.minHeight = 96f;

            HorizontalLayoutGroup hlg = cardObj.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(10, 10, 8, 8);
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            // Left: Tier & Status badge
            GameObject badgePanel = FactoryUIStyle.CreatePanel(
                cardObj.transform,
                "StatusBadge",
                FactoryUIStyle.BgRecessed,
                FactoryUIStyle.BorderSteel,
                1f);
            LayoutElement badgeLayout = badgePanel.AddComponent<LayoutElement>();
            badgeLayout.preferredWidth = 96f;
            badgeLayout.preferredHeight = 76f;
            badgeLayout.minWidth = 96f;

            Text badgeText = FactoryUIStyle.CreateText(
                badgePanel.transform,
                "BadgeText",
                "TIER " + milestone.Tier + "\nLOCKED",
                12,
                FactoryUIStyle.TextSecondary,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            FactoryUIStyle.StretchFill(badgeText.GetComponent<RectTransform>(), 4f, 4f);

            // Middle: Name, description, rewards, requirements, progress bar
            GameObject detailsCol = new GameObject("DetailsCol", typeof(RectTransform), typeof(VerticalLayoutGroup));
            detailsCol.transform.SetParent(cardObj.transform, false);
            LayoutElement detailsLayout = detailsCol.AddComponent<LayoutElement>();
            detailsLayout.flexibleWidth = 1f;
            detailsLayout.preferredHeight = 80f;

            VerticalLayoutGroup detVlg = detailsCol.GetComponent<VerticalLayoutGroup>();
            detVlg.spacing = 3f;
            detVlg.childControlWidth = true;
            detVlg.childControlHeight = true;
            detVlg.childForceExpandWidth = true;
            detVlg.childForceExpandHeight = false;

            string rewardStr =
                "  [+" + Mathf.RoundToInt(milestone.GlobalSpeedMultiplierBonus * 100f) + "% Speed, +" +
                Mathf.RoundToInt(milestone.GlobalYieldMultiplierBonus * 100f) + "% Yield]";

            Text titleText = FactoryUIStyle.CreateText(
                detailsCol.transform,
                "MilestoneTitle",
                "Tier " + milestone.Tier + ": " + milestone.Name + rewardStr,
                13,
                FactoryUIStyle.AccentAmber,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            titleText.gameObject.AddComponent<LayoutElement>().preferredHeight = 19f;

            Text descText = FactoryUIStyle.CreateText(
                detailsCol.transform,
                "MilestoneDesc",
                milestone.Description,
                10,
                FactoryUIStyle.TextSecondary,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            descText.gameObject.AddComponent<LayoutElement>().preferredHeight = 15f;

            Text reqText = FactoryUIStyle.CreateText(
                detailsCol.transform,
                "Requirements",
                string.Empty,
                11,
                FactoryUIStyle.TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            reqText.supportRichText = true;
            reqText.gameObject.AddComponent<LayoutElement>().preferredHeight = 20f;

            GameObject barObj = FactoryUIStyle.CreateProgressBar(
                detailsCol.transform,
                "MilestoneProgress",
                FactoryUIStyle.BgRecessed,
                FactoryUIStyle.AccentAmber,
                out Image fillImg,
                out Text barLabel);
            barObj.AddComponent<LayoutElement>().preferredHeight = 16f;

            // Right: Claim button
            Button claimBtn = FactoryUIStyle.CreateButton(
                cardObj.transform,
                "ClaimButton",
                "LOCKED",
                12,
                FactoryUIStyle.ButtonDisabled,
                FactoryUIStyle.TextMuted,
                OnClaimMilestoneClicked,
                FactoryUIStyle.BorderSteel);
            LayoutElement claimLayout = claimBtn.gameObject.AddComponent<LayoutElement>();
            claimLayout.preferredWidth = 128f;
            claimLayout.preferredHeight = 46f;
            claimLayout.minWidth = 128f;

            _milestoneCards.Add(new MilestoneCard
            {
                Milestone = milestone,
                CardBorderTarget = cardObj.GetComponent<Image>(),
                CardOutline = cardObj.GetComponent<Outline>(),
                StatusBadgeText = badgeText,
                StatusBadgeImage = badgePanel.GetComponent<Image>(),
                RequirementsText = reqText,
                ProgressFill = fillImg,
                ProgressLabel = barLabel,
                ClaimButton = claimBtn,
                ClaimButtonImage = claimBtn.GetComponent<Image>(),
                ClaimButtonLabel = claimBtn.GetComponentInChildren<Text>()
            });
        }

        private void CreateSectionBanner(Transform parent, string text, Color accentColor)
        {
            GameObject banner = FactoryUIStyle.CreatePanel(
                parent,
                "SectionBanner",
                new Color(0.10f, 0.13f, 0.18f, 0.98f),
                accentColor,
                1f);
            LayoutElement le = banner.AddComponent<LayoutElement>();
            le.preferredHeight = 26f;
            le.minHeight = 26f;

            Text label = FactoryUIStyle.CreateText(
                banner.transform,
                "Label",
                text,
                11,
                accentColor,
                TextAnchor.MiddleLeft,
                FontStyle.Bold);
            FactoryUIStyle.StretchFill(label.GetComponent<RectTransform>(), 10f, 2f);
        }

        private void RefreshMachinesTab()
        {
            for (int i = 0; i < _machineRows.Count; i++)
            {
                MachineCraftRow row = _machineRows[i];
                int owned = _sim.GetMachineInventoryCount(row.Type);
                row.OwnedText.text = "Owned: " + owned;
                row.OwnedText.color = owned > 0 ? FactoryUIStyle.AccentCyan : FactoryUIStyle.TextMuted;

                row.IngredientsText.text = FormatIngredientRequirements(row.Recipe.Ingredients, 1);

                bool canCraft1 = _sim.CanCraftMachine(row.Type, 1);
                bool canCraft5 = _sim.CanCraftMachine(row.Type, 5);

                row.Craft1Button.interactable = canCraft1;
                row.Craft1Image.color = canCraft1 ? FactoryUIStyle.AccentEmeraldDark : FactoryUIStyle.ButtonDisabled;
                row.Craft1Label.color = canCraft1 ? Color.white : FactoryUIStyle.TextMuted;

                row.Craft5Button.interactable = canCraft5;
                row.Craft5Image.color = canCraft5 ? FactoryUIStyle.AccentEmeraldDark : FactoryUIStyle.ButtonDisabled;
                row.Craft5Label.color = canCraft5 ? Color.white : FactoryUIStyle.TextMuted;
            }
        }

        private void RefreshResourcesTab()
        {
            for (int i = 0; i < _resourceRows.Count; i++)
            {
                ResourceRow row = _resourceRows[i];
                int rawCount = _sim.GetTotalItemCount(row.Definition.RawItemId);
                int procCount = _sim.GetTotalItemCount(row.Definition.ProcessedItemId);

                ItemDefinition rawDef = ItemCatalog.Get(row.Definition.RawItemId);
                ItemDefinition procDef = ItemCatalog.Get(row.Definition.ProcessedItemId);

                row.RawCountText.text = rawDef.DisplayName + ": " + FactoryUIStyle.FormatCount(rawCount);
                row.RawCountText.color = rawCount > 0 ? FactoryUIStyle.TextPrimary : FactoryUIStyle.TextMuted;

                row.ProcessedCountText.text = procDef.DisplayName + ": " + FactoryUIStyle.FormatCount(procCount);
                row.ProcessedCountText.color = procCount > 0 ? FactoryUIStyle.AccentEmerald : FactoryUIStyle.TextMuted;

                bool can1 = rawCount >= 1;
                bool can5 = rawCount >= 5;

                row.Process1Button.interactable = can1;
                row.Process1Image.color = can1 ? FactoryUIStyle.AccentCyanDark : FactoryUIStyle.ButtonDisabled;

                row.Process5Button.interactable = can5;
                row.Process5Image.color = can5 ? FactoryUIStyle.AccentCyanDark : FactoryUIStyle.ButtonDisabled;
            }
        }

        private void RefreshMilestonesTab()
        {
            int unlocked = _sim.CurrentMilestoneTier;
            int total = RecipeCatalog.Milestones.Count;

            if (_milestoneBannerText != null)
            {
                _milestoneBannerText.text =
                    "Unlocked Tier " + unlocked + " / " + total +
                    "   |   Compounded Speed: x" + _sim.GetGlobalSpeedMultiplier().ToString("0.00") +
                    "   |   Compounded Yield: x" + _sim.GetGlobalYieldMultiplier().ToString("0.00") +
                    "   |   Score: " + FactoryUIStyle.FormatNumber(_sim.Metrics.ExponentialAutomationScore);
            }

            for (int i = 0; i < _milestoneCards.Count; i++)
            {
                MilestoneCard card = _milestoneCards[i];
                ProgressionMilestone m = card.Milestone;

                bool isClaimed = m.Tier <= unlocked;
                bool isNext = m.Tier == unlocked + 1;
                bool canClaim = isNext && _sim.CanClaimNextMilestone();

                if (isClaimed)
                {
                    card.CardOutline.effectColor = FactoryUIStyle.AccentEmerald;
                    card.StatusBadgeImage.color = FactoryUIStyle.AccentEmeraldDark;
                    card.StatusBadgeText.text = "TIER " + m.Tier + "\nCLAIMED";
                    card.StatusBadgeText.color = Color.white;

                    card.RequirementsText.text = "<color=#66E099>Completed — Compounding bonus active!</color>";
                    card.ProgressFill.fillAmount = 1f;
                    card.ProgressFill.color = FactoryUIStyle.AccentEmerald;
                    card.ProgressLabel.text = "100% Complete";

                    card.ClaimButton.interactable = false;
                    card.ClaimButtonImage.color = FactoryUIStyle.AccentEmeraldDark;
                    card.ClaimButtonLabel.text = "UNLOCKED";
                    card.ClaimButtonLabel.color = FactoryUIStyle.AccentEmerald;
                }
                else
                {
                    card.RequirementsText.text = FormatIngredientRequirements(m.Requirements, 1);

                    float progress = ComputeRequirementsProgress(m.Requirements);
                    card.ProgressFill.fillAmount = progress;
                    card.ProgressFill.color = canClaim ? FactoryUIStyle.AccentEmerald : FactoryUIStyle.AccentAmber;
                    card.ProgressLabel.text = Mathf.RoundToInt(progress * 100f) + "% Ready";

                    if (isNext)
                    {
                        card.CardOutline.effectColor = canClaim ? FactoryUIStyle.AccentEmerald : FactoryUIStyle.AccentAmber;
                        card.StatusBadgeImage.color = canClaim ? FactoryUIStyle.AccentEmeraldDark : new Color(0.32f, 0.24f, 0.08f, 1f);
                        card.StatusBadgeText.text = "TIER " + m.Tier + "\n" + (canClaim ? "READY!" : "NEXT");
                        card.StatusBadgeText.color = canClaim ? Color.white : FactoryUIStyle.AccentAmber;

                        card.ClaimButton.interactable = canClaim;
                        card.ClaimButtonImage.color = canClaim ? FactoryUIStyle.AccentEmeraldDark : FactoryUIStyle.ButtonDisabled;
                        card.ClaimButtonLabel.text = canClaim ? "CLAIM\nMILESTONE" : "NEED\nRESOURCES";
                        card.ClaimButtonLabel.color = canClaim ? Color.white : FactoryUIStyle.TextMuted;
                    }
                    else
                    {
                        card.CardOutline.effectColor = FactoryUIStyle.BorderSteel;
                        card.StatusBadgeImage.color = FactoryUIStyle.BgRecessed;
                        card.StatusBadgeText.text = "TIER " + m.Tier + "\nLOCKED";
                        card.StatusBadgeText.color = FactoryUIStyle.TextMuted;

                        card.ClaimButton.interactable = false;
                        card.ClaimButtonImage.color = FactoryUIStyle.ButtonDisabled;
                        card.ClaimButtonLabel.text = "UNLOCK\nTIER " + (m.Tier - 1) + " FIRST";
                        card.ClaimButtonLabel.color = FactoryUIStyle.TextMuted;
                    }
                }
            }
        }

        private string FormatIngredientRequirements(IReadOnlyList<Ingredient> ingredients, int multiplier)
        {
            _sb.Length = 0;
            for (int i = 0; i < ingredients.Count; i++)
            {
                if (i > 0)
                {
                    _sb.Append("   ");
                }

                Ingredient ing = ingredients[i];
                int needed = ing.Amount * multiplier;
                int have = _sim.GetTotalItemCount(ing.ItemId);
                string itemName = FactoryUIStyle.GetItemDisplayName(ing.ItemId);
                string colorHex = have >= needed ? "#66E099" : "#F07070";

                _sb.Append("<color=").Append(colorHex).Append('>')
                   .Append(itemName).Append(' ')
                   .Append(FactoryUIStyle.FormatCount(have)).Append('/')
                   .Append(FactoryUIStyle.FormatCount(needed))
                   .Append("</color>");
            }
            return _sb.ToString();
        }

        private float ComputeRequirementsProgress(IReadOnlyList<Ingredient> ingredients)
        {
            if (ingredients == null || ingredients.Count == 0)
            {
                return 1f;
            }

            float sum = 0f;
            for (int i = 0; i < ingredients.Count; i++)
            {
                Ingredient ing = ingredients[i];
                int have = _sim.GetTotalItemCount(ing.ItemId);
                float ratio = ing.Amount > 0 ? Mathf.Clamp01((float)have / ing.Amount) : 1f;
                sum += ratio;
            }
            return sum / ingredients.Count;
        }

        private void OnCraftMachineClicked(MachineType type, int count)
        {
            if (_sim == null)
            {
                return;
            }

            if (_sim.CraftMachine(type, count))
            {
                if (_audio != null)
                {
                    _audio.PlayCraft();
                }

                Refresh();
                _onStateChanged?.Invoke();
            }
        }

        private void OnHandProcessClicked(string rawItemId, int count)
        {
            if (_sim == null)
            {
                return;
            }

            if (_sim.ManualProcess(rawItemId, count))
            {
                if (_audio != null)
                {
                    _audio.PlayCraft();
                }

                Refresh();
                _onStateChanged?.Invoke();
            }
        }

        private void OnClaimMilestoneClicked()
        {
            if (_sim == null)
            {
                return;
            }

            if (_sim.ClaimNextMilestone())
            {
                if (_audio != null)
                {
                    _audio.PlayMilestone();
                }

                Refresh();
                _onStateChanged?.Invoke();
            }
        }
    }
}
