using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArenaGameplay
{
    /// <summary>
    /// All purchasable power-ups in HUD display order.
    /// </summary>
    public enum PowerUpType
    {
        Shield = 0,
        ExtraLife = 1,
        DoubleScore = 2,
        StopRotation = 3,
        SlowBall = 4
    }

    [Serializable]
    public struct PowerUpDefinition
    {
        public PowerUpType type;
        public string displayName;
        public string activationMessage;
        public int cost;
        public float duration;

        public bool IsTimed => duration > 0f;
    }

    /// <summary>
    /// Centralized manager for the coin economy, power-up purchases,
    /// independent duration tracking, and gameplay effect states.
    /// </summary>
    public class PowerUpManager : MonoBehaviour
    {
        public const int CoinsPerSecond = 10;

        [Header("Slow Ball Settings")]
        [SerializeField, Range(0.15f, 0.9f)] private float slowBallSpeedScale = 0.5f;

        [Header("Power-Up Audio")]
        [SerializeField] private AudioSource activationAudio;
        [SerializeField] private AudioSource timerExpiredAudio;

        private static readonly PowerUpDefinition[] Definitions =
        {
            new PowerUpDefinition
            {
                type = PowerUpType.Shield,
                displayName = "SHIELD",
                activationMessage = "SHIELD ACTIVE!",
                cost = 500,
                duration = 20f
            },
            new PowerUpDefinition
            {
                type = PowerUpType.ExtraLife,
                displayName = "EXTRA LIFE",
                activationMessage = "EXTRA LIFE ADDED!",
                cost = 1000,
                duration = 0f
            },
            new PowerUpDefinition
            {
                type = PowerUpType.DoubleScore,
                displayName = "DOUBLE SCORE",
                activationMessage = "DOUBLE SCORE ACTIVE!",
                cost = 500,
                duration = 20f
            },
            new PowerUpDefinition
            {
                type = PowerUpType.StopRotation,
                displayName = "STOP ROTATION",
                activationMessage = "ROTATION STOPPED!",
                cost = 100,
                duration = 20f
            },
            new PowerUpDefinition
            {
                type = PowerUpType.SlowBall,
                displayName = "SLOW BALL",
                activationMessage = "SLOW BALL ACTIVE!",
                cost = 200,
                duration = 20f
            }
        };

        private readonly Dictionary<PowerUpType, float> _activeTimers = new();
        private readonly List<PowerUpType> _activeKeysBuffer = new(5);
        private readonly List<PowerUpType> _expiredBuffer = new(5);
        private float _survivalCoinRemainder;

        public static PowerUpManager Instance { get; private set; }

        public int Coins { get; private set; }

        public bool IsShieldActive => IsActive(PowerUpType.Shield);
        public bool IsDoubleScoreActive => IsActive(PowerUpType.DoubleScore);
        public bool IsRotationStopped => IsActive(PowerUpType.StopRotation);
        public bool IsSlowBallActive => IsActive(PowerUpType.SlowBall);
        public float CurrentBallSpeedScale => IsSlowBallActive ? slowBallSpeedScale : 1f;
        public int ScoreMultiplier => IsDoubleScoreActive ? 2 : 1;

        public event Action<int, int> OnCoinsChanged;             // (newBalance, delta)
        public event Action<PowerUpType, string> OnPowerUpActivated;
        public event Action<PowerUpType> OnPowerUpExpired;
        public event Action<PowerUpType> OnPowerUpTimerExpired;
        public event Action OnShieldAbsorbed;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Update()
        {
            AwardSurvivalCoins();

            if (_activeTimers.Count == 0)
                return;

            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            _activeKeysBuffer.Clear();
            _expiredBuffer.Clear();
            foreach (var kvp in _activeTimers)
            {
                _activeKeysBuffer.Add(kvp.Key);
                if (kvp.Value - dt <= 0f)
                    _expiredBuffer.Add(kvp.Key);
            }

            // Decrement remaining timers
            for (int i = 0; i < _activeKeysBuffer.Count; i++)
            {
                PowerUpType key = _activeKeysBuffer[i];
                _activeTimers[key] -= dt;
            }

            foreach (var expired in _expiredBuffer)
            {
                _activeTimers.Remove(expired);
                HandlePowerUpExpired(expired);
                timerExpiredAudio?.Play();
                OnPowerUpTimerExpired?.Invoke(expired);
            }
        }

        private void AwardSurvivalCoins()
        {
            if (LifeManager.Instance != null && LifeManager.Instance.IsGameOver)
                return;

            _survivalCoinRemainder += Time.deltaTime * CoinsPerSecond;
            int earnedCoins = Mathf.FloorToInt(_survivalCoinRemainder);
            if (earnedCoins <= 0)
                return;

            _survivalCoinRemainder -= earnedCoins;
            AddCoins(earnedCoins);
        }

        public PowerUpDefinition GetDefinition(PowerUpType type)
        {
            return Definitions[(int)type];
        }

        public int GetCost(PowerUpType type) => Definitions[(int)type].cost;
        public float GetDuration(PowerUpType type) => Definitions[(int)type].duration;

        public bool IsActive(PowerUpType type)
        {
            return _activeTimers.TryGetValue(type, out float remaining) && remaining > 0f;
        }

        public float GetRemainingTime(PowerUpType type)
        {
            return _activeTimers.TryGetValue(type, out float remaining) ? Mathf.Max(0f, remaining) : 0f;
        }

        public float GetNormalizedRemaining(PowerUpType type)
        {
            float duration = GetDuration(type);
            if (duration <= 0f) return 0f;
            return Mathf.Clamp01(GetRemainingTime(type) / duration);
        }

        public bool CanPurchase(PowerUpType type)
        {
            if (LifeManager.Instance != null && LifeManager.Instance.IsGameOver)
                return false;

            var def = GetDefinition(type);
            if (Coins < def.cost)
                return false;

            // Prevent stacking/corrupting active timed power-ups
            if (def.IsTimed && IsActive(type))
                return false;

            if (type == PowerUpType.ExtraLife && LifeManager.Instance == null)
                return false;

            return true;
        }

        public void AddCoins(int amount)
        {
            if (amount <= 0) return;
            Coins += amount;
            OnCoinsChanged?.Invoke(Coins, amount);
        }

        public bool TryPurchase(PowerUpType type)
        {
            if (!CanPurchase(type))
                return false;

            var def = GetDefinition(type);

            if (type == PowerUpType.ExtraLife)
            {
                if (LifeManager.Instance == null)
                    return false;

                Coins -= def.cost;
                LifeManager.Instance.AddExtraLife(1);
                OnCoinsChanged?.Invoke(Coins, -def.cost);
                OnPowerUpActivated?.Invoke(type, def.activationMessage);
                activationAudio?.Play();
                return true;
            }

            Coins -= def.cost;
            _activeTimers[type] = def.duration;
            ApplyTimedActivation(type);
            OnCoinsChanged?.Invoke(Coins, -def.cost);
            OnPowerUpActivated?.Invoke(type, def.activationMessage);
            activationAudio?.Play();
            return true;
        }

        /// <summary>
        /// Consumes the active Shield when an incorrect pillar collision occurs.
        /// Returns true if the mistake was absorbed.
        /// </summary>
        public bool TryConsumeShield()
        {
            if (!IsShieldActive)
                return false;

            _activeTimers.Remove(PowerUpType.Shield);
            OnShieldAbsorbed?.Invoke();
            OnPowerUpExpired?.Invoke(PowerUpType.Shield);
            return true;
        }

        public void ResetAll()
        {
            _expiredBuffer.Clear();
            foreach (var key in _activeTimers.Keys)
                _expiredBuffer.Add(key);

            _activeTimers.Clear();
            foreach (var expired in _expiredBuffer)
                HandlePowerUpExpired(expired);

            Coins = 0;
            _survivalCoinRemainder = 0f;
            OnCoinsChanged?.Invoke(0, 0);
        }

        private void ApplyTimedActivation(PowerUpType type)
        {
            if (type == PowerUpType.SlowBall)
                UpdateAllBallsSpeedScale(slowBallSpeedScale);
        }

        private void HandlePowerUpExpired(PowerUpType type)
        {
            if (type == PowerUpType.SlowBall)
                UpdateAllBallsSpeedScale(1f);

            OnPowerUpExpired?.Invoke(type);
        }

        private static void UpdateAllBallsSpeedScale(float targetScale)
        {
            foreach (var ball in FindObjectsByType<BallController>(FindObjectsSortMode.None))
            {
                if (ball != null)
                    ball.SetTargetSpeedScale(targetScale);
            }
        }
    }
}
