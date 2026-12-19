using UnityEngine;

public class DoorController : MonoBehaviour
{
    public float openAngle = 90f;
    public float rotationSpeed = 120f;

    private Quaternion closedRotation;
    private Quaternion openRotation;
    private Quaternion targetRotation;

    private bool isOpen = false;

    // Requested state and actual completion of the rotation.
    public bool IsOpen => isOpen;
    public bool IsAtTarget => Quaternion.Angle(
        transform.localRotation, targetRotation) <= 0.1f;

    void Awake()
    {
        closedRotation = transform.localRotation;

        openRotation = closedRotation *
            Quaternion.Euler(0, openAngle, 0);

        targetRotation = closedRotation;
    }

    void Update()
    {
        transform.localRotation = Quaternion.RotateTowards(
            transform.localRotation,
            targetRotation,
            rotationSpeed * Time.deltaTime
        );
    }

    public void Open()
    {
        targetRotation = openRotation;
        isOpen = true;
    }

    public void Close()
    {
        targetRotation = closedRotation;
        isOpen = false;
    }

    public void Toggle()
    {
        if (isOpen)
            Close();
        else
            Open();
    }
}
