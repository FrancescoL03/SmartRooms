
using UnityEngine;

public class WaterController : MonoBehaviour
{
    private ParticleSystem waterFlow;

    void Awake()
    {
        waterFlow = GetComponent<ParticleSystem>();
    }

    public void TurnOn()
    {
        waterFlow.Play();
    }

    public void TurnOff()
    {
        waterFlow.Stop(
            true,
            ParticleSystemStopBehavior.StopEmittingAndClear
        );
    }

    public void Toggle()
    {
        if (waterFlow.isPlaying)
            TurnOff();
        else
            TurnOn();
    }
}
