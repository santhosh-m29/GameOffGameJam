using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace ArenaGameplay
{
    /// <summary>
    /// Evaluates every ball collision.
    ///
    ///  - Arena wall  → small camera shake, no scoring.
    ///  - Correct pillar → heavy shake, score+combo, perfect-timing check.
    ///  - Incorrect pillar → heavy shake, life lost, combo reset.
    ///
    /// Wall detection uses tag "ArenaWall" OR the ArenaWalls layer.
    /// Pillar detection matches the PlayerPillarController.Pillars array.
    ///
    /// All events are deduped per-collider per collisionCooldown seconds.
    /// </summary>
    [RequireComponent(typeof(BallController))]
    public class BallPillarCollisionHandler : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerPillarController playerPillarController;

        [Header("Deduplication")]
        [SerializeField, Min(0.01f)] private float collisionCooldown = 0.12f;

        [Header("Impact VFX (ParticleSystem)")]
        [SerializeField] private ParticleSystem wallImpactParticlesPrefab;
        [SerializeField] private ParticleSystem pillarImpactParticlesPrefab;
        [SerializeField] private ParticleSystem wrongPillarImpactParticlesPrefab;

        [Header("Events (optional)")]
        [SerializeField] private UnityEvent<GameObject> onCorrectPillarCollision;
        [SerializeField] private UnityEvent<GameObject> onIncorrectPillarCollision;
        [SerializeField] private UnityEvent             onWallCollision;

        public event Action<BallPillarCollisionHandler, GameObject> CorrectPillarHit;
        public event Action<BallPillarCollisionHandler, GameObject> IncorrectPillarHit;
        public event Action<BallPillarCollisionHandler>             WallHit;

        public int CorrectHitCount   { get; private set; }
        public int IncorrectHitCount { get; private set; }

        // Dedup: track last-hit time per collider instance
        private readonly Dictionary<GameObject, float> _lastHitTime = new();

        // Perfect-timing: timestamp of last pillar switch
        private float _lastSwitchTime = float.NegativeInfinity;

        private void Awake()
        {
            if (playerPillarController == null)
                playerPillarController = FindAnyObjectByType<PlayerPillarController>();
        }

        private void OnEnable()
        {
            // Listen for pillar switches to track perfect-timing window
            var ppc = playerPillarController != null ? playerPillarController
                    : FindAnyObjectByType<PlayerPillarController>();
            if (ppc != null)
                ppc.PillarSwitched += OnPillarSwitched;
        }

        private void OnDisable()
        {
            var ppc = playerPillarController != null ? playerPillarController
                    : FindAnyObjectByType<PlayerPillarController>();
            if (ppc != null)
                ppc.PillarSwitched -= OnPillarSwitched;
        }

        private void OnPillarSwitched(int _, GameObject __)
        {
            _lastSwitchTime = Time.time;
        }

        public void SetPlayerController(PlayerPillarController controller)
        {
            playerPillarController = controller;
        }

        // ── Collision entry point ─────────────────────────────────────────────

        private void OnCollisionEnter(Collision collision)
        {
            if (playerPillarController == null)
            {
                playerPillarController = FindAnyObjectByType<PlayerPillarController>();
                if (playerPillarController == null) return;
            }

            var hitGo = collision.collider.gameObject;

            // Dedup check
            float now = Time.time;
            if (_lastHitTime.TryGetValue(hitGo, out float last) && (now - last) < collisionCooldown)
                return;
            _lastHitTime[hitGo] = now;

            Vector3 hitPos = transform.position;
            Vector3 hitNormal = Vector3.up;
            if (collision.contactCount > 0)
            {
                var contact = collision.GetContact(0);
                hitPos = contact.point;
                hitNormal = contact.normal;
            }

            // Classify collision
            GameObject hitPillar = ResolvePillar(collision.collider);
            if (hitPillar != null)
            {
                HandlePillarCollision(hitPillar, hitPos, hitNormal);
            }
            else if (IsWall(collision.collider) || playerPillarController == null)
            {
                // In scenes without pillars (or hitting arena walls/UI obstacles), treat as obstacle/wall hit with VFX & screen shake
                HandleWallCollision(hitPos, hitNormal);
            }
            // Other (floor etc.): ignore
        }

        // ── Handlers ─────────────────────────────────────────────────────────

        private void HandleWallCollision(Vector3 hitPos, Vector3 hitNormal)
        {
            CameraShakeController.Instance?.ShakeWall();
            SpawnImpactVfx(wallImpactParticlesPrefab, hitPos, hitNormal);
            WallHit?.Invoke(this);
            onWallCollision?.Invoke();
        }

        private void HandlePillarCollision(GameObject pillar, Vector3 hitPos, Vector3 hitNormal)
        {
            CameraShakeController.Instance?.ShakePillar();

            bool isCorrect = pillar == playerPillarController.CurrentPillar;
            if (isCorrect)
            {
                SpawnImpactVfx(pillarImpactParticlesPrefab, hitPos, hitNormal);
                CorrectHitCount++;
                bool perfect = IsPerfectTiming();
                ScoreManager.Instance?.RegisterCorrectHit(perfect);
                PowerUpManager.Instance?.AddCoins(PowerUpManager.CoinsPerCorrectHit);
                CorrectPillarHit?.Invoke(this, pillar);
                onCorrectPillarCollision?.Invoke(pillar);
            }
            else
            {
                if (PowerUpManager.Instance != null && PowerUpManager.Instance.TryConsumeShield())
                {
                    SpawnImpactVfx(pillarImpactParticlesPrefab, hitPos, hitNormal);
                    return;
                }

                var wrongPrefab = wrongPillarImpactParticlesPrefab != null ? wrongPillarImpactParticlesPrefab : pillarImpactParticlesPrefab;
                SpawnImpactVfx(wrongPrefab, hitPos, hitNormal);
                IncorrectHitCount++;
                ScoreManager.Instance?.RegisterIncorrectHit();
                LifeManager.Instance?.LoseLife();
                IncorrectPillarHit?.Invoke(this, pillar);
                onIncorrectPillarCollision?.Invoke(pillar);
            }
        }

        private static void SpawnImpactVfx(ParticleSystem prefab, Vector3 pos, Vector3 normal)
        {
            if (prefab == null) return;
            Quaternion rot = normal.sqrMagnitude > 0.001f ? Quaternion.LookRotation(normal) : Quaternion.identity;
            var ps = Instantiate(prefab, pos, rot);
            ps.Play();
            var main = ps.main;
            float life = main.duration + main.startLifetime.constantMax + 0.25f;
            Destroy(ps.gameObject, life);
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private bool IsPerfectTiming()
        {
            if (_lastSwitchTime == float.NegativeInfinity) return false;
            float window = ScoreManager.Instance?.perfectWindowSeconds ?? 0.5f;
            float elapsed = Time.time - _lastSwitchTime;
            return elapsed >= 0f && elapsed <= window;
        }

        private GameObject ResolvePillar(Collider col)
        {
            if (col == null || playerPillarController?.Pillars == null) return null;
            Transform hitT = col.transform;
            foreach (var p in playerPillarController.Pillars)
            {
                if (p == null) continue;
                if (hitT == p.transform || hitT.IsChildOf(p.transform)) return p;
            }
            return null;
        }

        private static bool IsWall(Collider col)
        {
            if (col == null) return false;
            Transform t = col.transform;
            while (t != null)
            {
                if (t.name.Contains("ArenaWall") || t.name.Contains("Wall")) return true;
                t = t.parent;
            }
            return false;
        }
    }
}
