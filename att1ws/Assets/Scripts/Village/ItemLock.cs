using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Adapter between an Interactable and the MainManager inventory:
/// runs different events depending on whether the player carries the required item.
/// Typical use: Interactable.onInteraction -> ItemLock.TryUse,
/// onUnlock -> BinaryMovement.Interact (+ a TriggerSequences with a line of dialogue),
/// onLocked -> TriggerSequences ("It's locked."), onUseUnlocked -> BinaryMovement.Interact.
/// </summary>
public class ItemLock : MonoBehaviour
{
    [Header("Requirement")]
    [SerializeField] private string requiredItem = "Key";
    [SerializeField] private bool consumeItem = true;
    [Tooltip("If true, the lock stays open after the first successful use.")]
    [SerializeField] private bool staysUnlocked = true;

    [Header("Events")]
    [SerializeField] private UnityEvent onUnlock;
    [SerializeField] private UnityEvent onLocked;
    [SerializeField] private UnityEvent onUseUnlocked;

    public bool IsUnlocked { get; private set; }

    public void SetUnlockedSilent(bool unlocked)
    {
        IsUnlocked = unlocked;
    }

    public void TryUse()
    {
        if (IsUnlocked)
        {
            onUseUnlocked?.Invoke();
            return;
        }

        MainManager manager = MainManager.Instance;
        if (manager != null && manager.HasItem(requiredItem))
        {
            if (consumeItem) manager.RemoveItem(requiredItem);
            IsUnlocked = staysUnlocked;
            onUnlock?.Invoke();
        }
        else
        {
            onLocked?.Invoke();
        }
    }
}
