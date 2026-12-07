using UnityEngine;

public class CameraController : MonoBehaviour
{
    public static bool IsDraggingObject = false;

    public float MoveSpeed = 8f;
    public float PanSpeed = 0.15f;
    public float ZoomSpeed = 6f;
    public float LookSensitivity = 2.0f;

    private float _yaw;
    private float _pitch;

    private void Start()
    {
        Vector3 angles = transform.eulerAngles;
        _yaw = angles.y;
        _pitch = angles.x;
    }

    private void Update()
    {
        bool canRotate = Input.GetMouseButton(1) || (Input.GetMouseButton(0) && !IsDraggingObject && GUIUtility.hotControl == 0);
        if (canRotate)
        {
            _yaw += Input.GetAxis("Mouse X") * LookSensitivity;
            _pitch -= Input.GetAxis("Mouse Y") * LookSensitivity;
            _pitch = Mathf.Clamp(_pitch, -89f, 89f);
            transform.eulerAngles = new Vector3(_pitch, _yaw, 0f);
        }

        if (Input.GetMouseButton(2))
        {
            float panX = -Input.GetAxis("Mouse X") * PanSpeed;
            float panY = -Input.GetAxis("Mouse Y") * PanSpeed;
            transform.position += (transform.right * panX + transform.up * panY);
        }

        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) > 0.001f)
        {
            transform.position += transform.forward * scroll * ZoomSpeed;
        }

        float speed = MoveSpeed * (Input.GetKey(KeyCode.LeftShift) ? 2.5f : 1f);
        Vector3 move = Vector3.zero;
        if (Input.GetKey(KeyCode.W)) move += transform.forward;
        if (Input.GetKey(KeyCode.S)) move -= transform.forward;
        if (Input.GetKey(KeyCode.D)) move += transform.right;
        if (Input.GetKey(KeyCode.A)) move -= transform.right;

        transform.position += move.normalized * speed * Time.unscaledDeltaTime;
    }
}
