using UnityEngine;

namespace ArenaVisuals
{
    /// <summary>
    /// Controls the localized cyan highlight visuals for a single arena pillar.
    /// Drives a blend 0→1 and delegates all animated rendering to PillarSelectionEffect.
    /// </summary>
    public class PillarHighlight : MonoBehaviour
    {
        [Header("Transition")]
        [SerializeField] private float transitionSpeed = 7f;

        // The new independent effect driver
        private PillarSelectionEffect _selectionEffect;

        private float _currentBlend;
        private float _targetBlend;

        private void Awake()
        {
            _selectionEffect = GetComponent<PillarSelectionEffect>();
            if (_selectionEffect == null)
                _selectionEffect = GetComponentInChildren<PillarSelectionEffect>();

            ApplyBlend(0f);
        }

        private void Update()
        {
            if (Mathf.Approximately(_currentBlend, _targetBlend))
                return;

            _currentBlend = Mathf.MoveTowards(_currentBlend, _targetBlend, transitionSpeed * Time.deltaTime);
            ApplyBlend(_currentBlend);
        }

        public void SetHighlighted(bool active, bool instant = false)
        {
            _targetBlend = active ? 1f : 0f;
            if (instant)
            {
                _currentBlend = _targetBlend;
                ApplyBlend(_currentBlend);
            }
        }

        private void ApplyBlend(float t)
        {
            if (_selectionEffect != null)
                _selectionEffect.SetBlend(t);
        }
    }
}
