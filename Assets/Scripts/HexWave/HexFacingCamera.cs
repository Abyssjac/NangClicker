using UnityEngine;

namespace NangClicker.HexWave
{
    [DefaultExecutionOrder(160)]
    public sealed class HexFacingCamera : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        public void Bind(Camera camera) => targetCamera = camera;

        private void LateUpdate()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            if (targetCamera == null) return;
            Vector3 forward = Vector3.ProjectOnPlane(targetCamera.transform.forward, Vector3.up);
            if (forward.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }
    }
}