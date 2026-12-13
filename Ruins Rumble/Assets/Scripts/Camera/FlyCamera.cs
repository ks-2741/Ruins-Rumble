using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RuinsRumble
{
    /// <summary>
    /// Free-fly camera that stays inside a box. Put one on the Hero camera and one on the
    /// Evil Mage camera. Hold right mouse to look, WASD to move where you are looking.
    /// When CameraRig switches this camera off, it snaps back to where it started.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class FlyCamera : MonoBehaviour
    {
        [Tooltip("BoxCollider that marks the area the camera can fly in.")]
        public BoxCollider bounds;

        public float moveSpeed = 8f;
        public float lookSensitivity = 2f;

        Camera cam;
        Vector3 startPosition;
        Quaternion startRotation;
        float yaw, pitch;
        bool wasActive;
        bool looking;

        void Awake()
        {
            cam = GetComponent<Camera>();
            startPosition = transform.position;
            startRotation = transform.rotation;

            // Only used for its shape, so it must not block tile clicks or physics.
            if (bounds != null) bounds.enabled = false;

            ResetView();
        }

        void Update()
        {
            // CameraRig enables only the camera of the team whose turn it is.
            if (!cam.enabled)
            {
                if (wasActive)
                {
                    SetLooking(false);
                    ResetView();
                    wasActive = false;
                }
                return;
            }

            wasActive = true;
            Look();
            Move();
        }

        public void ResetView()
        {
            transform.SetPositionAndRotation(startPosition, startRotation);

            Vector3 angles = startRotation.eulerAngles;
            yaw = angles.y;
            pitch = Mathf.DeltaAngle(0f, angles.x);
        }

        void Look()
        {
            SetLooking(LookHeld());
            if (!looking) return;

            Vector2 mouse = MouseDelta() * lookSensitivity;
            yaw += mouse.x;
            pitch = Mathf.Clamp(pitch - mouse.y, -89f, 89f);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        void Move()
        {
            Vector2 input = MoveInput();

            // transform.forward includes up/down tilt, so W flies exactly where you look.
            Vector3 direction = transform.forward * input.y + transform.right * input.x;
            Vector3 position = transform.position +
                               Vector3.ClampMagnitude(direction, 1f) * moveSpeed * Time.deltaTime;

            transform.position = KeepInside(position);
        }

        Vector3 KeepInside(Vector3 position)
        {
            if (bounds == null) return position;

            // Work in the box's own space so a rotated or scaled box still works.
            Transform box = bounds.transform;
            Vector3 local = box.InverseTransformPoint(position) - bounds.center;
            Vector3 half = bounds.size * 0.5f;

            local.x = Mathf.Clamp(local.x, -half.x, half.x);
            local.y = Mathf.Clamp(local.y, -half.y, half.y);
            local.z = Mathf.Clamp(local.z, -half.z, half.z);

            return box.TransformPoint(local + bounds.center);
        }

        void SetLooking(bool on)
        {
            if (looking == on && !on) return;
            looking = on;
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }

#if ENABLE_INPUT_SYSTEM
        static bool LookHeld() => Mouse.current != null && Mouse.current.rightButton.isPressed;

        // Scaled so the sensitivity feels similar to the old Input Manager.
        static Vector2 MouseDelta() =>
            Mouse.current != null ? Mouse.current.delta.ReadValue() * 0.05f : Vector2.zero;

        static Vector2 MoveInput()
        {
            Keyboard k = Keyboard.current;
            if (k == null) return Vector2.zero;

            float x = (k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f);
            float y = (k.wKey.isPressed ? 1f : 0f) - (k.sKey.isPressed ? 1f : 0f);
            return new Vector2(x, y);
        }
#else
        static bool LookHeld() => Input.GetMouseButton(1);

        static Vector2 MouseDelta() =>
            new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));

        static Vector2 MoveInput()
        {
            float x = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            float y = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
            return new Vector2(x, y);
        }
#endif
    }
}