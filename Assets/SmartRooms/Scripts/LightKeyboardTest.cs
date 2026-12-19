using UnityEngine;
using UnityEngine.InputSystem;

public class LightKeyboardTest : MonoBehaviour
{
    private LightController controller;

    public ScreenController screenController;
    public WaterController waterController;
    public ScreenController ovenController;
    public WaterController kitchenWaterController;
    public WaterController showerController;
    public FireController fireController;
    public ScreenController candleController;

    void Awake()
    {
        controller = GetComponent<LightController>();
    }

    void DebugKeyboardInput()
    {
        if (Keyboard.current == null)
            return;

        if (Keyboard.current.digit1Key.wasPressedThisFrame)
        {
            controller?.TurnOn();
            screenController?.TurnOn();
            waterController?.TurnOn();
            ovenController?.TurnOn();
            kitchenWaterController?.TurnOn();
            showerController?.TurnOn();
            fireController?.TurnOn();
            candleController?.TurnOn();
        }

        if (Keyboard.current.digit2Key.wasPressedThisFrame)
        {
            controller?.TurnOff();
            screenController?.TurnOff();
            waterController?.TurnOff();
            ovenController?.TurnOff();
            kitchenWaterController?.TurnOff();
            showerController?.TurnOff();
            fireController?.TurnOff();
            candleController?.TurnOff();
        }

        if (Keyboard.current.digit3Key.wasPressedThisFrame)
        {
            controller?.Toggle();
            screenController?.Toggle();
            waterController?.Toggle();
            ovenController?.Toggle();
            kitchenWaterController?.Toggle();
            showerController?.Toggle();
            fireController?.Toggle();
            candleController?.Toggle();
        }
    }
}
