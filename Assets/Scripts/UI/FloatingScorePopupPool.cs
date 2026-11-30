using System.Collections.Generic;
using UnityEngine;

namespace ArenaGameplay
{
    /// <summary>
    /// Simple pool for FloatingScorePopup instances.
    /// Popups spawn inside the HUD Canvas at a configurable anchor region.
    /// </summary>
    public class FloatingScorePopupPool : MonoBehaviour
    {
        [SerializeField] private FloatingScorePopup prefab;
        [SerializeField] private int poolSize = 8;
        [SerializeField] private RectTransform spawnAnchor;   // parent & position reference
        [SerializeField] private float spawnSpread = 40f;     // random X spread per popup

        private readonly Queue<FloatingScorePopup> _pool = new();

        public static FloatingScorePopupPool Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            for (int i = 0; i < poolSize; i++)
            {
                var p = Instantiate(prefab, spawnAnchor);
                p.gameObject.SetActive(false);
                _pool.Enqueue(p);
            }
        }

        public void Spawn(int points, bool perfect)
        {
            FloatingScorePopup popup;
            if (_pool.Count > 0)
            {
                popup = _pool.Dequeue();
                if (popup == null) { popup = Instantiate(prefab, spawnAnchor); }
            }
            else
            {
                popup = Instantiate(prefab, spawnAnchor);
            }

            // Re-queue when done (via active check in LateUpdate)
            float jitter = Random.Range(-spawnSpread, spawnSpread);
            var anchor = spawnAnchor != null ? spawnAnchor.anchoredPosition : Vector2.zero;
            popup.transform.SetParent(spawnAnchor, false);
            popup.Show(points, perfect, new Vector2(jitter, 0f));

            // Return to pool after lifetime via coroutine-driven deactivation
            StartCoroutine(ReturnAfterDelay(popup, 1.4f));
        }

        private System.Collections.IEnumerator ReturnAfterDelay(FloatingScorePopup p, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (p != null)
            {
                p.gameObject.SetActive(false);
                _pool.Enqueue(p);
            }
        }
    }
}
