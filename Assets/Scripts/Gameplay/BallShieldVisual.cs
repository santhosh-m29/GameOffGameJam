using UnityEngine;

namespace ArenaGameplay
{
    /// <summary>
    /// Displays a lightweight glowing cyan energy shield around the ball
    /// whenever the Shield power-up is active, and flashes on absorb.
    /// </summary>
    public class BallShieldVisual : MonoBehaviour
    {
        [SerializeField] private float shieldRadiusScale = 1.15f;
        [SerializeField] private Color shieldColor = new Color(0.18f, 0.92f, 1f, 0.32f);

        private GameObject _shieldSphere;
        private Material _shieldMaterial;
        private float _flashTimer;

        private void Awake()
        {
            CreateShieldMesh();
            SetShieldVisible(false);
        }

        private void OnEnable()
        {
            if (PowerUpManager.Instance != null)
            {
                PowerUpManager.Instance.OnPowerUpActivated += HandlePowerUpActivated;
                PowerUpManager.Instance.OnPowerUpExpired += HandlePowerUpExpired;
                PowerUpManager.Instance.OnShieldAbsorbed += HandleShieldAbsorbed;
                SetShieldVisible(PowerUpManager.Instance.IsShieldActive);
            }
        }

        private void OnDisable()
        {
            if (PowerUpManager.Instance != null)
            {
                PowerUpManager.Instance.OnPowerUpActivated -= HandlePowerUpActivated;
                PowerUpManager.Instance.OnPowerUpExpired -= HandlePowerUpExpired;
                PowerUpManager.Instance.OnShieldAbsorbed -= HandleShieldAbsorbed;
            }
        }

        private void OnDestroy()
        {
            if (_shieldMaterial != null)
                Destroy(_shieldMaterial);
        }

        private void Update()
        {
            if (_shieldSphere == null) return;

            bool active = PowerUpManager.Instance != null && PowerUpManager.Instance.IsShieldActive;
            if (_flashTimer > 0f)
            {
                _flashTimer -= Time.deltaTime;
                float u = Mathf.Clamp01(_flashTimer / 0.25f);
                float scale = shieldRadiusScale * Mathf.Lerp(1.45f, 1f, u);
                _shieldSphere.transform.localScale = Vector3.one * scale;
                if (_shieldMaterial != null)
                    _shieldMaterial.color = new Color(1f, 0.65f, 0.2f, 0.55f * u);
                if (_flashTimer <= 0f)
                    SetShieldVisible(false);
                return;
            }

            if (_shieldSphere.activeSelf != active)
                SetShieldVisible(active);

            if (active)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 5f) * 0.04f;
                _shieldSphere.transform.localScale = Vector3.one * (shieldRadiusScale * pulse);
                _shieldSphere.transform.Rotate(0f, 55f * Time.deltaTime, 25f * Time.deltaTime, Space.Self);
            }
        }

        private void HandlePowerUpActivated(PowerUpType type, string _)
        {
            if (type == PowerUpType.Shield)
            {
                _flashTimer = 0f;
                SetShieldVisible(true);
            }
        }

        private void HandlePowerUpExpired(PowerUpType type)
        {
            if (type == PowerUpType.Shield && _flashTimer <= 0f)
                SetShieldVisible(false);
        }

        private void HandleShieldAbsorbed()
        {
            _flashTimer = 0.25f;
            if (_shieldSphere != null) _shieldSphere.SetActive(true);
        }

        private void SetShieldVisible(bool visible)
        {
            if (_shieldSphere != null)
                _shieldSphere.SetActive(visible);
            if (visible && _shieldMaterial != null)
                _shieldMaterial.color = shieldColor;
        }

        private void CreateShieldMesh()
        {
            _shieldSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _shieldSphere.name = "BallShieldAura";
            _shieldSphere.transform.SetParent(transform, false);
            _shieldSphere.transform.localPosition = Vector3.zero;
            _shieldSphere.transform.localScale = Vector3.one * shieldRadiusScale;

            var col = _shieldSphere.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var mr = _shieldSphere.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;

                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                _shieldMaterial = new Material(shader);
                _shieldMaterial.color = shieldColor;

                // Configure URP Unlit for transparent blending
                if (_shieldMaterial.HasProperty("_Surface"))
                {
                    _shieldMaterial.SetFloat("_Surface", 1f);
                    _shieldMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    _shieldMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    _shieldMaterial.SetFloat("_ZWrite", 0f);
                    _shieldMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _shieldMaterial.renderQueue = 3000;
                }
                mr.material = _shieldMaterial;
            }
        }
    }
}
