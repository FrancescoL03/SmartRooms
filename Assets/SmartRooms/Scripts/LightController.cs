
using UnityEngine;

public class LightController : MonoBehaviour
{
    public Light targetLight;

    public void TurnOn()
    {
        targetLight.enabled = true;
    }

    public void TurnOff()
    {
        targetLight.enabled = false;
    }

    public void Toggle()
    {
        targetLight.enabled = !targetLight.enabled;
    }
}
