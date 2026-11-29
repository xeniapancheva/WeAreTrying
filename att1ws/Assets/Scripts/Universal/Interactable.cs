using UnityEngine;
using UnityEngine.Events;

public class Interactable : MonoBehaviour
{
    [SerializeField] private string prompt;
    [SerializeField] private UnityEvent onInteraction;

    private Outline outline;
    private System.Action overrideAction;

    public string Prompt => prompt;
    public static event System.Action<Interactable> OnAnyInteracted;

    private void Start()
    {
        outline = GetComponent<Outline>();
        SetFocused(false);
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
        if (outline != null) outline.enabled = b;
        if (b) MainManager.Instance.SetPrompt(prompt, Color.white, false, false);
        else MainManager.Instance.SetPrompt("", Color.white, false, false);
    }
}