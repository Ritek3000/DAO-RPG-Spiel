using UnityEngine;
using UnityEngine.InputSystem;

namespace DAO.Game
{
    /// <summary>Schwenken mit WASD, Drehen mit Q und E, Zoom mit dem Mausrad.</summary>
    public sealed class TacticsCamera : MonoBehaviour
    {
        [SerializeField] float pitch = 52;
        [SerializeField] float startDistance = 14;
        [SerializeField] float panSpeed = 8;

        Vector3 pivot;
        Vector2 limits = new Vector2(10, 10);
        float distance, yaw, targetYaw;

        public void Frame(int width, int depth)
        {
            limits = new Vector2(width - 1, depth - 1);
            // Etwas unterhalb der Mitte, damit die vordere Reihe über den Bedienfeldern bleibt.
            pivot = new Vector3((width - 1) / 2f, 0, (depth - 1) / 2f - 0.8f);
            yaw = targetYaw = 0;
            distance = startDistance;
            Apply();
        }

        void Update()
        {
            var keys = Keyboard.current;
            if (keys != null)
            {
                var move = Vector3.zero;
                if (keys.wKey.isPressed || keys.upArrowKey.isPressed) move.z += 1;
                if (keys.sKey.isPressed || keys.downArrowKey.isPressed) move.z -= 1;
                if (keys.aKey.isPressed || keys.leftArrowKey.isPressed) move.x -= 1;
                if (keys.dKey.isPressed || keys.rightArrowKey.isPressed) move.x += 1;
                pivot += Quaternion.Euler(0, yaw, 0) * move.normalized * (panSpeed * Time.deltaTime);
                pivot.x = Mathf.Clamp(pivot.x, 0, limits.x);
                pivot.z = Mathf.Clamp(pivot.z, -1, limits.y);
                if (keys.qKey.wasPressedThisFrame) targetYaw += 45;
                if (keys.eKey.wasPressedThisFrame) targetYaw -= 45;
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                var scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * 1.2f, 7, 20);
            }

            yaw = Mathf.LerpAngle(yaw, targetYaw, 1 - Mathf.Exp(-10 * Time.deltaTime));
            Apply();
        }

        void Apply()
        {
            var rotation = Quaternion.Euler(pitch, yaw, 0);
            transform.SetPositionAndRotation(pivot - rotation * Vector3.forward * distance, rotation);
        }
    }
}
