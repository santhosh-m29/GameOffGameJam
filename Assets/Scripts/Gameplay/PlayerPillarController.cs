using System;
using UnityEngine;
using UnityEngine.Events;
using ArenaVisuals;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ArenaGameplay
{
    /// <summary>
    /// Manages sequential player pillar switching via Left/Right Shift or Space and updates
    /// active-pillar cyan visual feedback without modifying pillar transforms or meshes.
    /// </summary>
    public class PlayerPillarController : MonoBehaviour
    {
        [Header("Pillar Configuration")]
        [SerializeField] private GameObject[] pillars = Array.Empty<GameObject>();
        [SerializeField] private int currentPillarIndex = 0;

        [Header("Visual Feedback")]
        [SerializeField] private ActivePillarController activePillarVisuals;
        [SerializeField, Range(0.2f, 3f)] private float activePillarGlowIntensity = 1.0f;
        [SerializeField, Min(0.01f)] private float switchingAnimationDuration = 0.15f;

        [Header("Events")]
        [SerializeField] private UnityEvent<int, GameObject> onPillarSwitched;

        public GameObject[] Pillars => pillars;
        public int CurrentPillarIndex => currentPillarIndex;
        public GameObject CurrentPillar =>
            (pillars != null && currentPillarIndex >= 0 && currentPillarIndex < pillars.Length)
                ? pillars[currentPillarIndex]
                : null;

        public event Action<int, GameObject> PillarSwitched;

        public void Configure(GameObject[] pillarArray, ActivePillarController visualsController)
        {
            pillars = pillarArray ?? Array.Empty<GameObject>();
            activePillarVisuals = visualsController;
            currentPillarIndex = 0;
        }

        private void Start()
        {
            if (activePillarVisuals == null)
                activePillarVisuals = FindAnyObjectByType<ActivePillarController>();

            SyncVisualTransitionSettings();
            SetActivePillar(0, instant: true);
        }

        private void Update()
        {
            if (pillars == null || pillars.Length == 0)
                return;

            if (WasShiftPressedThisFrame())
            {
                SwitchToNextPillar();
            }
        }

        private static bool WasShiftPressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return false;
            return kb.leftShiftKey.wasPressedThisFrame
                || kb.rightShiftKey.wasPressedThisFrame
                || kb.spaceKey.wasPressedThisFrame;
#else
            return false;
#endif
        }

        public void SwitchToNextPillar()
        {
            if (pillars == null || pillars.Length == 0)
                return;

            int nextIndex = (currentPillarIndex + 1) % pillars.Length;
            SetActivePillar(nextIndex, instant: false);
        }

        public void SetActivePillar(int index, bool instant = false)
        {
            if (pillars == null || pillars.Length == 0)
                return;

            currentPillarIndex = ((index % pillars.Length) + pillars.Length) % pillars.Length;
            GameObject selected = pillars[currentPillarIndex];

            if (activePillarVisuals != null && selected != null)
            {
                activePillarVisuals.SelectPillar(selected.transform, instant);
            }
            else
            {
                for (int i = 0; i < pillars.Length; i++)
                {
                    if (pillars[i] == null) continue;
                    var hl = pillars[i].GetComponent<PillarHighlight>();
                    if (hl != null) hl.SetHighlighted(i == currentPillarIndex, instant);
                }
            }

            PillarSwitched?.Invoke(currentPillarIndex, selected);
            onPillarSwitched?.Invoke(currentPillarIndex, selected);
        }

        private void SyncVisualTransitionSettings()
        {
            if (pillars == null) return;
            float speed = switchingAnimationDuration > 0.001f ? (1f / switchingAnimationDuration) : 100f;
            foreach (var p in pillars)
            {
                if (p == null) continue;
                var hl = p.GetComponent<PillarHighlight>();
                if (hl != null)
                {
                    // PillarHighlight uses its configured transition speed & emission;
                    // keep it synchronized if needed in future extensions.
                    _ = speed;
                    _ = activePillarGlowIntensity;
                }
            }
        }
    }
}
