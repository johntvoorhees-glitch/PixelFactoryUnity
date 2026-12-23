using UnityEngine;
using UnityEngine.EventSystems;
using PixelFactory.Core.Grid;

namespace PixelFactory.Unity
{
    /// <summary>
    /// Smooth orthographic 2D factory camera controller supporting WASD/Arrow panning,
    /// Middle-mouse drag panning, scroll-wheel zoom (4..26), and Home/Space recentering.
    /// </summary>
    public class CameraController : MonoBehaviour
    {
        public const float MinOrthoSize = 4f;
        public const float MaxOrthoSize = 26f;
        public const float DefaultOrthoSize = 10f;

        [SerializeField]
        private float keyboardPanSpeedMultiplier = 1.45f;

        [SerializeField]
        private float zoomSensitivity = 2.6f;

        [SerializeField]
        private float positionSmoothing = 14f;

        [SerializeField]
        private float zoomSmoothing = 12f;

        [SerializeField]
        private float boundsPadding = 3f;

        private Camera _camera;
        private int _gridWidth = 48;
        private int _gridHeight = 48;

        private Vector3 _targetPosition = new Vector3(24f, 24f, -10f);
        private float _targetOrthoSize = DefaultOrthoSize;

        private bool _isMiddleDragging;
        private Vector3 _dragOriginWorld;

        /// <summary>
        /// The orthographic Camera controlled by this component.
        /// </summary>
        public Camera ControlledCamera
        {
            get { return _camera; }
        }

        private void Awake()
        {
            EnsureCamera();
            _targetPosition = new Vector3(transform.position.x, transform.position.y, -10f);
            _targetOrthoSize = Mathf.Clamp(_camera.orthographicSize, MinOrthoSize, MaxOrthoSize);
        }

        /// <summary>
        /// Configures world bounds for camera clamping and centers on the spawn clearing.
        /// </summary>
        public void Initialize(int gridWidth, int gridHeight)
        {
            EnsureCamera();
            _gridWidth = Mathf.Max(1, gridWidth);
            _gridHeight = Mathf.Max(1, gridHeight);

            _camera.orthographic = true;
            _targetOrthoSize = Mathf.Clamp(DefaultOrthoSize, MinOrthoSize, MaxOrthoSize);
            _camera.orthographicSize = _targetOrthoSize;

            Recenter(immediate: true);
        }

        /// <summary>
        /// Smoothly (or immediately) recenters the camera on the map spawn center (width/2, height/2).
        /// </summary>
        public void Recenter(bool immediate = false)
        {
            _targetPosition = new Vector3(_gridWidth * 0.5f, _gridHeight * 0.5f, -10f);
            _targetPosition = ClampToBounds(_targetPosition);

            if (immediate)
            {
                transform.position = _targetPosition;
            }
        }

        /// <summary>
        /// Moves the camera target to focus on a specific grid tile.
        /// </summary>
        public void FocusOn(GridPos pos, bool immediate = false)
        {
            _targetPosition = ClampToBounds(new Vector3(pos.X + 0.5f, pos.Y + 0.5f, -10f));
            if (immediate)
            {
                transform.position = _targetPosition;
            }
        }

        private void Update()
        {
            EnsureCamera();
            if (_camera == null)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f)
            {
                dt = Time.deltaTime;
            }

            HandleRecenterHotkey();
            HandleKeyboardPan(dt);
            HandleMiddleMouseDrag();
            HandleScrollZoom();

            _targetPosition = ClampToBounds(_targetPosition);
            _targetOrthoSize = Mathf.Clamp(_targetOrthoSize, MinOrthoSize, MaxOrthoSize);

            float posLerp = 1f - Mathf.Exp(-positionSmoothing * dt);
            float zoomLerp = 1f - Mathf.Exp(-zoomSmoothing * dt);

            if (_isMiddleDragging)
            {
                transform.position = new Vector3(_targetPosition.x, _targetPosition.y, -10f);
            }
            else
            {
                Vector3 current = transform.position;
                Vector3 next = Vector3.Lerp(current, _targetPosition, posLerp);
                transform.position = new Vector3(next.x, next.y, -10f);
            }

            _camera.orthographicSize = Mathf.Lerp(_camera.orthographicSize, _targetOrthoSize, zoomLerp);
        }

        private void HandleRecenterHotkey()
        {
            if (Input.GetKeyDown(KeyCode.Home) || Input.GetKeyDown(KeyCode.Space))
            {
                Recenter(immediate: false);
            }
        }

        private void HandleKeyboardPan(float dt)
        {
            float moveX = 0f;
            float moveY = 0f;

            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))
            {
                moveY += 1f;
            }
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
            {
                moveY -= 1f;
            }
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow))
            {
                moveX += 1f;
            }
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))
            {
                moveX -= 1f;
            }

            if (Mathf.Approximately(moveX, 0f) && Mathf.Approximately(moveY, 0f))
            {
                return;
            }

            Vector2 dir = new Vector2(moveX, moveY).normalized;
            float panSpeed = _camera.orthographicSize * keyboardPanSpeedMultiplier;
            _targetPosition += new Vector3(dir.x * panSpeed * dt, dir.y * panSpeed * dt, 0f);
        }

        private void HandleMiddleMouseDrag()
        {
            if (Input.GetMouseButtonDown(2))
            {
                _isMiddleDragging = true;
                _dragOriginWorld = ScreenToWorldOnGridPlane(Input.mousePosition);
                _targetPosition = transform.position;
            }
            else if (Input.GetMouseButtonUp(2))
            {
                _isMiddleDragging = false;
            }

            if (_isMiddleDragging && Input.GetMouseButton(2))
            {
                Vector3 currentWorld = ScreenToWorldOnGridPlane(Input.mousePosition);
                Vector3 delta = _dragOriginWorld - currentWorld;
                _targetPosition = ClampToBounds(transform.position + new Vector3(delta.x, delta.y, 0f));
                transform.position = new Vector3(_targetPosition.x, _targetPosition.y, -10f);
                _dragOriginWorld = ScreenToWorldOnGridPlane(Input.mousePosition);
            }
        }

        private void HandleScrollZoom()
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) < 0.001f)
            {
                return;
            }

            // Proportional zoom step so zooming feels smooth across both close-up and overview scales
            float scaleStep = Mathf.Max(0.8f, _targetOrthoSize * 0.16f);
            float nextSize = Mathf.Clamp(_targetOrthoSize - (scroll * zoomSensitivity * scaleStep * 0.45f), MinOrthoSize, MaxOrthoSize);
            _targetOrthoSize = nextSize;
        }

        private Vector3 ScreenToWorldOnGridPlane(Vector3 screenPos)
        {
            Vector3 world = _camera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -_camera.transform.position.z));
            world.z = 0f;
            return world;
        }

        private Vector3 ClampToBounds(Vector3 pos)
        {
            float minX = -boundsPadding;
            float maxX = _gridWidth + boundsPadding;
            float minY = -boundsPadding;
            float maxY = _gridHeight + boundsPadding;

            return new Vector3(
                Mathf.Clamp(pos.x, minX, maxX),
                Mathf.Clamp(pos.y, minY, maxY),
                -10f);
        }

        private void EnsureCamera()
        {
            if (_camera == null)
            {
                _camera = GetComponent<Camera>();
                if (_camera == null)
                {
                    _camera = Camera.main;
                }
            }
        }
    }
}
