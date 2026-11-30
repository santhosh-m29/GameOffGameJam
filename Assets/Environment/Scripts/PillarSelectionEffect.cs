using UnityEngine;
using System.Collections.Generic;

namespace ArenaVisuals
{
    /// <summary>
    /// Independently animates the selection beam and segmented ring indicator on a pillar.
    /// Meant to be driven by PillarHighlight which controls blend (0=inactive, 1=active).
    /// </summary>
    public class PillarSelectionEffect : MonoBehaviour
    {
        // ── Selection Beam ─────────────────────────────────────────────────────
        [Header("Selection Beam")]
        [SerializeField] private Renderer beamRenderer;
        [SerializeField] private float beamPulseSpeed   = 1.4f;    // Hz of alpha pulse
        [SerializeField] private float beamAlphaMin     = 0.08f;
        [SerializeField] private float beamAlphaMax     = 0.18f;
        [SerializeField] private float beamScaleXZMin   = 0.96f;
        [SerializeField] private float beamScaleXZMax   = 1.04f;

        // ── Ring Segments ──────────────────────────────────────────────────────
        [Header("Ring Segments")]
        [SerializeField] private Transform ringContainer;
        [SerializeField] private List<Renderer> ringSegmentRenderers = new();
        [SerializeField] private float ringRotationSpeed  = 42f;    // deg/sec
        [SerializeField] private float ringEmissiveMin    = 2.5f;
        [SerializeField] private float ringEmissiveMax    = 6.0f;
        [SerializeField] private float ringPulseSpeed     = 2.1f;   // Hz

        // ── Floor Point Light ──────────────────────────────────────────────────
        [Header("Floor Glow Light")]
        [SerializeField] private Light floorGlowLight;
        [SerializeField] private float floorLightIntensityActive = 7.5f;
        [SerializeField] private float floorLightIntensityDim    = 0.6f;

        // ── Edge Rim Material (the pillar itself) ─────────────────────────────
        [Header("Pillar Rim Emission")]
        [SerializeField] private Renderer pillarRenderer;
        [SerializeField] private Color rimEmissionDim    = new Color(0.08f, 1.40f, 2.20f, 1f);
        [SerializeField] private Color rimEmissionActive = new Color(0.35f, 4.50f, 7.00f, 1f);

        // ── State ──────────────────────────────────────────────────────────────
        private float _blend;          // 0 = dim, 1 = active (set externally)
        private float _beamPhase;
        private float _ringPhase;
        private float _ringAngle;
        private Vector3 _beamBaseScale = Vector3.one;

        private MaterialPropertyBlock _beamMpb;
        private MaterialPropertyBlock _ringMpb;
        private MaterialPropertyBlock _pillarMpb;

        private static readonly int BaseColorId    = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId     = Shader.PropertyToID("_EmissionColor");

        // Called by PillarHighlight every Update
        public void SetBlend(float blend)
        {
            _blend = Mathf.Clamp01(blend);
        }

        private void Awake()
        {
            _beamMpb   ??= new MaterialPropertyBlock();
            _ringMpb   ??= new MaterialPropertyBlock();
            _pillarMpb ??= new MaterialPropertyBlock();
            if (beamRenderer != null)
                _beamBaseScale = beamRenderer.transform.localScale;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _beamPhase += dt * beamPulseSpeed * Mathf.PI * 2f;
            _ringPhase += dt * ringPulseSpeed  * Mathf.PI * 2f;
            _ringAngle += dt * ringRotationSpeed;

            UpdateBeam(dt);
            UpdateRingSegments();
            UpdateFloorLight();
            UpdatePillarRim();
        }

        // ── Beam ───────────────────────────────────────────────────────────────
        private void UpdateBeam(float dt)
        {
            if (beamRenderer == null) return;

            bool visible = _blend > 0.01f;
            if (beamRenderer.gameObject.activeSelf != visible)
                beamRenderer.gameObject.SetActive(visible);

            if (!visible) return;

            float pulse = Mathf.Sin(_beamPhase) * 0.5f + 0.5f;  // 0..1
            float alpha = Mathf.Lerp(beamAlphaMin, beamAlphaMax, pulse) * _blend;
            float scaleXZ = Mathf.Lerp(beamScaleXZMin, beamScaleXZMax, pulse);

            // Breathe the beam's XZ scale around its configured base scale
            beamRenderer.transform.localScale = new Vector3(
                _beamBaseScale.x * scaleXZ, _beamBaseScale.y, _beamBaseScale.z * scaleXZ);

            // Apply alpha via MPB
            beamRenderer.GetPropertyBlock(_beamMpb);
            _beamMpb.SetColor(BaseColorId, new Color(0.15f, 0.88f, 1.0f, alpha));
            beamRenderer.SetPropertyBlock(_beamMpb);
        }

        // ── Ring Segments ──────────────────────────────────────────────────────
        private void UpdateRingSegments()
        {
            if (ringSegmentRenderers == null || ringSegmentRenderers.Count == 0) return;

            Transform container = ringContainer;
            if (container == null && ringSegmentRenderers[0] != null && ringSegmentRenderers[0].transform.parent != null)
                container = ringSegmentRenderers[0].transform.parent.parent;

            bool visible = _blend > 0.01f;
            if (container != null && container.gameObject.activeSelf != visible)
                container.gameObject.SetActive(visible);

            if (!visible) return;

            if (container != null)
                container.localEulerAngles = new Vector3(0f, _ringAngle, 0f);

            float pulse = Mathf.Sin(_ringPhase) * 0.5f + 0.5f;
            float emissive = Mathf.Lerp(ringEmissiveMin, ringEmissiveMax, pulse) * _blend;
            Color emitCol  = new Color(0.15f * emissive, 0.90f * emissive, 1.0f * emissive, 1f);

            foreach (var seg in ringSegmentRenderers)
            {
                if (seg == null) continue;
                if (!seg.gameObject.activeSelf)
                    seg.gameObject.SetActive(true);

                seg.GetPropertyBlock(_ringMpb);
                _ringMpb.SetColor(EmissionId, emitCol);
                _ringMpb.SetColor(BaseColorId, new Color(0.08f, 0.55f, 0.72f, 1f));
                seg.SetPropertyBlock(_ringMpb);
            }
        }

        // ── Floor Light ────────────────────────────────────────────────────────
        private void UpdateFloorLight()
        {
            if (floorGlowLight == null) return;
            floorGlowLight.intensity = Mathf.Lerp(
                floorLightIntensityDim, floorLightIntensityActive, _blend);
        }

        // ── Pillar Rim ─────────────────────────────────────────────────────────
        private void UpdatePillarRim()
        {
            if (pillarRenderer == null) return;
            pillarRenderer.GetPropertyBlock(_pillarMpb);
            _pillarMpb.SetColor(EmissionId, Color.Lerp(rimEmissionDim, rimEmissionActive, _blend));
            pillarRenderer.SetPropertyBlock(_pillarMpb);
        }

        // ── Editor helper ──────────────────────────────────────────────────────
        public void Configure(
            Renderer beam,
            List<Renderer> rings,
            Light floorLight,
            Renderer pillar)
        {
            beamRenderer          = beam;
            ringSegmentRenderers  = rings ?? new List<Renderer>();
            floorGlowLight        = floorLight;
            pillarRenderer        = pillar;
        }
    }
}
