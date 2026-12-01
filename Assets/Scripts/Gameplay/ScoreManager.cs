using System;
using System.Collections;
using UnityEngine;

namespace ArenaGameplay
{
    /// <summary>
    /// Tracks score, combo, and perfect-timing bonus.
    /// Communicates results via C# events consumed by the HUD and popup systems.
    /// </summary>
    public class ScoreManager : MonoBehaviour
    {
        [Header("Base Points")]
        [SerializeField] private int basePoints = 100;
        [SerializeField] private int perfectBonus = 50;
        [SerializeField] private float rotationSpeed = 10f;
        private int prevScore = 0;
        private int prevRotScore = 0;
        private int turnDir = 1;
        private float _rotationBlend = 1f;

        [Header("Perfect Timing")]
        [SerializeField] public float perfectWindowSeconds = 0.5f;

        [Header("Combo Multiplier Thresholds")]
        [SerializeField] private int[] comboThresholds = { 1, 5, 10, 15, 20 };
        [SerializeField] private int[] multipliers     = { 1, 2,  3,  4,  5 };

        // ── Public state ──────────────────────────────────────────────────────
        public int   Score        { get; private set; }
        public int   ComboCount   { get; private set; }
        public int   Multiplier   { get; private set; } = 1;
        public int   BestCombo    { get; private set; }
        public int   BestScore    { get; private set; }
        public GameObject ball;
        [SerializeField] private Vector3 spawnPoint;
        private bool ball2 = false;
        [SerializeField] private GameObject Platform;

        private const string BestScoreKey = "ArenaBestScore";

        // ── Events ────────────────────────────────────────────────────────────
        public event Action<int, int, bool> OnScoreAdded;    // (points, totalScore, wasPerfect)
        public event Action<int, int>       OnComboChanged;  // (comboCount, multiplier)
        public event Action                 OnComboReset;
        public event Action<int, int>       OnComboMilestone; // (comboCount, multiplier)

        public static ScoreManager Instance { get; private set; }
        public GameObject targetObject; 

        void Start()
        {
            StartCoroutine(ActivateAfterDelay(3f));
        }
        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BestScore = PlayerPrefs.GetInt(BestScoreKey, 0);
        }

        /// <summary>Call when the ball correctly hits the player's pillar.</summary>
        public void RegisterCorrectHit(bool wasPerfect)
        {
            ComboCount++;
            BestCombo = Mathf.Max(BestCombo, ComboCount);
            Multiplier = GetMultiplier(ComboCount);

            int powerUpMult = PowerUpManager.Instance != null ? PowerUpManager.Instance.ScoreMultiplier : 1;
            int points = (basePoints + (wasPerfect ? perfectBonus : 0)) * Multiplier * powerUpMult;
            Score += points;
            if (Score > BestScore)
            {
                BestScore = Score;
                PlayerPrefs.SetInt(BestScoreKey, BestScore);
            }

            OnScoreAdded?.Invoke(points, Score, wasPerfect);
            OnComboChanged?.Invoke(ComboCount, Multiplier);

            // Fire milestone event when crossing a threshold boundary
            int prevMultiplier = GetMultiplier(ComboCount - 1);
            if (Multiplier > prevMultiplier || IsExactMilestone(ComboCount))
                OnComboMilestone?.Invoke(ComboCount, Multiplier);
        }

        /// <summary>Call when the ball incorrectly hits a non-occupied pillar.</summary>
        public void RegisterIncorrectHit()
        {
            if (ComboCount == 0) return; // already reset
            ComboCount = 0;
            Multiplier = 1;
            OnComboReset?.Invoke();
            OnComboChanged?.Invoke(0, 1);
        }

        public void ResetAll()
        {
            Score = 0; ComboCount = 0; Multiplier = 1;
            OnComboChanged?.Invoke(0, 1);
        }

        private int GetMultiplier(int combo)
        {
            int m = 1;
            for (int i = comboThresholds.Length - 1; i >= 0; i--)
                if (combo >= comboThresholds[i]) { m = multipliers[i]; break; }
            return m;
        }

        private bool IsExactMilestone(int combo)
        {
            foreach (var t in comboThresholds)
                if (combo == t) return true;
            return false;
        }
    
        void Update()
        {
            if (Score >= prevRotScore + 10000 && !ball2)
            {
                ball2 = true;
                prevRotScore+=10000;
                Instantiate(ball, spawnPoint, Quaternion.identity);
                PowerUpHUDController.Instance?.ShowLevelUpMessage();
                CameraShakeController.Instance?.AddShake(0.28f, 0.15f);
            }

            if (Score >= prevScore + 1000)
            {
                prevScore = Score;
                turnDir *= -1;
                PowerUpHUDController.Instance?.ShowGameplayMessage("PLATFORM ROTATION CHANGED!");
                CameraShakeController.Instance?.AddShake(0.22f, 0.12f);
            }

            bool rotationStopped = PowerUpManager.Instance != null && PowerUpManager.Instance.IsRotationStopped;
            float targetBlend = rotationStopped ? 0f : 1f;
            _rotationBlend = Mathf.MoveTowards(_rotationBlend, targetBlend, Time.deltaTime * (rotationStopped ? 12f : 2.5f));

            if (prevScore >= 1000 && _rotationBlend > 0.001f)
            {
                Platform.transform.Rotate(0f, -1 * turnDir * (rotationSpeed + (prevScore / 100)) * _rotationBlend * Time.deltaTime, 0f);
            }
        }

        IEnumerator ActivateAfterDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            
            if (targetObject != null)
            {
                targetObject.SetActive(false);
            }
        }

    }
}
