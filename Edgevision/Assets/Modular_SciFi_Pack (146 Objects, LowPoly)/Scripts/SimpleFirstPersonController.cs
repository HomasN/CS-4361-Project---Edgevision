using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ModularSciFiPack
{
    /// <summary>
    /// Minimal first-person walker for the demo: WASD / arrows to walk, mouse to look.
    /// Click to capture the cursor, Esc to release it. Works with the Input System and the old Input Manager.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class SimpleFirstPersonController : MonoBehaviour
    {
        [Tooltip("Camera that looks around (a child of this object, at eye height).")]
        public Transform cameraTransform;
        [Tooltip("Walking speed, m/s.")]
        [Min(0f)] public float walkSpeed = 3f;
        [Tooltip("Mouse sensitivity, degrees per pixel of mouse movement.")]
        [Range(0.01f, 1f)] public float lookSensitivity = 0.12f;
        [Tooltip("Lowest and highest look angle, degrees.")]
        [Range(10f, 89f)] public float pitchLimit = 80f;
        [Tooltip("Gravity, m/s².")]
        public float gravity = -9.81f;

        CharacterController body;
        float pitch, fallSpeed;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            if (cameraTransform == null && Camera.main != null && Camera.main.transform.IsChildOf(transform)) cameraTransform = Camera.main.transform;
            if (cameraTransform != null) pitch = NormalizeAngle(cameraTransform.localEulerAngles.x);
        }

        void OnEnable() => Capture(true);
        void OnDisable() => Capture(false);

        static void Capture(bool on)
        {
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }

        void Update()
        {
            if (ReleasePressed()) Capture(false);
            else if (ClickPressed()) Capture(true);

            if (Cursor.lockState == CursorLockMode.Locked)
            {
                var look = ReadLook() * lookSensitivity;
                transform.Rotate(0f, look.x, 0f, Space.Self);
                pitch = Mathf.Clamp(pitch - look.y, -pitchLimit, pitchLimit);
                if (cameraTransform != null) cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }

            var move = ReadMove();
            var dir = transform.right * move.x + transform.forward * move.y;
            if (dir.sqrMagnitude > 1f) dir.Normalize();
            if (body.isGrounded && fallSpeed < 0f) fallSpeed = -1f;
            fallSpeed += gravity * Time.deltaTime;
            body.Move((dir * walkSpeed + Vector3.up * fallSpeed) * Time.deltaTime);
        }

        static float NormalizeAngle(float a) => a > 180f ? a - 360f : a;

#if ENABLE_INPUT_SYSTEM
        static Vector2 ReadMove()
        {
            var k = Keyboard.current;
            if (k == null) return Vector2.zero;
            float x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1f : 0f) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1f : 0f);
            float y = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1f : 0f) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1f : 0f);
            return new Vector2(x, y);
        }
        static Vector2 ReadLook() => Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
        static bool ClickPressed() => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        static bool ReleasePressed() => Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        static Vector2 ReadMove() => new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        // the old Input Manager reports mouse movement as pixels x 0.1
        static Vector2 ReadLook() => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;
        static bool ClickPressed() => Input.GetMouseButtonDown(0);
        static bool ReleasePressed() => Input.GetKeyDown(KeyCode.Escape);
#endif
    }
}
