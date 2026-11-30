using System.Collections;
using TMPro;
using UnityEngine;

namespace ArenaGameplay
{
    /// <summary>
    /// Displays milestone streak notifications (5, 10, 15, 20+ hits)
    /// with overshoot scale-in, glow, and smooth fade-out.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ComboNotification : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI comboLine;
        [SerializeField] private TextMeshProUGUI multLine;

        [SerializeField] private float holdTime = 1.0f;
        [SerializeField] private float scaleInTime = 0.20f;
        [SerializeField] private float fadeOutTime = 0.35f;

        private CanvasGroup _cg;
        private Coroutine _anim;

        private static readonly Color ColorCyan = new Color(0.22f, 0.96f, 1f, 1f);
        private static readonly Color ColorGold = new Color(1f, 0.74f, 0.16f, 1f);

        private void Awake() => _cg = GetComponent<CanvasGroup>();

        public void Show(int comboCount, int multiplier)
        {
            if (comboCount < 5) return; // Milestones start at 5 hits
            if (_anim != null) StopCoroutine(_anim);

            comboLine.text = $"{comboCount} HIT STREAK!";
            comboLine.color = ColorCyan;
            multLine.text = comboCount >= 20 ? "MAX MULTIPLIER!" : $"MULTIPLIER x{multiplier}!";
            multLine.color = ColorGold;

            gameObject.SetActive(true);
            _anim = StartCoroutine(Animate());
        }

        private IEnumerator Animate()
        {
            transform.localScale = Vector3.zero;
            _cg.alpha = 1f;
            float elapsed = 0f;
            while (elapsed < scaleInTime)
            {
                elapsed += Time.deltaTime;
                float u = elapsed / scaleInTime;
                float s = u < 0.7f
                    ? Mathf.Lerp(0f, 1.16f, u / 0.7f)
                    : Mathf.Lerp(1.16f, 1f, (u - 0.7f) / 0.3f);
                transform.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            transform.localScale = Vector3.one;

            yield return new WaitForSeconds(holdTime);

            elapsed = 0f;
            while (elapsed < fadeOutTime)
            {
                elapsed += Time.deltaTime;
                _cg.alpha = 1f - (elapsed / fadeOutTime);
                yield return null;
            }
            gameObject.SetActive(false);
        }
    }
}
