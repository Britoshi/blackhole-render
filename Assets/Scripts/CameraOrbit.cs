using UnityEngine;

public class CameraOrbit : MonoBehaviour
{
    public Transform target;
    public float distance = 10f;
    public float orbitSpeed = 3f;

    private float yaw;
    private float pitch = 20f;

    void LateUpdate()
    {
        if (target == null) return;

        // Hold left mouse button and drag to orbit.
        if (Input.GetMouseButton(0))
        {
            yaw += Input.GetAxis("Mouse X") * orbitSpeed;
            pitch -= Input.GetAxis("Mouse Y") * orbitSpeed;
            pitch = Mathf.Clamp(pitch, -80f, 80f);
        }

        // Scroll to zoom in or out.
        distance = Mathf.Clamp(distance - Input.mouseScrollDelta.y * 2f, 2f, 30f);

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        transform.position = target.position - rotation * Vector3.forward * distance;
        transform.rotation = rotation;
    }
}
