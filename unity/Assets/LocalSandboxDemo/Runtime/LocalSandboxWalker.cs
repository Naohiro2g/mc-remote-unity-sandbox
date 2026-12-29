using UnityEngine;

namespace Code2Create.UnitySandbox.LocalDemo
{
    internal sealed class LocalSandboxWalker : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern int SandboxWsIsPointerLocked();
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void SandboxWsRequestPointerLock();
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void SandboxWsExitPointerLock();
#endif

        private const float DoubleTapThreshold = 0.35f;
        private const float WalkSpeed = 6f;
        private const float FlyHorizontalSpeed = 8.5f;
        private const float FlyVerticalSpeed = 7.5f;
        private const float FastWalkMultiplier = 2.0f;
        private const float FastFlyHorizontalMultiplier = 2.2f;
        private const float FastFlyVerticalMultiplier = 2.0f;

        private CharacterController body;
        private Vector3 spawn;
        private float pitch;
        private float verticalSpeed;
        private bool isFlying;
        private float lastSpaceDownTime = -10f;
        private float lastShiftDownTime = -10f;
        private float lockGraceUntil = -10f;
        private Vector2 virtualMove;
        private bool virtualJumpHeld;
        private bool virtualJumpJustPressed;
        private bool virtualDescendHeld;

        internal Camera View { get; private set; }
        internal bool IsTypingChat { get; set; }
        internal bool IsFlying => isFlying;
        internal bool IsFastSpeed { get; set; }

        internal void Initialize(Vector3Int origin)
        {
            // transform.positionはUnity座標の足位置。区画8の南側(+Z)から北(-mcZ = Unity +Z)向きに初期配置する。
            spawn = DemoCoordinates.McToUnityPos(new Vector3(origin.x + 0.5f, 63.04f, origin.z + 14.5f));
            transform.position = spawn;
            body = gameObject.AddComponent<CharacterController>();
            body.height = 1.8f;
            body.radius = .28f;
            body.center = Vector3.up * .9f;
            body.skinWidth = .02f;
            body.stepOffset = .3f;
            var eye = new GameObject("Demo camera");
            eye.transform.SetParent(transform, false);
            eye.transform.localPosition = Vector3.up * 1.6f;
            View = eye.AddComponent<Camera>();
            View.nearClipPlane = .05f;
            View.farClipPlane = 900;
            View.fieldOfView = 65;
            View.clearFlags = CameraClearFlags.SolidColor;
            View.backgroundColor = new Color(.57f, .76f, .89f);
            ResetPose();
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (IsTypingChat)
            {
                Unlock();
                ApplyGravityOnly();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape)) Unlock();
            if (Input.GetKeyDown(KeyCode.R)) ResetPose();

#if UNITY_WEBGL && !UNITY_EDITOR
            if (Cursor.lockState == CursorLockMode.Locked &&
                Time.unscaledTime > lockGraceUntil &&
                SandboxWsIsPointerLocked() == 0)
            {
                Unlock();
            }
#endif

            if (Cursor.lockState == CursorLockMode.Locked)
            {
                float mouseX = Input.GetAxisRaw("Mouse X");
                float mouseY = Input.GetAxisRaw("Mouse Y");
                if (mouseX != 0f)
                {
                    transform.Rotate(0, mouseX * 2f, 0);
                }
                if (mouseY != 0f)
                {
                    pitch = Mathf.Clamp(pitch - mouseY * 2f, -90f, 90f);
                    View.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
                }
            }

            var horizontal = Input.GetAxisRaw("Horizontal");
            var forward = Input.GetAxisRaw("Vertical");
            bool spaceDown = Input.GetKeyDown(KeyCode.Space);
            bool spaceHeld = Input.GetKey(KeyCode.Space);
            bool shiftDown = Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);
            bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            StepWithInput(Time.deltaTime, horizontal, forward, spaceDown, spaceHeld, shiftDown, shiftHeld);
