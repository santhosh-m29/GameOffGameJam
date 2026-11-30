using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ArenaVisuals
{
    /// <summary>
    /// Dynamically tracks and highlights whichever arena pillar is currently selected/occupied.
    /// Call SelectPillar(index) or SelectPillar(transform) from gameplay code when switching pillars.
    /// </summary>
    public class ActivePillarController : MonoBehaviour
    {
        [SerializeField] private List<PillarHighlight> pillars = new List<PillarHighlight>();
        [SerializeField] private int activeIndex = 0;
        [SerializeField] private bool allowNumberKeysToTest = false;

        public int ActiveIndex => activeIndex;
        public PillarHighlight ActivePillar =>
            (activeIndex >= 0 && activeIndex < pillars.Count) ? pillars[activeIndex] : null;

        public void SetPillars(List<PillarHighlight> list, int initialIndex = 0)
        {
            pillars = list ?? new List<PillarHighlight>();
            SelectPillar(initialIndex, instant: true);
        }

        private void Start()
        {
            SelectPillar(activeIndex, instant: true);
        }

        private void Update()
        {
            if (!allowNumberKeysToTest || pillars.Count == 0)
                return;

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.tabKey.wasPressedThisFrame)
                SelectNextPillar();
            else if (kb.digit1Key.wasPressedThisFrame) SelectPillar(0);
            else if (kb.digit2Key.wasPressedThisFrame) SelectPillar(1);
            else if (kb.digit3Key.wasPressedThisFrame) SelectPillar(2);
            else if (kb.digit4Key.wasPressedThisFrame) SelectPillar(3);
            else if (kb.digit5Key.wasPressedThisFrame) SelectPillar(4);
#endif
        }

        public void SelectNextPillar()
        {
            if (pillars.Count == 0) return;
            SelectPillar((activeIndex + 1) % pillars.Count);
        }

        public void SelectPillar(int index, bool instant = false)
        {
            if (pillars.Count == 0) return;
            activeIndex = Mathf.Clamp(index, 0, pillars.Count - 1);
            for (int i = 0; i < pillars.Count; i++)
            {
                if (pillars[i] != null)
                    pillars[i].SetHighlighted(i == activeIndex, instant);
            }
        }

        public void SelectPillar(Transform pillarTransform, bool instant = false)
        {
            if (pillarTransform == null) return;
            for (int i = 0; i < pillars.Count; i++)
            {
                if (pillars[i] != null && (pillars[i].transform == pillarTransform || pillarTransform.IsChildOf(pillars[i].transform)))
                {
                    SelectPillar(i, instant);
                    return;
                }
            }
        }
    }
}
