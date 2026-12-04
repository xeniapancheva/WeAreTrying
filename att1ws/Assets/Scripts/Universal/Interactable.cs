using UnityEngine;
using UnityEngine.Events;

public class Interactable : MonoBehaviour
{
    [SerializeField] private string prompt;
    [SerializeField] private UnityEvent onInteraction;

    private Outline outline;
    private System.Action overrideAction;

    private bool isFocused;
    private bool proximityHighlightEnabled = true;
    private Color baseOutlineColor = new Color(1f, 0.94f, 0.76f, 1f);
    private float baseOutlineWidth = 5f;
    private float nextProximityCheckTime;
    private bool passiveGlowActive;

    private const float PassiveHighlightDistance = 4.2f;

    public string Prompt => prompt;
    public static event System.Action<Interactable> OnAnyInteracted;

    private void Start()
    {
        outline = GetComponent<Outline>();

        // Keep generic doors/shutters clean from afar; gently highlight nearby story items, notes, keys, props, bell, hatch, grave, etc.
        string n = gameObject.name;
        if (n == "Door" || n == "Shutter" || n == "GateLeaf" || n == "Car")
            proximityHighlightEnabled = false;

        var childRend = GetComponentInChildren<Renderer>();
        if (outline == null && proximityHighlightEnabled && childRend != null && !childRend.isPartOfStaticBatch)
        {
            outline = gameObject.AddComponent<Outline>();
            outline.OutlineColor = new Color(1f, 0.92f, 0.72f, 1f);
            outline.OutlineWidth = 3.8f;
        }

        if (outline != null)
        {
            // Never render X-ray through walls or fog (OutlineVisible uses ZTest LessEqual!)
            outline.OutlineMode = Outline.Mode.OutlineVisible;
            baseOutlineColor = outline.OutlineColor;
            baseOutlineWidth = Mathf.Clamp(outline.OutlineWidth, 3.0f, 4.2f);
            outline.enabled = false;
        }

        SetFocused(false);
    }

    private void Update()
    {
        if (outline == null || !proximityHighlightEnabled || isFocused) return;
        if (MainManager.Instance == null || MainManager.Instance.Player == null) return;

        if (Time.time < nextProximityCheckTime && !passiveGlowActive) return;
        nextProximityCheckTime = Time.time + 0.15f;

        Transform playerT = MainManager.Instance.Player.transform;
        float distSqr = (playerT.position - transform.position).sqrMagnitude;
        bool withinRange = distSqr <= PassiveHighlightDistance * PassiveHighlightDistance;

        if (withinRange)
        {
            passiveGlowActive = true;
            if (!outline.enabled) outline.enabled = true;
            float dist01 = 1f - Mathf.Clamp01(Mathf.Sqrt(distSqr) / PassiveHighlightDistance);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.2f);
            Color c = baseOutlineColor;
            c.a = Mathf.Lerp(0.10f, 0.26f, pulse) * Mathf.Lerp(0.45f, 1.0f, dist01);
            outline.OutlineColor = c;
            outline.OutlineWidth = Mathf.Lerp(0.9f, 1.55f, pulse);
        }
        else if (passiveGlowActive)
        {
            passiveGlowActive = false;
            outline.enabled = false;
        }
    }

    public void SetProximityHighlight(bool enabled)
    {
        proximityHighlightEnabled = enabled;
        if (!enabled && !isFocused && outline != null)
        {
            passiveGlowActive = false;
            outline.enabled = false;
        }
    }

    public void SetPromptText(string newPrompt) => prompt = newPrompt;

    public void SetOverrideAction(System.Action action) => overrideAction = action;

    public void Interact()
    {
        SetFocused(false);
        OnAnyInteracted?.Invoke(this);
        if (overrideAction != null) overrideAction.Invoke();
        else onInteraction.Invoke();
    }

    public void SetFocused(bool b)
    {
        isFocused = b;
        if (outline != null)
        {
            if (b)
            {
                Color bright = baseOutlineColor;
                bright.a = 1f;
                outline.OutlineColor = bright;
                outline.OutlineWidth = baseOutlineWidth;
                outline.enabled = true;
            }
            else if (!proximityHighlightEnabled)
            {
                outline.enabled = false;
            }
            else
            {
                // Return to subtle proximity shimmer on next check
                passiveGlowActive = false;
                nextProximityCheckTime = 0f;
            }
        }
        if (b) MainManager.Instance.SetPrompt(prompt, Color.white, false, false);
        else MainManager.Instance.SetPrompt("", Color.white, false, false);
    }
}