using System;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using PixelFactory.Core.Data;
using PixelFactory.Core.Grid;
using PixelFactory.Core.Persistence;
using PixelFactory.Core.Simulation;

namespace PixelFactory.Unity
{
    /// <summary>
    /// Scene entry point attached to the GameBootstrap GameObject in MainGame.unity.
    /// Initializes the deterministic <see cref="FactorySimulation"/>, camera, grid renderer,
    /// input controller, procedural chiptune audio, runtime UI, simulation feedback effects,
    /// and JSON quick-save / load persistence.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        public const int DefaultGridWidth = 48;
        public const int DefaultGridHeight = 48;
        public const int DefaultWorldSeed = 1337;
        public const string SaveFileName = "pixel_factory_save.json";

        private const float MaxTickDeltaTime = 0.25f;
        private const float AutoPopupMinInterval = 0.10f;

        private Camera _mainCamera;
        private CameraController _cameraController;
        private UIManager _uiManager;
        private bool _initialized;

        private float _lastHarvestPopupTime = -10f;
        private float _lastProcessPopupTime = -10f;

        public FactorySimulation Simulation { get; private set; }
        public InputController InputController { get; private set; }
        public GridRenderer GridRenderer { get; private set; }
        public ProceduralAudio Audio { get; private set; }
        public CameraController CameraController { get { return _cameraController; } }

        public string SaveFilePath
        {
            get { return Path.Combine(Application.persistentDataPath, SaveFileName); }
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void Start()
        {
            EnsureInitialized();
        }

        private void Update()
        {
            if (Simulation == null)
            {
                return;
            }

            float dt = Mathf.Min(Time.deltaTime, MaxTickDeltaTime);
            if (dt > 0f)
            {
                Simulation.Tick(dt);
            }

            if (Input.GetKeyDown(KeyCode.F5))
            {
                SaveGame();
            }
            else if (Input.GetKeyDown(KeyCode.F9))
            {
                LoadGame();
            }
        }

        private void OnDestroy()
        {
            UnsubscribeSimulationEvents(Simulation);
        }

        /// <summary>
        /// Serializes the active <see cref="FactorySimulation"/> to JSON using <see cref="SaveSystem.Serialize"/>
        /// and writes it to <c>Application.persistentDataPath + "/pixel_factory_save.json"</c>.
        /// </summary>
        public bool SaveGame()
        {
            if (Simulation == null)
            {
                return false;
            }

            try
            {
                string path = SaveFilePath;
                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                string json = SaveSystem.Serialize(Simulation);
                File.WriteAllText(path, json);

                Audio?.PlayCraft();
                SpawnCameraNotice("GAME SAVED!", new Color(0.45f, 1.0f, 0.58f, 1f));
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError("[GameBootstrap] Failed to save game: " + ex.Message);
                SpawnCameraNotice("SAVE FAILED!", new Color(1.0f, 0.35f, 0.35f, 1f));
                return false;
            }
        }

        /// <summary>
        /// Loads and deserializes <see cref="FactorySimulation"/> from <c>Application.persistentDataPath + "/pixel_factory_save.json"</c>
        /// via <see cref="SaveSystem.Deserialize"/> and rebinds GridRenderer, InputController, CameraController, and UIManager.
        /// </summary>
        public bool LoadGame()
        {
            string path = SaveFilePath;
            if (!File.Exists(path))
            {
                SpawnCameraNotice("NO SAVE FOUND", new Color(1.0f, 0.72f, 0.35f, 1f));
                return false;
            }

            try
            {
                string json = File.ReadAllText(path);
                FactorySimulation loaded = SaveSystem.Deserialize(json);
                if (loaded == null)
                {
                    SpawnCameraNotice("LOAD FAILED!", new Color(1.0f, 0.35f, 0.35f, 1f));
                    return false;
                }

                RebindSimulation(loaded);
                Audio?.PlayUpgrade();
                SpawnCameraNotice("GAME LOADED!", new Color(0.42f, 0.90f, 1.0f, 1f));
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError("[GameBootstrap] Failed to load game: " + ex.Message);
                SpawnCameraNotice("LOAD FAILED!", new Color(1.0f, 0.35f, 0.35f, 1f));
                return false;
            }
        }

        private void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }
            _initialized = true;

            EnsureEventSystem();
            EnsureMainCamera();

            Simulation = new FactorySimulation(DefaultGridWidth, DefaultGridHeight, DefaultWorldSeed);
            SubscribeSimulationEvents(Simulation);

            Audio = GetComponent<ProceduralAudio>();
            if (Audio == null)
            {
                Audio = gameObject.AddComponent<ProceduralAudio>();
            }

            _cameraController = _mainCamera.GetComponent<CameraController>();
            if (_cameraController == null)
            {
                _cameraController = _mainCamera.gameObject.AddComponent<CameraController>();
            }
            _cameraController.Initialize(Simulation.Grid.Width, Simulation.Grid.Height);

            InputController = GetComponent<InputController>();
            if (InputController == null)
            {
                InputController = gameObject.AddComponent<InputController>();
            }
            InputController.Initialize(Simulation, _mainCamera, Audio);

            GameObject gridObj = new GameObject("FactoryGrid");
            GridRenderer = gridObj.AddComponent<GridRenderer>();
            GridRenderer.Initialize(Simulation, InputController);

