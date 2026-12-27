using System.Collections;
using UnityEngine;

namespace Ashgrove.Adaptive
{
    /// <summary>
    /// Controls the circular double-leaf wooden hatch lid on top of the village well:
    /// - Two semicircular wooden doors (left/west and right/east) fitted cleanly to the round stone rim.
    /// - Smoothly opens and closes both leaves symmetrically outward on their iron side hinges.
    /// - Displays/hides the central iron padlock & hasp bridging the two leaves when locked/unlocked.
    /// - Toggles the well's blocking top collider so the player sees into the raycasted deep shaft when open.
    /// - Plays the luminous soul-release effect rising from the well depths in the True Ending.
    /// </summary>
    public class WellHatchController : MonoBehaviour
    {
        public bool IsOpen { get; private set; }
        public bool IsLocked { get; private set; } = true;
        public bool IsAnimating { get; private set; }

        [Header("Hatch Parts")]
        [SerializeField] private Transform leftHingePivot;
        [SerializeField] private Transform rightHingePivot;
        [SerializeField] private GameObject padlockGroup;
        [SerializeField] private Collider wellTopLidCollider;
        [SerializeField] private Interactable hatchInteractable;

        [Header("Depth & Soul VFX")]
        [SerializeField] private Material depthMaterial;
        [SerializeField] private Material soulWispMaterial;
        [SerializeField] private Light deepGlowLight;

        [Header("Audio")]
        [SerializeField] private AudioClip creakClip;
        [SerializeField] private AudioClip unlockClip;

        public Interactable HatchInteractable => hatchInteractable;

        private const float ClosedAngleZ = 0f;
        private const float LeftOpenAngleZ = 102f;
        private const float RightOpenAngleZ = -102f;

        private Coroutine swingRoutine;
        private Coroutine soulRoutine;
        private Material runtimeDepthMaterial;

        private void Awake()
        {
            IsLocked = true;
            IsOpen = false;
            EnsureRuntimeDepthMaterial();
            ApplyInstantState();
        }

        private void OnDestroy()
        {
            if (runtimeDepthMaterial != null)
            {
                Destroy(runtimeDepthMaterial);
                runtimeDepthMaterial = null;
            }
        }

