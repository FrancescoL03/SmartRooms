
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

public class FreeCameraController : MonoBehaviour
{
    public float movementSpeed = 2f;
    public float fastMultiplier = 3f;
    public float mouseSensitivity = 0.15f;

    private float yaw;
    private float pitch;

    [SerializeField] private TMP_InputField commandInput;

    void Start()
    {
        yaw = transform.eulerAngles.y;
        pitch = Mathf.DeltaAngle(0, transform.eulerAngles.x);
    }

    void Update()
    {
        if (commandInput != null && commandInput.isFocused)
            return;

        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        if (keyboard == null || mouse == null)
            return;

        float speed = movementSpeed;

        if (keyboard.leftShiftKey.isPressed)
            speed *= fastMultiplier;

        Vector3 movement = Vector3.zero;

        if (keyboard.wKey.isPressed)
            movement += transform.forward;

        if (keyboard.sKey.isPressed)
            movement -= transform.forward;

        if (keyboard.aKey.isPressed)
            movement -= transform.right;

        if (keyboard.dKey.isPressed)
            movement += transform.right;

        if (keyboard.eKey.isPressed)
            movement += Vector3.up;

        if (keyboard.qKey.isPressed)
            movement -= Vector3.up;

        transform.position += movement.normalized
            * speed * Time.deltaTime;

        if (mouse.rightButton.isPressed)
        {
            Vector2 delta = mouse.delta.ReadValue();

            yaw += delta.x * mouseSensitivity;
            pitch -= delta.y * mouseSensitivity;

            pitch = Mathf.Clamp(pitch, -89f, 89f);

            transform.rotation = Quaternion.Euler(
                pitch, yaw, 0
            );
        }

        float scroll = mouse.scroll.ReadValue().y;

        Camera cam = GetComponent<Camera>();

        if (cam != null && cam.orthographic)
        {
            cam.orthographicSize = Mathf.Clamp(
                cam.orthographicSize - scroll * 0.002f,
                0.2f, 30f
            );
        }
        else
        {
            transform.position +=
                transform.forward * scroll * 0.002f;
        }
    }
}
