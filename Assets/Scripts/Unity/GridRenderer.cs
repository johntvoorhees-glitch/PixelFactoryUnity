using System.Collections.Generic;
using UnityEngine;
using PixelFactory.Core.Data;
using PixelFactory.Core.Grid;
using PixelFactory.Core.Simulation;

namespace PixelFactory.Unity
{
    /// <summary>
    /// Renders the entire <see cref="FactorySimulation"/> in crisp pixel art:
    /// terrain tiles, regenerating resource nodes with HP &amp; regen bars, animated &amp; rotated
    /// machines with upgrade badges and I/O port arrows, elevated variable-length ConveyorBridges
    /// spanning over underlying machines, smooth pooled conveyor items, ghost placement previews,
    /// and selection highlights.
    /// </summary>
    public class GridRenderer : MonoBehaviour
    {
        private const string LayerTerrain = "Terrain";
        private const string LayerResource = "Resource";
        private const string LayerMachine = "Machine";
        private const string LayerConveyorItem = "ConveyorItem";
        private const string LayerBridgeSpan = "BridgeSpan";
        private const string LayerOverlay = "Overlay";

        private const float BarBgWidth = 0.84f;
        private const float BarBgHeight = 0.16f;
        private const float BarFillMaxWidth = 0.76f;
        private const float BarFillHeight = 0.10f;

        private const float BridgeSpanElevationY = 0.14f;
        private const float BridgeShadowOffsetX = 0.06f;
        private const float BridgeShadowOffsetY = -0.10f;
        private const float BridgeItemArchHeight = 0.22f;

        private FactorySimulation _sim;
        private InputController _input;

        private Transform _terrainRoot;
        private Transform _resourceRoot;
        private Transform _machineRoot;
        private Transform _itemRoot;
        private Transform _overlayRoot;

        private readonly Dictionary<GridPos, ResourceVisual> _resourceVisuals =
            new Dictionary<GridPos, ResourceVisual>();

        private readonly Dictionary<GridPos, MachineVisual> _machineVisuals =
            new Dictionary<GridPos, MachineVisual>();

        private readonly List<GridPos> _removedMachineKeys = new List<GridPos>();
        private readonly List<SpriteRenderer> _itemRendererPool = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _portArrowPool = new List<SpriteRenderer>();

        private SpriteRenderer _selectionCursor;
        private SpriteRenderer _hoverCursor;

        // Ghost placement preview objects
        private Transform _ghostRoot;
        private SpriteRenderer _ghostMainRenderer;
        private SpriteRenderer _ghostBridgeExitRenderer;
        private readonly List<SpriteRenderer> _ghostBridgeSpans = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _ghostPortArrows = new List<SpriteRenderer>();

        /// <summary>
        /// Converts a grid tile coordinate to its centered world-space position.
        /// </summary>
        public static Vector3 GridToWorld(GridPos pos, float z = 0f)
        {
            return new Vector3(pos.X + 0.5f, pos.Y + 0.5f, z);
        }

        /// <summary>
        /// Converts a world-space coordinate into the containing integer <see cref="GridPos"/>.
        /// </summary>
        public static GridPos WorldToGrid(Vector3 worldPos)
        {
            return new GridPos(Mathf.FloorToInt(worldPos.x), Mathf.FloorToInt(worldPos.y));
        }

        /// <summary>
        /// Initializes (or cleanly rebinds) this renderer to a <see cref="FactorySimulation"/> and <see cref="InputController"/>.
        /// </summary>
        public void Initialize(FactorySimulation sim, InputController input)
        {
            _sim = sim;
            _input = input;

            RebuildWorld();
        }

        /// <summary>
        /// Destroys previous scene visuals and constructs fresh terrain, resource, machine, item, and overlay layers.
        /// </summary>
        public void RebuildWorld()
        {
            ClearAllVisuals();

            if (_sim == null || _sim.Grid == null)
            {
                return;
            }

            _terrainRoot = CreateChildRoot("TerrainLayer");
            _resourceRoot = CreateChildRoot("ResourceLayer");
            _machineRoot = CreateChildRoot("MachineLayer");
            _itemRoot = CreateChildRoot("ConveyorItemLayer");
            _overlayRoot = CreateChildRoot("OverlayLayer");

            BuildTerrainVisuals();
            BuildResourceVisuals();
            BuildOverlayVisuals();

            SyncMachines();
            SyncConveyorItems();
            SyncOverlays();
        }

        private void LateUpdate()
        {
            if (_sim == null || _sim.Grid == null)
            {
                return;
            }

            SyncResources();
            SyncMachines();
            SyncConveyorItems();
            SyncOverlays();
        }

        private void ClearAllVisuals()
        {
            _resourceVisuals.Clear();
            _machineVisuals.Clear();
            _itemRendererPool.Clear();
            _portArrowPool.Clear();
            _ghostBridgeSpans.Clear();
            _ghostPortArrows.Clear();

            _selectionCursor = null;
            _hoverCursor = null;
            _ghostRoot = null;
            _ghostMainRenderer = null;
            _ghostBridgeExitRenderer = null;

            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }
        }

        private Transform CreateChildRoot(string rootName)
        {
            GameObject go = new GameObject(rootName);
            go.transform.SetParent(transform, false);
            return go.transform;
        }

        // --------------------------------------------------------------------
        // Terrain & Resource Construction
        // --------------------------------------------------------------------

