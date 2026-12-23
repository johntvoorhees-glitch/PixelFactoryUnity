using UnityEngine;

namespace PixelFactory.Unity
{
    /// <summary>
    /// Lightweight Canvas-free world-space floating pixel text popup.
    /// Rises smoothly with a subtle pop-in bounce, fades out cleanly, and self-destructs.
    /// </summary>
    public class FloatingTextEffect : MonoBehaviour
    {
        private const int TextFontSize = 48;
        private const float TextCharacterSize = 0.065f;
        private const float DefaultFloatDistance = 0.90f;
        private const float DepthOffsetTowardCamera = -1.0f;
        private const int MainSortingOrder = 100;
        private const int ShadowSortingOrder = 99;
        private static readonly Vector3 ShadowLocalOffset = new Vector3(0.032f, -0.032f, 0.01f);

        private TextMesh _mainText;
        private TextMesh _shadowText;

        private Vector3 _startPosition;
        private Vector3 _baseScale = Vector3.one;
        private Color _baseColor = Color.white;
        private Color _shadowBaseColor = new Color(0.06f, 0.06f, 0.10f, 0.85f);

        private float _duration = 0.85f;
        private float _floatDistance = DefaultFloatDistance;
        private float _elapsed;
        private bool _configured;

        /// <summary>
        /// Spawns a crisp world-space floating text popup at the specified world position.
        /// </summary>
        /// <param name="worldPos">World position where the popup starts.</param>
        /// <param name="text">Text string to display (e.g., "+1 Aspen", "UPGRADED!").</param>
        /// <param name="color">Base foreground color of the popup text.</param>
        /// <param name="duration">Total lifetime in seconds before self-destruction.</param>
        /// <returns>The spawned FloatingTextEffect component instance.</returns>
        public static FloatingTextEffect Spawn(Vector3 worldPos, string text, Color color, float duration = 0.85f)
        {
            return Spawn(worldPos, text, color, duration, DefaultFloatDistance, 1f);
        }

        /// <summary>
        /// Spawns a crisp world-space floating text popup with custom vertical float distance and scale.
        /// </summary>
        /// <param name="worldPos">World position where the popup starts.</param>
        /// <param name="text">Text string to display.</param>
        /// <param name="color">Base foreground color of the popup text.</param>
        /// <param name="duration">Total lifetime in seconds before self-destruction.</param>
        /// <param name="floatDistance">Total upward travel in world units.</param>
        /// <param name="scale">Uniform scale multiplier for the popup.</param>
        /// <returns>The spawned FloatingTextEffect component instance.</returns>
        public static FloatingTextEffect Spawn(
            Vector3 worldPos,
            string text,
            Color color,
            float duration,
            float floatDistance,
            float scale)
        {
            GameObject root = new GameObject("FloatingText");
            root.transform.position = new Vector3(worldPos.x, worldPos.y, worldPos.z + DepthOffsetTowardCamera);

            FloatingTextEffect effect = root.AddComponent<FloatingTextEffect>();
            effect.Initialize(text, color, duration, floatDistance, scale);
            return effect;
        }

        /// <summary>
        /// Configures this FloatingTextEffect's label, color, timing, float distance, and scale.
        /// </summary>
        public void Initialize(
            string text,
            Color color,
            float duration = 0.85f,
            float floatDistance = DefaultFloatDistance,
            float scale = 1f)
        {
            _startPosition = transform.position;
            _baseColor = color;
            _shadowBaseColor = new Color(0.06f, 0.06f, 0.10f, Mathf.Clamp01(color.a * 0.85f));
            _duration = Mathf.Max(0.05f, duration);
            _floatDistance = floatDistance;
            float clampedScale = Mathf.Max(0.1f, scale);
            _baseScale = new Vector3(clampedScale, clampedScale, 1f);
            _elapsed = 0f;

            EnsureTextMeshes();

            string safeText = text ?? string.Empty;
            _mainText.text = safeText;
            _mainText.color = _baseColor;

            if (_shadowText != null)
            {
                _shadowText.text = safeText;
                _shadowText.color = _shadowBaseColor;
            }

            transform.localScale = _baseScale * 0.65f;
            _configured = true;
        }

        private void EnsureTextMeshes()
        {
            if (_mainText == null)
            {
                _mainText = GetComponent<TextMesh>();
                if (_mainText == null)
                {
                    _mainText = gameObject.AddComponent<TextMesh>();
                }

                ConfigureTextMesh(_mainText, MainSortingOrder);
            }

            if (_shadowText == null)
            {
                GameObject shadowObj = new GameObject("Shadow");
                shadowObj.transform.SetParent(transform, false);
                shadowObj.transform.localPosition = ShadowLocalOffset;
                shadowObj.transform.localScale = Vector3.one;

                _shadowText = shadowObj.AddComponent<TextMesh>();
                ConfigureTextMesh(_shadowText, ShadowSortingOrder);
            }
        }

        private static void ConfigureTextMesh(TextMesh textMesh, int sortingOrder)
        {
            textMesh.fontSize = TextFontSize;
            textMesh.characterSize = TextCharacterSize;
            textMesh.anchor = TextAnchor.MiddleCenter;
            textMesh.alignment = TextAlignment.Center;
            textMesh.fontStyle = FontStyle.Bold;

            MeshRenderer meshRenderer = textMesh.GetComponent<MeshRenderer>();
            if (meshRenderer != null)
            {
                meshRenderer.sortingOrder = sortingOrder;
            }
        }

        private void Update()
        {
            if (!_configured)
            {
                return;
            }

            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);

            // Smooth ease-out upward drift: launches briskly then settles gently
            float easeOut = 1f - (1f - t) * (1f - t);
            transform.position = _startPosition + Vector3.up * (_floatDistance * easeOut);

            // Crisp pop-in bounce during the opening 18% of lifetime
            float scaleFactor;
            if (t < 0.12f)
            {
                float popT = t / 0.12f;
                scaleFactor = Mathf.Lerp(0.65f, 1.12f, popT);
            }
            else if (t < 0.22f)
            {
                float settleT = (t - 0.12f) / 0.10f;
                scaleFactor = Mathf.Lerp(1.12f, 1.0f, settleT);
            }
            else
            {
                scaleFactor = 1.0f;
            }
            transform.localScale = _baseScale * scaleFactor;

            // Hold full readability for first 45%, then smoothly fade to transparent
            float alphaFactor = 1f;
            if (t > 0.45f)
            {
                float fadeT = (t - 0.45f) / 0.55f;
                alphaFactor = 1f - (fadeT * fadeT);
            }

            if (_mainText != null)
            {
                _mainText.color = new Color(
                    _baseColor.r,
                    _baseColor.g,
                    _baseColor.b,
                    _baseColor.a * alphaFactor);
            }

            if (_shadowText != null)
            {
                _shadowText.color = new Color(
                    _shadowBaseColor.r,
                    _shadowBaseColor.g,
                    _shadowBaseColor.b,
                    _shadowBaseColor.a * alphaFactor);
            }

            if (_elapsed >= _duration)
            {
                Destroy(gameObject);
            }
        }
    }
}
