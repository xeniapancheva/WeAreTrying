using System.Collections.Generic;
using UnityEngine;

public class TriggerSequences : MonoBehaviour
{
    [Header("Customization")]
    [SerializeField] private bool isPhysical = false;
    [SerializeField] private bool selfDestructs = false;
    [SerializeField] private bool playerOnly = true;

    [Header("Triggers")]
    [SerializeField] private List<Trigger> triggers = new List<Trigger>();

    private bool consumed = false;
    private int lastTriggeredFrame = -1;

    private void OnTriggerEnter(Collider other)
    {
        if (isPhysical && (!playerOnly || other.CompareTag("Player")))
            AddTriggers();
    }

    private bool HasCriticalTriggers()
    {
        for (int i = 0; i < triggers.Count; i++)
        {
            TriggerType t = triggers[i].triggerType;
            if (t != TriggerType.DisplayDialogue &&
                t != TriggerType.Wait &&
                t != TriggerType.PlaySound &&
                t != TriggerType.GlitchEffect)
            {
                return true;
            }
        }
        return false;
    }

    public void AddTriggers()
    {
        if (consumed || MainManager.Instance == null) return;
        if (lastTriggeredFrame == Time.frameCount) return;

        bool critical = isPhysical || selfDestructs || HasCriticalTriggers();
        if (!critical && MainManager.Instance.IsExecutingTriggers) return;

        lastTriggeredFrame = Time.frameCount;

        foreach (Trigger trigger in triggers)
            MainManager.Instance.AddTrigger(trigger);

        if (selfDestructs)
        {
            consumed = true;
            Destroy(gameObject);
        }
    }
}