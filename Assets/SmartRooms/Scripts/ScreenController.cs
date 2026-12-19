
using UnityEngine;

public class ScreenController : MonoBehaviour
{
    public Material onMaterial;
    public Material offMaterial;
    public int materialIndex = 1;

    private MeshRenderer screenRenderer;
    private bool isOn;

    void Awake()
    {
        screenRenderer = GetComponent<MeshRenderer>();

        isOn = screenRenderer.sharedMaterials[materialIndex]
            == onMaterial;
    }

    private void SetScreenMaterial(Material material)
    {
        Material[] materials = screenRenderer.sharedMaterials;

        materials[materialIndex] = material;

        screenRenderer.sharedMaterials = materials;
    }

    public void TurnOn()
    {
        SetScreenMaterial(onMaterial);
        isOn = true;
    }

    public void TurnOff()
    {
        SetScreenMaterial(offMaterial);
        isOn = false;
    }

    public void Toggle()
    {
        if (isOn)
            TurnOff();
        else
            TurnOn();
    }
}
