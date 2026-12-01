using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ArenaGameplay
{
    /// <summary>
    /// Futuristic floating arcade HUD: animated score roll, conditional 3+ hit combo display,
    /// glowing hearts, pooled popups, milestone banners, and floating Game Over overlay.
    /// </summary>
    public class GameplayHUD : MonoBehaviour
    {
        [Header("Score (Top-Left)")]
        [SerializeField] private TextMeshProUGUI scoreTitleLabel;
        [SerializeField] private TextMeshProUGUI scoreLabel;

        [Header("Active Combo (Top-Center, hidden below 3 hits)")]
        [SerializeField] private CanvasGroup activeComboGroup;
        [SerializeField] private TextMeshProUGUI comboLabel;
        [SerializeField] private TextMeshProUGUI multLabel;

        [Header("Hearts (Top-Right)")]
        [SerializeField] private HeartUIController[] hearts;

        [Header("Combo Milestone Notification")]
        [SerializeField] private ComboNotification comboNotification;

        [Header("Score Popups")]
        [SerializeField] private FloatingScorePopupPool popupPool;

        [Header("Game Over Overlay")]
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private TextMeshProUGUI finalScoreLabel;
        [SerializeField] private TextMeshProUGUI bestComboLabel;
        [SerializeField] private TextMeshProUGUI bestScoreLabel;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button mainMenuButton;

        private float _displayedScore;
        private int _targetScore;
        private float _scorePopScale = 1f;
        private Color _scoreTargetColor = Color.white;
        private int _lastMult = 1;
        private int _lastCombo = 0;
        private Coroutine _comboFadeRoutine;
        private readonly List<HeartUIController> _heartControllers = new();

        private static readonly Color CyanFlash = new Color(0.25f, 0.96f, 1f, 1f);
        private static readonly Color BreakRed = new Color(1f, 0.30f, 0.18f, 1f);

        private void Start()
        {
            var score = ScoreManager.Instance;
            if (score != null)
            {
                score.OnScoreAdded += HandleScoreAdded;
                score.OnComboChanged += HandleComboChanged;
                score.OnComboReset += HandleComboReset;
                score.OnComboMilestone += HandleComboMilestone;
                _targetScore = score.Score;
                _displayedScore = score.Score;
                if (scoreLabel != null) scoreLabel.text = _targetScore.ToString("N0");
            }

            if (activeComboGroup != null)
            {
                activeComboGroup.alpha = 0f;
                activeComboGroup.gameObject.SetActive(false);
            }

            _heartControllers.Clear();
            if (hearts != null)
            {
                for (int i = 0; i < hearts.Length; i++)
                {
                    if (hearts[i] != null) _heartControllers.Add(hearts[i]);
                }
            }

            var life = LifeManager.Instance;
            if (life != null)
            {
                life.LifeLost += HandleLifeLost;
                life.LivesChanged += HandleLivesChanged;
                life.GameOver += HandleGameOver;
                RefreshHearts(life.LivesRemaining);
            }

            if (gameOverPanel != null) gameOverPanel.SetActive(false);
            if (retryButton != null) retryButton.onClick.AddListener(OnRetry);
            if (mainMenuButton != null) mainMenuButton.onClick.AddListener(OnMainMenu);
        }

        private void OnDestroy()
        {
            if (ScoreManager.Instance != null)
            {
                ScoreManager.Instance.OnScoreAdded -= HandleScoreAdded;
                ScoreManager.Instance.OnComboChanged -= HandleComboChanged;
                ScoreManager.Instance.OnComboReset -= HandleComboReset;
                ScoreManager.Instance.OnComboMilestone -= HandleComboMilestone;
            }
            if (LifeManager.Instance != null)
            {
                LifeManager.Instance.LifeLost -= HandleLifeLost;
                LifeManager.Instance.LivesChanged -= HandleLivesChanged;
                LifeManager.Instance.GameOver -= HandleGameOver;
            }
        }

        private void Update()
        {
            // Smooth score count-up & settle
            if (scoreLabel != null)
            {
                if (!Mathf.Approximately(_displayedScore, _targetScore))
                {
                    float speed = Mathf.Max(250f, Mathf.Abs(_targetScore - _displayedScore) * 8f);
                    _displayedScore = Mathf.MoveTowards(_displayedScore, _targetScore, speed * Time.unscaledDeltaTime);
                    scoreLabel.text = Mathf.RoundToInt(_displayedScore).ToString("N0");
                }

                _scorePopScale = Mathf.Lerp(_scorePopScale, 1f, Time.unscaledDeltaTime * 10f);
                scoreLabel.transform.localScale = new Vector3(_scorePopScale, _scorePopScale, 1f);
                scoreLabel.color = Color.Lerp(scoreLabel.color, Color.white, Time.unscaledDeltaTime * 6f);
            }

            // Subtle continuous pulse on SCORE title
            if (scoreTitleLabel != null)
            {
                float glow = 0.78f + Mathf.Sin(Time.unscaledTime * 2.4f) * 0.18f;
                scoreTitleLabel.color = new Color(0.25f, 0.92f, 1f, glow);
            }

            // Subtle pulse on active combo
            if (activeComboGroup != null && activeComboGroup.gameObject.activeSelf && _lastCombo >= 3)
            {
                float s = Mathf.Lerp(activeComboGroup.transform.localScale.x, 1f + Mathf.Sin(Time.unscaledTime * 4f) * 0.02f, Time.unscaledDeltaTime * 10f);
                activeComboGroup.transform.localScale = new Vector3(s, s, 1f);
            }
        }

        private void HandleScoreAdded(int points, int total, bool perfect)
        {
            _targetScore = total;
            _scorePopScale = perfect ? 1.24f : 1.15f;
            if (scoreLabel != null) scoreLabel.color = CyanFlash;
            if (popupPool != null) popupPool.Spawn(points, perfect);
        }

        private void HandleComboChanged(int combo, int mult)
        {
            _lastCombo = combo;
            if (activeComboGroup == null) return;

            if (combo < 3)
            {
                // Keep hidden for 0, 1, 2 hits
                if (_comboFadeRoutine == null && activeComboGroup.gameObject.activeSelf && combo > 0)
                    activeComboGroup.gameObject.SetActive(false);
                _lastMult = mult;
                return;
            }

            if (_comboFadeRoutine != null) { StopCoroutine(_comboFadeRoutine); _comboFadeRoutine = null; }

            bool justAppeared = !activeComboGroup.gameObject.activeSelf;
            activeComboGroup.gameObject.SetActive(true);
            activeComboGroup.alpha = 1f;

            if (comboLabel != null)
                comboLabel.text = $"<color=#FF9918>{combo}</color> HIT COMBO!";

            if (multLabel != null)
                multLabel.text = $"x{mult}";

            activeComboGroup.transform.localScale = Vector3.one * (justAppeared ? 1.25f : 1.12f);

            if (mult > _lastMult && multLabel != null)
                StartCoroutine(PulseRect(multLabel.transform, 1.35f, 0.25f));
            _lastMult = mult;
        }

        private void HandleComboReset()
        {
            if (activeComboGroup == null) return;
            if (_lastCombo >= 3 && activeComboGroup.gameObject.activeSelf)
            {
                if (_comboFadeRoutine != null) StopCoroutine(_comboFadeRoutine);
                _comboFadeRoutine = StartCoroutine(ShowBreakAndFade());
            }
            else
            {
                activeComboGroup.alpha = 0f;
                activeComboGroup.gameObject.SetActive(false);
            }
            _lastCombo = 0;
            _lastMult = 1;
        }

        private IEnumerator ShowBreakAndFade()
        {
            if (comboLabel != null) comboLabel.text = "<color=#FF4D26>COMBO LOST!</color>";
            if (multLabel != null) multLabel.text = "";
            yield return new WaitForSecondsRealtime(0.45f);

            float t = 0f;
            const float dur = 0.28f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                activeComboGroup.alpha = 1f - (t / dur);
                yield return null;
            }
            activeComboGroup.alpha = 0f;
            activeComboGroup.gameObject.SetActive(false);
            _comboFadeRoutine = null;
        }

        private void HandleComboMilestone(int combo, int mult)
        {
            if (comboNotification != null) comboNotification.Show(combo, mult);
        }

        private void HandleLifeLost(int remaining)
        {
            for (int i = 0; i < _heartControllers.Count; i++)
            {
                if (_heartControllers[i] == null) continue;
                bool shouldBeFull = i < remaining;
                bool wasFull = i < remaining + 1;
                if (!shouldBeFull && wasFull)
                    _heartControllers[i].SetFull(false);
                else
                    _heartControllers[i].SetFull(shouldBeFull, instant: true);
            }
        }

        private void HandleLivesChanged(int remaining)
        {
            EnsureHeartCount(remaining);
            for (int i = 0; i < _heartControllers.Count; i++)
            {
                if (_heartControllers[i] == null) continue;
                bool shouldBeFull = i < remaining;
                if (shouldBeFull)
                    _heartControllers[i].SetFull(true, instant: false);
            }
        }

        private void HandleGameOver()
        {
            if (gameOverPanel == null) return;
            gameOverPanel.SetActive(true);
            var sm = ScoreManager.Instance;
            if (finalScoreLabel != null) finalScoreLabel.text = (sm?.Score ?? 0).ToString("N0");
            if (bestComboLabel != null) bestComboLabel.text = (sm?.BestCombo ?? 0).ToString();
            if (bestScoreLabel != null) bestScoreLabel.text = (sm?.BestScore ?? 0).ToString("N0");
        }

        private void RefreshHearts(int remaining)
        {
            EnsureHeartCount(remaining);
            for (int i = 0; i < _heartControllers.Count; i++)
                if (_heartControllers[i] != null) _heartControllers[i].SetFull(i < remaining, instant: true);
        }

        private void EnsureHeartCount(int requiredCount)
        {
            if (_heartControllers.Count == 0 || requiredCount <= _heartControllers.Count)
                return;

            HeartUIController template = _heartControllers[0];
            if (template == null) return;

            var templateRt = template.GetComponent<RectTransform>();
            float baseX = templateRt != null ? templateRt.anchoredPosition.x : -186f;
            float baseY = templateRt != null ? templateRt.anchoredPosition.y : 0f;
            float step = 76f;

            while (_heartControllers.Count < requiredCount)
            {
                int extraIndex = _heartControllers.Count - 2; // 1 for 4th heart, 2 for 5th, etc.
                var clone = Instantiate(template, template.transform.parent);
                clone.name = $"Heart_{_heartControllers.Count + 1}";
                var rt = clone.GetComponent<RectTransform>();
                if (rt != null)
                    rt.anchoredPosition = new Vector2(baseX - step * extraIndex, baseY);
                _heartControllers.Add(clone);
            }
        }

        private static IEnumerator PulseRect(Transform t, float peak, float dur)
        {
            float elapsed = 0f;
            while (elapsed < dur && t != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = elapsed / dur;
                float s = u < 0.35f ? Mathf.Lerp(1f, peak, u / 0.35f) : Mathf.Lerp(peak, 1f, (u - 0.35f) / 0.65f);
                t.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            if (t != null) t.localScale = Vector3.one;
        }

        private void OnRetry()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void OnMainMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(0);
        }
    }
}
