using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ArenaGameplay
{
    /// <summary>
    /// Smooth hover scale, glow tint, and press animation for arcade HUD buttons.
    /// </summary>
    public class ArcadeButtonAnimator : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private Graphic targetGraphic;
        [SerializeField] private float hoverScale = 1.07f;
        [SerializeField] private float pressScale = 0.94f;
        [SerializeField] private float animSpeed = 14f;

        private Color _baseColor = Color.white;
        private float _targetScale = 1f;
        private bool _hovered;

        private void Awake()
        {
            if (targetGraphic == null) targetGraphic = GetComponent<Graphic>();
            if (targetGraphic != null) _baseColor = targetGraphic.color;
        }

        private void OnEnable()
        {
            _hovered = false;
            _targetScale = 1f;
            transform.localScale = Vector3.one;
        }

        private void Update()
        {
            float s = Mathf.Lerp(transform.localScale.x, _targetScale, Time.unscaledDeltaTime * animSpeed);
            transform.localScale = new Vector3(s, s, 1f);

            if (targetGraphic != null)
            {
                Color goal = _hovered ? Color.Lerp(_baseColor, Color.white, 0.25f) : _baseColor;
                targetGraphic.color = Color.Lerp(targetGraphic.color, goal, Time.unscaledDeltaTime * animSpeed);
            }
        }

        public void OnPointerEnter(PointerEventData eventData) { _hovered = true; _targetScale = hoverScale; }
        public void OnPointerExit(PointerEventData eventData) { _hovered = false; _targetScale = 1f; }
        public void OnPointerDown(PointerEventData eventData) { _targetScale = pressScale; }
        public void OnPointerUp(PointerEventData eventData) { _targetScale = _hovered ? hoverScale : 1f; }
    }
}
