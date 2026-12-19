using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

public class CameraManager : MonoBehaviour
{
    [SerializeField] private Camera overviewCamera;
    [SerializeField] private Camera robotCamera;

    [SerializeField] private TMP_InputField commandInput;

    private bool robotView = false;

    private void Start()
    {
        UpdateCamera();
    }

    private void Update()
    {
        // Ignora la scorciatoia mentre l'utente scrive
        if (commandInput != null && commandInput.isFocused)
            return;

        if (Keyboard.current != null &&
            Keyboard.current.cKey.wasPressedThisFrame)
        {
            SwitchCamera();
        }
    }

    public void SwitchCamera()
    {
        robotView = !robotView;
        UpdateCamera();
    }

    private void UpdateCamera()
    {
        overviewCamera.enabled = !robotView;
        robotCamera.enabled = robotView;
    }
}