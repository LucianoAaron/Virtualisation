using UnityEngine;

public class FreeCameraController : MonoBehaviour
{
    public float moveSpeed = 10f;
    public float lookSpeed = 2f;

    float rotationX = 0f;
    float rotationY = 0f;

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked; // Cache et bloque la souris au centre
    }

    void Update()
    {
        // Rotation à la souris
        rotationX += Input.GetAxis("Mouse X") * lookSpeed;
        rotationY -= Input.GetAxis("Mouse Y") * lookSpeed;
        rotationY = Mathf.Clamp(rotationY, -90f, 90f);

        transform.localRotation = Quaternion.Euler(rotationY, rotationX, 0);

        // Déplacement ZQSD ou WASD
        float moveX = Input.GetAxis("Horizontal"); // A/D
        float moveZ = Input.GetAxis("Vertical");   // W/S

        Vector3 move = transform.right * moveX + transform.forward * moveZ;
        transform.position += move * moveSpeed * Time.deltaTime;

        // Zoom avec molette (facultatif)
        if (Input.GetKey(KeyCode.E)) transform.position += transform.up * moveSpeed * Time.deltaTime;
        if (Input.GetKey(KeyCode.Q)) transform.position -= transform.up * moveSpeed * Time.deltaTime;

        // Appuie sur Échap pour relâcher la souris
        if (Input.GetKeyDown(KeyCode.Escape))
            Cursor.lockState = CursorLockMode.None;
    }
}
