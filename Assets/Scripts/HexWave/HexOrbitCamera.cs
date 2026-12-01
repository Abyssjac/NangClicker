using System.Collections;
using UnityEngine;

namespace NangClicker.HexWave
{
    [DefaultExecutionOrder(100)]
    public sealed class HexOrbitCamera : CameraBase
    {
        [SerializeField] private float groundFocus = 1;
        [SerializeField] private Vector2 overviewCenter;
        [SerializeField, Range(0, 0.5f)] private float overviewWeight;
        [SerializeField, Range(20, 75)] private float pitch = 35;
        [SerializeField] private float yaw = -22;
        [SerializeField, Min(0.01f)] private float turnSeconds = 0.32f;
        [SerializeField, Min(1)] private float distance = 24;
        [SerializeField, Min(1)] private float minZoom = 6;
        [SerializeField, Min(1)] private float maxZoom = 15;
        [SerializeField] private bool enableZoom;
        public bool EnableZoom => enableZoom;
        private float currentYaw, startYaw, turnProgress = 1;
        private Vector3 focus;
        private bool focused;

        protected override void Awake()
        {
            currentYaw = yaw;
            base.Awake();
            StartCoroutine(ActivateWhenRegistered());
        }

        private IEnumerator ActivateWhenRegistered()
        {
            while (AllCameraManager.Instance == null || !AllCameraManager.Instance.FindCamerasByMode(CameraMode).Contains(this))
                yield return null;
            if (!AllCameraManager.Instance.HasCameraOverride)
                AllCameraManager.Instance.SwitchCameraMode(CameraMode);
        }

        public override void Update()
        {
            if (!CachedCamera.isActiveAndEnabled || !CanReadPlayerInput || Time.timeScale <= 0 || SpellManager.EditingText()) return;
            if (Input.GetKeyDown(KeyCode.R) && !Input.GetKey(KeyCode.LeftAlt) && !Input.GetKey(KeyCode.RightAlt) &&
                !Input.GetKey(KeyCode.LeftControl) && !Input.GetKey(KeyCode.RightControl))
                RotateStep();
            if (!enableZoom) return;
            float wheel = Input.mouseScrollDelta.y;
            if (wheel == 0) return;
            if (CachedCamera.orthographic)
                CachedCamera.orthographicSize = Mathf.Clamp(CachedCamera.orthographicSize - wheel * 0.7f, minZoom, maxZoom);
            else
                CachedCamera.fieldOfView = Mathf.Clamp(CachedCamera.fieldOfView - wheel * 3, 22, 62);
        }

        public void RotateStep()
        {
            startYaw = currentYaw;
            yaw += 60;
            turnProgress = 0;
        }

        public override void LateUpdate()
        {
            if (PlayerManager.Instance != null && PlayerManager.Instance.ActivePlayer != null)
                target = PlayerManager.Instance.ActivePlayer.transform;
            if (target == null) return;
            Vector3 desired = new Vector3(
                Mathf.Lerp(target.position.x, overviewCenter.x, overviewWeight),
                groundFocus,
                Mathf.Lerp(target.position.z, overviewCenter.y, overviewWeight));
            focus = focused ? Vector3.Lerp(focus, desired, 1 - Mathf.Exp(-12 * Time.deltaTime)) : desired;
            focused = true;
            if (turnProgress < 1)
            {
                turnProgress = Mathf.Min(1, turnProgress + Time.deltaTime / turnSeconds);
                currentYaw = Mathf.SmoothStep(startYaw, yaw, turnProgress);
                if (turnProgress >= 1) yaw = currentYaw = Mathf.Repeat(yaw, 360);
            }
            Quaternion rotation = Quaternion.Euler(pitch, currentYaw, 0);
            transform.SetPositionAndRotation(focus - rotation * Vector3.forward * distance, rotation);
        }
    }
}