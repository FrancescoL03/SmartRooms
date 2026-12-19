using TMPro;
using UnityEngine;

public class CommandStatusUI : MonoBehaviour
{
    [SerializeField] private CommandManager commandManager;
    [SerializeField] private TMP_Text statusText;

    private static readonly Color Green = new Color32(74, 222, 128, 255);
    private static readonly Color Amber = new Color32(251, 191, 36, 255);
    private static readonly Color Blue = new Color32(147, 197, 253, 255);
    private static readonly Color Red = new Color32(252, 165, 165, 255);

    private void Update()
    {
        if (statusText == null)
            return;

        if (commandManager == null || !commandManager.isActiveAndEnabled ||
            commandManager.validator == null ||
            commandManager.validator.recognizer == null)
        {
            Show("Failed: AI unavailable", Red);
            return;
        }

        if (!commandManager.validator.recognizer.IsReady)
        {
            Show("Initializing AI...", Amber);
            return;
        }

        if (commandManager.robot == null ||
            !commandManager.robot.isActiveAndEnabled)
        {
            Show("Failed: robot unavailable", Red);
            return;
        }

        Color color;
        switch (commandManager.Status)
        {
            case CommandManager.CommandStatus.Executing:
                color = Blue;
                break;
            case CommandManager.CommandStatus.Rejected:
                color = Amber;
                break;
            case CommandManager.CommandStatus.Failed:
                color = Red;
                break;
            case CommandManager.CommandStatus.Initializing:
                color = Amber;
                break;
            default:
                color = Green;
                break;
        }

        Show(commandManager.StatusMessage, color);
    }

    private void Show(string message, Color color)
    {
        if (statusText.text != message)
            statusText.text = message;

        if (statusText.color != color)
            statusText.color = color;
    }
}
