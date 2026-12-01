
using UnityEngine;
using System.Collections;

namespace ArenaGameplay
{
    /// <summary>
    /// Controls continuous XZ-plane Rigidbody movement and speed preservation for an arena ball.
    /// Supports multiple independent balls in the same scene.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public class BallController : MonoBehaviour
    {
        public enum MovementPlane
        {
            XZ,
            XY
        }

        [Header("Movement Plane")]
        [SerializeField] private MovementPlane movementPlane = MovementPlane.XZ;

        [Header("Speed Settings")]
        [SerializeField, Min(0.1f)] private float initialSpeed = 7.5f;
        [SerializeField, Min(0.1f)] private float minSpeed = 5.0f;
        [SerializeField, Min(0.1f)] private float maxSpeed = 16.0f;
        [SerializeField] private bool progressiveSpeed = true;
        [SerializeField, Min(0f)] private float speedIncreasePerSecond = 0.25f;

        [Header("Initial Direction")]
        [SerializeField] private Vector2 initialDirection = new Vector2(0.85f, 0.52f);
        [SerializeField] private bool randomizeDirection = false;

        [Header("Speed Recovery")]
        [SerializeField, Min(0.01f)] private float minValidVelocity = 0.15f;
        [SerializeField, Min(0.05f)] private float stuckNudgeStrength = 0.35f;

        private Rigidbody _rb;
        private float _targetSpeed;
        private float _currentSpeedScale = 1f;
        private float _targetSpeedScale = 1f;
        private Vector3 _lastValidDirection = Vector3.forward;
        private Vector3 _spawnPosition;
        private bool _hasLaunched;
        private bool _launchPending;

        public MovementPlane CurrentMovementPlane => movementPlane;
        public float TargetSpeed => _targetSpeed * _currentSpeedScale;

        public float CurrentSpeed =>
            _rb != null ? GetPlanarVector(_rb.linearVelocity).magnitude : 0f;

        private Vector3 GetPlanarVector(Vector3 v)
        {
            return movementPlane == MovementPlane.XY
                ? new Vector3(v.x, v.y, 0f)
                : new Vector3(v.x, 0f, v.z);
        }

        private Vector3 CreatePlanarDirection(float u, float v)
        {
            return movementPlane == MovementPlane.XY
                ? new Vector3(u, v, 0f)
                : new Vector3(u, 0f, v);
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _spawnPosition = transform.position;

            ConfigureRigidbody();

            _targetSpeed = Mathf.Clamp(initialSpeed, minSpeed, maxSpeed);
            if (GetComponent<BallShieldVisual>() == null)
                gameObject.AddComponent<BallShieldVisual>();
        }

        private void Start()
        {
            if (PowerUpManager.Instance != null)
            {
                _targetSpeedScale = PowerUpManager.Instance.CurrentBallSpeedScale;
                _currentSpeedScale = _targetSpeedScale;
            }
            StartCoroutine(DelayedLaunch());
        }

        // Launch after two frames
        private IEnumerator DelayedLaunch()
        {
            yield return null;
            yield return null;

            Launch();
        }

        public void ConfigureRigidbody()
        {
            if (_rb == null)
                _rb = GetComponent<Rigidbody>();

            _rb.useGravity = false;
            _rb.linearDamping = 0f;
            _rb.angularDamping = 0f;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;

            if (movementPlane == MovementPlane.XY)
            {
                _rb.constraints =
                    RigidbodyConstraints.FreezePositionZ |
                    RigidbodyConstraints.FreezeRotationX |
                    RigidbodyConstraints.FreezeRotationY;
            }
            else
            {
                _rb.constraints =
                    RigidbodyConstraints.FreezePositionY |
                    RigidbodyConstraints.FreezeRotationX |
                    RigidbodyConstraints.FreezeRotationZ;
            }
        }

        public void SetTargetSpeed(float newSpeed)
        {
            _targetSpeed = Mathf.Clamp(newSpeed, minSpeed, maxSpeed);
        }

        public void SetTargetSpeedScale(float scale)
        {
            _targetSpeedScale = Mathf.Clamp(scale, 0.1f, 2f);
        }

        public void Launch()
        {
            if (_launchPending || _hasLaunched)
                return;

            _launchPending = true;
            StartCoroutine(LaunchRoutine());
        }

        private IEnumerator LaunchRoutine()
        {
            yield return null;

            _launchPending = false;
            LaunchNow();
        }

        private void LaunchNow()
        {
            _hasLaunched = true;

            Vector3 dir;

            if (randomizeDirection)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);

                dir = CreatePlanarDirection(
                    Mathf.Cos(angle),
                    Mathf.Sin(angle)
                );
            }
            else
            {
                dir = CreatePlanarDirection(
                    initialDirection.x,
                    initialDirection.y
                );

                if (dir.sqrMagnitude < 0.0001f)
                    dir = CreatePlanarDirection(0.85f, 0.52f);

                dir.Normalize();
            }

