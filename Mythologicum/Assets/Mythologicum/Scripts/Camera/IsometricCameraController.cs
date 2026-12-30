using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;

namespace Mythologicum
{
    [RequireComponent(typeof(Camera))]
    public sealed class IsometricCameraController : MonoBehaviour
    {
        private const float MinimumTilt = 15f, MaximumTilt = 80f;
        private enum CameraDrag { None, Orbit, RightPan, MiddlePan }

        [SerializeField, Min(1f)] private float moveSpeed = 20f;
        [SerializeField, Min(1f)] private float rotationSpeed = 90f;
        [SerializeField, Min(0.001f)] private float zoomSpeed = 2f;
        [SerializeField, Min(1f)] private float minimumZoom = 5f;
        [SerializeField, Min(1f)] private float maximumZoom = 35f;
        [SerializeField, Min(1f)] private float initialZoom = 18f;
        [SerializeField, Range(MinimumTilt, MaximumTilt)] private float tilt = 35.264f;
        [SerializeField] private Vector2 mapMinimum = new Vector2(-45f, -45f);
        [SerializeField] private Vector2 mapMaximum = new Vector2(45f, 45f);
        [SerializeField] private Vector3 focusPoint;
        private Camera view;
        private bool hasCityBoundary;
        private Vector2 eyeMinimum, eyeMaximum;
        private float initialTilt;
        private CameraDrag drag;
        private Vector2 lastPointer;
        private bool dragStarted;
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
            // Shoreline water needs scene depth even without city smog or the cartoon pass.
            view.GetUniversalAdditionalCameraData().requiresDepthTexture = true;
            initialTilt = tilt;
            zoomLevel = Mathf.Clamp(initialZoom, minimumZoom, maximumZoom);
            ApplyPose();
        }

        private void OnEnable()
        {
            GameSettings.AntiAliasingChanged += ApplyAntiAliasing;
            ApplyAntiAliasing();
        }

        private void ApplyAntiAliasing()
        {
            var data = view.GetUniversalAdditionalCameraData();
            var option = GameSettings.AntiAliasing;
            data.antialiasing = option == AntiAliasingOption.Off ? AntialiasingMode.None
                : option == AntiAliasingOption.FXAA ? AntialiasingMode.FastApproximateAntialiasing
                : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = option == AntiAliasingOption.SMAALow ? AntialiasingQuality.Low
                : option == AntiAliasingOption.SMAAMedium ? AntialiasingQuality.Medium : AntialiasingQuality.High;
        }

