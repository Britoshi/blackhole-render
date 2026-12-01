
using UnityEngine;
using UnityEngine.InputSystem;

public class ValidationCameraPresets : MonoBehaviour
{
    public float distance = 10f;

    void Update()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current.digit1Key.wasPressedThisFrame)
            SetView(5f, distance, 60f);

        if (Keyboard.current.digit2Key.wasPressedThisFrame)
            SetView(15f, distance, 60f);

        if (Keyboard.current.digit3Key.wasPressedThisFrame)
            SetView(45f, distance, 60f);

        if (Keyboard.current.digit4Key.wasPressedThisFrame)
            SetView(90f, distance, 60f);

        if (Keyboard.current.digit5Key.wasPressedThisFrame)
            SetView(45f, 3f, 30f);
    }

    void SetView(float angle, float radius, float fov)
    {
        float radians = angle * Mathf.Deg2Rad;

        transform.position = new Vector3(
            0f,
            radius * Mathf.Sin(radians),
            -radius * Mathf.Cos(radians)
        );

        Vector3 up = angle == 90f
            ? Vector3.forward
            : Vector3.up;

        transform.rotation = Quaternion.LookRotation(
            -transform.position.normalized, up);

        GetComponent<Camera>().fieldOfView = fov;

        Debug.Log($"Camera preset: {angle} degrees");
    }
}
