using System;
using UnityEngine;
using UnityEngine.EventSystems;
using PixelFactory.Core.Data;
using PixelFactory.Core.Grid;
using PixelFactory.Core.Simulation;

namespace PixelFactory.Unity
{
    /// <summary>
    /// Active player interaction mode on the factory grid.
    /// </summary>
    public enum ToolMode
    {
        HarvestInspect,
        PlaceMachine,
        Demolish
    }

    /// <summary>
    /// Handles mouse and keyboard input on the factory grid: harvesting, selecting/inspecting,
    /// placing/dragging machines and variable-length bridges, rotating, demolishing, quick-upgrading,
    /// and hotbar shortcuts while respecting UI raycasts via EventSystem.
    /// </summary>
    public class InputController : MonoBehaviour
    {
        private const float HoldHarvestInterval = 0.20f;
        private const float DepletedNoticeCooldown = 0.65f;
        private const float OutOfStockNoticeCooldown = 0.55f;

        private static readonly MachineType[] HotbarShortcuts = new MachineType[]
        {
            MachineType.ConveyorNormal,     // 1
            MachineType.ConveyorCurveLeft,  // 2
            MachineType.ConveyorCurveRight, // 3
            MachineType.ConveyorSplitter,   // 4
            MachineType.ConveyorCombiner,   // 5
            MachineType.ConveyorBridge,     // 6
            MachineType.Sawblade,           // 7
            MachineType.Drill,              // 8
            MachineType.Sawmill,            // 9
            MachineType.Storage             // 0
        };

        private FactorySimulation _sim;
        private Camera _camera;
        private ProceduralAudio _audio;

        private bool _isDraggingAction;
        private GridPos? _lastDragTile;
        private float _nextHoldHarvestTime;
        private float _lastDepletedNoticeTime = -10f;
        private float _lastOutOfStockNoticeTime = -10f;

        public ToolMode CurrentTool { get; private set; } = ToolMode.HarvestInspect;
        public MachineType SelectedMachineType { get; private set; } = MachineType.ConveyorNormal;
        public Direction PlacementFacing { get; private set; } = Direction.North;
        public int PlacementBridgeLength { get; private set; } = MachineCatalog.BridgeMinLength;
        public GridPos? SelectedTile { get; private set; }
        public GridPos? HoveredTile { get; private set; }

        public event Action<GridPos?> OnSelectionChanged;
        public event Action OnToolChanged;

        /// <summary>
        /// Binds (or rebinds) this input controller to the active simulation, camera, and audio synthesizer.
        /// </summary>
        public void Initialize(FactorySimulation sim, Camera cam, ProceduralAudio audio)
        {
            _sim = sim;
            _camera = cam != null ? cam : Camera.main;
            _audio = audio;

            _isDraggingAction = false;
            _lastDragTile = null;
            PlacementBridgeLength = Mathf.Clamp(
                PlacementBridgeLength,
                MachineCatalog.BridgeMinLength,
                MachineCatalog.BridgeMaxLength);

            if (SelectedTile.HasValue && (_sim == null || !_sim.Grid.InBounds(SelectedTile.Value)))
            {
                ClearSelection();
            }
            else
            {
                OnSelectionChanged?.Invoke(SelectedTile);
            }

            OnToolChanged?.Invoke();
        }

        /// <summary>
        /// Switches to Harvest &amp; Inspect tool mode.
        /// </summary>
        public void SetToolHarvestInspect()
        {
            if (CurrentTool == ToolMode.HarvestInspect)
            {
                return;
            }

            CurrentTool = ToolMode.HarvestInspect;
            _isDraggingAction = false;
            _lastDragTile = null;
            OnToolChanged?.Invoke();
        }

        /// <summary>
        /// Switches to Demolish tool mode.
        /// </summary>
        public void SetToolDemolish()
        {
            if (CurrentTool == ToolMode.Demolish)
            {
                return;
            }

            CurrentTool = ToolMode.Demolish;
            _isDraggingAction = false;
            _lastDragTile = null;
            OnToolChanged?.Invoke();
        }

