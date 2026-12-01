using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ArenaGameplay
{
    /// <summary>
    /// Minimal power-up slot on the right-edge HUD stack:
    /// displays only the original power-up icon and its coin price below it,
    /// with smooth grayscale-to-color affordability transitions and hover/tap feedback.
    /// </summary>
    public class PowerUpSlotUI : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        private static readonly int GrayscalePropId = Shader.PropertyToID("_GrayscaleAmount");

        private static readonly Color IconDisabledTint = new Color(0.62f, 0.62f, 0.65f, 0.80f);
        private static readonly Color CostAffordableColor = Color.white;
        private static readonly Color CostUnaffordableColor = new Color(0.82f, 0.82f, 0.85f, 0.85f);

        private PowerUpType _type;
        private Button _button;
        private Image _hitArea;
        private Image _iconImage;
        private Material _iconMaterial;
        private TextMeshProUGUI _costLabel;

        private bool _isHovered;
        private bool _isPressed;
        private bool _isAffordable;
        private bool _wasAffordable;
        private bool _isActive;
        private float _grayAmount = 1f;
        private float _targetScale = 1f;
        private float _popBoost;
        private float _animPhase;

        public void Initialize(
            PowerUpType type,
            Sprite iconSprite,
            Sprite coinSprite,
            TMP_FontAsset font,
            Shader grayscaleShader)
        {
            _type = type;
            _animPhase = (int)type * 0.85f;

            // Perfect 1:1 square icon with smaller compact coin row below
            var rt = GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(96f, 112f);

            // Transparent raycast-only hit area so the slot is clickable/tappable without any visible card
            _hitArea = gameObject.AddComponent<Image>();
            _hitArea.color = new Color(0f, 0f, 0f, 0f);

            _button = gameObject.AddComponent<Button>();
            _button.targetGraphic = _hitArea;
            _button.transition = Selectable.Transition.None;
            _button.onClick.AddListener(HandleClicked);

            // Large icon image (primary visual element)
            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(transform, false);
            var iconRt = iconGo.AddComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0.5f, 1f);
            iconRt.anchorMax = new Vector2(0.5f, 1f);
            iconRt.pivot = new Vector2(0.5f, 1f);
            iconRt.anchoredPosition = new Vector2(0f, -2f);
            iconRt.sizeDelta = new Vector2(88f, 88f);

            _iconImage = iconGo.AddComponent<Image>();
            _iconImage.sprite = iconSprite;
            _iconImage.preserveAspect = false;
            _iconImage.raycastTarget = false;

            if (grayscaleShader != null)
            {
                _iconMaterial = new Material(grayscaleShader);
                _iconImage.material = _iconMaterial;
            }

            // Smaller compact coin price row directly below the 1:1 icon
            var costRow = new GameObject("CostRow");
            costRow.transform.SetParent(transform, false);
            var costRt = costRow.AddComponent<RectTransform>();
            costRt.anchorMin = new Vector2(0f, 0f);
            costRt.anchorMax = new Vector2(1f, 0f);
            costRt.pivot = new Vector2(0.5f, 0f);
            costRt.anchoredPosition = new Vector2(0f, 2f);
            costRt.sizeDelta = new Vector2(0f, 18f);

            var layout = costRow.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 11f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var coinGo = new GameObject("CoinIcon");
            coinGo.transform.SetParent(costRow.transform, false);
            var coinRt = coinGo.AddComponent<RectTransform>();
            coinRt.sizeDelta = new Vector2(14f, 14f);
            var coinImg = coinGo.AddComponent<Image>();
            coinImg.sprite = coinSprite;
            coinImg.preserveAspect = true;
            coinImg.raycastTarget = false;

            var costTextGo = new GameObject("CostText");
            costTextGo.transform.SetParent(costRow.transform, false);
            var costTextRt = costTextGo.AddComponent<RectTransform>();
            costTextRt.sizeDelta = new Vector2(44f, 18f);
            _costLabel = costTextGo.AddComponent<TextMeshProUGUI>();
            if (font != null) _costLabel.font = font;
            _costLabel.fontSize = 15f;
            _costLabel.fontStyle = FontStyles.Bold;
            _costLabel.alignment = TextAlignmentOptions.Left;
            _costLabel.raycastTarget = false;
            _costLabel.text = PowerUpManager.Instance != null
                ? PowerUpManager.Instance.GetCost(type).ToString()
                : "0";

            RefreshState(instant: true);
        }

        private void OnDestroy()
        {
            if (_iconMaterial != null)
                Destroy(_iconMaterial);
        }

        public void RefreshState(bool instant = false)
        {
            var mgr = PowerUpManager.Instance;
            if (mgr == null) return;

            var def = mgr.GetDefinition(_type);
            if (_costLabel != null)
                _costLabel.text = def.cost.ToString();

            _isActive = def.IsTimed && mgr.IsActive(_type);
            _isAffordable = mgr.CanPurchase(_type);
            if (!_wasAffordable && _isAffordable && !instant)
                _popBoost = 0.28f;
            _wasAffordable = _isAffordable;

            if (_button != null)
                _button.interactable = _isAffordable;

            if (instant)
            {
                _popBoost = 0f;
                _grayAmount = (_isAffordable || _isActive) ? 0f : 1f;
                ApplyVisuals(1f);
            }
        }

        private void Update()
        {
            var mgr = PowerUpManager.Instance;
            if (mgr != null)
            {
                var def = mgr.GetDefinition(_type);
                _isActive = def.IsTimed && mgr.IsActive(_type);
                _isAffordable = mgr.CanPurchase(_type);
                if (!_wasAffordable && _isAffordable)
                    _popBoost = 0.28f;
                _wasAffordable = _isAffordable;

                if (_button != null)
                    _button.interactable = _isAffordable;
            }

            ApplyVisuals(Time.unscaledDeltaTime * 10f);
        }

        private void ApplyVisuals(float lerpFactor)
        {
            bool fullColor = _isAffordable || _isActive;
            float targetGray = fullColor ? 0f : 1f;
            _grayAmount = Mathf.MoveTowards(_grayAmount, targetGray, lerpFactor);

            if (_iconMaterial != null)
                _iconMaterial.SetFloat(GrayscalePropId, _grayAmount);

            if (_iconImage != null)
            {
                Color targetIconColor = fullColor ? Color.white : IconDisabledTint;
                _iconImage.color = Color.Lerp(_iconImage.color, targetIconColor, lerpFactor);
            }

            if (_costLabel != null)
            {
                Color targetCost = _isAffordable ? CostAffordableColor : CostUnaffordableColor;
                _costLabel.color = Color.Lerp(_costLabel.color, targetCost, lerpFactor);
            }

            _popBoost = Mathf.MoveTowards(_popBoost, 0f, Time.unscaledDeltaTime * 1.6f);

            float hoverGoal = 1f;
            if (_isPressed && _isAffordable) hoverGoal = 0.92f;
            else if (_isHovered && _isAffordable) hoverGoal = 1.09f;
            else if (_isAffordable)
                hoverGoal = 1f + Mathf.Sin(Time.unscaledTime * 3.8f + _animPhase) * 0.045f;

            hoverGoal += _popBoost;
            _targetScale = Mathf.Lerp(_targetScale, hoverGoal, lerpFactor);
            transform.localScale = new Vector3(_targetScale, _targetScale, 1f);

            if (_iconImage != null)
            {
                float targetAngle = _isAffordable && !_isPressed
                    ? Mathf.Sin(Time.unscaledTime * 2.4f + _animPhase) * 2.5f
                    : 0f;
                Quaternion goalRot = Quaternion.Euler(0f, 0f, targetAngle);
                _iconImage.transform.localRotation = Quaternion.Lerp(_iconImage.transform.localRotation, goalRot, lerpFactor);
            }
        }

        private void HandleClicked()
        {
            PowerUpManager.Instance?.TryPurchase(_type);
            RefreshState();
        }

        public void OnPointerEnter(PointerEventData eventData) => _isHovered = true;
        public void OnPointerExit(PointerEventData eventData) { _isHovered = false; _isPressed = false; }
        public void OnPointerDown(PointerEventData eventData) { if (_isAffordable) _isPressed = true; }
        public void OnPointerUp(PointerEventData eventData) => _isPressed = false;
    }
}
