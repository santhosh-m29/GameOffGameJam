using System.Collections;
using UnityEngine;

namespace ArenaGameplay
{
    /// <summary>
    /// Lightweight camera shake controller. Saves the camera's rest position each frame
    /// and applies a decaying perlin-noise offset so the camera always returns cleanly.
    /// Works with multiple simultaneous shake requests (additive, clamped).
    /// </summary>
    public class CameraShakeController : MonoBehaviour
    {
        [Header("Camera Reference")]
        [SerializeField] private Camera targetCamera;

        [Header("Wall Hit Shake")]
        [SerializeField] public float wallDuration  = 0.12f;
        [SerializeField] public float wallIntensity = 0.04f;

        [Header("Pillar Hit Shake")]
        [SerializeField] public float pillarDuration  = 0.22f;
        [SerializeField] public float pillarIntensity = 0.12f;

        [Header("Clamp")]
        [SerializeField] private float maxIntensity = 0.25f;

        // Runtime state
        private float _traumaRemaining;
        private float _shakeDuration = 0.12f;
        private float _currentIntensity;
        private Vector3 _restLocalPos;
        private bool _restCaptured;

        public static CameraShakeController Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            if (targetCamera == null) targetCamera = GetComponent<Camera>();
            if (targetCamera == null) targetCamera = Camera.main;
        }

        private void OnEnable()
        {
            if (targetCamera != null)
            {
                _restLocalPos = targetCamera.transform.localPosition;
                _restCaptured = true;
            }
        }

        private void LateUpdate()
        {
            if (targetCamera == null) return;

            if (!_restCaptured)
            {
                _restLocalPos = targetCamera.transform.localPosition;
                _restCaptured = true;
            }

            if (_traumaRemaining <= 0f)
            {
                _currentIntensity = 0f;
                targetCamera.transform.localPosition = _restLocalPos;
                return;
            }

            _traumaRemaining = Mathf.Max(0f, _traumaRemaining - Time.deltaTime);

            float normalized = _shakeDuration > 0.001f ? Mathf.Clamp01(_traumaRemaining / _shakeDuration) : 0f;
            float shake = _currentIntensity * (normalized * normalized);

            float seed = Time.unscaledTime * 28f;
            float ox = (Mathf.PerlinNoise(seed,       0f) - 0.5f) * 2f * shake;
            float oy = (Mathf.PerlinNoise(seed + 11f, 3f) - 0.5f) * 2f * shake;

            targetCamera.transform.localPosition = _restLocalPos + new Vector3(ox, oy, 0f);
        }

        public void ShakeWall()   => AddShake(wallDuration, wallIntensity);
        public void ShakePillar() => AddShake(pillarDuration, pillarIntensity);

        public void AddShake(float duration, float intensity)
        {
            intensity = Mathf.Clamp(intensity, 0f, maxIntensity);
            if (_traumaRemaining <= 0f)
            {
                _currentIntensity = intensity;
                _shakeDuration = Mathf.Max(0.01f, duration);
                _traumaRemaining = duration;
            }
            else
            {
                _currentIntensity = Mathf.Clamp(Mathf.Max(_currentIntensity, intensity) + intensity * 0.25f, 0f, maxIntensity);
                if (duration > _traumaRemaining)
                {
                    _traumaRemaining = duration;
                    _shakeDuration = Mathf.Max(_shakeDuration, duration);
                }
            }
        }
    }
}
