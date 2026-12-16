using FromNothing.Items;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Local-player glue: input → movement / look / interaction, hotbar selection, spawning onto streamed terrain,
    /// and death/respawn. Remote instances only run cosmetic animation.
    /// </summary>
    public sealed class PlayerController : MonoBehaviour
    {
        public PlayerMotor Motor;
        public PlayerVitals Vitals;
        public PlayerInteractor Interactor;
        public BuildController Builder;
        public Transform CameraRoot;
        public Camera Camera;
        public AudioListener Listener;
        public ViewModel ViewModel;
        public RemoteAvatar Avatar;

        public bool IsLocal { get; private set; }
        public int SelectedSlot { get; private set; }
        public bool Placed { get; private set; }
        public PlayerNetwork Net { get; private set; }

        private GameInput _input;
        private float _pitch, _yaw;
        private float _bobPhase;
        private float _footstepDistance;
        private GameContext _ctx;
        private float _vitalsReportTimer;

        public event System.Action<int> SelectedSlotChanged;

        public void ActivateLocal(PlayerNetwork net)
        {
            Net = net;
            _ctx = GameContext.Current;
            IsLocal = true;
            gameObject.layer = 2; // Ignore Raycast: own collider never blocks interaction rays
            Camera.enabled = true;
            Listener.enabled = true;
            Camera.tag = "MainCamera";
            Motor.enabled = true;
            GetComponent<CharacterController>().enabled = true;
            if (Avatar != null) Avatar.gameObject.SetActive(false);
            _yaw = transform.eulerAngles.y;
            _input = new GameInput();
            _input.Enable();
            Motor.Landed += OnLanded;
            Motor.Jumped += OnJumped;
            Vitals.Died += OnDied;
            if (_ctx.Streamer != null) _ctx.Streamer.SetObserver(transform);
            var ocean = FindAnyObjectByType<OceanView>();
            if (ocean != null) ocean.Follow = Camera.transform;
            var menuCam = GameObject.FindWithTag("MenuCamera");
            if (menuCam != null) menuCam.SetActive(false);
            HudController.Instance?.BindLocalPlayer(this);
            ApplySettings();
            GameSettings.Changed += ApplySettings;
        }

        public void ActivateRemote(PlayerNetwork net)
        {
            Net = net;
            IsLocal = false;
            Camera.enabled = false;
            Listener.enabled = false;
            Motor.enabled = false;
            GetComponent<CharacterController>().enabled = false;
            if (ViewModel != null) ViewModel.gameObject.SetActive(false);
            if (Avatar != null) { Avatar.gameObject.SetActive(true); Avatar.SetName(net.DisplayName.Value.ToString()); }
        }

        private void OnDestroy()
        {
            if (!IsLocal) return;
            GameSettings.Changed -= ApplySettings;
            _input?.Dispose();
            HudController.Instance?.UnbindLocalPlayer(this);
            // MenuBackdrop re-activates the menu camera when the session ends.
        }

        private void ApplySettings()
        {
            Camera.fieldOfView = GameSettings.Current.FieldOfView;
            if (_ctx?.Audio != null)
            {
                _ctx.Audio.MasterVolume = GameSettings.Current.MasterVolume;
                _ctx.Audio.EffectsVolume = GameSettings.Current.EffectsVolume;
                _ctx.Audio.UiVolume = GameSettings.Current.UiVolume;
            }
        }

        public ItemDefinition HeldItem
        {
            get
            {
                if (Net == null || Net.Inventory == null) return null;
                var s = Net.Inventory[SelectedSlot];
                return s.IsEmpty ? null : _ctx.Database.Items.Get(s.ItemId);
            }
        }

        /// <summary>Sets view orientation (used for respawn, save restore and automated playtests).</summary>
        public void SetLook(float yaw, float pitch)
        {
            _yaw = yaw;
            _pitch = Mathf.Clamp(pitch, -88f, 88f);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
        }

        public void SelectSlot(int slot)
        {
            slot = (slot % SessionServer.HotbarSlots + SessionServer.HotbarSlots) % SessionServer.HotbarSlots;
            if (slot == SelectedSlot) return;
            SelectedSlot = slot;
            SelectedSlotChanged?.Invoke(slot);
            _ctx?.Audio?.PlayUi(SfxId.UiHover);
        }

        private void Update()
        {
            if (!IsLocal) return;
            if (_ctx == null || !_ctx.WorldReady) return;
            float dt = Time.deltaTime;

            if (!Placed)
            {
                TryPlaceOnTerrain();
                return;
            }

            bool menu = UiState.BlockingMenuOpen;
            var hud = HudController.Instance;
            if (_input.Inventory.WasPressedThisFrame()) hud?.ToggleInventory();
            if (_input.Build.WasPressedThisFrame()) { if (Builder.Active) Builder.Cancel(); else hud?.ToggleBuildMenu(); }
            if (_input.Handbook.WasPressedThisFrame()) hud?.ToggleHandbook();
            if (_input.Overview.WasPressedThisFrame()) hud?.ToggleOverview();
            if (_input.QuickSave.WasPressedThisFrame() && NetworkSession.Instance?.Server != null) NetworkSession.Instance.Server.Save(out _);
            if (_input.Pause.WasPressedThisFrame())
            {
                if (Builder.Active && !menu) Builder.Cancel();
                else hud?.TogglePause();
            }
            _vitalsReportTimer += dt;
            if (_vitalsReportTimer > 5f) { _vitalsReportTimer = 0f; Net.ReportVitals(Vitals.Health, Vitals.Hunger, Vitals.Thirst); }
            Cursor.lockState = menu ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = menu;

            Vector2 move = menu ? Vector2.zero : _input.Move.ReadValue<Vector2>();
            Vector2 look = menu ? Vector2.zero : _input.Look.ReadValue<Vector2>();

            if (!menu)
            {
                var s = GameSettings.Current;
                _yaw += look.x * s.MouseSensitivity;
                _pitch += (s.InvertY ? look.y : -look.y) * s.MouseSensitivity;
                _pitch = Mathf.Clamp(_pitch, -88f, 88f);
                transform.rotation = Quaternion.Euler(0f, _yaw, 0f);

                for (int i = 0; i < _input.Hotbar.Length; i++)
                    if (_input.Hotbar[i].WasPressedThisFrame()) SelectSlot(i);
                float scroll = _input.Scroll.ReadValue<float>();
                if (scroll > 0.1f) SelectSlot(SelectedSlot - 1);
                else if (scroll < -0.1f) SelectSlot(SelectedSlot + 1);
            }

            bool asleep = Net != null && Net.Sleeping;
            if (asleep) move = Vector2.zero; // lying on the bed: no walking (E gets up)
            bool sprint = !menu && !asleep && _input.Sprint.IsPressed();
            bool crouch = !menu && _input.Crouch.IsPressed();
            bool jumpPressed = !menu && !asleep && _input.Jump.WasPressedThisFrame() && Vitals.Stamina >= Vitals.JumpCost;
            bool jumpHeld = !menu && _input.Jump.IsPressed();
            Motor.Tick(move, sprint, crouch, jumpPressed, jumpHeld, !Vitals.Exhausted, dt);
            Vitals.Tick(Motor.IsSprinting && Motor.HorizontalSpeed > 1f, Motor.IsSwimming && move.sqrMagnitude > 0.01f, dt);
            Footsteps(dt);

            // Camera: pitch, subtle optional bob, trauma shake.
            float motion = GameSettings.Current.CameraMotion;
            float speed = Motor.HorizontalSpeed;
            _bobPhase += dt * (Motor.IsGrounded ? speed * 1.7f : 0f);
            Vector3 bob = new Vector3(Mathf.Cos(_bobPhase * 0.5f) * 0.016f, Mathf.Sin(_bobPhase) * 0.022f, 0f) * (motion * Mathf.Clamp01(speed / 5f));
            Vector3 shake = GameplayCamera.Sample(dt);
            Camera.transform.localPosition = bob;
            Camera.transform.localRotation = Quaternion.Euler(_pitch + shake.y, shake.x, 0f);
            float targetFov = GameSettings.Current.FieldOfView + (Motor.IsSprinting ? 4f * motion : 0f);
            Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, targetFov, dt * 6f);

            var held = HeldItem;
            ViewModel?.Show(Builder.Active ? null : held);
            ViewModel?.Tick(speed, look, motion, dt);
            if (menu) return;
            if (Builder.Active)
            {
                // Holding X also picks things up while a build piece is selected.
                Builder.TickDeconstruct(Camera, Net, _input.Deconstruct.IsPressed(), dt);
                if (Builder.DeconstructTarget != null) return;
                Builder.Tick(Camera, Net, _input.Primary.WasPressedThisFrame(), _input.Rotate.WasPressedThisFrame());
                if (_input.Secondary.WasPressedThisFrame()) Builder.Cancel();
                return;
            }
            Builder.TickDeconstruct(Camera, Net, _input.Deconstruct.IsPressed(), dt);
            Interactor.Tick(Camera, _input.Primary.WasPressedThisFrame(), _input.Primary.IsPressed(), _input.Interact.WasPressedThisFrame(),
                _input.Secondary.WasPressedThisFrame(), held, SelectedSlot, Net, ViewModel, Vitals, dt);
        }

        private void TryPlaceOnTerrain()
        {
            Vector3 p = transform.position;
            if (!_ctx.Streamer.IsReadyAt(p)) return;
            float y = _ctx.Generator.SurfaceHeight(p.x, p.z);
            Motor.Teleport(new Vector3(p.x, Mathf.Max(y, 0f) + 0.15f, p.z));
            Placed = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void Footsteps(float dt)
        {
            if (!Motor.IsGrounded || Motor.IsSwimming) return;
            _footstepDistance += Motor.HorizontalSpeed * dt;
            float stride = Motor.IsSprinting ? 2.4f : Motor.IsCrouching ? 1.4f : 1.9f;
            if (_footstepDistance < stride) return;
            _footstepDistance = 0f;
            _ctx.Audio?.Play(SfxId.Footstep, transform.position);
        }

        private void OnJumped() { Vitals.SpendJump(); _ctx.Audio?.Play(SfxId.Jump, transform.position); }

        private void OnLanded(float speed)
        {
            Vitals.OnLanded(speed);
            if (speed > 8f) GameplayCamera.Shake(Mathf.Clamp01((speed - 8f) / 15f));
            _ctx.Audio?.Play(SfxId.Footstep, transform.position);
        }

        private void OnDied()
        {
            HudController.Instance?.ShowToast("You collapsed… and wake up back at camp.", ToastKind.Warning);
            Motor.Teleport(_ctx.SpawnPoint + Vector3.up * 0.3f);
            Vitals.ResetVitals();
        }

        public void PlayRemoteSwing() => Avatar?.PlaySwing();
    }
}