            _lastValidDirection = dir;
            _rb.linearVelocity = dir * (_targetSpeed * _currentSpeedScale);
        }

        public void ResetToSpawn()
        {
            transform.position = _spawnPosition;

            _targetSpeed = Mathf.Clamp(initialSpeed, minSpeed, maxSpeed);
            _currentSpeedScale = 1f;
            _targetSpeedScale = 1f;
            _hasLaunched = false;
            _launchPending = false;

            if (_rb != null)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }
        }

        private void FixedUpdate()
        {
            if (!_hasLaunched)
                return;

            _currentSpeedScale = Mathf.MoveTowards(_currentSpeedScale, _targetSpeedScale, Time.fixedDeltaTime * 3.5f);

            if (progressiveSpeed && _targetSpeed < maxSpeed)
            {
                _targetSpeed = Mathf.Min(
                    maxSpeed,
                    _targetSpeed + speedIncreasePerSecond * Time.fixedDeltaTime
                );
            }

            Vector3 vel = _rb.linearVelocity;
            Vector3 planar = GetPlanarVector(vel);

            if (planar.sqrMagnitude < minValidVelocity * minValidVelocity)
            {
                planar = RecoverDirection();
            }
            else
            {
                planar.Normalize();
                _lastValidDirection = planar;
            }

            _rb.linearVelocity = planar * (_targetSpeed * _currentSpeedScale);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!_hasLaunched)
                return;

            if (collision.contactCount > 0)
            {
                Vector3 n = collision.GetContact(0).normal;
                Vector3 planarN = GetPlanarVector(n);

                if (planarN.sqrMagnitude > 0.0001f)
                {
                    planarN.Normalize();

                    Vector3 reflected = Vector3.Reflect(
                        _lastValidDirection,
                        planarN
                    );

                    Vector3 planarReflected = GetPlanarVector(reflected);

                    if (planarReflected.sqrMagnitude > 0.0001f)
                    {
                        _lastValidDirection = planarReflected.normalized;

                        if (_rb != null)
                        {
                            _rb.linearVelocity =
                                _lastValidDirection * (_targetSpeed * _currentSpeedScale);
                        }
                    }
                }
            }
        }

        private void OnCollisionStay(Collision collision)
        {
            if (!_hasLaunched)
                return;

            Vector3 vel = _rb.linearVelocity;
            Vector3 planar = GetPlanarVector(vel);

            if (planar.sqrMagnitude < minValidVelocity * minValidVelocity &&
                collision.contactCount > 0)
            {
                Vector3 n = collision.GetContact(0).normal;
                Vector3 planarN = GetPlanarVector(n);

                if (planarN.sqrMagnitude > 0.0001f)
                {
                    planarN.Normalize();

                    Vector3 nudged =
                        (_lastValidDirection + planarN * stuckNudgeStrength).normalized;

                    if (nudged.sqrMagnitude < 0.0001f)
                        nudged = planarN;

                    _lastValidDirection = nudged;
                    _rb.linearVelocity = nudged * (_targetSpeed * _currentSpeedScale);
                }
            }
        }

        private Vector3 RecoverDirection()
        {
            if (_lastValidDirection.sqrMagnitude > 0.0001f)
                return _lastValidDirection.normalized;

            float angle = Random.Range(0f, Mathf.PI * 2f);

            _lastValidDirection = CreatePlanarDirection(
                Mathf.Cos(angle),
                Mathf.Sin(angle)
            );

            return _lastValidDirection;
        }
    }
}