        /// <summary>
        /// Switches to PlaceMachine mode for the given <paramref name="type"/>.
        /// </summary>
        public void SetToolPlaceMachine(MachineType type)
        {
            bool changed = CurrentTool != ToolMode.PlaceMachine || SelectedMachineType != type;
            CurrentTool = ToolMode.PlaceMachine;
            SelectedMachineType = type;
            _isDraggingAction = false;
            _lastDragTile = null;

            if (changed)
            {
                OnToolChanged?.Invoke();
            }
        }

        /// <summary>
        /// Rotates the placement ghost preview when in PlaceMachine mode, or rotates the currently
        /// selected (or hovered) placed machine when in HarvestInspect mode.
        /// </summary>
        public void RotatePlacementOrSelected(bool clockwise = true)
        {
            if (CurrentTool == ToolMode.PlaceMachine)
            {
                PlacementFacing = clockwise ? PlacementFacing.RotateCW() : PlacementFacing.RotateCCW();
                _audio?.PlayRotate();
                OnToolChanged?.Invoke();
                return;
            }

            if (_sim == null)
            {
                return;
            }

            GridPos? targetPos = SelectedTile.HasValue && _sim.GetMachine(SelectedTile.Value) != null
                ? SelectedTile
                : HoveredTile;

            if (targetPos.HasValue && _sim.RotateMachine(targetPos.Value, clockwise))
            {
                _audio?.PlayRotate();
                if (SelectedTile.HasValue && SelectedTile.Value == targetPos.Value)
                {
                    OnSelectionChanged?.Invoke(SelectedTile);
                }
            }
        }

        /// <summary>
        /// Adjusts bridge span length (clamped to 2..8) for the placement preview when placing
        /// a ConveyorBridge, or for the selected placed ConveyorBridge when in HarvestInspect mode.
        /// </summary>
        public void AdjustBridgeLength(int delta)
        {
            if (delta == 0)
            {
                return;
            }

            if (CurrentTool == ToolMode.PlaceMachine && SelectedMachineType == MachineType.ConveyorBridge)
            {
                int next = Mathf.Clamp(
                    PlacementBridgeLength + delta,
                    MachineCatalog.BridgeMinLength,
                    MachineCatalog.BridgeMaxLength);
                if (next != PlacementBridgeLength)
                {
                    PlacementBridgeLength = next;
                    _audio?.PlayRotate();
                    OnToolChanged?.Invoke();
                }
                return;
            }

            if (_sim != null && SelectedTile.HasValue)
            {
                MachineInstance selected = _sim.GetMachine(SelectedTile.Value);
                if (selected != null && selected.Type == MachineType.ConveyorBridge)
                {
                    int next = Mathf.Clamp(
                        selected.BridgeLength + delta,
                        MachineCatalog.BridgeMinLength,
                        MachineCatalog.BridgeMaxLength);
                    if (next != selected.BridgeLength && _sim.SetBridgeLength(selected.Position, next))
                    {
                        _audio?.PlayRotate();
                        OnSelectionChanged?.Invoke(SelectedTile);
                    }
                    return;
                }
            }

            // Also adjust default placement bridge length when user tweaks [ ] / Q E anytime
            int fallbackNext = Mathf.Clamp(
                PlacementBridgeLength + delta,
                MachineCatalog.BridgeMinLength,
                MachineCatalog.BridgeMaxLength);
            if (fallbackNext != PlacementBridgeLength)
            {
                PlacementBridgeLength = fallbackNext;
                _audio?.PlayRotate();
                OnToolChanged?.Invoke();
            }
        }

        /// <summary>
        /// Clears the currently selected tile and notifies listeners.
        /// </summary>
        public void ClearSelection()
        {
            if (!SelectedTile.HasValue)
            {
                return;
            }

            SelectedTile = null;
            OnSelectionChanged?.Invoke(null);
        }