        private void Update()
        {
            if (hasFollowTarget && !IsFollowing) StopFollowing();
            bool inputBlocked = GameSaveMenu.IsOpen || SettingsPresentation.IsOpen || GameInput.BlocksGameplayInput
                || GetComponent<BuildModeController>()?.ManagementOpen == true;
            Keyboard keys = Keyboard.current;
            InputField input = EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null
                ? EventSystem.current.currentSelectedGameObject.GetComponent<InputField>() : null;
            bool editing = input != null && input.isFocused;
            float previousYaw = yaw;
            if (!inputBlocked && !editing && keys != null)
            {
                float horizontal = (GameInput.Held(GameplayAction.MoveRight) ? 1 : 0)
                    - (GameInput.Held(GameplayAction.MoveLeft) ? 1 : 0);
                float vertical = (GameInput.Held(GameplayAction.MoveForward) ? 1 : 0)
                    - (GameInput.Held(GameplayAction.MoveBack) ? 1 : 0);
                Vector3 movement = Vector3.ClampMagnitude(new Vector3(horizontal, 0f, vertical), 1f);
                if (movement.sqrMagnitude > 0f) StopFollowing();
                // A long load or frame stall must not turn a single key sample into a large jump.
                float inputSeconds = Mathf.Min(.05f, Time.unscaledDeltaTime);
                focusPoint += Quaternion.Euler(0f, yaw, 0f) * movement * (moveSpeed * GameSettings.MoveSensitivity * inputSeconds);
                float step = rotationSpeed * GameSettings.RotationSensitivity * inputSeconds;
                yaw += ((GameInput.Held(GameplayAction.RotateRight) ? 1 : 0) - (GameInput.Held(GameplayAction.RotateLeft) ? 1 : 0)) * step;
                int pitch = (GameInput.Held(GameplayAction.TiltSteeper) ? 1 : 0) - (GameInput.Held(GameplayAction.TiltFlatter) ? 1 : 0);
                tilt = GameInput.Pressed(GameplayAction.ResetTilt) ? initialTilt
                    : Mathf.Clamp(tilt + pitch * step * .5f, MinimumTilt, MaximumTilt);
            }
            HandleMouse(Mouse.current, inputBlocked || editing);

            if (IsFollowing)
            {
                Vector3 subject = followingTarget.TransformPoint(followOffset);
                Quaternion rotation = Quaternion.Euler(tilt, yaw, 0f);
                Vector3 offsetPerZoom = rotation * new Vector3(view.aspect * (1f - 2f * selectionViewportX),
                    1f - 2f * selectionViewportY, 0f);
                float allowedZoom = ZoomToWall(subject, offsetPerZoom, rotation);
                // Selection can finish framing while a menu is open or the simulation is paused.
                float blend = 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime);
                if (framingSelection)
                {
                    targetZoom = Mathf.Min(SelectionZoom(), allowedZoom);
                    zoomLevel = Mathf.Lerp(zoomLevel, targetZoom, blend);
                }
                else zoomLevel = Mathf.Min(zoomLevel, allowedZoom);
                // Centre the subject in the park area left clear by its inspector.
                focusPoint = Vector3.Lerp(focusPoint, subject + offsetPerZoom * zoomLevel, blend);
            }
            else
            {
                focusPoint.x = Mathf.Clamp(focusPoint.x, mapMinimum.x, mapMaximum.x);
                focusPoint.z = Mathf.Clamp(focusPoint.z, mapMinimum.y, mapMaximum.y);
            }
            ApplyPose();
            LogRotationInput(keys, inputBlocked, editing, previousYaw);
        }

        private void HandleMouse(Mouse mouse, bool blocked)
        {
            if (blocked || mouse == null || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
            {
                drag = CameraDrag.None;
                return;
            }
            Vector2 pointer = mouse.position.ReadValue();
            if (!view.pixelRect.Contains(pointer))
            {
                drag = CameraDrag.None;
                return;
            }
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > .001f && GetComponent<BuildModeController>()?.TryScrollTerrainBrush(scroll) != true)
            {
                framingSelection = false;
                zoomLevel = Mathf.Clamp(zoomLevel - scroll * zoomSpeed * GameSettings.ZoomSensitivity, minimumZoom, maximumZoom);
            }
            if (mouse.leftButton.isPressed || GameInput.CommandModifierHeld)
            {
                drag = CameraDrag.None;
                return;
            }

            // Choose the gesture on the press edge. Crossing into the park from a UI
            // control or releasing Shift partway through a pan must not start an orbit.
            if (mouse.middleButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
            {
                drag = mouse.middleButton.wasPressedThisFrame
                    ? (Keyboard.current?.shiftKey.isPressed == true ? CameraDrag.MiddlePan : CameraDrag.Orbit)
                    : CameraDrag.RightPan;
                lastPointer = pointer;
                dragStarted = false;
            }
            if (drag == CameraDrag.None) return;
            if (!(drag == CameraDrag.RightPan ? mouse.rightButton.isPressed : mouse.middleButton.isPressed))
            {
                drag = CameraDrag.None;
                return;
            }
            Vector2 delta = pointer - lastPointer;
            // Tolerate a few pixels of hand movement on a construction cancel click.
            if (delta.sqrMagnitude == 0f || (!dragStarted && delta.sqrMagnitude < 16f)) return;
            dragStarted = true;
            if (drag == CameraDrag.Orbit)
            {
                // Pointer displacement is already integrated over the frame.
                float degreesPerPixel = rotationSpeed * GameSettings.RotationSensitivity / view.pixelHeight;
                yaw += delta.x * degreesPerPixel * 1.5f;
                tilt = Mathf.Clamp(tilt + delta.y * degreesPerPixel, MinimumTilt, MaximumTilt);
            }
            else
            {
                StopFollowing();
                focusPoint += PanOffset(lastPointer, pointer) * GameSettings.MoveSensitivity;
            }
            lastPointer = pointer;
        }

        private Vector3 PanOffset(Vector2 from, Vector2 to)
        {
            // Grab the ground at focus height. Near the horizon ray intersections
            // become unbounded, so blend back to the scale at the screen centre.
            Vector2 delta = (from - to) * (2f * zoomLevel / view.pixelHeight);
            Vector3 centred = Quaternion.Euler(0f, yaw, 0f)
                * new Vector3(delta.x, 0f, delta.y / Mathf.Sin(tilt * Mathf.Deg2Rad));
            Ray before = view.ScreenPointToRay(from);
            Ray after = view.ScreenPointToRay(to);
            var plane = new Plane(Vector3.up, focusPoint);
            if (!plane.Raycast(before, out float first) || !plane.Raycast(after, out float second)) return centred;
            Vector3 offset = before.GetPoint(first) - after.GetPoint(second);
            float limit = delta.magnitude * 4f;
            return Vector3.Lerp(offset, centred, Mathf.InverseLerp(limit, 2f * limit, offset.magnitude));
        }

        private void OnDisable()
        {
            GameSettings.AntiAliasingChanged -= ApplyAntiAliasing;
            drag = CameraDrag.None;
        }
        private void OnApplicationFocus(bool focused) { if (!focused) drag = CameraDrag.None; }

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
        public void FocusOn(Vector3 point)
        {
            StopFollowing();
            focusPoint = point;
            zoomLevel = Mathf.Min(zoomLevel, ZoomToWall(point, Vector3.zero, Quaternion.Euler(tilt, yaw, 0f)));
            ApplyPose();
        }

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
        public void SetMapBounds(Vector3 origin, float width, float depth, UrbanCityStreets streets = null)
        {
            mapMinimum=new Vector2(origin.x+2f,origin.z+2f);mapMaximum=new Vector2(origin.x+width-2f,origin.z+depth-2f);
            maximumZoom=Mathf.Max(maximumZoom,Mathf.Max(width,depth)*.4f);
            hasCityBoundary = streets != null;
            if (!hasCityBoundary) return;
            float margin = streets.CameraBoundary;
            eyeMinimum = new Vector2(origin.x - margin, origin.z - margin);
            eyeMaximum = new Vector2(origin.x + width + margin, origin.z + depth + margin);
            // Even looking diagonally from the far corner, finish the haze before clipping.
            float maxHeight = maximumZoom / Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
            float span = new Vector3(width + margin, maxHeight, depth + margin).magnitude;
            view.farClipPlane = Mathf.Max(view.farClipPlane, span + streets.SmogEnd + 32f);
            ApplyPose();
        }

        // Directed views (an inspection or a location link) need to keep their
        // subject on screen. Fit the camera-to-subject line inside the boulevard.
        private float ZoomToWall(Vector3 subject, Vector3 offsetPerZoom, Quaternion rotation)
        {
            if (!hasCityBoundary) return maximumZoom;
            Vector3 arm = offsetPerZoom - rotation * Vector3.forward / Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
            float limit = maximumZoom;
            if (Mathf.Abs(arm.x) > .0001f)
                limit = Mathf.Min(limit, ((arm.x > 0 ? eyeMaximum.x : eyeMinimum.x) - subject.x) / arm.x);
            if (Mathf.Abs(arm.z) > .0001f)
                limit = Mathf.Min(limit, ((arm.z > 0 ? eyeMaximum.y : eyeMinimum.y) - subject.z) / arm.z);
            return Mathf.Max(minimumZoom, limit);
        }
        public float SavedYaw => yaw;
        public float SavedZoom => zoomLevel;
        public float SavedTilt => tilt;
        public void RestorePose(Vector3 focus, float heading, float zoom)
            => RestorePose(focus, heading, zoom, initialTilt);

        public void RestorePose(Vector3 focus, float heading, float zoom, float savedTilt)
        {
            drag = CameraDrag.None;
            StopFollowing();
            focusPoint = focus; yaw = heading;
            // Saves written before variable tilt have a missing (zero) angle.
            tilt = savedTilt == 0f || float.IsNaN(savedTilt) || float.IsInfinity(savedTilt)
                ? initialTilt : Mathf.Clamp(savedTilt, MinimumTilt, MaximumTilt);
            zoomLevel = Mathf.Clamp(zoom, minimumZoom, maximumZoom); ApplyPose();
        }

        private void ApplyPose()
        {
            // Rotation remains bounded even after restoring an old park. Otherwise
            // float precision at a large accumulated heading can erase small steps.
            yaw = Mathf.Repeat(yaw, 360f);
            transform.rotation = Quaternion.Euler(tilt, yaw, 0f);
            // Match the previous framing at the focus point; zoom now moves the camera
            // through the world while perspective supplies natural depth and scale.
            float distance = zoomLevel / Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Vector3 arm = transform.forward * distance;
            if (hasCityBoundary)
            {
                // Slide along either wall without changing free-view tilt or zoom.
                // Keep the focus in sync so the next pan away responds immediately.
                focusPoint.x = Mathf.Clamp(focusPoint.x, eyeMinimum.x + arm.x, eyeMaximum.x + arm.x);
                focusPoint.z = Mathf.Clamp(focusPoint.z, eyeMinimum.y + arm.z, eyeMaximum.y + arm.z);
            }
            var park=GetComponent<BuildModeController>();
            if(park?.Terrain!=null && !IsFollowing)focusPoint.y=park.CameraElevation(focusPoint);
            transform.position = focusPoint - arm;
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
