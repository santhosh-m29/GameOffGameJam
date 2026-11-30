using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ArenaGameplay
{
    /// <summary>
    /// Glowing arcade heart life indicator with subtle idle breathing pulse
    /// and a scatter-fragment break animation on life loss.
    /// </summary>
    public class HeartUIController : MonoBehaviour
    {
        [SerializeField] private Image heartImage;
        [SerializeField] private Color fullColor = new Color(1f, 0.34f, 0.18f, 1f);
        [SerializeField] private Color emptyColor = new Color(0.55f, 0.15f, 0.12f, 0.45f);
        [SerializeField] private float breakDuration = 0.50f;
        [SerializeField] private float pulseOffset = 0f;

        private bool _isFull = true;
        private bool _isBreaking;

        private void Awake()
        {
            if (heartImage == null) heartImage = GetComponent<Image>();
            SetFull(true, instant: true);
        }

        private void Update()
        {
            if (_isFull && !_isBreaking)
            {
                float wave = Mathf.Sin(Time.unscaledTime * 2.6f + pulseOffset) * 0.5f + 0.5f;
                float s = Mathf.Lerp(0.98f, 1.045f, wave);
                transform.localScale = new Vector3(s, s, 1f);
            }
        }

        public void SetFull(bool full, bool instant = false)
        {
            _isFull = full;
            if (instant)
            {
                StopAllCoroutines();
                _isBreaking = false;
                if (heartImage != null)
                {
                    heartImage.color = full ? fullColor : emptyColor;
                    heartImage.enabled = true;
                }
                transform.localScale = Vector3.one;
            }
            else if (!full)
            {
                StartCoroutine(BreakAnimation());
            }
            else if (heartImage != null)
            {
                heartImage.color = fullColor;
                heartImage.enabled = true;
            }
        }

        private IEnumerator BreakAnimation()
        {
            _isBreaking = true;
            SpawnScatterFragments();

            // Flash bright red/white and pop
            if (heartImage != null) heartImage.color = new Color(1f, 0.2f, 0.15f, 1f);
            float t = 0f;
            float popTime = 0.12f;
            while (t < popTime)
            {
                t += Time.unscaledDeltaTime;
                float s = Mathf.Lerp(1f, 1.42f, t / popTime);
                transform.localScale = new Vector3(s, s, 1f);
                yield return null;
            }

            // Shrink & fade out
            float fadeTime = Mathf.Max(0.2f, breakDuration - popTime);
            t = 0f;
            while (t < fadeTime)
            {
                t += Time.unscaledDeltaTime;
                float u = t / fadeTime;
                float s = Mathf.Lerp(1.42f, 0.2f, u);
                transform.localScale = new Vector3(s, s, 1f);
                if (heartImage != null)
                    heartImage.color = Color.Lerp(new Color(1f, 0.25f, 0.15f, 1f), emptyColor, u);
                yield return null;
            }

            transform.localScale = Vector3.one;
            if (heartImage != null) heartImage.color = emptyColor;
            _isBreaking = false;
        }

        private void SpawnScatterFragments()
        {
            for (int i = 0; i < 6; i++)
            {
                var fragGo = new GameObject("HeartShard");
                fragGo.transform.SetParent(transform, false);
                var rt = fragGo.AddComponent<RectTransform>();
                rt.sizeDelta = new Vector2(10f, 10f);
                var img = fragGo.AddComponent<Image>();
                img.color = new Color(1f, 0.42f, 0.18f, 1f);
                img.raycastTarget = false;

                float angle = (i * 60f + Random.Range(-18f, 18f)) * Mathf.Deg2Rad;
                Vector2 vel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(75f, 130f);
                StartCoroutine(AnimateShard(rt, img, vel));
            }
        }

        private static IEnumerator AnimateShard(RectTransform rt, Image img, Vector2 vel)
        {
            float elapsed = 0f;
            const float dur = 0.42f;
            Vector2 pos = Vector2.zero;
            while (elapsed < dur && rt != null)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                pos += vel * dt;
                vel.y -= 180f * dt;
                rt.anchoredPosition = pos;
                rt.Rotate(0f, 0f, 360f * dt);
                float a = 1f - (elapsed / dur);
                img.color = new Color(1f, 0.42f, 0.18f, a);
                yield return null;
            }
            if (rt != null) Destroy(rt.gameObject);
        }
    }
}
