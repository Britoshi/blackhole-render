using UnityEngine;

public class ScreenSpaceOrbit : MonoBehaviour
{
    public Transform target;
    public float orbitSpeed = 20.0f; 
    public float orbitRadius = 1000.0f;



    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        // setting the initial position where the camera starts
        transform.position = new Vector3(0,100, -orbitRadius);
    }

    // Update is called once per frame
    void Update()
    {
        //                      position          rotating axis  speed  
        transform.RotateAround(new Vector3(0,0,0), Vector3.up, orbitSpeed * Time.deltaTime);
        Shader.SetGlobalFloat("_CameraZAngle", transform.eulerAngles.z);
        
    }
}
