// [DefaultExecutionOrder(-100)]
// public class CameraOrbit : MonoBehaviour
// using UnityEngine;

// public class CameraOrbit : MonoBehaviour
// {
//     public Transform target;
//     public float distance = 10f;
//     public float orbitSpeed = 3f;

//     private float yaw;
//     private float pitch = 20f;

//     void LateUpdate()
//     {
//         if (target == null) return;

//         // Hold left mouse button and drag to orbit.
//         if (Input.GetMouseButton(0))
//         {
//             yaw += Input.GetAxis("Mouse X") * orbitSpeed;
//             pitch -= Input.GetAxis("Mouse Y") * orbitSpeed;
//             pitch = Mathf.Clamp(pitch, -80f, 80f);
//         }

//         // Scroll to zoom in or out.
//         distance = Mathf.Clamp(distance - Input.mouseScrollDelta.y * 2f, 2f, 30f);

//         Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
//         transform.position = target.position - rotation * Vector3.forward * distance;
//         transform.rotation = rotation;
//     }
// }


// using UnityEngine;
// using UnityEngine.InputSystem;

// [DefaultExecutionOrder(-100)]
// public class CameraOrbit : MonoBehaviour
// {
//     public Transform target;
//     // public float distance = 10f;
//     // public float orbitSpeed = 3f;
//     public float orbitSpeed = 0.15f;   // degrees per pixel
//     public float pitch = 15f;          // was private, 20

//     private float yaw;
//     private float pitch = 20f;

//     void LateUpdate()
//     {
//         if (target == null) return;

//         // Hold left mouse button and drag to orbit.
//         if (Mouse.current != null && Mouse.current.leftButton.isPressed)
//         {
//             Vector2 mouseDelta = Mouse.current.delta.ReadValue();

//             // yaw += mouseDelta.x * orbitSpeed * Time.deltaTime;
//             // pitch -= mouseDelta.y * orbitSpeed * Time.deltaTime;
//             yaw   += mouseDelta.x * orbitSpeed;
//             pitch -= mouseDelta.y * orbitSpeed;

//             pitch = Mathf.Clamp(pitch, -80f, 80f);
//         }

//         // Scroll to zoom.
//         if (Mouse.current != null)
//         {
//             float scroll = Mouse.current.scroll.ReadValue().y;

//             distance = Mathf.Clamp(
//                 distance - scroll * 0.01f,
//                 2f,
//                 30f
//             );
//         }

//         Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);

//         transform.position =
//             target.position - rotation * Vector3.forward * distance;

//         transform.rotation = rotation;
//     }
// }

using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-100)]
public class CameraOrbit : MonoBehaviour
{
    public Transform target;
    public float distance = 10f;
    public float orbitSpeed = 0.15f;   // degrees per pixel

    public float yaw;
    public float pitch = 15f;         // positive = camera above the disk plane

    void LateUpdate()
    {
        if (target == null) return;

        // Hold left mouse button and drag to orbit.
        if (Mouse.current != null && Mouse.current.leftButton.isPressed)
        {
            Vector2 mouseDelta = Mouse.current.delta.ReadValue();

            yaw   += mouseDelta.x * orbitSpeed;
            pitch -= mouseDelta.y * orbitSpeed;

            // pitch = Mathf.Clamp(pitch, -80f, 80f);
            pitch = Mathf.Clamp(pitch, -89f, 89f);
        }

        // Scroll to zoom.
        if (Mouse.current != null)
        {
            float scroll = Mouse.current.scroll.ReadValue().y;

            distance = Mathf.Clamp(
                distance - scroll * 0.01f,
                3f,
                30f
            );
        }

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);

        transform.position =
            target.position - rotation * Vector3.forward * distance;

        transform.rotation = rotation;
    }
}