        private void Update()
        {
            if (_sim == null)
            {
                return;
            }

            if (_camera == null)
            {
                _camera = Camera.main;
                if (_camera == null)
                {
                    return;
                }
            }

            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            UpdateHoveredTile(pointerOverUi);

            HandleKeyboardInput();

            if (!pointerOverUi)
            {
                HandleMouseInput();
            }
            else if (Input.GetMouseButtonUp(0))
            {
                _isDraggingAction = false;
                _lastDragTile = null;
            }
        }

        private void UpdateHoveredTile(bool pointerOverUi)
        {
            if (pointerOverUi)
            {
                HoveredTile = null;
                return;
            }

            Vector3 mouseScreen = Input.mousePosition;
            Vector3 worldPos = _camera.ScreenToWorldPoint(new Vector3(mouseScreen.x, mouseScreen.y, -_camera.transform.position.z));
            GridPos gridPos = GridRenderer.WorldToGrid(worldPos);
            HoveredTile = _sim.Grid.InBounds(gridPos) ? gridPos : (GridPos?)null;
        }

        private void HandleKeyboardInput()
        {
            bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (CurrentTool != ToolMode.HarvestInspect)
                {
                    SetToolHarvestInspect();
                }
                else
                {
                    ClearSelection();
                }
            }

            if (Input.GetKeyDown(KeyCode.R))
            {
                RotatePlacementOrSelected(clockwise: !shiftHeld);
            }

            if (Input.GetKeyDown(KeyCode.LeftBracket) || Input.GetKeyDown(KeyCode.Q))
            {
                AdjustBridgeLength(-1);
            }
            else if (Input.GetKeyDown(KeyCode.RightBracket) || Input.GetKeyDown(KeyCode.E))
            {
                AdjustBridgeLength(1);
            }

            if (Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.Delete))
            {
                TryQuickDemolish();
            }

            if (Input.GetKeyDown(KeyCode.U))
            {
                TryQuickUpgrade(shiftHeld ? UpgradeStat.Efficiency : UpgradeStat.Speed);
            }

