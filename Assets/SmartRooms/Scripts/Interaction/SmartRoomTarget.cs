
using UnityEngine;
using UnityEngine.Events;

public class SmartRoomTarget : MonoBehaviour
{
    public string targetId;

    public Transform interactionPoint;
    public Transform alternateInteractionPoint;

    [Header("Available Actions")]

    public UnityEvent onTurnOn = new UnityEvent();
    public UnityEvent onTurnOff = new UnityEvent();

    public UnityEvent onOpen = new UnityEvent();
    public UnityEvent onClose = new UnityEvent();


    public bool ExecuteAction(string action)
    {
        UnityEvent selectedAction;

        switch (action)
        {
            case "TURN_ON":
                selectedAction = onTurnOn;
                break;

            case "TURN_OFF":
                selectedAction = onTurnOff;
                break;

            case "OPEN":
                selectedAction = onOpen;
                break;

            case "CLOSE":
                selectedAction = onClose;
                break;

            default:
                Debug.LogWarning(
                    "Unsupported action: " + action
                );

                return false;
        }

        if (selectedAction == null ||
            selectedAction.GetPersistentEventCount() == 0)
        {
            Debug.LogWarning(
                "Action not configured: " +
                targetId + " - " + action
            );

            return false;
        }

        for (int i = 0;
             i < selectedAction.GetPersistentEventCount();
             i++)
        {
            if (selectedAction.GetPersistentTarget(i) == null ||
                string.IsNullOrEmpty(
                    selectedAction.GetPersistentMethodName(i)) ||
                selectedAction.GetPersistentListenerState(i)
                    == UnityEventCallState.Off)
            {
                Debug.LogWarning(
                    "Invalid event configuration: " + targetId
                );

                return false;
            }
        }

        selectedAction.Invoke();

        Debug.Log(
            "ACTION DISPATCHED | " +
            targetId + " | " + action
        );

        return true;
    }
}
