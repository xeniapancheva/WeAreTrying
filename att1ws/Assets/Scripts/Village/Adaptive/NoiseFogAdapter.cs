using System.Collections.Generic;
using UnityEngine;

namespace Ashgrove.Adaptive
{
    /// <summary>
    /// Mechanic 1 (Simple): "Echo of Footsteps in the Fog".
    /// Tracks player sprint noise with hysteresis; high noise thickens linear night fog
    /// and temporarily flickers out the nearest village streetlamp.
    /// </summary>
    public class NoiseFogAdapter : MonoBehaviour
    {
        [Header("Thresholds (Hysteresis)")]
        [SerializeField, Range(0f, 1f)] private float triggerThreshold = 0.65f;
        [SerializeField, Range(0f, 1f)] private float recoverThreshold = 0.30f;

        [Header("Fog Adaptation")]
        [SerializeField] private float normalFogStart = 5f;
        [SerializeField] private float denseFogStart = 3f;
        [SerializeField] private float normalFogEnd = 34f;
        [SerializeField] private float denseFogEnd = 16f;
        [SerializeField] private float fogTransitionSpeed = 6f;

        [Header("Lamp Reaction")]
        [SerializeField] private Transform streetLampsRoot;
        [SerializeField] private float maxLampDistance = 16f;
        [SerializeField] private AudioClip lampFlickerClip;

        public bool IsTriggered { get; private set; }
        public float CurrentFogEnd => RenderSettings.fogEndDistance;
        public string ExtinguishedLampName => extinguishedLamp != null ? extinguishedLamp.transform.parent.name : "None";

        private readonly List<LightFlicker> streetLamps = new List<LightFlicker>();
        private LightFlicker extinguishedLamp;

        private void Start()
        {
            if (streetLamps.Count == 0 && streetLampsRoot != null)
                streetLamps.AddRange(streetLampsRoot.GetComponentsInChildren<LightFlicker>(true));
        }

        public void Configure(Transform lampsRoot, AudioClip flickerClip)
        {
            streetLamps.Clear();
            if (lampsRoot != null)
                streetLamps.AddRange(lampsRoot.GetComponentsInChildren<LightFlicker>(true));
            if (flickerClip != null)
                lampFlickerClip = flickerClip;
        }

        private void Update()
        {
            var tracker = PlayerBehaviorTracker.Instance;
            if (MainManager.Instance == null || MainManager.Instance.IsPaused || tracker == null || tracker.Player == null)
                return;

            float noise = tracker.NoiseLevel;

            if (!IsTriggered && noise >= triggerThreshold)
            {
                IsTriggered = true;
                ExtinguishNearestLamp(tracker.Player.transform.position, tracker.IsFinalChaseActive);
            }
            else if (IsTriggered && noise <= recoverThreshold)
            {
                IsTriggered = false;
                RestoreExtinguishedLamp(tracker.IsFinalChaseActive);
            }

            float targetEnd = IsTriggered ? denseFogEnd : normalFogEnd;
            float targetStart = IsTriggered ? denseFogStart : normalFogStart;
            RenderSettings.fogEndDistance = Mathf.MoveTowards(RenderSettings.fogEndDistance, targetEnd, fogTransitionSpeed * Time.deltaTime);
            RenderSettings.fogStartDistance = Mathf.MoveTowards(RenderSettings.fogStartDistance, targetStart, (fogTransitionSpeed * 0.25f) * Time.deltaTime);
        }

        private void ExtinguishNearestLamp(Vector3 playerPos, bool finalChaseActive)
        {
            if (finalChaseActive || extinguishedLamp != null) return;

            LightFlicker best = null;
            float bestDist = maxLampDistance;
            foreach (var lamp in streetLamps)
            {
                if (lamp == null || !lamp.gameObject.activeInHierarchy || !lamp.IsOn) continue;
                float d = Vector3.Distance(playerPos, lamp.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = lamp;
                }
            }

            if (best != null)
            {
                extinguishedLamp = best;
                extinguishedLamp.FlickerOut(0.9f);
                if (lampFlickerClip != null && MainManager.Instance != null)
                    MainManager.Instance.PlayEffect(lampFlickerClip);
            }
        }

        private void RestoreExtinguishedLamp(bool finalChaseActive)
        {
            if (extinguishedLamp == null) return;
            if (!finalChaseActive)
                extinguishedLamp.TurnOn();
            extinguishedLamp = null;
        }
    }
}
