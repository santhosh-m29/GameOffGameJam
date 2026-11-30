using System.Collections;
using TMPro;
using UnityEngine;

namespace ArenaGameplay
{
    /// <summary>
    /// Floating arcade score popup (+100 / +300 PERFECT!) with quick scale-in,
    /// upward drift, and smooth fade-out.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class FloatingScorePopup : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI label;
        [SerializeField] private float riseSpeed = 62f;
        [SerializeField] private float lifetime = 1.05f;
        [SerializeField] private float scaleInTime = 0.12f;

        private CanvasGroup _cg;
        private Coroutine _anim;

        private static readonly Color ColorNormal = Color.white;
        private static readonly Color ColorPerfect = new Color(0.20f, 0.95f, 1f, 1f);

        private void Awake() => _cg = GetComponent<CanvasGroup>();

        public void Show(int points, bool perfect, Vector2 anchoredPos)
        {
            if (_anim != null) StopCoroutine(_anim);
            ((RectTransform)transform).anchoredPosition = anchoredPos;
            label.text = perfect ? $"+{points}\n<size=68%>PERFECT!</size>" : $"+{points}";
            label.color = perfect ? ColorPerfect : ColorNormal;
            gameObject.SetActive(true);
            _anim = StartCoroutine(Animate(perfect ? 1.25f : 1.08f));
        }

        private IEnumerator Animate(float peakScale)
        {
            var rt = (RectTransform)transform;
            Vector2 startPos = rt.anchoredPosition;
            float elapsed = 0f;

            transform.localScale = Vector3.zero;
            _cg.alpha = 1f;
            while (elapsed < scaleInTime)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / scaleInTime;
                float s = Mathf.SmoothStep(0f, peakScale, t);
                transform.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            transform.localScale = Vector3.one;

            float fadeStart = lifetime * 0.45f;
            elapsed = 0f;
            while (elapsed < lifetime)
            {
                elapsed += Time.deltaTime;
                rt.anchoredPosition = startPos + Vector2.up * (riseSpeed * elapsed);
                float settle = Mathf.Lerp(peakScale, 1f, Mathf.Clamp01(elapsed * 5f));
                transform.localScale = new Vector3(settle, settle, 1f);
                if (elapsed > fadeStart)
                    _cg.alpha = 1f - (elapsed - fadeStart) / (lifetime - fadeStart);
                yield return null;
            }
            gameObject.SetActive(false);
        }
    }
}
