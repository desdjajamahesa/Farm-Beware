using UnityEngine;
using FarmBeware.Core.Runtime;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FeaturesCamera
{
    /// <summary>
    /// Unified isometric camera controller (merges IsometricCamera + CameraController).
    /// Features: smooth follow, mouse orbit (right-drag), zoom (scroll), orthographic projection.
    /// ONLY active in Gameplay mode (CameraManager enforces).
    /// </summary>
    public class IsometricCameraController : MonoBehaviour
    {
        [Header("Target & Follow")]
        [Tooltip("Player transform to follow.")]
        public Transform target;

        [Tooltip("Offset applied to target position to center player character nicely (e.g. chest/center).")]
        public Vector3 targetOffset = new Vector3(0f, 1.0f, 0f);

        [Tooltip("Camera offset from target (isometric default).")]
        public Vector3 offset = new Vector3(-10f, 10f, -10f);

        [Tooltip("Smooth follow speed.")]
        public float smoothSpeed = 5f;

        [Header("Orbit Controls")]
        [Tooltip("Camera pitch angle (vertical).")]
        [Range(10f, 85f)]
        public float pitch = 30f;

        [Tooltip("Camera yaw angle (horizontal).")]
        public float yaw = 45f;

        [Tooltip("Distance from target.")]
        public float distance = 20f;

        [Tooltip("Enable mouse right-drag orbit.")]
        public bool allowMouseOrbit = true;

        [Header("Projection & Size")]
        [Tooltip("Use orthographic projection (eliminates perspective narrowing).")]
        public bool isOrthographic = true;

        [Tooltip("Orthographic camera size (locked from mouse scroll; controlled exclusively via script events).")]
        public float orthographicSize = 6f;

        public static IsometricCameraController Instance { get; private set; }

        private Camera cam;
        private Vector3 shakeOffset = Vector3.zero;
        private Coroutine shakeCoroutine;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // Preserve primary instance
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>
        /// Applies a subtle camera shake when the player takes a hit (subtle impact shudder).
        /// </summary>
        public void TriggerShake(float duration = 0.14f, float intensity = 0.22f)
        {
            if (shakeCoroutine != null) StopCoroutine(shakeCoroutine);
            shakeCoroutine = StartCoroutine(RoutineShake(duration, intensity));
        }

        public void StopShake()
        {
            if (shakeCoroutine != null)
            {
                StopCoroutine(shakeCoroutine);
                shakeCoroutine = null;
            }
            shakeOffset = Vector3.zero;
        }

        private System.Collections.IEnumerator RoutineShake(float duration, float intensity)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float damp = Mathf.Clamp01(1f - (elapsed / duration));
                Vector2 r = Random.insideUnitCircle;
                shakeOffset = new Vector3(r.x, r.y * 0.4f, r.x * 0.4f) * (intensity * damp);
                yield return null;
            }
            shakeOffset = Vector3.zero;
            shakeCoroutine = null;
        }

        private void Start()
        {
            cam = GetComponent<Camera>();
            if (cam == null)
                cam = CameraCacheUtility.Main;

            if (target == null)
            {
                GameObject player = GameObject.Find("Player");
                if (player == null)
                    player = GameObject.Find("PlayerCapsule");
                if (player != null)
                    target = player.transform;
            }

            // Apply orthographic projection
            if (cam != null)
            {
                cam.orthographic = isOrthographic;
                if (orthographicSize > 0f)
                    cam.orthographicSize = orthographicSize;
                else if (cam.orthographicSize > 0f)
                    orthographicSize = cam.orthographicSize;
            }
        }

        private void LateUpdate()
        {
            // Guard: Only run in Gameplay mode
            if (CameraManager.Instance != null && CameraManager.Instance.CurrentMode != CameraManager.CameraMode.Gameplay)
                return;

            if (target == null)
                return;

            // Handle orbit input (new Input System only)
            bool isOrbiting = false;
            float deltaX = 0f;
            float deltaY = 0f;

            if (Mouse.current != null)
            {
                isOrbiting = Mouse.current.middleButton.isPressed || (Keyboard.current != null && Keyboard.current.altKey.isPressed && Mouse.current.rightButton.isPressed);
                Vector2 delta = Mouse.current.delta.ReadValue();
                deltaX = delta.x * 0.2f;
                deltaY = delta.y * 0.2f;
            }

            // Apply orbit
            if (allowMouseOrbit && isOrbiting)
            {
                yaw += deltaX;
                pitch -= deltaY;
                pitch = Mathf.Clamp(pitch, 10f, 85f);
            }

            // Calculate camera position (orbit-based)
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 targetCenter = target.position + targetOffset;
            Vector3 targetPosition = targetCenter - (rotation * Vector3.forward * distance);

            // Smooth follow + Shake offset (uses unscaledDeltaTime during Boss Focus pause)
            bool useUnscaled = ServiceLocator.TryResolve<ICutsceneService>(out var cutscene) &&
                               cutscene != null &&
                               cutscene.IsBossFocusActive;
            float dt = useUnscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            Vector3 smoothedPos = Vector3.Lerp(transform.position, targetPosition, dt * smoothSpeed);

            Vector3 managerShakePos = Vector3.zero;
            Quaternion managerShakeRot = Quaternion.identity;
            if (CameraManager.Instance != null)
            {
                managerShakePos = CameraManager.Instance.CurrentShakeOffset;
                managerShakeRot = CameraManager.Instance.CurrentShakeRotation;
            }

            transform.position = smoothedPos + shakeOffset + managerShakePos;
            transform.rotation = Quaternion.Slerp(transform.rotation, rotation * managerShakeRot, dt * smoothSpeed);
        }

        /// <summary>
        /// Instantly snaps the camera to the player target position without smoothing.
        /// Essential when loading save games or teleporting between zones.
        /// </summary>
        public void SnapToTarget()
        {
            if (target == null)
            {
                var player = GameObject.FindWithTag("Player");
                if (player == null) player = GameObject.Find("Player");
                if (player != null) target = player.transform;
            }
            if (target == null) return;

            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 targetCenter = target.position + targetOffset;
            Vector3 targetPosition = targetCenter - (rotation * Vector3.forward * distance);
            transform.position = targetPosition;
            transform.rotation = rotation;
        }

        /// <summary>
        /// Explicitly changes orthographic camera size from source code events or cutscenes.
        /// Player cannot zoom the camera with mouse scroll.
        /// </summary>
        public void SetOrthographicSize(float size)
        {
            orthographicSize = size;
            if (cam != null && cam.orthographic)
            {
                cam.orthographicSize = size;
            }
        }
    }
}
