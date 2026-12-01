using UnityEngine;

namespace NangClicker.HexWave
{
    /// <summary>Turns the sprite around its upright visual pivot, optionally facing the orbit camera.</summary>
    [DefaultExecutionOrder(150), DisallowMultipleComponent]
    public sealed class HexPlayerFacing : MonoBehaviour
    {
        [SerializeField] private Transform flipPivot;
        [SerializeField] private Camera facingCamera;
        [Min(0.01f), SerializeField] private float turnDuration = 0.15f;
        private PlayerControl input;
        private HexPlayerMotor motor;
        private float startAngle, angle, targetAngle, elapsed;
        private void Awake() { input = GetComponent<PlayerControl>(); motor = GetComponent<HexPlayerMotor>(); }
        public void SetHorizontalFacing(float horizontal)
        {
            if (Mathf.Abs(horizontal) < 0.1f) return;
            float target = horizontal < 0 ? 180 : 0;
            if (target == targetAngle) return;
            startAngle = angle; targetAngle = target; elapsed = 0;
        }
        private void LateUpdate()
        {
            if (input != null && (motor == null || motor.InputAllowed)) SetHorizontalFacing(input.MoveInput().x);
            elapsed += Time.deltaTime;
            float u = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / turnDuration));
            angle = Mathf.Lerp(startAngle, targetAngle, u);
            if (flipPivot == null) return;
            Quaternion flip = Quaternion.Euler(0, angle, 0);
            if (facingCamera == null) { flipPivot.localRotation = flip; return; }
            var forward = Vector3.ProjectOnPlane(facingCamera.transform.forward, Vector3.up);
            if (forward.sqrMagnitude > 0.001f)
                flipPivot.rotation = Quaternion.LookRotation(forward, Vector3.up) * flip;
        }
    }
}
