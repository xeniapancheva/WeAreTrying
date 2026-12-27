using System.Collections;
using UnityEngine;

/// <summary>
/// Gentle candle/lamp flicker with hooks for scripted horror beats
/// (call TurnOff / FlickerOut / FlickerBurst from UnityEvents or Custom triggers).
/// </summary>
[RequireComponent(typeof(Light))]
public class LightFlicker : MonoBehaviour
{
    [Header("Flicker")]
    [SerializeField] private float baseIntensity = 0f;
    [SerializeField, Range(0f, 1f)] private float flickerAmount = 0.15f;
    [SerializeField] private float flickerSpeed = 6f;
    [SerializeField] private bool startOn = true;

    [Header("Optional")]
    [Tooltip("Object shown only while the light is on (e.g. a glowing lamp glass).")]
    [SerializeField] private GameObject glowObject;
    [SerializeField] private AudioSource buzzSource;

    private Light targetLight;
    private float noiseSeed;
    private bool isOn;
    private Coroutine routine;

    public bool IsOn => isOn;
    public float BaseIntensity => baseIntensity;

    private void Awake()
    {
        targetLight = GetComponent<Light>();
        if (baseIntensity <= 0f) baseIntensity = targetLight.intensity;
        noiseSeed = Random.value * 100f;
        SetOn(startOn);
    }

    private void Update()
    {
        if (!isOn || routine != null) return;
        float n = Mathf.PerlinNoise(noiseSeed, Time.time * flickerSpeed);
        targetLight.intensity = baseIntensity * (1f - flickerAmount + flickerAmount * 2f * n);
    }

    public void TurnOn()
    {
        if (routine != null) { StopCoroutine(routine); routine = null; }
        SetOn(true);
    }

    public void TurnOff()
    {
        if (routine != null) { StopCoroutine(routine); routine = null; }
        SetOn(false);
    }

    /// <summary>Stutters for a moment, then goes dark.</summary>
    public void FlickerOut(float duration)
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Stutter(duration, false));
    }

    /// <summary>Stutters for a moment, then comes back on.</summary>
    public void FlickerBurst(float duration)
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Stutter(duration, true));
    }

    private IEnumerator Stutter(float duration, bool endOn)
    {
        float t = 0f;
        while (t < duration)
        {
            SetOn(Random.value > 0.45f);
            targetLight.intensity = baseIntensity * Random.Range(0.2f, 1.2f);
            float wait = Random.Range(0.03f, 0.12f);
            t += wait;
            yield return new WaitForSeconds(wait);
        }
        routine = null;
        SetOn(endOn);
    }

    private void SetOn(bool on)
    {
        isOn = on;
        if (targetLight == null) targetLight = GetComponent<Light>();
        targetLight.enabled = on;
        if (on) targetLight.intensity = baseIntensity;
        if (glowObject != null) glowObject.SetActive(on);
        if (buzzSource != null)
        {
            if (on && !buzzSource.isPlaying) buzzSource.Play();
            else if (!on) buzzSource.Stop();
        }
    }
}
