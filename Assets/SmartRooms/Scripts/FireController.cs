
using UnityEngine;

[RequireComponent(typeof(ParticleSystem))]
public class FireController : MonoBehaviour
{
    private ParticleSystem fireParticles;

    public Light fireLight;

    void Awake()
    {
        fireParticles = GetComponent<ParticleSystem>();
    }

    public void TurnOn()
    {
        fireParticles.Play();

        if (fireLight != null)
            fireLight.enabled = true;
    }

    public void TurnOff()
    {
        fireParticles.Stop(
            true,
            ParticleSystemStopBehavior.StopEmittingAndClear
        );

        if (fireLight != null)
            fireLight.enabled = false;
    }

    public void Toggle()
    {
        if (fireParticles.isPlaying)
            TurnOff();
        else
            TurnOn();
    }
}