        private void BuildTerrainVisuals()
        {
            TileGrid grid = _sim.Grid;
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    GridPos pos = new GridPos(x, y);
                    TerrainType terrain = grid.GetTerrain(pos);

                    GameObject tileObj = new GameObject("T_" + x + "_" + y);
                    tileObj.transform.SetParent(_terrainRoot, false);
                    tileObj.transform.position = GridToWorld(pos);

                    SpriteRenderer sr = tileObj.AddComponent<SpriteRenderer>();
                    sr.sprite = SpriteLibrary.GetTerrainSprite(terrain);
                    sr.sortingLayerName = LayerTerrain;
                    sr.sortingOrder = 0;

                    // Subtle checkerboard contrast for crisp grid readability
                    float shade = ((x + y) & 1) == 0 ? 1.0f : 0.965f;
                    sr.color = new Color(shade, shade, shade, 1f);
                }
            }
        }

        private void BuildResourceVisuals()
        {
            foreach (KeyValuePair<GridPos, ResourceNode> kvp in _sim.Grid.Resources)
            {
                ResourceNode node = kvp.Value;
                if (node == null)
                {
                    continue;
                }

                GameObject resObj = new GameObject("Res_" + node.ResourceType + "_" + node.Position.X + "_" + node.Position.Y);
                resObj.transform.SetParent(_resourceRoot, false);
                resObj.transform.position = GridToWorld(node.Position);

                SpriteRenderer mainSr = resObj.AddComponent<SpriteRenderer>();
                mainSr.sprite = SpriteLibrary.GetResourceSprite(node.ResourceType, node.IsDepleted);
                mainSr.sortingLayerName = LayerResource;
                mainSr.sortingOrder = 1;

                // Crisp pixel HP / Regeneration bar near bottom of tile
                GameObject barRoot = new GameObject("ProgressBar");
                barRoot.transform.SetParent(resObj.transform, false);
                barRoot.transform.localPosition = new Vector3(0f, -0.40f, 0f);

                GameObject bgObj = new GameObject("Bg");
                bgObj.transform.SetParent(barRoot.transform, false);
                bgObj.transform.localScale = new Vector3(BarBgWidth, BarBgHeight, 1f);
                SpriteRenderer bgSr = bgObj.AddComponent<SpriteRenderer>();
                bgSr.sprite = SpriteLibrary.GetUISprite("ui_bar_bg");
                bgSr.sortingLayerName = LayerOverlay;
                bgSr.sortingOrder = 5;

                GameObject fillObj = new GameObject("Fill");
                fillObj.transform.SetParent(barRoot.transform, false);
                SpriteRenderer fillSr = fillObj.AddComponent<SpriteRenderer>();
                fillSr.sprite = SpriteLibrary.GetUISprite("ui_bar_fill");
                fillSr.sortingLayerName = LayerOverlay;
                fillSr.sortingOrder = 6;

                barRoot.SetActive(false);

                ResourceVisual vis = new ResourceVisual
                {
                    Node = node,
                    MainRenderer = mainSr,
                    BarRoot = barRoot,
                    BarFillTransform = fillObj.transform,
                    BarFillRenderer = fillSr,
                    LastDepleted = node.IsDepleted
                };
                _resourceVisuals[node.Position] = vis;
            }
        }

        private void SyncResources()
        {
            foreach (KeyValuePair<GridPos, ResourceVisual> kvp in _resourceVisuals)
            {
                ResourceVisual vis = kvp.Value;
                ResourceNode node = vis.Node;
                if (node == null)
                {
                    continue;
                }

                if (vis.LastDepleted != node.IsDepleted)
                {
                    vis.LastDepleted = node.IsDepleted;
                    vis.MainRenderer.sprite = SpriteLibrary.GetResourceSprite(node.ResourceType, node.IsDepleted);
                }

                if (node.IsDepleted)
                {
                    // Show cyan-to-emerald regeneration progress bar in the exact same tile
                    vis.BarRoot.SetActive(true);
                    float regen = Mathf.Clamp01(node.RegenProgress);
                    SetLeftAnchoredBar(vis.BarFillTransform, regen);
                    vis.BarFillRenderer.color = Color.Lerp(
                        new Color(0.18f, 0.85f, 0.96f, 1f),
                        new Color(0.28f, 0.96f, 0.56f, 1f),
                        regen);
                }
                else if (node.CurrentHp < node.MaxHp - 0.001f)
                {
                    // Show crisp HP bar when damaged
                    vis.BarRoot.SetActive(true);
                    float hp = Mathf.Clamp01(node.HpProgress);
                    SetLeftAnchoredBar(vis.BarFillTransform, hp);
                    vis.BarFillRenderer.color = hp > 0.5f
                        ? Color.Lerp(new Color(0.98f, 0.82f, 0.22f, 1f), new Color(0.32f, 0.92f, 0.36f, 1f), (hp - 0.5f) * 2f)
                        : Color.Lerp(new Color(0.95f, 0.24f, 0.22f, 1f), new Color(0.98f, 0.82f, 0.22f, 1f), hp * 2f);
                }
                else
                {
                    if (vis.BarRoot.activeSelf)
                    {
                        vis.BarRoot.SetActive(false);
                    }
                }
            }
        }

        // --------------------------------------------------------------------
        // Machines & Variable-Length ConveyorBridges
        // --------------------------------------------------------------------

        private void SyncMachines()
        {
            // 1. Remove visuals for deleted or replaced machines
            _removedMachineKeys.Clear();
            foreach (KeyValuePair<GridPos, MachineVisual> kvp in _machineVisuals)
            {
                if (!_sim.Machines.TryGetValue(kvp.Key, out MachineInstance live) ||
                    live == null ||
                    live.InstanceId != kvp.Value.InstanceId)
                {
                    _removedMachineKeys.Add(kvp.Key);
                }
            }

            for (int i = 0; i < _removedMachineKeys.Count; i++)
            {
                GridPos key = _removedMachineKeys[i];
                if (_machineVisuals.TryGetValue(key, out MachineVisual oldVis))
                {
                    if (oldVis.Root != null)
                    {
                        Destroy(oldVis.Root);
                    }
                    _machineVisuals.Remove(key);
                }
            }

            float globalSpeed = _sim.GetGlobalSpeedMultiplier();
            float now = Time.time;

            // 2. Add new machines & update existing visuals
            foreach (KeyValuePair<GridPos, MachineInstance> kvp in _sim.Machines)
            {
                MachineInstance machine = kvp.Value;
                if (machine == null)
                {
                    continue;
                }

                if (!_machineVisuals.TryGetValue(kvp.Key, out MachineVisual vis))
                {
                    vis = CreateMachineVisual(machine);
                    _machineVisuals[kvp.Key] = vis;
                }

                UpdateMachineVisual(vis, machine, globalSpeed, now);
            }
        }

        private MachineVisual CreateMachineVisual(MachineInstance machine)
        {
            GameObject root = new GameObject("Machine_" + machine.Type + "_" + machine.InstanceId);
            root.transform.SetParent(_machineRoot, false);
            root.transform.position = GridToWorld(machine.Position);

            GameObject bodyObj = new GameObject("Body");
            bodyObj.transform.SetParent(root.transform, false);
            SpriteRenderer mainSr = bodyObj.AddComponent<SpriteRenderer>();
            mainSr.sortingLayerName = LayerMachine;
            mainSr.sortingOrder = machine.Type == MachineType.ConveyorBridge ? 4 : 2;
            mainSr.sprite = machine.Type == MachineType.ConveyorBridge
                ? SpriteLibrary.GetBridgePartSprite("entry")
                : SpriteLibrary.GetMachineSprite(machine.Type, false);

            // Upgrade tier star badge (unrotated top-right corner)
            GameObject badgeObj = new GameObject("UpgradeBadge");
            badgeObj.transform.SetParent(root.transform, false);
            badgeObj.transform.localPosition = new Vector3(0.32f, 0.32f, 0f);
            badgeObj.transform.localScale = new Vector3(0.42f, 0.42f, 1f);
            SpriteRenderer badgeSr = badgeObj.AddComponent<SpriteRenderer>();
            badgeSr.sprite = SpriteLibrary.GetUISprite("ui_star_badge");
            badgeSr.sortingLayerName = LayerMachine;
            badgeSr.sortingOrder = 12;
            badgeObj.SetActive(false);

            // Processor progress micro-bar (near top of tile)
            GameObject procBarRoot = null;
            Transform procFillTransform = null;
            SpriteRenderer procFillSr = null;
            if (machine.Category == MachineCategory.Processor)
            {
                procBarRoot = new GameObject("ProcessBar");
                procBarRoot.transform.SetParent(root.transform, false);
                procBarRoot.transform.localPosition = new Vector3(0f, 0.42f, 0f);

                GameObject pBg = new GameObject("Bg");
                pBg.transform.SetParent(procBarRoot.transform, false);
                pBg.transform.localScale = new Vector3(0.74f, 0.11f, 1f);
                SpriteRenderer pBgSr = pBg.AddComponent<SpriteRenderer>();
                pBgSr.sprite = SpriteLibrary.GetUISprite("ui_bar_bg");
                pBgSr.sortingLayerName = LayerMachine;
                pBgSr.sortingOrder = 10;

                GameObject pFill = new GameObject("Fill");
                pFill.transform.SetParent(procBarRoot.transform, false);
                procFillSr = pFill.AddComponent<SpriteRenderer>();
                procFillSr.sprite = SpriteLibrary.GetUISprite("ui_bar_fill");
                procFillSr.color = new Color(0.32f, 0.90f, 1f, 1f);
                procFillSr.sortingLayerName = LayerMachine;
                procFillSr.sortingOrder = 11;
                procFillTransform = pFill.transform;
                procBarRoot.SetActive(false);
            }

            MachineVisual vis = new MachineVisual
            {
                InstanceId = machine.InstanceId,
                Type = machine.Type,
                Root = root,
                BodyTransform = bodyObj.transform,
                MainRenderer = mainSr,
                UpgradeBadgeRenderer = badgeSr,
                ProcessBarRoot = procBarRoot,
                ProcessBarFill = procFillTransform,
                ProcessBarFillRenderer = procFillSr,
                LastFacing = (Direction)(-1),
                LastBridgeLength = -1
            };

            if (machine.Type == MachineType.ConveyorBridge)
            {
                GameObject bridgePartsRoot = new GameObject("BridgeParts");
                bridgePartsRoot.transform.SetParent(root.transform, false);
                vis.BridgePartsRoot = bridgePartsRoot.transform;
            }

            return vis;
        }

        private void UpdateMachineVisual(MachineVisual vis, MachineInstance machine, float globalSpeed, float now)
        {
            float zRot = machine.Facing.ToUnityZRotation();
            if (vis.LastFacing != machine.Facing)
            {
                vis.BodyTransform.localRotation = Quaternion.Euler(0f, 0f, zRot);
            }

            // Sprite animation frames
            if (machine.Type == MachineType.ConveyorBridge)
            {
                if (vis.LastFacing != machine.Facing || vis.LastBridgeLength != machine.BridgeLength)
                {
                    RebuildBridgeSpanVisuals(vis, machine);
                }
            }
            else if (machine.IsConveyor)
            {
                float speed = Mathf.Clamp(machine.EffectiveSpeed(globalSpeed), 0.5f, 18f);
                bool altFrame = ((int)(now * speed * 4.0f) & 1) == 1;
                if (altFrame != vis.LastAltFrame)
                {
                    vis.LastAltFrame = altFrame;
                    vis.MainRenderer.sprite = SpriteLibrary.GetMachineSprite(machine.Type, altFrame);
                }
            }
            else if (machine.Category == MachineCategory.Processor)
            {
                bool isWorking = !string.IsNullOrEmpty(machine.ActiveRecipeId) || machine.ActionProgress > 0.01f;
                bool altFrame = isWorking && (((int)(now * 6.0f) & 1) == 0 || machine.ActionProgress > 0.01f);
                if (altFrame != vis.LastAltFrame)
                {
                    vis.LastAltFrame = altFrame;
                    vis.MainRenderer.sprite = SpriteLibrary.GetMachineSprite(machine.Type, altFrame);
                }

                if (vis.ProcessBarRoot != null)
                {
                    if (isWorking)
                    {
                        vis.ProcessBarRoot.SetActive(true);
                        float p = Mathf.Clamp01(machine.ActionProgress);
                        float w = 0.66f * p;
                        vis.ProcessBarFill.localScale = new Vector3(w, 0.07f, 1f);
                        vis.ProcessBarFill.localPosition = new Vector3(-0.33f + w * 0.5f, 0f, 0f);
                    }
                    else if (vis.ProcessBarRoot.activeSelf)
                    {
                        vis.ProcessBarRoot.SetActive(false);
                    }
                }
            }
            else if (machine.Category == MachineCategory.Harvester)
            {
                bool isHarvesting = machine.ActionProgress > 0.01f;
                bool altFrame = isHarvesting && (((int)(now * 8.0f) & 1) == 0);
                if (altFrame != vis.LastAltFrame)
                {
                    vis.LastAltFrame = altFrame;
                    vis.MainRenderer.sprite = SpriteLibrary.GetMachineSprite(machine.Type, altFrame);
                }
            }

            vis.LastFacing = machine.Facing;
            vis.LastBridgeLength = machine.BridgeLength;

            // Upgrade tier badge & subtle prestige tint
            int upgradeTotal = (machine.SpeedLevel - 1) + (machine.EfficiencyLevel - 1);
            if (upgradeTotal != vis.LastUpgradeTotal)
            {
                vis.LastUpgradeTotal = upgradeTotal;
                ApplyUpgradeVisuals(vis, upgradeTotal);
            }
        }

        private void RebuildBridgeSpanVisuals(MachineVisual vis, MachineInstance bridge)
        {
            if (vis.BridgePartsRoot == null)
            {
                return;
            }

            for (int i = vis.BridgePartsRoot.childCount - 1; i >= 0; i--)
            {
                Destroy(vis.BridgePartsRoot.GetChild(i).gameObject);
            }

            Quaternion rot = Quaternion.Euler(0f, 0f, bridge.Facing.ToUnityZRotation());
            GridPos delta = bridge.Facing.ToDelta();
            Sprite spanSprite = SpriteLibrary.GetBridgePartSprite("span");
            Sprite exitSprite = SpriteLibrary.GetBridgePartSprite("exit");
            Sprite solidPixel = SpriteLibrary.GetSolidPixelSprite();

            // Intermediate span tiles 1 .. BridgeLength - 1 rendered ABOVE underlying machines
            for (int step = 1; step < bridge.BridgeLength; step++)
            {
                Vector3 localOffset = new Vector3(delta.X * step, delta.Y * step, 0f);

                // Drop shadow on BridgeSpan layer underneath the elevated deck
                GameObject shadowObj = new GameObject("BridgeShadow_" + step);
                shadowObj.transform.SetParent(vis.BridgePartsRoot, false);
                shadowObj.transform.localPosition = localOffset + new Vector3(BridgeShadowOffsetX, BridgeShadowOffsetY, 0f);
                shadowObj.transform.localRotation = rot;
                shadowObj.transform.localScale = new Vector3(0.82f, 0.96f, 1f);
                SpriteRenderer shadowSr = shadowObj.AddComponent<SpriteRenderer>();
                shadowSr.sprite = solidPixel;
                shadowSr.color = new Color(0.02f, 0.03f, 0.06f, 0.38f);
                shadowSr.sortingLayerName = LayerBridgeSpan;
                shadowSr.sortingOrder = 0;

                // Elevated span deck
                GameObject spanObj = new GameObject("BridgeSpan_" + step);
                spanObj.transform.SetParent(vis.BridgePartsRoot, false);
                spanObj.transform.localPosition = localOffset + new Vector3(0f, BridgeSpanElevationY, 0f);
                spanObj.transform.localRotation = rot;
                SpriteRenderer spanSr = spanObj.AddComponent<SpriteRenderer>();
                spanSr.sprite = spanSprite;
                spanSr.sortingLayerName = LayerBridgeSpan;
                spanSr.sortingOrder = 2;
            }

            // Bridge exit cap at GetBridgeExitPosition()
            GridPos exitOffsetGrid = bridge.GetBridgeExitPosition() - bridge.Position;
            Vector3 exitLocalOffset = new Vector3(exitOffsetGrid.X, exitOffsetGrid.Y, 0f);

            GameObject exitObj = new GameObject("BridgeExit");
            exitObj.transform.SetParent(vis.BridgePartsRoot, false);
            exitObj.transform.localPosition = exitLocalOffset + new Vector3(0f, 0.04f, 0f);
            exitObj.transform.localRotation = rot;
            SpriteRenderer exitSr = exitObj.AddComponent<SpriteRenderer>();
            exitSr.sprite = exitSprite;
            exitSr.sortingLayerName = LayerBridgeSpan;
            exitSr.sortingOrder = 1;
        }

        private static void ApplyUpgradeVisuals(MachineVisual vis, int upgradeTotal)
        {
            if (upgradeTotal <= 0)
            {
                vis.UpgradeBadgeRenderer.gameObject.SetActive(false);
                vis.MainRenderer.color = Color.white;
                return;
            }

            vis.UpgradeBadgeRenderer.gameObject.SetActive(true);
            if (upgradeTotal <= 3)
            {
                vis.UpgradeBadgeRenderer.color = new Color(0.55f, 0.92f, 1.00f, 1f); // Tier I Cyan
                vis.MainRenderer.color = new Color(0.95f, 0.99f, 1.00f, 1f);
            }
            else if (upgradeTotal <= 7)
            {
                vis.UpgradeBadgeRenderer.color = new Color(1.00f, 0.85f, 0.25f, 1f); // Tier II Gold
                vis.MainRenderer.color = new Color(1.00f, 0.98f, 0.90f, 1f);
            }
            else if (upgradeTotal <= 12)
            {
                vis.UpgradeBadgeRenderer.color = new Color(0.98f, 0.45f, 0.96f, 1f); // Tier III Magenta
                vis.MainRenderer.color = new Color(1.00f, 0.93f, 1.00f, 1f);
            }
            else
            {
                vis.UpgradeBadgeRenderer.color = new Color(0.45f, 1.00f, 0.78f, 1f); // Tier IV Apex
                vis.MainRenderer.color = new Color(0.92f, 1.00f, 0.97f, 1f);
            }
        }

        // --------------------------------------------------------------------
        // Pooled Smooth Conveyor Item Rendering
        // --------------------------------------------------------------------

        private void SyncConveyorItems()
        {
            int activeCount = 0;

            foreach (KeyValuePair<GridPos, MachineInstance> kvp in _sim.Machines)
            {
                MachineInstance machine = kvp.Value;
                if (machine == null || !machine.IsConveyor || machine.BeltItems.Count == 0)
                {
                    continue;
                }

                bool isBridge = machine.Type == MachineType.ConveyorBridge;
                for (int i = 0; i < machine.BeltItems.Count; i++)
                {
                    ConveyorItem item = machine.BeltItems[i];
                    if (item == null || string.IsNullOrEmpty(item.ItemId) || item.StackCount <= 0)
                    {
                        continue;
                    }

                    SpriteRenderer sr = AcquirePooledItemRenderer(activeCount++);
                    sr.sprite = SpriteLibrary.GetItemSprite(item.ItemId);

                    float itemScale = item.StackCount > 1 ? 0.64f : 0.54f;
                    sr.transform.localScale = new Vector3(itemScale, itemScale, 1f);

                    if (isBridge)
                    {
                        sr.transform.position = ComputeBridgeItemWorldPosition(machine, item);
                        sr.sortingLayerName = LayerBridgeSpan;
                        sr.sortingOrder = 6;
                    }
                    else
                    {
                        sr.transform.position = ComputeBeltItemWorldPosition(machine, item);
                        sr.sortingLayerName = LayerConveyorItem;
                        sr.sortingOrder = 2;
                    }
                }
            }

            // Disable unused pooled item renderers
            for (int i = activeCount; i < _itemRendererPool.Count; i++)
            {
                if (_itemRendererPool[i].gameObject.activeSelf)
                {
                    _itemRendererPool[i].gameObject.SetActive(false);
                }
            }
        }

        private SpriteRenderer AcquirePooledItemRenderer(int index)
        {
            while (_itemRendererPool.Count <= index)
            {
                GameObject go = new GameObject("BeltItem_" + _itemRendererPool.Count);
                go.transform.SetParent(_itemRoot, false);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sortingLayerName = LayerConveyorItem;
                sr.sortingOrder = 2;
                _itemRendererPool.Add(sr);
            }

            SpriteRenderer pooled = _itemRendererPool[index];
            if (!pooled.gameObject.activeSelf)
            {
                pooled.gameObject.SetActive(true);
            }
            return pooled;
        }

        private static Vector3 ComputeBeltItemWorldPosition(MachineInstance belt, ConveyorItem item)
        {
            Vector3 center = GridToWorld(belt.Position);
            Vector3 entryEdge = center + DirectionToVector3(item.EntryDirection) * 0.5f;
            Vector3 exitEdge = center + DirectionToVector3(item.TargetExitDirection) * 0.5f;

            // Quadratic Bezier: exact straight line for straight belts, silky corner arc for curves/splitters/combiners
            float t = Mathf.Clamp01(item.Progress);
            float inv = 1f - t;
            return (inv * inv * entryEdge) + (2f * inv * t * center) + (t * t * exitEdge);
        }

        private static Vector3 ComputeBridgeItemWorldPosition(MachineInstance bridge, ConveyorItem item)
        {
            Vector3 forward = DirectionToVector3(bridge.Facing);
            Vector3 startPos = GridToWorld(bridge.Position) - forward * 0.42f;
            Vector3 endPos = GridToWorld(bridge.GetBridgeExitPosition()) - forward * 0.35f;

            float t = Mathf.Clamp01(item.Progress);
            Vector3 pos = Vector3.Lerp(startPos, endPos, t);

            // Parabolic elevation arc over intermediate spanned tiles
            float arch = Mathf.Sin(t * Mathf.PI) * BridgeItemArchHeight;
            pos.y += arch + (t > 0.05f && t < 0.95f ? 0.04f : 0f);
            return pos;
        }

        // --------------------------------------------------------------------
        // Selection Cursor, I/O Port Arrows, and Ghost Placement Preview
        // --------------------------------------------------------------------

        private void BuildOverlayVisuals()
        {
            Sprite selectionSprite = SpriteLibrary.GetUISprite("ui_selection");

            GameObject selObj = new GameObject("SelectionCursor");
            selObj.transform.SetParent(_overlayRoot, false);
            _selectionCursor = selObj.AddComponent<SpriteRenderer>();
            _selectionCursor.sprite = selectionSprite;
            _selectionCursor.sortingLayerName = LayerOverlay;
            _selectionCursor.sortingOrder = 15;
            selObj.SetActive(false);

            GameObject hovObj = new GameObject("HoverCursor");
            hovObj.transform.SetParent(_overlayRoot, false);
            _hoverCursor = hovObj.AddComponent<SpriteRenderer>();
            _hoverCursor.sprite = selectionSprite;
            _hoverCursor.sortingLayerName = LayerOverlay;
            _hoverCursor.sortingOrder = 14;
            hovObj.SetActive(false);

            GameObject ghostObj = new GameObject("PlacementGhost");
            ghostObj.transform.SetParent(_overlayRoot, false);
            _ghostRoot = ghostObj.transform;

            GameObject ghostMain = new GameObject("GhostMain");
            ghostMain.transform.SetParent(_ghostRoot, false);
            _ghostMainRenderer = ghostMain.AddComponent<SpriteRenderer>();
            _ghostMainRenderer.sortingLayerName = LayerOverlay;
            _ghostMainRenderer.sortingOrder = 18;

            GameObject ghostExit = new GameObject("GhostBridgeExit");
            ghostExit.transform.SetParent(_ghostRoot, false);
            _ghostBridgeExitRenderer = ghostExit.AddComponent<SpriteRenderer>();
            _ghostBridgeExitRenderer.sprite = SpriteLibrary.GetBridgePartSprite("exit");
            _ghostBridgeExitRenderer.sortingLayerName = LayerOverlay;
            _ghostBridgeExitRenderer.sortingOrder = 18;
            ghostExit.SetActive(false);

            ghostObj.SetActive(false);
        }

        private void SyncOverlays()
        {
            if (_input == null)
            {
                return;
            }

            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 5.0f);

            // 1. Selection highlight cursor
            if (_selectionCursor != null)
            {
                if (_input.SelectedTile.HasValue && _sim.Grid.InBounds(_input.SelectedTile.Value))
                {
                    _selectionCursor.gameObject.SetActive(true);
                    _selectionCursor.transform.position = GridToWorld(_input.SelectedTile.Value);
                    _selectionCursor.color = new Color(1.0f, 0.90f, 0.25f, pulse);
                }
                else if (_selectionCursor.gameObject.activeSelf)
                {
                    _selectionCursor.gameObject.SetActive(false);
                }
            }

            // 2. Hover highlight cursor (in HarvestInspect or Demolish mode)
            if (_hoverCursor != null)
            {
                bool showHover = _input.HoveredTile.HasValue &&
                                 _input.CurrentTool != ToolMode.PlaceMachine &&
                                 _sim.Grid.InBounds(_input.HoveredTile.Value);
                if (showHover)
                {
                    _hoverCursor.gameObject.SetActive(true);
                    _hoverCursor.transform.position = GridToWorld(_input.HoveredTile.Value);

                    if (_input.CurrentTool == ToolMode.Demolish)
                    {
                        bool hasMachine = _sim.GetMachine(_input.HoveredTile.Value) != null;
                        _hoverCursor.color = hasMachine
                            ? new Color(1.0f, 0.25f, 0.25f, 0.90f)
                            : new Color(1.0f, 0.50f, 0.50f, 0.35f);
                    }
                    else
                    {
                        _hoverCursor.color = new Color(0.65f, 0.92f, 1.0f, 0.45f);
                    }
                }
                else if (_hoverCursor.gameObject.activeSelf)
                {
                    _hoverCursor.gameObject.SetActive(false);
                }
            }

            // 3. Directional I/O port arrows on selected and hovered placed machines
            SyncPlacedMachinePortArrows();

            // 4. Ghost placement preview (with full bridge span & validity tint)
            SyncPlacementGhost();
        }

        private void SyncPlacedMachinePortArrows()
        {
            int arrowCount = 0;

            MachineInstance selectedMachine = _input.SelectedTile.HasValue
                ? _sim.GetMachine(_input.SelectedTile.Value)
                : null;
            MachineInstance hoveredMachine = _input.HoveredTile.HasValue
                ? _sim.GetMachine(_input.HoveredTile.Value)
                : null;

            if (selectedMachine != null)
            {
                RenderPortArrowsForMachine(selectedMachine, ref arrowCount, alpha: 0.95f);
            }

            if (hoveredMachine != null && hoveredMachine != selectedMachine)
            {
                RenderPortArrowsForMachine(hoveredMachine, ref arrowCount, alpha: 0.65f);
            }

            for (int i = arrowCount; i < _portArrowPool.Count; i++)
            {
                if (_portArrowPool[i].gameObject.activeSelf)
                {
                    _portArrowPool[i].gameObject.SetActive(false);
                }
            }
        }

        private void RenderPortArrowsForMachine(MachineInstance machine, ref int arrowIndex, float alpha)
        {
            Vector3 center = GridToWorld(machine.Position);
            Sprite inSprite = SpriteLibrary.GetUISprite("ui_arrow_in");
            Sprite outSprite = SpriteLibrary.GetUISprite("ui_arrow_out");

            Direction[] inputSides = machine.GetInputSides();
            for (int i = 0; i < inputSides.Length; i++)
            {
                Direction side = inputSides[i];
                SpriteRenderer sr = AcquirePooledPortArrow(arrowIndex++);
                sr.sprite = inSprite;
                sr.transform.position = center + DirectionToVector3(side) * 0.44f;
                // Sprite points North by default -> opposite of side points INTO the machine
                sr.transform.rotation = Quaternion.Euler(0f, 0f, side.Opposite().ToUnityZRotation());
                sr.transform.localScale = new Vector3(0.42f, 0.42f, 1f);
                sr.color = new Color(1f, 1f, 1f, alpha);
            }

            Direction[] outputSides = machine.GetOutputSides();
            for (int i = 0; i < outputSides.Length; i++)
            {
                Direction side = outputSides[i];
                SpriteRenderer sr = AcquirePooledPortArrow(arrowIndex++);
                sr.sprite = outSprite;

                if (machine.Type == MachineType.ConveyorBridge && side == machine.Facing)
                {
                    Vector3 exitCenter = GridToWorld(machine.GetBridgeExitPosition());
                    sr.transform.position = exitCenter + DirectionToVector3(side) * 0.44f;
                }
                else
                {
                    sr.transform.position = center + DirectionToVector3(side) * 0.44f;
                }

                sr.transform.rotation = Quaternion.Euler(0f, 0f, side.ToUnityZRotation());
                sr.transform.localScale = new Vector3(0.42f, 0.42f, 1f);
                sr.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        private SpriteRenderer AcquirePooledPortArrow(int index)
        {
            while (_portArrowPool.Count <= index)
            {
                GameObject go = new GameObject("PortArrow_" + _portArrowPool.Count);
                go.transform.SetParent(_overlayRoot, false);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sortingLayerName = LayerOverlay;
                sr.sortingOrder = 22;
                _portArrowPool.Add(sr);
            }

            SpriteRenderer pooled = _portArrowPool[index];
            if (!pooled.gameObject.activeSelf)
            {
                pooled.gameObject.SetActive(true);
            }
            return pooled;
        }

        private void SyncPlacementGhost()
        {
            if (_ghostRoot == null)
            {
                return;
            }

            if (_input.CurrentTool != ToolMode.PlaceMachine || !_input.HoveredTile.HasValue)
            {
                if (_ghostRoot.gameObject.activeSelf)
                {
                    _ghostRoot.gameObject.SetActive(false);
                }
                return;
            }

            GridPos pos = _input.HoveredTile.Value;
            MachineType type = _input.SelectedMachineType;
            Direction facing = _input.PlacementFacing;
            int bridgeLen = _input.PlacementBridgeLength;

            bool validPlacement = _sim.CanPlaceMachine(type, pos, facing, bridgeLen);
            bool hasStock = _sim.GetMachineInventoryCount(type) > 0;
            bool isValid = validPlacement && hasStock;

            Color tint = isValid
                ? new Color(0.35f, 1.00f, 0.48f, 0.72f)
                : new Color(1.00f, 0.30f, 0.30f, 0.72f);

            _ghostRoot.gameObject.SetActive(true);
            _ghostRoot.position = GridToWorld(pos);

            Quaternion rot = Quaternion.Euler(0f, 0f, facing.ToUnityZRotation());
            _ghostMainRenderer.sprite = type == MachineType.ConveyorBridge
                ? SpriteLibrary.GetBridgePartSprite("entry")
                : SpriteLibrary.GetMachineSprite(type, false);
            _ghostMainRenderer.transform.localPosition = Vector3.zero;
            _ghostMainRenderer.transform.localRotation = rot;
            _ghostMainRenderer.color = tint;

            // Bridge span & exit preview
            if (type == MachineType.ConveyorBridge)
            {
                int spanCount = Mathf.Max(0, bridgeLen - 1);
                GridPos delta = facing.ToDelta();
                Sprite spanSprite = SpriteLibrary.GetBridgePartSprite("span");

                while (_ghostBridgeSpans.Count < spanCount)
                {
                    GameObject spanGo = new GameObject("GhostSpan_" + _ghostBridgeSpans.Count);
                    spanGo.transform.SetParent(_ghostRoot, false);
                    SpriteRenderer sr = spanGo.AddComponent<SpriteRenderer>();
                    sr.sortingLayerName = LayerOverlay;
                    sr.sortingOrder = 19;
                    _ghostBridgeSpans.Add(sr);
                }

                for (int i = 0; i < _ghostBridgeSpans.Count; i++)
                {
                    SpriteRenderer sr = _ghostBridgeSpans[i];
                    if (i < spanCount)
                    {
                        int step = i + 1;
                        sr.gameObject.SetActive(true);
                        sr.sprite = spanSprite;
                        sr.transform.localPosition = new Vector3(delta.X * step, delta.Y * step + BridgeSpanElevationY, 0f);
                        sr.transform.localRotation = rot;
                        sr.color = tint;
                    }
                    else if (sr.gameObject.activeSelf)
                    {
                        sr.gameObject.SetActive(false);
                    }
                }

                _ghostBridgeExitRenderer.gameObject.SetActive(true);
                _ghostBridgeExitRenderer.transform.localPosition = new Vector3(delta.X * bridgeLen, delta.Y * bridgeLen + 0.04f, 0f);
                _ghostBridgeExitRenderer.transform.localRotation = rot;
                _ghostBridgeExitRenderer.color = tint;
            }
            else
            {
                for (int i = 0; i < _ghostBridgeSpans.Count; i++)
                {
                    if (_ghostBridgeSpans[i].gameObject.activeSelf)
                    {
                        _ghostBridgeSpans[i].gameObject.SetActive(false);
                    }
                }
                if (_ghostBridgeExitRenderer.gameObject.activeSelf)
                {
                    _ghostBridgeExitRenderer.gameObject.SetActive(false);
                }
            }

            // Ghost I/O directional port arrows
            SyncGhostPortArrows(type, facing, bridgeLen, isValid);
        }

        private void SyncGhostPortArrows(MachineType type, Direction facing, int bridgeLen, bool isValid)
        {
            MachineDefinition def = MachineCatalog.Get(type);
            Sprite inSprite = SpriteLibrary.GetUISprite("ui_arrow_in");
            Sprite outSprite = SpriteLibrary.GetUISprite("ui_arrow_out");
            Color arrowColor = isValid
                ? new Color(1f, 1f, 1f, 0.92f)
                : new Color(1f, 0.55f, 0.55f, 0.78f);

            int arrowIdx = 0;
            for (int i = 0; i < def.InputSides.Length; i++)
            {
                Direction worldSide = facing.RelativeToWorld(def.InputSides[i]);
                SpriteRenderer sr = AcquireGhostArrow(arrowIdx++);
                sr.sprite = inSprite;
                sr.transform.localPosition = DirectionToVector3(worldSide) * 0.46f;
                sr.transform.localRotation = Quaternion.Euler(0f, 0f, worldSide.Opposite().ToUnityZRotation());
                sr.transform.localScale = new Vector3(0.44f, 0.44f, 1f);
                sr.color = arrowColor;
            }

            for (int i = 0; i < def.OutputSides.Length; i++)
            {
                Direction worldSide = facing.RelativeToWorld(def.OutputSides[i]);
                SpriteRenderer sr = AcquireGhostArrow(arrowIdx++);
                sr.sprite = outSprite;

                if (type == MachineType.ConveyorBridge && worldSide == facing)
                {
                    GridPos delta = facing.ToDelta();
                    Vector3 exitOffset = new Vector3(delta.X * bridgeLen, delta.Y * bridgeLen, 0f);
                    sr.transform.localPosition = exitOffset + DirectionToVector3(worldSide) * 0.46f;
                }
                else
                {
                    sr.transform.localPosition = DirectionToVector3(worldSide) * 0.46f;
                }

                sr.transform.localRotation = Quaternion.Euler(0f, 0f, worldSide.ToUnityZRotation());
                sr.transform.localScale = new Vector3(0.44f, 0.44f, 1f);
                sr.color = arrowColor;
            }

            for (int i = arrowIdx; i < _ghostPortArrows.Count; i++)
            {
                if (_ghostPortArrows[i].gameObject.activeSelf)
                {
                    _ghostPortArrows[i].gameObject.SetActive(false);
                }
            }
        }

        private SpriteRenderer AcquireGhostArrow(int index)
        {
            while (_ghostPortArrows.Count <= index)
            {
                GameObject go = new GameObject("GhostArrow_" + _ghostPortArrows.Count);
                go.transform.SetParent(_ghostRoot, false);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sortingLayerName = LayerOverlay;
                sr.sortingOrder = 23;
                _ghostPortArrows.Add(sr);
            }

            SpriteRenderer pooled = _ghostPortArrows[index];
            if (!pooled.gameObject.activeSelf)
            {
                pooled.gameObject.SetActive(true);
            }
            return pooled;
        }

        // --------------------------------------------------------------------
        // Utility Helpers
        // --------------------------------------------------------------------

        private static void SetLeftAnchoredBar(Transform fillTransform, float normalizedProgress)
        {
            float clamped = Mathf.Clamp01(normalizedProgress);
            float width = BarFillMaxWidth * clamped;
            fillTransform.localScale = new Vector3(width, BarFillHeight, 1f);
            fillTransform.localPosition = new Vector3((-BarFillMaxWidth * 0.5f) + (width * 0.5f), 0f, 0f);
        }

        private static Vector3 DirectionToVector3(Direction dir)
        {
            GridPos delta = dir.ToDelta();
            return new Vector3(delta.X, delta.Y, 0f);
        }

        private sealed class ResourceVisual
        {
            public ResourceNode Node;
            public SpriteRenderer MainRenderer;
            public GameObject BarRoot;
            public Transform BarFillTransform;
            public SpriteRenderer BarFillRenderer;
            public bool LastDepleted;
        }

        private sealed class MachineVisual
        {
            public int InstanceId;
            public MachineType Type;
            public GameObject Root;
            public Transform BodyTransform;
            public SpriteRenderer MainRenderer;
            public SpriteRenderer UpgradeBadgeRenderer;
            public Transform BridgePartsRoot;
            public GameObject ProcessBarRoot;
            public Transform ProcessBarFill;
            public SpriteRenderer ProcessBarFillRenderer;
            public Direction LastFacing;
            public int LastBridgeLength;
            public bool LastAltFrame;
            public int LastUpgradeTotal;
        }
    }
}