#endif
        }

        internal void SetVirtualInput(float right, float forward, bool jumpHeld, bool jumpJustPressed, bool descendHeld)
        {
            virtualMove = new Vector2(Mathf.Clamp(right, -1f, 1f), Mathf.Clamp(forward, -1f, 1f));
            virtualJumpHeld = jumpHeld;
            virtualJumpJustPressed |= jumpJustPressed;
            virtualDescendHeld = descendHeld;
        }

        internal void ClearVirtualInput()
        {
            virtualMove = Vector2.zero;
            virtualJumpHeld = false;
            virtualJumpJustPressed = false;
            virtualDescendHeld = false;
        }

        internal void SetFlying(bool flying)
        {
            isFlying = flying;
            verticalSpeed = 0f;
            lastSpaceDownTime = -10f;
            lastShiftDownTime = -10f;
        }

        internal void ToggleFlying() => SetFlying(!isFlying);

        internal void ApplyLookDeltaDegrees(float yawDeltaDeg, float pitchDeltaDeg)
        {
            if (IsTypingChat || View == null) return;
            if (Mathf.Abs(yawDeltaDeg) > 0.0001f)
            {
                transform.Rotate(0f, yawDeltaDeg, 0f);
            }
            if (Mathf.Abs(pitchDeltaDeg) > 0.0001f)
            {
                pitch = Mathf.Clamp(pitch + pitchDeltaDeg, -90f, 90f);
                View.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
        }

        internal void StepWithInput(
            float dt,
            float keyHorizontal,
            float keyForward,
            bool keySpaceDown,
            bool keySpaceHeld,
            bool keyShiftDown,
            bool keyShiftHeld)
        {
            if (body == null) return;

            float horizontal = Mathf.Clamp(keyHorizontal + virtualMove.x, -1f, 1f);
            float forward = Mathf.Clamp(keyForward + virtualMove.y, -1f, 1f);
            bool vJumpDown = virtualJumpJustPressed;
            virtualJumpJustPressed = false;

            float moveSpeed = isFlying
                ? FlyHorizontalSpeed * (IsFastSpeed ? FastFlyHorizontalMultiplier : 1f)
                : WalkSpeed * (IsFastSpeed ? FastWalkMultiplier : 1f);
            var movement = transform.TransformDirection(Vector3.ClampMagnitude(new Vector3(horizontal, 0f, forward), 1f)) * moveSpeed;

            if (keySpaceDown)
            {
                if (!isFlying && Time.unscaledTime - lastSpaceDownTime <= DoubleTapThreshold)
                {
                    isFlying = true;
                    verticalSpeed = 0f;
                    lastSpaceDownTime = -10f;
                    lastShiftDownTime = -10f;
                }
                else
                {
                    lastSpaceDownTime = Time.unscaledTime;
                }
            }

            if (keyShiftDown)
            {
                if (isFlying && Time.unscaledTime - lastShiftDownTime <= DoubleTapThreshold)
                {
                    isFlying = false;
                    verticalSpeed = 0f;
                    lastShiftDownTime = -10f;
                    lastSpaceDownTime = -10f;
                }
                else
                {
                    lastShiftDownTime = Time.unscaledTime;
                }
            }

            if (isFlying)
            {
                float verticalDir = 0f;
                bool up = keySpaceHeld || virtualJumpHeld;
                bool down = keyShiftHeld || virtualDescendHeld;
                if (up && transform.position.y < 340f) verticalDir += 1f;
                if (down) verticalDir -= 1f;
                verticalSpeed = verticalDir * FlyVerticalSpeed * (IsFastSpeed ? FastFlyVerticalMultiplier : 1f);
            }
            else
            {
                if (body.isGrounded && verticalSpeed < 0f)
                {
                    verticalSpeed = -2f;
                    if (keySpaceDown || vJumpDown || virtualJumpHeld) verticalSpeed = 6.2f;
                }
                verticalSpeed += Physics.gravity.y * dt;
            }

            movement.y = verticalSpeed;
            if (!(isFlying && movement.sqrMagnitude == 0f))
            {
                body.Move(movement * dt);
            }

            EnforceWorldBoundsAndRespawn();
        }

        internal void LockCursor()
        {
            if (IsTypingChat) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            lockGraceUntil = Time.unscaledTime + 0.35f;
#if UNITY_WEBGL && !UNITY_EDITOR
            SandboxWsRequestPointerLock();
#endif
        }

        internal void UnlockCursor() => Unlock();

        internal void WarpToPlot(int plotIndex)
        {
            var origin = DemoCoordinates.PlotOrigin(plotIndex);
            var mcTargetPos = new Vector3(origin.x + 5.5f, 96f, origin.z + 40.5f);
            var mcLookTarget = new Vector3(origin.x + 0.5f, 96f, origin.z + 0.5f);
            isFlying = true;
            WarpTo(DemoCoordinates.McToUnityPos(mcTargetPos), DemoCoordinates.McToUnityPos(mcLookTarget));
        }

        internal void WarpNearCell(Vector3Int cell)
        {
            var lookTarget = DemoCoordinates.Center(cell);
            var mcTargetPos = new Vector3(
                Mathf.Clamp(cell.x + 0.5f, -398f, 398f),
                Mathf.Max(63.04f, cell.y + 1.04f),
                Mathf.Clamp(cell.z + 8.5f, -398f, 398f));
            WarpTo(DemoCoordinates.McToUnityPos(mcTargetPos), lookTarget);
        }

        private void WarpTo(Vector3 targetPos, Vector3 lookTarget)
        {
            if (body == null) return;
            Vector3 flatDir = lookTarget - targetPos;
            flatDir.y = 0;
            Quaternion yaw = flatDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(flatDir.normalized, Vector3.up) : Quaternion.identity;

            body.enabled = false;
            transform.SetPositionAndRotation(targetPos, yaw);
            body.enabled = true;
            verticalSpeed = 0;

            Vector3 eyePos = targetPos + Vector3.up * 1.6f;
            Vector3 toTarget = lookTarget - eyePos;
            float flatDist = new Vector2(toTarget.x, toTarget.z).magnitude;
            pitch = Mathf.Clamp(-Mathf.Atan2(toTarget.y, Mathf.Max(0.1f, flatDist)) * Mathf.Rad2Deg, -85f, 85f);
            View.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        }

        private void ApplyGravityOnly()
        {
            if (body == null) return;
            if (isFlying)
            {
                verticalSpeed = 0f;
                return;
            }
            if (body.isGrounded && verticalSpeed < 0) verticalSpeed = -2f;
            verticalSpeed += Physics.gravity.y * Time.deltaTime;
            body.Move(new Vector3(0, verticalSpeed, 0) * Time.deltaTime);
            EnforceWorldBoundsAndRespawn();
        }

        internal void EnforceWorldBoundsAndRespawn()
        {
            if (body == null) return;
            Vector3 mcPos = DemoCoordinates.UnityToMcPos(transform.position);
            if (mcPos.y <= DemoCoordinates.RespawnVoidY)
            {
                ResetPose();
                return;
            }

            float clampedX = Mathf.Clamp(mcPos.x, DemoCoordinates.PlayerMinX, DemoCoordinates.PlayerMaxX);
            float clampedZ = Mathf.Clamp(mcPos.z, DemoCoordinates.PlayerMinZ, DemoCoordinates.PlayerMaxZ);
            if (!Mathf.Approximately(clampedX, mcPos.x) || !Mathf.Approximately(clampedZ, mcPos.z))
            {
                bool wasEnabled = body.enabled;
                body.enabled = false;
                transform.position = DemoCoordinates.McToUnityPos(new Vector3(clampedX, mcPos.y, clampedZ));
                body.enabled = wasEnabled;
            }
        }

        internal void ResetPose()
        {
            if (body == null) return;
            ClearVirtualInput();
            isFlying = false;
            body.enabled = false;
            transform.SetPositionAndRotation(spawn, Quaternion.identity);
            body.enabled = true;
            verticalSpeed = 0;
            pitch = 8;
            if (View != null)
            {
                View.transform.localPosition = Vector3.up * 1.6f;
                View.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            }
        }

        internal void GetMinecraftPose(out Vector3 feetPos, out float mcYaw, out float mcPitch)
        {
            feetPos = DemoCoordinates.UnityToMcPos(transform.position);
            mcYaw = DemoCoordinates.UnityEulerYToMcYaw(transform.eulerAngles.y);
            mcPitch = pitch == 0f ? 0f : pitch;
        }

        internal void ApplyRemotePose(
            bool hasPos,
            Vector3 targetPos,
            bool hasRotation,
            float mcYaw,
            float mcPitch,
            bool hasFlying = false,
            bool flying = false)
        {
            if (body == null) return;
            Quaternion targetRot = hasRotation
                ? Quaternion.Euler(0f, DemoCoordinates.McYawToUnityEulerY(mcYaw), 0f)
                : transform.rotation;

            if (hasPos)
            {
                Vector3 unityTargetPos = DemoCoordinates.McToUnityPos(targetPos);
                body.enabled = false;
                transform.SetPositionAndRotation(unityTargetPos, targetRot);
                body.enabled = true;
                verticalSpeed = 0f;
            }
            else if (hasRotation)
            {
                transform.rotation = targetRot;
            }

            if (hasRotation)
            {
                pitch = Mathf.Clamp(mcPitch, -90f, 90f);
                if (View != null)
                {
                    View.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                }
            }

            if (hasFlying)
            {
                isFlying = flying;
                verticalSpeed = 0f;
            }
        }

        private void OnApplicationFocus(bool focused) { if (!focused) Unlock(); }
        private void OnDisable() => Unlock();
        private static void Unlock()
        {
            if (Cursor.lockState != CursorLockMode.None || !Cursor.visible)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
#if UNITY_WEBGL && !UNITY_EDITOR
                SandboxWsExitPointerLock();
#endif
            }
        }
    }
}