            HandleHotbarKeys();
        }

        private void HandleHotbarKeys()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) SetToolPlaceMachine(HotbarShortcuts[0]);
            else if (Input.GetKeyDown(KeyCode.Alpha2)) SetToolPlaceMachine(HotbarShortcuts[1]);
            else if (Input.GetKeyDown(KeyCode.Alpha3)) SetToolPlaceMachine(HotbarShortcuts[2]);
            else if (Input.GetKeyDown(KeyCode.Alpha4)) SetToolPlaceMachine(HotbarShortcuts[3]);
            else if (Input.GetKeyDown(KeyCode.Alpha5)) SetToolPlaceMachine(HotbarShortcuts[4]);
            else if (Input.GetKeyDown(KeyCode.Alpha6)) SetToolPlaceMachine(HotbarShortcuts[5]);
            else if (Input.GetKeyDown(KeyCode.Alpha7)) SetToolPlaceMachine(HotbarShortcuts[6]);
            else if (Input.GetKeyDown(KeyCode.Alpha8)) SetToolPlaceMachine(HotbarShortcuts[7]);
            else if (Input.GetKeyDown(KeyCode.Alpha9)) SetToolPlaceMachine(HotbarShortcuts[8]);
            else if (Input.GetKeyDown(KeyCode.Alpha0)) SetToolPlaceMachine(HotbarShortcuts[9]);
        }

        private void HandleMouseInput()
        {
            if (Input.GetMouseButtonDown(1))
            {
                HandleRightClick();
                return;
            }

            if (Input.GetMouseButtonUp(0))
            {
                _isDraggingAction = false;
                _lastDragTile = null;
            }

            if (!HoveredTile.HasValue)
            {
                return;
            }

            GridPos pos = HoveredTile.Value;

            if (Input.GetMouseButtonDown(0))
            {
                _isDraggingAction = true;
                _lastDragTile = pos;
                ExecutePrimaryClick(pos, isInitialClick: true);
                _nextHoldHarvestTime = Time.time + HoldHarvestInterval;
            }
            else if (_isDraggingAction && Input.GetMouseButton(0))
            {
                if (CurrentTool == ToolMode.PlaceMachine && CanDragPlace(SelectedMachineType))
                {
                    if (!_lastDragTile.HasValue || _lastDragTile.Value != pos)
                    {
                        _lastDragTile = pos;
                        ExecutePrimaryClick(pos, isInitialClick: false);
                    }
                }
                else if (CurrentTool == ToolMode.Demolish)
                {
                    if (!_lastDragTile.HasValue || _lastDragTile.Value != pos)
                    {
                        _lastDragTile = pos;
                        ExecutePrimaryClick(pos, isInitialClick: false);
                    }
                }
                else if (CurrentTool == ToolMode.HarvestInspect && Time.time >= _nextHoldHarvestTime)
                {
                    // Allow holding LMB on a resource node to smoothly repeat manual harvest swings
                    if (_sim.GetMachine(pos) == null && _sim.Grid.GetResource(pos) != null)
                    {
                        _nextHoldHarvestTime = Time.time + HoldHarvestInterval;
                        PerformManualHarvest(pos);
                    }
                }
            }
        }

        private void ExecutePrimaryClick(GridPos pos, bool isInitialClick)
        {
            switch (CurrentTool)
            {
                case ToolMode.HarvestInspect:
                    HandleHarvestInspectClick(pos);
                    break;

                case ToolMode.PlaceMachine:
                    HandlePlaceClick(pos, isInitialClick);
                    break;

                case ToolMode.Demolish:
                    HandleDemolishClick(pos);
                    break;
            }
        }

        private void HandleHarvestInspectClick(GridPos pos)
        {
            MachineInstance machine = _sim.GetMachine(pos);
            if (machine != null)
            {
                SelectTile(pos);
                return;
            }

            ResourceNode node = _sim.Grid.GetResource(pos);
            if (node != null)
            {
                SelectTile(pos);
                PerformManualHarvest(pos);
                return;
            }

            ClearSelection();
        }

        private void PerformManualHarvest(GridPos pos)
        {
            ResourceNode node = _sim.Grid.GetResource(pos);
            if (node == null)
            {
                return;
            }

            if (node.IsDepleted)
            {
                if (Time.time - _lastDepletedNoticeTime >= DepletedNoticeCooldown)
                {
                    _lastDepletedNoticeTime = Time.time;
                    int pct = Mathf.RoundToInt(node.RegenProgress * 100f);
                    FloatingTextEffect.Spawn(
                        GridRenderer.GridToWorld(pos) + Vector3.up * 0.30f,
                        "Regen " + pct + "%",
                        new Color(0.45f, 0.90f, 0.96f, 1f),
                        0.65f,
                        0.55f,
                        0.72f);
                }
                return;
            }

            ResourceDefinition resDef = ResourceCatalog.Get(node.ResourceType);
            float prevHp = node.CurrentHp;

            if (_sim.ManualHarvest(pos, out string harvestedItemId, out int amount))
            {
                PlayHarvestSound(resDef.Category);

                // When the hit damages without depleting, show crisp hit feedback
                // (depletion popups are spawned automatically via GameBootstrap's OnItemHarvested handler).
                if (amount <= 0)
                {
                    float dealt = Mathf.Max(1f, prevHp - node.CurrentHp);
                    FloatingTextEffect.Spawn(
                        GridRenderer.GridToWorld(pos) + Vector3.up * 0.25f,
                        "-" + Mathf.RoundToInt(dealt),
                        new Color(1f, 0.92f, 0.55f, 1f),
                        0.50f,
                        0.45f,
                        0.72f);
                }
            }
        }

        private void HandlePlaceClick(GridPos pos, bool showFailureFeedback)
        {
            int length = SelectedMachineType == MachineType.ConveyorBridge
                ? PlacementBridgeLength
                : MachineCatalog.BridgeMinLength;

            if (_sim.PlaceMachine(SelectedMachineType, pos, PlacementFacing, length, consumeFromInventory: true))
            {
                _audio?.PlayPlace();
                OnToolChanged?.Invoke();
                return;
            }

            if (showFailureFeedback &&
                _sim.GetMachineInventoryCount(SelectedMachineType) <= 0 &&
                Time.time - _lastOutOfStockNoticeTime >= OutOfStockNoticeCooldown)
            {
                _lastOutOfStockNoticeTime = Time.time;
                FloatingTextEffect.Spawn(
                    GridRenderer.GridToWorld(pos) + Vector3.up * 0.30f,
                    "Craft More!",
                    new Color(1f, 0.42f, 0.38f, 1f),
                    0.75f,
                    0.65f,
                    0.78f);
            }
        }

        private void HandleDemolishClick(GridPos pos)
        {
            MachineInstance existing = _sim.GetMachine(pos);
            if (existing == null)
            {
                return;
            }

            string machineName = existing.Definition.DisplayName;
            if (_sim.RemoveMachine(pos, refundToInventory: true))
            {
                _audio?.PlayDemolish();
                FloatingTextEffect.Spawn(
                    GridRenderer.GridToWorld(pos) + Vector3.up * 0.30f,
                    "+" + machineName,
                    new Color(0.95f, 0.72f, 0.35f, 1f),
                    0.75f,
                    0.65f,
                    0.72f);

                if (SelectedTile.HasValue && SelectedTile.Value == pos)
                {
                    ClearSelection();
                }

                OnToolChanged?.Invoke();
            }
        }

        private void HandleRightClick()
        {
            if (CurrentTool != ToolMode.HarvestInspect)
            {
                SetToolHarvestInspect();
                return;
            }

            if (HoveredTile.HasValue && _sim.GetMachine(HoveredTile.Value) != null)
            {
                if (_sim.RotateMachine(HoveredTile.Value, clockwise: true))
                {
                    _audio?.PlayRotate();
                    if (SelectedTile.HasValue && SelectedTile.Value == HoveredTile.Value)
                    {
                        OnSelectionChanged?.Invoke(SelectedTile);
                    }
                }
                return;
            }

            ClearSelection();
        }

        private void TryQuickDemolish()
        {
            GridPos? target = SelectedTile.HasValue && _sim.GetMachine(SelectedTile.Value) != null
                ? SelectedTile
                : HoveredTile;

            if (target.HasValue && _sim.GetMachine(target.Value) != null)
            {
                HandleDemolishClick(target.Value);
            }
        }

        private void TryQuickUpgrade(UpgradeStat stat)
        {
            GridPos? target = SelectedTile.HasValue && _sim.GetMachine(SelectedTile.Value) != null
                ? SelectedTile
                : HoveredTile;

            if (!target.HasValue)
            {
                return;
            }

            MachineInstance machine = _sim.GetMachine(target.Value);
            if (machine == null)
            {
                return;
            }

            if (_sim.UpgradeMachine(target.Value, stat))
            {
                if (SelectedTile.HasValue && SelectedTile.Value == target.Value)
                {
                    OnSelectionChanged?.Invoke(SelectedTile);
                }
            }
            else
            {
                FloatingTextEffect.Spawn(
                    GridRenderer.GridToWorld(target.Value) + Vector3.up * 0.35f,
                    "Need Materials",
                    new Color(1f, 0.45f, 0.40f, 1f),
                    0.70f,
                    0.55f,
                    0.72f);
            }
        }

        private void SelectTile(GridPos pos)
        {
            bool changed = !SelectedTile.HasValue || SelectedTile.Value != pos;
            SelectedTile = pos;
            if (changed)
            {
                OnSelectionChanged?.Invoke(SelectedTile);
            }
        }

        private void PlayHarvestSound(ResourceCategory category)
        {
            if (_audio == null)
            {
                return;
            }

            switch (category)
            {
                case ResourceCategory.Wood:
                    _audio.PlayChop();
                    break;
                case ResourceCategory.Ore:
                    _audio.PlayMine();
                    break;
                case ResourceCategory.Gem:
                    _audio.PlayGemChime();
                    break;
            }
        }

        private static bool CanDragPlace(MachineType type)
        {
            return type == MachineType.ConveyorNormal ||
                   type == MachineType.ConveyorCurveLeft ||
                   type == MachineType.ConveyorCurveRight;
        }
    }
}
