using System.Collections;
using UnityEngine;

namespace Ashgrove.Adaptive
{
    /// <summary>
    /// Controls the 3D hinged iron-bound wooden hatch lid on top of the village well:
    /// - Smoothly opens and closes like a trapdoor/hatch around its northern hinge pivot.
    /// - Displays/hides the heavy iron padlock & lock chain when locked/unlocked.
    /// - Toggles the well's blocking top collider so the player sees into the raycasted deep shaft when open.
    /// - Plays the luminous soul-release effect rising from the well depths in the True Ending.
    /// </summary>
    public class WellHatchController : MonoBehaviour
    {
        public bool IsOpen { get; private set; }
        public bool IsLocked { get; private set; } = true;
        public bool IsAnimating { get; private set; }

        public Interactable HatchInteractable { get; private set; }

        private Transform hingePivot;
        private GameObject padlockGroup;
        private Collider wellTopLidCollider;
        private Material depthMaterial;
        private Light deepGlowLight;
        private AudioClip creakClip;
        private AudioClip unlockClip;

        private const float ClosedAngleX = 0f;
        private const float OpenAngleX = 106f;

        private Coroutine swingRoutine;
        private Coroutine soulRoutine;

        public void Initialize(
            Transform hinge,
            GameObject padlock,
            Collider lidCol,
            Material depthMat,
            Light glowLight,
            Interactable interactable,
            AudioClip creak,
            AudioClip unlock)
        {
            hingePivot = hinge;
            padlockGroup = padlock;
            wellTopLidCollider = lidCol;
            depthMaterial = depthMat;
            deepGlowLight = glowLight;
            HatchInteractable = interactable;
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
            if (hingePivot == null) return;
            IsOpen = open;

            if (playSound && creakClip != null && MainManager.Instance != null)
                MainManager.Instance.PlayEffect(creakClip);

            if (swingRoutine != null) StopCoroutine(swingRoutine);
            swingRoutine = StartCoroutine(SwingHatchRoutine(open ? OpenAngleX : ClosedAngleX, Mathf.Max(0.05f, duration)));
        }

        public void ToggleOpen(float duration = 0.85f)
        {
            if (IsLocked) return;
            SetOpen(!IsOpen, duration, true);
        }

        public void PlaySoulReleaseEffect()
        {
            if (soulRoutine != null) StopCoroutine(soulRoutine);
            soulRoutine = StartCoroutine(SoulReleaseRoutine());
        }

        private void ApplyInstantState()
        {
            if (hingePivot != null)
                hingePivot.localRotation = Quaternion.Euler(IsOpen ? OpenAngleX : ClosedAngleX, 0f, 0f);
            if (padlockGroup != null)
                padlockGroup.SetActive(IsLocked);
            if (wellTopLidCollider != null)
                wellTopLidCollider.enabled = !IsOpen;
            if (deepGlowLight != null)
                deepGlowLight.intensity = IsOpen ? 1.8f : 0.25f;
        }

        private IEnumerator SwingHatchRoutine(float targetAngleX, float duration)
        {
            IsAnimating = true;
            Quaternion startRot = hingePivot.localRotation;
            Quaternion endRot = Quaternion.Euler(targetAngleX, 0f, 0f);

            float startLight = deepGlowLight != null ? deepGlowLight.intensity : 0f;
            float endLight = IsOpen ? 1.8f : 0.25f;

            if (wellTopLidCollider != null && IsOpen)
                wellTopLidCollider.enabled = false;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                // Smooth heavy-iron hinge easing
                float eased = t * t * (3f - 2f * t);
                hingePivot.localRotation = Quaternion.Slerp(startRot, endRot, eased);
                if (deepGlowLight != null)
                    deepGlowLight.intensity = Mathf.Lerp(startLight, endLight, eased);
                yield return null;
            }

            hingePivot.localRotation = endRot;
            if (wellTopLidCollider != null)
                wellTopLidCollider.enabled = !IsOpen;
            if (deepGlowLight != null)
                deepGlowLight.intensity = endLight;

            IsAnimating = false;
            swingRoutine = null;
        }

        private IEnumerator SoulReleaseRoutine()
        {
            // Brighten the water glow inside the well and send a cold pale-white soul wisp ascending into the night sky
            if (depthMaterial != null)
                depthMaterial.SetFloat("_WaterGlowStrength", 1.85f);

            GameObject wisp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            wisp.name = "MiraSoulWisp";
            var col = wisp.GetComponent<Collider>();
            if (col != null) Destroy(col);

            wisp.transform.position = new Vector3(0f, 0.70f, 0f);
            wisp.transform.localScale = new Vector3(0.38f, 0.52f, 0.38f);

            Shader ps1 = Shader.Find("PS1/Lit");
            Material wispMat = new Material(ps1 != null ? ps1 : Shader.Find("Universal Render Pipeline/Lit"));
            wispMat.SetColor("_BaseColor", new Color(0.80f, 0.92f, 1f, 1f));
            wispMat.SetColor("_EmissionColor", new Color(0.85f, 0.95f, 1.0f, 1f) * 2.2f);
            var rend = wisp.GetComponent<MeshRenderer>();
            if (rend != null) rend.sharedMaterial = wispMat;

            Light wispLight = wisp.AddComponent<Light>();
            wispLight.type = LightType.Point;
            wispLight.color = new Color(0.75f, 0.90f, 1.0f);
            wispLight.intensity = 4.2f;
            wispLight.range = 11f;
            wispLight.shadows = LightShadows.None;

            float duration = 4.5f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float y = Mathf.Lerp(0.75f, 11.5f, t * t * 0.7f + t * 0.3f);
                float swayX = Mathf.Sin(elapsed * 2.8f) * 0.25f * (1f - t * 0.5f);
                float swayZ = Mathf.Cos(elapsed * 2.3f) * 0.25f * (1f - t * 0.5f);
                wisp.transform.position = new Vector3(swayX, y, swayZ);

                float scale = Mathf.Lerp(0.42f, 0.04f, t);
                wisp.transform.localScale = new Vector3(scale, scale * 1.4f, scale);
                wispLight.intensity = Mathf.Lerp(4.2f, 0f, t);

                if (depthMaterial != null)
                    depthMaterial.SetFloat("_WaterGlowStrength", Mathf.Lerp(1.85f, 0.35f, t));
                yield return null;
            }

            Destroy(wisp);
            Destroy(wispMat);
            soulRoutine = null;
        }
    }
}
