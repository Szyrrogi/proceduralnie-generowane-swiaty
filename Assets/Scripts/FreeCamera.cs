using UnityEngine;


public class FreeCamera : MonoBehaviour
{
    [Header("Ruch")]
    [Min(0f)] public float speed = 10f;
    [Min(1f)] public float sprintMultiplier = 3f; 

    [Header("Mysz")]
    [Min(0f)] public float mouseSensitivity = 2f; 
    public bool lockCursor = true; 

    private float pitch; 
    private float yaw; 

    void Start()
    {
        Vector3 angles = transform.eulerAngles; 
        pitch = angles.x > 180f ? angles.x - 360f : angles.x;
        yaw = angles.y;

        if (lockCursor)
            SetCursorLocked(true);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
            SetCursorLocked(false);
        else if (lockCursor && Input.GetMouseButtonDown(0))
            SetCursorLocked(true);

      
        if (Cursor.lockState == CursorLockMode.Locked || Input.GetMouseButton(1))
        {
            yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
            pitch -= Input.GetAxis("Mouse Y") * mouseSensitivity;
            pitch = Mathf.Clamp(pitch, -89f, 89f);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        Vector3 direction = Vector3.zero;
        if (Input.GetKey(KeyCode.W)) direction += transform.forward;
        if (Input.GetKey(KeyCode.S)) direction -= transform.forward;
        if (Input.GetKey(KeyCode.D)) direction += transform.right;
        if (Input.GetKey(KeyCode.A)) direction -= transform.right;
        if (Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.E)) direction += Vector3.up;
        if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.Q)) direction -= Vector3.up;

        float v = speed;
        if (Input.GetKey(KeyCode.LeftShift)) v *= sprintMultiplier;

        transform.position += direction.normalized * v * Time.deltaTime;
    }

    private void SetCursorLocked(bool locked) 
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
