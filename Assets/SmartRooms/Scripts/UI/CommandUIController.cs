using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CommandUIController : MonoBehaviour
{
    [SerializeField] private TMP_InputField commandInput;
    [SerializeField] private Button executeButton;
    [SerializeField] private CommandManager commandManager;

    private int lastSubmitFrame = -1;

    private void OnEnable()
    {
        if (commandInput == null || executeButton == null ||
            commandManager == null)
        {
            Debug.LogError("CommandUIController: missing references!");
            if (executeButton != null)
                executeButton.interactable = false;
            enabled = false;
            return;
        }

        executeButton.onClick.AddListener(SubmitCommand);
        commandInput.onSubmit.AddListener(OnInputSubmit);
        RefreshButton();
    }

    private void OnDisable()
    {
        if (executeButton != null)
        {
            executeButton.onClick.RemoveListener(SubmitCommand);
            executeButton.interactable = false;
        }

        if (commandInput != null)
            commandInput.onSubmit.RemoveListener(OnInputSubmit);
    }

    private void Update()
    {
        RefreshButton();
    }

    private bool CanExecute()
    {
        return commandManager.isActiveAndEnabled &&
            commandManager.validator != null &&
            commandManager.validator.recognizer != null &&
            commandManager.validator.recognizer.IsReady &&
            commandManager.robot != null &&
            commandManager.robot.isActiveAndEnabled &&
            !commandManager.robot.IsBusy &&
            commandManager.Status != CommandManager.CommandStatus.Executing &&
            !string.IsNullOrWhiteSpace(commandInput.text);
    }

    private void RefreshButton()
    {
        executeButton.interactable = CanExecute();
    }

    private void OnInputSubmit(string text)
    {
        SubmitCommand();
    }

    public void SubmitCommand()
    {
        if (!isActiveAndEnabled || !CanExecute() ||
            lastSubmitFrame == Time.frameCount)
            return;

        lastSubmitFrame = Time.frameCount;

        string query = commandInput.text.Trim();
        commandManager.ExecuteCommand(query);

        // Lasciamo il testo visibile come riferimento per l'utente.
        RefreshButton();
    }
}
