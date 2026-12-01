using System;
using UnityEngine;
using UnityEngine.Events;

namespace ArenaGameplay
{
    /// <summary>
    /// Tracks player lives, handles incorrect-hit life reduction, game-over trigger.
    /// </summary>
    public class LifeManager : MonoBehaviour
    {
        [Header("Lives")]
        [SerializeField] private int startingLives = 3;

        [Header("Events")]
        [SerializeField] private UnityEvent<int> onLifeLost;      // remaining lives
        [SerializeField] private UnityEvent       onGameOver;

        public int LivesRemaining { get; private set; }
        public int MaxLives       { get; private set; }
        public bool IsGameOver    { get; private set; }

        public event Action<int> LifeLost;     // remaining lives
        public event Action<int> LivesChanged; // remaining lives (loss or extra life)
        public event Action      GameOver;

        public static LifeManager Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            MaxLives = startingLives;
            LivesRemaining = startingLives;
        }

        /// <summary>Call when incorrect pillar hit confirmed (no shield).</summary>
        public void LoseLife()
        {
            if (IsGameOver) return;
            LivesRemaining = Mathf.Max(0, LivesRemaining - 1);
            LifeLost?.Invoke(LivesRemaining);
            LivesChanged?.Invoke(LivesRemaining);
            onLifeLost?.Invoke(LivesRemaining);

            if (LivesRemaining <= 0) TriggerGameOver();
        }

        public void RestoreLife(int amount = 1)
        {
            LivesRemaining = Mathf.Min(MaxLives, LivesRemaining + amount);
            LifeLost?.Invoke(LivesRemaining); // reuse event to refresh UI
            LivesChanged?.Invoke(LivesRemaining);
        }

        /// <summary>Adds an additional life (can exceed initial startingLives).</summary>
        public void AddExtraLife(int amount = 1)
        {
            if (IsGameOver || amount <= 0) return;
            LivesRemaining += amount;
            if (LivesRemaining > MaxLives)
                MaxLives = LivesRemaining;
            LivesChanged?.Invoke(LivesRemaining);
        }

        private void TriggerGameOver()
        {
            IsGameOver = true;
            GameOver?.Invoke();
            onGameOver?.Invoke();

            // Disable ball movement safely
            foreach (var bc in FindObjectsByType<BallController>(FindObjectsSortMode.None))
            {
                var rb = bc.GetComponent<Rigidbody>();
                if (rb != null) rb.linearVelocity = Vector3.zero;
                bc.enabled = false;
            }

            // Disable player input
            var ppc = FindAnyObjectByType<PlayerPillarController>();
            if (ppc != null) ppc.enabled = false;
        }

        public void Restart()
        {
            IsGameOver = false;
            LivesRemaining = MaxLives;
            LifeLost?.Invoke(LivesRemaining);

            foreach (var bc in FindObjectsByType<BallController>(FindObjectsSortMode.None))
            {
                bc.enabled = true;
                bc.ResetToSpawn();
                bc.Launch();
            }

            var ppc = FindAnyObjectByType<PlayerPillarController>();
            if (ppc != null) ppc.enabled = true;
        }
    }
}
