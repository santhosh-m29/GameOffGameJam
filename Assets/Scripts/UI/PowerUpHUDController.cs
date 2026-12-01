using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArenaGameplay
{
    /// <summary>
    /// Minimal Coin counter (below Score), right-edge Power-Up icon stack,
    /// and bottom-center active Power-Up notification with progress bar & remaining seconds.
    /// </summary>
    public class PowerUpHUDController : MonoBehaviour
    {
        public static PowerUpHUDController Instance { get; private set; }
        [Header("Power-Up Icons (Existing Sprites)")]
        [SerializeField] private Sprite shieldIcon;
        [SerializeField] private Sprite extraLifeIcon;
        [SerializeField] private Sprite doubleScoreIcon;
        [SerializeField] private Sprite stopRotationIcon;
        [SerializeField] private Sprite slowBallIcon;

        [Header("Typography & Shader")]
        [SerializeField] private TMP_FontAsset arcadeFont;
        [SerializeField] private Shader grayscaleIconShader;

        [Header("Layout References")]
        [SerializeField] private RectTransform scoreHudRoot;

        private readonly List<PowerUpSlotUI> _slots = new(5);
        private Sprite _coinSprite;
        private Texture2D _coinTexture;
        private Sprite _whiteSprite;
        private Texture2D _whiteTexture;

        // Coin UI (below Score)
        private RectTransform _coinIconRt;
        private TextMeshProUGUI _coinLabel;
        private float _displayedCoins;
        private int _targetCoins;
        private float _coinPopScale = 1f;

        // Bottom-center active power-up notification
        private GameObject _notifRoot;
        private CanvasGroup _notifGroup;
        private Image _notifIcon;
        private TextMeshProUGUI _notifTitle;
        private GameObject _notifBarRoot;
        private Image _notifBarFill;
        private TextMeshProUGUI _notifSeconds;

        private PowerUpType? _trackedTimedType;
        private float _briefMessageTimer;
        private float _notifPopScale = 1f;
        private RectTransform _notifRt;
        private bool _showingLevelUp;

        private static readonly Color GoldColor = new Color(1f, 0.82f, 0.18f, 1f);
        private static readonly Color OrangeBarColor = new Color(1f, 0.56f, 0.12f, 1f);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (arcadeFont == null)
            {
                var anyTmp = FindAnyObjectByType<TextMeshProUGUI>();
                if (anyTmp != null) arcadeFont = anyTmp.font;
            }
            if (grayscaleIconShader == null)
                grayscaleIconShader = Shader.Find("UI/GrayscaleIcon");

            _coinSprite = CreateCoinSprite();
            _whiteSprite = CreateWhiteSprite();
            BuildCoinDisplay();
            BuildPowerUpStack();
            BuildBottomNotification();
        }

        private void Start()
        {
            var mgr = PowerUpManager.Instance;
            if (mgr == null)
            {
                var mgrGo = new GameObject("PowerUpManager");
                mgr = mgrGo.AddComponent<PowerUpManager>();
            }

            mgr.OnCoinsChanged += HandleCoinsChanged;
            mgr.OnPowerUpActivated += HandlePowerUpActivated;
            mgr.OnPowerUpExpired += HandlePowerUpExpired;
            mgr.OnPowerUpTimerExpired += HandlePowerUpTimerExpired;
            mgr.OnShieldAbsorbed += HandleShieldAbsorbed;

            _targetCoins = mgr.Coins;
            _displayedCoins = mgr.Coins;
            if (_coinLabel != null) _coinLabel.text = _targetCoins.ToString("N0");

            RefreshAllSlots(instant: true);
        }

        private void OnDestroy()
        {
            if (PowerUpManager.Instance != null)
            {
                PowerUpManager.Instance.OnCoinsChanged -= HandleCoinsChanged;
                PowerUpManager.Instance.OnPowerUpActivated -= HandlePowerUpActivated;
                PowerUpManager.Instance.OnPowerUpExpired -= HandlePowerUpExpired;
                PowerUpManager.Instance.OnPowerUpTimerExpired -= HandlePowerUpTimerExpired;
                PowerUpManager.Instance.OnShieldAbsorbed -= HandleShieldAbsorbed;
            }

            if (_coinTexture != null) Destroy(_coinTexture);
            if (_whiteTexture != null) Destroy(_whiteTexture);
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            UpdateCoinCounter();
            UpdateBottomNotification();
        }

        private void UpdateCoinCounter()
        {
            if (_coinLabel == null) return;

            if (!Mathf.Approximately(_displayedCoins, _targetCoins))
            {
                float speed = Mathf.Max(220f, Mathf.Abs(_targetCoins - _displayedCoins) * 8f);
                _displayedCoins = Mathf.MoveTowards(_displayedCoins, _targetCoins, speed * Time.unscaledDeltaTime);
                _coinLabel.text = Mathf.RoundToInt(_displayedCoins).ToString("N0");
            }

            _coinPopScale = Mathf.Lerp(_coinPopScale, 1f, Time.unscaledDeltaTime * 10f);
            _coinLabel.transform.localScale = new Vector3(_coinPopScale, _coinPopScale, 1f);
            if (_coinIconRt != null)
                _coinIconRt.localScale = new Vector3(_coinPopScale, _coinPopScale, 1f);
            _coinLabel.color = Color.Lerp(_coinLabel.color, Color.white, Time.unscaledDeltaTime * 6f);
        }

        private void UpdateBottomNotification()
        {
            if (_notifRoot == null || _notifGroup == null) return;

            var mgr = PowerUpManager.Instance;
            bool showingBrief = _briefMessageTimer > 0f;
            if (showingBrief)
            {
                _briefMessageTimer -= Time.unscaledDeltaTime;
            }
            else if (mgr != null)
            {
                // If tracked timed power-up expired, switch to another active timed one if present
                if (_trackedTimedType.HasValue && !mgr.IsActive(_trackedTimedType.Value))
                    _trackedTimedType = FindAnyActiveTimedType(mgr);
            }

            bool shouldShow = showingBrief || (_trackedTimedType.HasValue && mgr != null && mgr.IsActive(_trackedTimedType.Value));

            if (shouldShow)
            {
                if (!_notifRoot.activeSelf)
                    _notifRoot.SetActive(true);

                _notifGroup.alpha = Mathf.MoveTowards(_notifGroup.alpha, 1f, Time.unscaledDeltaTime * 8f);
                _notifPopScale = Mathf.Lerp(_notifPopScale, 1f, Time.unscaledDeltaTime * 9f);
                float idleBreath = 1f + Mathf.Sin(Time.unscaledTime * 4.5f) * 0.03f;
                float s = _notifPopScale * idleBreath;
                _notifRoot.transform.localScale = new Vector3(s, s, 1f);
                if (_notifRt != null && !_showingLevelUp)
                    _notifRt.anchoredPosition = new Vector2(0f, 28f + Mathf.Sin(Time.unscaledTime * 3.2f) * 3f);

                if (!showingBrief && _trackedTimedType.HasValue && mgr != null)
                {
                    PowerUpType t = _trackedTimedType.Value;
                    if (_notifBarRoot != null && !_notifBarRoot.activeSelf)
                        _notifBarRoot.SetActive(true);
                    if (_notifBarFill != null)
                        _notifBarFill.fillAmount = mgr.GetNormalizedRemaining(t);
                    if (_notifSeconds != null)
                        _notifSeconds.text = $"{Mathf.CeilToInt(mgr.GetRemainingTime(t))}s";
                }
            }
            else if (_notifRoot.activeSelf)
            {
                _notifGroup.alpha = Mathf.MoveTowards(_notifGroup.alpha, 0f, Time.unscaledDeltaTime * 6f);
                if (_notifGroup.alpha <= 0.01f)
                {
                    _notifGroup.alpha = 0f;
                    _notifRoot.SetActive(false);
                }
            }
        }

        private static PowerUpType? FindAnyActiveTimedType(PowerUpManager mgr)
        {
            PowerUpType[] timed = { PowerUpType.Shield, PowerUpType.DoubleScore, PowerUpType.StopRotation, PowerUpType.SlowBall };
            for (int i = 0; i < timed.Length; i++)
            {
                if (mgr.IsActive(timed[i]))
                    return timed[i];
            }
            return null;
        }

        private void HandleCoinsChanged(int newBalance, int delta)
        {
            _targetCoins = newBalance;
            if (delta > 0)
            {
                _coinPopScale = 1.24f;
                if (_coinLabel != null) _coinLabel.color = GoldColor;
            }
            RefreshAllSlots(instant: false);
        }

        private void HandlePowerUpActivated(PowerUpType type, string message)
        {
            RefreshAllSlots(instant: false);
            UseBottomNotificationLayout();

            var mgr = PowerUpManager.Instance;
            if (mgr == null) return;

            var def = mgr.GetDefinition(type);
            if (_notifIcon != null)
                _notifIcon.sprite = GetIconForType(type);
            if (_notifTitle != null)
                _notifTitle.text = message.TrimEnd('!');

            _notifPopScale = 1.14f;
            if (_notifRoot != null && !_notifRoot.activeSelf)
            {
                _notifGroup.alpha = 0f;
                _notifRoot.SetActive(true);
            }

            if (def.IsTimed)
            {
                _briefMessageTimer = 0f;
                _trackedTimedType = type;
                if (_notifBarRoot != null) _notifBarRoot.SetActive(true);
                if (_notifSeconds != null) _notifSeconds.gameObject.SetActive(true);
            }
            else
            {
                // Extra Life: brief message without timer bar
                _briefMessageTimer = 1.5f;
                if (_notifBarRoot != null) _notifBarRoot.SetActive(false);
                if (_notifSeconds != null) _notifSeconds.gameObject.SetActive(false);
            }
        }

        private void HandlePowerUpExpired(PowerUpType type)
        {
            RefreshAllSlots(instant: false);
            if (_trackedTimedType.HasValue && _trackedTimedType.Value == type)
                _trackedTimedType = PowerUpManager.Instance != null ? FindAnyActiveTimedType(PowerUpManager.Instance) : null;
        }

        private void HandlePowerUpTimerExpired(PowerUpType type)
        {
            ShowBottomMessage($"{PowerUpManager.Instance.GetDefinition(type).displayName} OVER!");
        }

        public void ShowBottomMessage(string message)
        {
            UseBottomNotificationLayout();
            _trackedTimedType = null;
            _briefMessageTimer = 1.5f;
            _notifPopScale = 1.16f;
            if (_notifTitle != null) _notifTitle.text = message;
            if (_notifBarRoot != null) _notifBarRoot.SetActive(false);
            if (_notifSeconds != null) _notifSeconds.gameObject.SetActive(false);
            if (_notifRoot != null && !_notifRoot.activeSelf)
            {
                _notifGroup.alpha = 0f;
                _notifRoot.SetActive(true);
            }
        }

        public void ShowGameplayMessage(string message)
        {
            ShowBottomMessage(message);
            if (_notifIcon != null) _notifIcon.gameObject.SetActive(false);
            if (_notifTitle != null)
            {
                var titleRt = _notifTitle.rectTransform;
                titleRt.anchorMin = new Vector2(0f, 0f);
                titleRt.anchorMax = new Vector2(1f, 1f);
                titleRt.pivot = new Vector2(0.5f, 0.5f);
                titleRt.anchoredPosition = Vector2.zero;
                titleRt.sizeDelta = new Vector2(-24f, 0f);
                _notifTitle.alignment = TextAlignmentOptions.Center;
            }
        }

        public void ShowLevelUpMessage()
        {
            _showingLevelUp = true;
            _trackedTimedType = null;
            _briefMessageTimer = 1.8f;
            _notifPopScale = 1.2f;

            if (_notifRt != null)
            {
                _notifRt.anchorMin = new Vector2(0.5f, 0.5f);
                _notifRt.anchorMax = new Vector2(0.5f, 0.5f);
                _notifRt.pivot = new Vector2(0.5f, 0.5f);
                _notifRt.anchoredPosition = Vector2.zero;
                _notifRt.sizeDelta = new Vector2(600f, 80f);
            }
            if (_notifIcon != null) _notifIcon.gameObject.SetActive(false);
            if (_notifTitle != null)
            {
                var titleRt = _notifTitle.rectTransform;
                titleRt.anchorMin = Vector2.zero;
                titleRt.anchorMax = Vector2.one;
                titleRt.pivot = new Vector2(0.5f, 0.5f);
                titleRt.anchoredPosition = Vector2.zero;
                titleRt.sizeDelta = Vector2.zero;
                _notifTitle.text = "LEVEL UP! NEW BALL ADDED!";
                _notifTitle.fontSize = 34f;
                _notifTitle.fontStyle = FontStyles.Bold;
                _notifTitle.color = Color.white;
                _notifTitle.alignment = TextAlignmentOptions.Center;
            }
            if (_notifBarRoot != null) _notifBarRoot.SetActive(false);
            if (_notifSeconds != null) _notifSeconds.gameObject.SetActive(false);
            if (_notifRoot != null && !_notifRoot.activeSelf)
            {
                _notifGroup.alpha = 0f;
                _notifRoot.SetActive(true);
            }
        }

        private void UseBottomNotificationLayout()
        {
            _showingLevelUp = false;
            if (_notifRt != null)
            {
                _notifRt.anchorMin = new Vector2(0.5f, 0f);
                _notifRt.anchorMax = new Vector2(0.5f, 0f);
                _notifRt.pivot = new Vector2(0.5f, 0f);
                _notifRt.anchoredPosition = new Vector2(0f, 28f);
                _notifRt.sizeDelta = new Vector2(420f, 64f);
            }
            if (_notifIcon != null) _notifIcon.gameObject.SetActive(true);
            if (_notifTitle != null)
            {
                var titleRt = _notifTitle.rectTransform;
                titleRt.anchorMin = new Vector2(0f, 1f);
                titleRt.anchorMax = new Vector2(1f, 1f);
                titleRt.pivot = new Vector2(0f, 1f);
                titleRt.anchoredPosition = new Vector2(88f, -10f);
                titleRt.sizeDelta = new Vector2(-102f, 28f);
                _notifTitle.fontSize = 22f;
                _notifTitle.alignment = TextAlignmentOptions.Left;
            }
        }

        private void HandleShieldAbsorbed()
        {
            RefreshAllSlots(instant: false);
            UseBottomNotificationLayout();
            if (_notifIcon != null) _notifIcon.sprite = shieldIcon;
            if (_notifTitle != null) _notifTitle.text = "SHIELD ABSORBED HIT";
            if (_notifBarRoot != null) _notifBarRoot.SetActive(false);
            if (_notifSeconds != null) _notifSeconds.gameObject.SetActive(false);
            _briefMessageTimer = 1.4f;
            _notifPopScale = 1.16f;
            if (_notifRoot != null && !_notifRoot.activeSelf)
            {
                _notifGroup.alpha = 0f;
                _notifRoot.SetActive(true);
            }
        }

        private Sprite GetIconForType(PowerUpType type)
        {
            return type switch
            {
                PowerUpType.Shield => shieldIcon,
                PowerUpType.ExtraLife => extraLifeIcon,
                PowerUpType.DoubleScore => doubleScoreIcon,
                PowerUpType.StopRotation => stopRotationIcon,
                PowerUpType.SlowBall => slowBallIcon,
                _ => shieldIcon
            };
        }

        private void RefreshAllSlots(bool instant)
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i] != null)
                    _slots[i].RefreshState(instant);
            }
        }

        private void BuildCoinDisplay()
        {
            Transform parent = scoreHudRoot;
            if (parent == null)
            {
                var found = transform.Find("ScoreHUD");
                parent = found != null ? found : transform;
            }

            var coinGo = new GameObject("CoinHUD");
            coinGo.transform.SetParent(parent, false);
            var coinRow = coinGo.AddComponent<RectTransform>();
            coinRow.anchorMin = new Vector2(0f, 1f);
            coinRow.anchorMax = new Vector2(1f, 1f);
            coinRow.pivot = new Vector2(0f, 1f);
            coinRow.anchoredPosition = new Vector2(0f, -110f);
            coinRow.sizeDelta = new Vector2(0f, 42f);

            var layout = coinGo.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.spacing = 16f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var iconGo = new GameObject("CoinIcon");
            iconGo.transform.SetParent(coinGo.transform, false);
            _coinIconRt = iconGo.AddComponent<RectTransform>();
            _coinIconRt.sizeDelta = new Vector2(32f, 32f);
            var iconImg = iconGo.AddComponent<Image>();
            iconImg.sprite = _coinSprite;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            var textGo = new GameObject("CoinLabel");
            textGo.transform.SetParent(coinGo.transform, false);
            var textRt = textGo.AddComponent<RectTransform>();
            textRt.pivot = new Vector2(0f, 0.5f);
            textRt.sizeDelta = new Vector2(220f, 40f);
            _coinLabel = textGo.AddComponent<TextMeshProUGUI>();
            if (arcadeFont != null) _coinLabel.font = arcadeFont;
            _coinLabel.fontSize = 34f;
            _coinLabel.fontStyle = FontStyles.Bold;
            _coinLabel.color = Color.white;
            _coinLabel.alignment = TextAlignmentOptions.Left;
            _coinLabel.raycastTarget = false;
            _coinLabel.text = "0";
        }

        private void BuildPowerUpStack()
        {
            var stackGo = new GameObject("PowerUpStack");
            stackGo.transform.SetParent(transform, false);
            var stackRt = stackGo.AddComponent<RectTransform>();
            stackRt.anchorMin = new Vector2(1f, 0.5f);
            stackRt.anchorMax = new Vector2(1f, 0.5f);
            stackRt.pivot = new Vector2(1f, 0.5f);
            stackRt.anchoredPosition = new Vector2(-20f, -18f);
            stackRt.sizeDelta = new Vector2(114f, 640f);

            var vlg = stackGo.AddComponent<VerticalLayoutGroup>();
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.spacing = 10f;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;

            CreateSlot(stackGo.transform, PowerUpType.Shield, shieldIcon);
            CreateSlot(stackGo.transform, PowerUpType.ExtraLife, extraLifeIcon);
            CreateSlot(stackGo.transform, PowerUpType.DoubleScore, doubleScoreIcon);
            CreateSlot(stackGo.transform, PowerUpType.StopRotation, stopRotationIcon);
            CreateSlot(stackGo.transform, PowerUpType.SlowBall, slowBallIcon);
        }

        private void CreateSlot(Transform parent, PowerUpType type, Sprite icon)
        {
            var slotGo = new GameObject($"PowerUp_{type}");
            slotGo.transform.SetParent(parent, false);
            slotGo.AddComponent<RectTransform>();
            var slot = slotGo.AddComponent<PowerUpSlotUI>();
            slot.Initialize(type, icon, _coinSprite, arcadeFont, grayscaleIconShader);
            _slots.Add(slot);
        }

        private void BuildBottomNotification()
        {
            _notifRoot = new GameObject("ActivePowerUpNotification");
            _notifRoot.transform.SetParent(transform, false);
            _notifRt = _notifRoot.AddComponent<RectTransform>();
            _notifRt.anchorMin = new Vector2(0.5f, 0f);
            _notifRt.anchorMax = new Vector2(0.5f, 0f);
            _notifRt.pivot = new Vector2(0.5f, 0f);
            _notifRt.anchoredPosition = new Vector2(0f, 28f);
            _notifRt.sizeDelta = new Vector2(420f, 64f);

            _notifGroup = _notifRoot.AddComponent<CanvasGroup>();
            _notifGroup.alpha = 0f;

            // Left: Power-up 1:1 icon (borderless)
            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(_notifRoot.transform, false);
            var iconRt = iconGo.AddComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0f, 0.5f);
            iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0f, 0.5f);
            iconRt.anchoredPosition = new Vector2(8f, 0f);
            iconRt.sizeDelta = new Vector2(56f, 56f);
            _notifIcon = iconGo.AddComponent<Image>();
            _notifIcon.preserveAspect = false;
            _notifIcon.raycastTarget = false;
            if (grayscaleIconShader != null)
            {
                var notifMat = new Material(grayscaleIconShader);
                notifMat.SetFloat("_GrayscaleAmount", 0f);
                _notifIcon.material = notifMat;
            }

            // Top-right of icon: Title
            var titleGo = new GameObject("Title");
            titleGo.transform.SetParent(_notifRoot.transform, false);
            var titleRt = titleGo.AddComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0f, 1f);
            titleRt.anchoredPosition = new Vector2(88f, -10f);
            titleRt.sizeDelta = new Vector2(-102f, 28f);
            _notifTitle = titleGo.AddComponent<TextMeshProUGUI>();
            if (arcadeFont != null) _notifTitle.font = arcadeFont;
            _notifTitle.fontSize = 22f;
            _notifTitle.fontStyle = FontStyles.Bold;
            _notifTitle.color = Color.white;
            _notifTitle.alignment = TextAlignmentOptions.Left;
            _notifTitle.textWrappingMode = TextWrappingModes.NoWrap;
            _notifTitle.raycastTarget = false;

            // Bottom-right of icon: Progress bar
            _notifBarRoot = new GameObject("ProgressBar");
            _notifBarRoot.transform.SetParent(_notifRoot.transform, false);
            var barRt = _notifBarRoot.AddComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 0f);
            barRt.anchorMax = new Vector2(1f, 0f);
            barRt.pivot = new Vector2(0f, 0f);
            barRt.anchoredPosition = new Vector2(88f, 16f);
            barRt.sizeDelta = new Vector2(-156f, 11f);

            var barBg = _notifBarRoot.AddComponent<Image>();
            barBg.color = new Color(0.16f, 0.20f, 0.28f, 0.90f);
            barBg.raycastTarget = false;

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(_notifBarRoot.transform, false);
            var fillRt = fillGo.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            _notifBarFill = fillGo.AddComponent<Image>();
            _notifBarFill.sprite = _whiteSprite;
            _notifBarFill.color = OrangeBarColor;
            _notifBarFill.type = Image.Type.Filled;
            _notifBarFill.fillMethod = Image.FillMethod.Horizontal;
            _notifBarFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            _notifBarFill.fillAmount = 1f;
            _notifBarFill.raycastTarget = false;

            // Far right: Remaining seconds ("17s")
            var secGo = new GameObject("Seconds");
            secGo.transform.SetParent(_notifRoot.transform, false);
            var secRt = secGo.AddComponent<RectTransform>();
            secRt.anchorMin = new Vector2(1f, 0f);
            secRt.anchorMax = new Vector2(1f, 0f);
            secRt.pivot = new Vector2(1f, 0f);
            secRt.anchoredPosition = new Vector2(-14f, 10f);
            secRt.sizeDelta = new Vector2(48f, 24f);
            _notifSeconds = secGo.AddComponent<TextMeshProUGUI>();
            if (arcadeFont != null) _notifSeconds.font = arcadeFont;
            _notifSeconds.fontSize = 18f;
            _notifSeconds.fontStyle = FontStyles.Bold;
            _notifSeconds.color = new Color(0.85f, 0.88f, 0.92f, 1f);
            _notifSeconds.alignment = TextAlignmentOptions.Right;
            _notifSeconds.raycastTarget = false;

            _notifRoot.SetActive(false);
        }

        private Sprite CreateCoinSprite()
        {
            const int size = 64;
            _coinTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            float center = (size - 1) * 0.5f;
            float outerR = size * 0.46f;
            float innerR = size * 0.34f;
            Color32 rimCol = new Color32(255, 165, 20, 255);
            Color32 faceCol = new Color32(255, 215, 50, 255);
            Color32 shineCol = new Color32(255, 244, 150, 255);
            Color32 clearCol = new Color32(0, 0, 0, 0);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist > outerR + 1f)
                    {
                        _coinTexture.SetPixel(x, y, clearCol);
                        continue;
                    }

                    float aa = Mathf.Clamp01(outerR + 1f - dist);
                    Color c = dist > innerR ? (Color)rimCol : (Color)faceCol;
                    if (dist < innerR * 0.72f && Mathf.Abs(dx) < size * 0.055f && Mathf.Abs(dy) < innerR * 0.55f)
                        c = shineCol;
                    c.a *= aa;
                    _coinTexture.SetPixel(x, y, c);
                }
            }

            _coinTexture.Apply();
            return Sprite.Create(_coinTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private Sprite CreateWhiteSprite()
        {
            _whiteTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var pixels = new Color32[]
            {
                new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255)
            };
            _whiteTexture.SetPixels32(pixels);
            _whiteTexture.Apply();
            return Sprite.Create(_whiteTexture, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
