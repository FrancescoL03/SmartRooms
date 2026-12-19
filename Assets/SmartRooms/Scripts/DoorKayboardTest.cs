using UnityEngine;
using UnityEngine.InputSystem;

public class DoorKeyboardTest : MonoBehaviour
{
    private DoorController controller;

    void Awake()
    {
        controller = GetComponent<DoorController>();
    }

    void DebugKeyboardInput()
    {
        if (Keyboard.current == null)
            return;

        if (Keyboard.current.digit4Key.wasPressedThisFrame)
            controller.Open();

        if (Keyboard.current.digit5Key.wasPressedThisFrame)
            controller.Close();

        if (Keyboard.current.digit6Key.wasPressedThisFrame)
            controller.Toggle();
    }
}