        private void EnsureRuntimeDepthMaterial()
        {
            if (runtimeDepthMaterial != null || depthMaterial == null) return;
            var rends = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                var mats = rends[i].sharedMaterials;
                bool matched = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] == depthMaterial)
                    {
                        if (runtimeDepthMaterial == null)
                        {
                            runtimeDepthMaterial = new Material(depthMaterial);
                            runtimeDepthMaterial.name = depthMaterial.name + " (Runtime Instance)";
                        }
                        mats[m] = runtimeDepthMaterial;
                        matched = true;
                    }
                }
                if (matched)
                    rends[i].sharedMaterials = mats;
            }
        }

        public void Initialize(
            Transform leftHinge,
            Transform rightHinge,
            GameObject padlock,
            Collider lidCol,
            Material depthMat,
            Light glowLight,
            Interactable interactable,
            AudioClip creak,
            AudioClip unlock)
        {
            leftHingePivot = leftHinge;
            rightHingePivot = rightHinge;
            padlockGroup = padlock;
            wellTopLidCollider = lidCol;
            depthMaterial = depthMat;
            deepGlowLight = glowLight;
            hatchInteractable = interactable;
            creakClip = creak;
            unlockClip = unlock;

            IsLocked = true;
            IsOpen = false;
            ApplyInstantState();
        }

        public void SetLocked(bool locked, bool playSound = false)
        {
            IsLocked = locked;
            if (padlockGroup != null)
                padlockGroup.SetActive(locked);

            if (!locked && playSound && unlockClip != null && MainManager.Instance != null)
                MainManager.Instance.PlayEffect(unlockClip);
        }

        public void SetOpen(bool open, float duration = 1.0f, bool playSound = true)
        {
            if (leftHingePivot == null && rightHingePivot == null) return;
            IsOpen = open;

            if (playSound && creakClip != null && MainManager.Instance != null)
                MainManager.Instance.PlayEffect(creakClip);

            if (swingRoutine != null) StopCoroutine(swingRoutine);
            swingRoutine = StartCoroutine(SwingHatchRoutine(open, Mathf.Max(0.05f, duration)));
        }

        public void ToggleOpen(float duration = 0.85f)
        {
            if (IsLocked) return;
            SetOpen(!IsOpen, duration, true);
        }

        public Transform ActiveSoulWisp { get; private set; }

        public Transform PlaySoulReleaseEffect()
        {
            if (soulRoutine != null) StopCoroutine(soulRoutine);
            GameObject wisp = SpawnSoulWispObject(out Material wispMat, out Light wispLight);
            ActiveSoulWisp = wisp.transform;
            soulRoutine = StartCoroutine(SoulReleaseRoutine(wisp, wispMat, wispLight));
            return ActiveSoulWisp;
        }

        private void ApplyInstantState()
        {
            if (leftHingePivot != null)
                leftHingePivot.localRotation = Quaternion.Euler(0f, 0f, IsOpen ? LeftOpenAngleZ : ClosedAngleZ);
            if (rightHingePivot != null)
                rightHingePivot.localRotation = Quaternion.Euler(0f, 0f, IsOpen ? RightOpenAngleZ : ClosedAngleZ);
            if (padlockGroup != null)
                padlockGroup.SetActive(IsLocked);
            if (wellTopLidCollider != null)
                wellTopLidCollider.enabled = !IsOpen;
            if (deepGlowLight != null)
                deepGlowLight.intensity = IsOpen ? 1.8f : 0.25f;
        }

        private IEnumerator SwingHatchRoutine(bool opening, float duration)
        {
            IsAnimating = true;
            Quaternion startL = leftHingePivot != null ? leftHingePivot.localRotation : Quaternion.identity;
            Quaternion endL = Quaternion.Euler(0f, 0f, opening ? LeftOpenAngleZ : ClosedAngleZ);
            Quaternion startR = rightHingePivot != null ? rightHingePivot.localRotation : Quaternion.identity;
            Quaternion endR = Quaternion.Euler(0f, 0f, opening ? RightOpenAngleZ : ClosedAngleZ);

            float startLight = deepGlowLight != null ? deepGlowLight.intensity : 0f;
            float endLight = opening ? 1.8f : 0.25f;

            if (wellTopLidCollider != null && opening)
                wellTopLidCollider.enabled = false;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = t * t * (3f - 2f * t);
                if (leftHingePivot != null)
                    leftHingePivot.localRotation = Quaternion.Slerp(startL, endL, eased);
                if (rightHingePivot != null)
                    rightHingePivot.localRotation = Quaternion.Slerp(startR, endR, eased);
                if (deepGlowLight != null)
                    deepGlowLight.intensity = Mathf.Lerp(startLight, endLight, eased);
                yield return null;
            }

            if (leftHingePivot != null) leftHingePivot.localRotation = endL;
            if (rightHingePivot != null) rightHingePivot.localRotation = endR;
            if (wellTopLidCollider != null)
                wellTopLidCollider.enabled = !opening;
            if (deepGlowLight != null)
                deepGlowLight.intensity = endLight;

            IsAnimating = false;
            swingRoutine = null;
        }

        private GameObject SpawnSoulWispObject(out Material wispMat, out Light wispLight)
        {
            EnsureRuntimeDepthMaterial();
            if (runtimeDepthMaterial != null)
                runtimeDepthMaterial.SetFloat("_WaterGlowStrength", 2.15f);

            GameObject wisp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            wisp.name = "MiraSoulWisp";
            var col = wisp.GetComponent<Collider>();
            if (col != null) Destroy(col);

            wisp.transform.position = new Vector3(0f, 0.55f, 0f);
            wisp.transform.localScale = new Vector3(0.36f, 0.54f, 0.36f);

            wispMat = soulWispMaterial;
            var rend = wisp.GetComponent<MeshRenderer>();
            if (rend != null && wispMat != null) rend.sharedMaterial = wispMat;

            wispLight = wisp.AddComponent<Light>();
            wispLight.type = LightType.Point;
            wispLight.color = new Color(0.76f, 0.92f, 1.0f);
            wispLight.intensity = 4.6f;
            wispLight.range = 13f;
            wispLight.shadows = LightShadows.None;
            return wisp;
        }

        private IEnumerator SoulReleaseRoutine(GameObject wisp, Material wispMat, Light wispLight)
        {
            float duration = 4.6f;
            float elapsed = 0f;
            float nextTrailTime = 0.08f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                // Smooth graceful rise from deep well mouth up into the night sky
                float y = Mathf.Lerp(0.55f, 11.8f, t * t * 0.65f + t * 0.35f);
                float swayX = Mathf.Sin(elapsed * 2.6f) * 0.28f * (1f - t * 0.45f);
                float swayZ = Mathf.Cos(elapsed * 2.1f) * 0.28f * (1f - t * 0.45f);
                wisp.transform.position = new Vector3(swayX, y, swayZ);

                float scale = Mathf.Lerp(0.42f, 0.05f, t);
                wisp.transform.localScale = new Vector3(scale, scale * 1.45f, scale);
                wispLight.intensity = Mathf.Lerp(4.6f, 0f, t);

                if (elapsed >= nextTrailTime && t < 0.82f)
                {
                    nextTrailTime = elapsed + 0.14f;
                    StartCoroutine(SpawnTrailSpark(wisp.transform.position, wispMat));
                }

                if (runtimeDepthMaterial != null)
                    runtimeDepthMaterial.SetFloat("_WaterGlowStrength", Mathf.Lerp(2.15f, 0.32f, t));
                yield return null;
            }

            ActiveSoulWisp = null;
            Destroy(wisp);
            soulRoutine = null;
        }

        private IEnumerator SpawnTrailSpark(Vector3 origin, Material mat)
        {
            GameObject spark = GameObject.CreatePrimitive(PrimitiveType.Cube);
            spark.name = "SoulSpark";
            var col = spark.GetComponent<Collider>();
            if (col != null) Destroy(col);

            spark.transform.position = origin + new Vector3(Random.Range(-0.18f, 0.18f), Random.Range(-0.12f, 0.05f), Random.Range(-0.18f, 0.18f));
            spark.transform.rotation = Random.rotation;
            var r = spark.GetComponent<MeshRenderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;

            float life = 0.85f;
            float e = 0f;
            Vector3 drift = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.4f, 1.1f), Random.Range(-0.3f, 0.3f));
            while (e < life)
            {
                e += Time.deltaTime;
                float u = e / life;
                spark.transform.position += drift * Time.deltaTime;
                float s = Mathf.Lerp(0.09f, 0.005f, u);
                spark.transform.localScale = new Vector3(s, s, s);
                yield return null;
            }
            Destroy(spark);
        }
    }
}