            GameObject uiObj = new GameObject("GameUI");
            _uiManager = uiObj.AddComponent<UIManager>();
            _uiManager.Initialize(Simulation, InputController, Audio, this);
        }

        private void RebindSimulation(FactorySimulation newSimulation)
        {
            UnsubscribeSimulationEvents(Simulation);

            Simulation = newSimulation;
            SubscribeSimulationEvents(Simulation);

            EnsureMainCamera();

            if (_cameraController != null)
            {
                _cameraController.Initialize(Simulation.Grid.Width, Simulation.Grid.Height);
            }

            if (InputController != null)
            {
                InputController.ClearSelection();
                InputController.SetToolHarvestInspect();
                InputController.Initialize(Simulation, _mainCamera, Audio);
            }

            if (GridRenderer != null)
            {
                GridRenderer.Initialize(Simulation, InputController);
            }

            if (_uiManager != null)
            {
                _uiManager.Initialize(Simulation, InputController, Audio, this);
            }
        }

        private void SubscribeSimulationEvents(FactorySimulation sim)
        {
            if (sim == null)
            {
                return;
            }

            sim.OnItemHarvested += HandleItemHarvested;
            sim.OnItemProcessed += HandleItemProcessed;
            sim.OnMachineUpgraded += HandleMachineUpgraded;
            sim.OnMilestoneUnlocked += HandleMilestoneUnlocked;
        }

        private void UnsubscribeSimulationEvents(FactorySimulation sim)
        {
            if (sim == null)
            {
                return;
            }

            sim.OnItemHarvested -= HandleItemHarvested;
            sim.OnItemProcessed -= HandleItemProcessed;
            sim.OnMachineUpgraded -= HandleMachineUpgraded;
            sim.OnMilestoneUnlocked -= HandleMilestoneUnlocked;
        }

        private void HandleItemHarvested(GridPos pos, string itemId, int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            float now = Time.time;
            if (now - _lastHarvestPopupTime < AutoPopupMinInterval)
            {
                return;
            }
            _lastHarvestPopupTime = now;

            string label = "+" + amount + " " + ResolveItemDisplayName(itemId);
            Color color = ResolveItemAccentColor(itemId, new Color(0.55f, 0.96f, 0.52f, 1f));
            FloatingTextEffect.Spawn(
                GridRenderer.GridToWorld(pos) + Vector3.up * 0.30f,
                label,
                color,
                0.85f,
                0.85f,
                0.78f);
        }

        private void HandleItemProcessed(GridPos pos, string itemId, int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            float now = Time.time;
            if (now - _lastProcessPopupTime < AutoPopupMinInterval)
            {
                return;
            }
            _lastProcessPopupTime = now;

            string label = "+" + amount + " " + ResolveItemDisplayName(itemId);
            Color color = ResolveItemAccentColor(itemId, new Color(0.45f, 0.92f, 1.0f, 1f));
            FloatingTextEffect.Spawn(
                GridRenderer.GridToWorld(pos) + Vector3.up * 0.35f,
                label,
                color,
                0.85f,
                0.80f,
                0.76f);
        }

        private void HandleMachineUpgraded(MachineInstance machine, UpgradeStat stat)
        {
            Audio?.PlayUpgrade();

            if (machine == null)
            {
                return;
            }

            int level = stat == UpgradeStat.Speed ? machine.SpeedLevel : machine.EfficiencyLevel;
            string statLabel = stat == UpgradeStat.Speed ? "SPD" : "EFF";
            FloatingTextEffect.Spawn(
                GridRenderer.GridToWorld(machine.Position) + Vector3.up * 0.40f,
                statLabel + " LV." + level + "!",
                new Color(1.0f, 0.88f, 0.25f, 1f),
                1.05f,
                1.05f,
                0.92f);
        }

        private void HandleMilestoneUnlocked(ProgressionMilestone milestone)
        {
            Audio?.PlayMilestone();

            if (milestone == null)
            {
                return;
            }

            SpawnCameraNotice(
                "MILESTONE T" + milestone.Tier + ": " + milestone.Name.ToUpperInvariant() + "!",
                new Color(1.0f, 0.92f, 0.32f, 1f),
                duration: 1.75f,
                scale: 1.15f);
        }

        private void SpawnCameraNotice(string message, Color color, float duration = 1.15f, float scale = 0.95f)
        {
            Vector3 spawnPos = _mainCamera != null
                ? new Vector3(_mainCamera.transform.position.x, _mainCamera.transform.position.y + 1.2f, 0f)
                : new Vector3(DefaultGridWidth * 0.5f, DefaultGridHeight * 0.5f, 0f);

            FloatingTextEffect.Spawn(spawnPos, message, color, duration, 1.1f, scale);
        }

        private static string ResolveItemDisplayName(string itemId)
        {
            if (ItemCatalog.TryGet(itemId, out ItemDefinition def))
            {
                return def.DisplayName;
            }
            return itemId ?? string.Empty;
        }

        private static Color ResolveItemAccentColor(string itemId, Color fallback)
        {
            if (ItemCatalog.TryGet(itemId, out ItemDefinition itemDef) &&
                ResourceCatalog.TryGet(itemDef.SourceResource, out ResourceDefinition resDef))
            {
                if (ColorUtility.TryParseHtmlString(resDef.SecondaryHexColor, out Color parsed))
                {
                    return Color.Lerp(parsed, Color.white, 0.22f);
                }
            }
            return fallback;
        }

        private void EnsureMainCamera()
        {
            if (_mainCamera != null)
            {
                return;
            }

            _mainCamera = Camera.main;
            if (_mainCamera == null)
            {
                GameObject camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                _mainCamera = camObj.AddComponent<Camera>();
                _mainCamera.orthographic = true;
                _mainCamera.orthographicSize = CameraController.DefaultOrthoSize;
                _mainCamera.clearFlags = CameraClearFlags.SolidColor;
                _mainCamera.backgroundColor = new Color(0.086f, 0.098f, 0.133f, 1f);
                camObj.AddComponent<AudioListener>();
            }
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
            {
                return;
            }

            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<StandaloneInputModule>();
        }
    }
}
