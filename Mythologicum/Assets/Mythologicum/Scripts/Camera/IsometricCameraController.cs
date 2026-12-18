using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mythologicum
{
    [RequireComponent(typeof(Camera))]
    public sealed class IsometricCameraController : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float moveSpeed = 20f;
        [SerializeField, Min(1f)] private float rotationSpeed = 90f;
        [SerializeField, Min(0.001f)] private float zoomSpeed = 2f;
        [SerializeField, Min(1f)] private float minimumZoom = 5f;
        [SerializeField, Min(1f)] private float maximumZoom = 35f;
        [SerializeField, Min(1f)] private float initialZoom = 18f;
        [SerializeField, Range(15f, 80f)] private float tilt = 35.264f;
        [SerializeField] private Vector2 mapMinimum = new Vector2(-45f, -45f);
        [SerializeField] private Vector2 mapMaximum = new Vector2(45f, 45f);
        [SerializeField] private Vector3 focusPoint;
        private Camera view;
        private float yaw = 45f;
        private float zoomLevel;
        private Transform followingTarget;
        private CreatureAgent followingActor;
        private Vector3 followOffset;
        private Vector3 followExtents;
        private float selectionViewportX = .5f;
        private float selectionViewportY = .5f;
        private float targetZoom;
        private bool hasFollowTarget;
        private bool framingSelection;
        private bool fitSelectionBounds = true;
        private int rotationDiagnosticSamples;

        public Transform FollowingTarget => followingTarget;
        public bool IsFollowing => followingTarget != null && followingTarget.gameObject.activeInHierarchy
            && (followingActor == null || followingActor.Alive);

        private void Awake()
        {
            view = GetComponent<Camera>();
            view.orthographic = false;
            zoomLevel = Mathf.Clamp(initialZoom, minimumZoom, maximumZoom);
            ApplyPose();
        }

        private void Update()
        {
            if (hasFollowTarget && !IsFollowing) StopFollowing();
            bool inputBlocked = GameSaveMenu.IsOpen || SettingsPresentation.IsOpen || GameInput.BlocksGameplayInput
                || GetComponent<BuildModeController>()?.ManagementOpen == true;
            Keyboard keys = Keyboard.current;
            InputField input = EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null
                ? EventSystem.current.currentSelectedGameObject.GetComponent<InputField>() : null;
            float previousYaw = yaw;
            if (!inputBlocked && keys != null && (input == null || !input.isFocused))
            {
                float horizontal = (GameInput.Held(GameplayAction.MoveRight) ? 1 : 0)
                    - (GameInput.Held(GameplayAction.MoveLeft) ? 1 : 0);
                float vertical = (GameInput.Held(GameplayAction.MoveForward) ? 1 : 0)
                    - (GameInput.Held(GameplayAction.MoveBack) ? 1 : 0);
                Vector3 movement = Vector3.ClampMagnitude(new Vector3(horizontal, 0f, vertical), 1f);
                if (movement.sqrMagnitude > 0f) StopFollowing();
                focusPoint += Quaternion.Euler(0f, yaw, 0f) * movement * (moveSpeed * GameSettings.MoveSensitivity * Time.unscaledDeltaTime);
                yaw += ((GameInput.Held(GameplayAction.RotateRight) ? 1 : 0) - (GameInput.Held(GameplayAction.RotateLeft) ? 1 : 0))
                    * rotationSpeed * GameSettings.RotationSensitivity * Time.unscaledDeltaTime;
            }
            if (!inputBlocked && Mouse.current != null && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
            {
                float scroll = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > .001f)
                {
                    framingSelection = false;
                    zoomLevel = Mathf.Clamp(zoomLevel
                        - scroll * zoomSpeed * GameSettings.ZoomSensitivity, minimumZoom, maximumZoom);
                }
            }

            if (IsFollowing)
            {
                // Selection can finish framing while a menu is open or the simulation is paused.
                float blend = 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime);
                if (framingSelection)
                {
                    targetZoom = SelectionZoom();
                    zoomLevel = Mathf.Lerp(zoomLevel, targetZoom, blend);
                }
                // Centre the subject in the park area left clear by its inspector.
                Vector3 screenOffset = Quaternion.Euler(0f, yaw, 0f) * Vector3.right
                    * (zoomLevel * view.aspect * (1f - 2f * selectionViewportX))
                    + Quaternion.Euler(tilt, yaw, 0f) * Vector3.up * (zoomLevel * (1f - 2f * selectionViewportY));
                focusPoint = Vector3.Lerp(focusPoint, followingTarget.TransformPoint(followOffset) + screenOffset, blend);
            }
            else
            {
                focusPoint.x = Mathf.Clamp(focusPoint.x, mapMinimum.x, mapMaximum.x);
                focusPoint.z = Mathf.Clamp(focusPoint.z, mapMinimum.y, mapMaximum.y);
            }
            ApplyPose();
            LogRotationInput(keys, inputBlocked, input != null && input.isFocused, previousYaw);
        }

        // A handful of press-edge samples help diagnose machine-specific keyboard
        // failures in standalone Player.log, without per-frame logging or text contents.
        private void LogRotationInput(Keyboard keys, bool blocked, bool editing, float previousYaw)
        {
            if (keys == null || editing || rotationDiagnosticSamples >= 4 || SettingsPresentation.IsOpen || GameSaveMenu.IsOpen || SceneTransition.IsLoading) return;
            var left = keys[GameInput.GetKey(GameplayAction.RotateLeft)];
            var right = keys[GameInput.GetKey(GameplayAction.RotateRight)];
            if (!left.wasPressedThisFrame && !right.wasPressedThisFrame && !keys.qKey.wasPressedThisFrame && !keys.eKey.wasPressedThisFrame) return;
            rotationDiagnosticSamples++;
            Debug.Log($"[CameraInput] layout={keys.keyboardLayout}; bindings={left.keyCode}/{right.keyCode}; "
                + $"held={left.isPressed}/{right.isPressed}; rawQE={keys.qKey.isPressed}/{keys.eKey.isPressed}; "
                + $"blocked={blocked}; modifier={GameInput.CommandModifierHeld}; capture={GameInput.IsCapturing}; "
                + $"speed={rotationSpeed}; sensitivity={GameSettings.RotationSensitivity}; dt={Time.unscaledDeltaTime:R}; "
                + $"yaw={previousYaw:R}->{yaw:R}; unity={Application.unityVersion}");
        }

        public Vector3 SavedFocus => focusPoint;
        public void FocusOn(Vector3 point) { StopFollowing(); focusPoint = point; ApplyPose(); }

        /// <summary>Track the subject's centre; optionally fit its bounds instead of using the normal close inspection zoom.</summary>
        public void Follow(Transform target, Bounds worldBounds, float viewportX = .5f, float viewportY = .5f, bool fitBounds = true)
        {
            if (target == null) return;
            followingTarget = target;
            followingActor = target.GetComponent<CreatureAgent>();
            hasFollowTarget = true;
            followOffset = target.InverseTransformPoint(worldBounds.center);
            followExtents = worldBounds.extents;
            selectionViewportX = Mathf.Clamp(viewportX, .25f, .5f);
            selectionViewportY = Mathf.Clamp(viewportY, .25f, .9f);
            framingSelection = true;
            fitSelectionBounds = fitBounds;
            targetZoom = SelectionZoom();
        }

        private float SelectionZoom()
        {
            // People normally reach minimumZoom. Buildings use that same close view rather
            // than zooming out until their whole model fits above the horizontal inspector.
            if (!fitSelectionBounds) return minimumZoom;
            Quaternion inverseView = Quaternion.Inverse(Quaternion.Euler(tilt, yaw, 0f));
            Vector3 extent = Vector3.zero;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 corner = inverseView * Vector3.Scale(followExtents, new Vector3(x, y, z));
                        extent = Vector3.Max(extent, new Vector3(Mathf.Abs(corner.x), Mathf.Abs(corner.y), Mathf.Abs(corner.z)));
                    }
            float tangent = Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
            // Reserve space for the inspector and a small margin around the model.
            float verticalSpace = Mathf.Max(.1f, 1f - Mathf.Abs(2f * selectionViewportY - 1f));
            return Mathf.Clamp(Mathf.Max((extent.y + 1f) / verticalSpace, (extent.x + 1f) / Mathf.Max(.4f, view.aspect * selectionViewportX * 1.7f))
                + extent.z * tangent, minimumZoom, maximumZoom);
        }

        public void StopFollowing()
        {
            followingTarget = null;
            followingActor = null;
            hasFollowTarget = false;
            framingSelection = false;
        }
        public void SetMapBounds(Vector3 origin,float width,float depth)
        {
            mapMinimum=new Vector2(origin.x+2f,origin.z+2f);mapMaximum=new Vector2(origin.x+width-2f,origin.z+depth-2f);
            maximumZoom=Mathf.Max(maximumZoom,Mathf.Max(width,depth)*.4f);
        }
        public float SavedYaw => yaw;
        public float SavedZoom => zoomLevel;
        public void RestorePose(Vector3 focus, float heading, float zoom)
        {
            StopFollowing();
            focusPoint = focus; yaw = heading;
            zoomLevel = Mathf.Clamp(zoom, minimumZoom, maximumZoom); ApplyPose();
        }

        private void ApplyPose()
        {
            // Rotation remains bounded even after restoring an old park. Otherwise
            // float precision at a large accumulated heading can erase small steps.
            yaw = Mathf.Repeat(yaw, 360f);
            var park=GetComponent<BuildModeController>();
            if(park?.Terrain!=null && !IsFollowing)focusPoint.y=park.CameraElevation(focusPoint);
            transform.rotation = Quaternion.Euler(tilt, yaw, 0f);
            // Match the previous framing at the focus point; zoom now moves the camera
            // through the world while perspective supplies natural depth and scale.
            float distance = zoomLevel / Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
            transform.position = focusPoint - transform.forward * distance;
            if(park?.Terrain!=null)
            {var p=transform.position;p.y=Mathf.Max(p.y,park.CameraElevation(p)+2f);transform.position=p;}
        }

        private void OnValidate()
        {
            maximumZoom = Mathf.Max(minimumZoom, maximumZoom);
            initialZoom = Mathf.Clamp(initialZoom, minimumZoom, maximumZoom);
            mapMaximum = Vector2.Max(mapMinimum, mapMaximum);
        }
    }
}
