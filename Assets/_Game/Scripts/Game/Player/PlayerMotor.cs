using FromNothing.World;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Responsive first-person movement on a CharacterController: walk, sprint, crouch, jump, swim.
    /// Runs only on the owning client; other instances are driven by NetworkTransform.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        [Header("Speeds (m/s)")]
        public float WalkSpeed = 5.2f;
        public float SprintSpeed = 8.4f;
        public float CrouchSpeed = 2.3f;
        public float SwimSpeed = 3.6f;
        [Header("Physics")]
        public float JumpHeight = 1.15f;
        public float Gravity = -22f;
        public float GroundAcceleration = 60f;
        public float AirAcceleration = 12f;
        [Header("Shape")]
        public float StandHeight = 1.8f;
        public float CrouchHeight = 1.15f;
        public float EyeOffsetFromTop = 0.12f;
        public Transform CameraRoot;

        public bool IsGrounded { get; private set; }
        public bool IsSwimming { get; private set; }
        public bool IsSprinting { get; private set; }
        public bool IsCrouching { get; private set; }
        public Vector3 Velocity => _velocity;
        public float HorizontalSpeed => new Vector2(_velocity.x, _velocity.z).magnitude;
        public float LastLandingSpeed { get; private set; }
        public event System.Action<float> Landed;
        public event System.Action Jumped;

        private CharacterController _cc;
        private Vector3 _velocity;
        private float _currentHeight;
        private bool _wasGrounded;
        private float _airTime;
        private float _stepSmooth, _lastY;

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _currentHeight = StandHeight;
        }

        public void Teleport(Vector3 position)
        {
            _cc.enabled = false;
            transform.position = position;
            _velocity = Vector3.zero;
            _lastY = position.y; _stepSmooth = 0f;
            _cc.enabled = true;
            GraphicsQuality.ResetTemporalHistory(Camera.main); // no TAA ghost of the previous location
        }

        /// <param name="move">Input in [-1,1]² relative to facing.</param>
        public void Tick(Vector2 move, bool sprintHeld, bool crouchHeld, bool jumpPressed, bool jumpHeld, bool canSprint, float dt)
        {
            var gen = GameContext.Current != null ? GameContext.Current.Generator : null;
            float waterSurface = gen != null ? gen.WaterLevel(transform.position.x, transform.position.z) : WorldGenerator.SeaLevel;
            float chest = transform.position.y + _cc.height * 0.55f;
            IsSwimming = chest < waterSurface - 0.1f;

            // Crouch (stand back up only if there is headroom).
            bool wantCrouch = crouchHeld && !IsSwimming;
            if (!wantCrouch && IsCrouching && Physics.SphereCast(transform.position + Vector3.up * (_cc.radius + 0.05f), _cc.radius * 0.9f, Vector3.up, out _, StandHeight - _cc.radius, ~0, QueryTriggerInteraction.Ignore))
                wantCrouch = true;
            IsCrouching = wantCrouch;
            float targetHeight = IsCrouching ? CrouchHeight : StandHeight;
            _currentHeight = Mathf.MoveTowards(_currentHeight, targetHeight, dt * 6f);
            _cc.height = _currentHeight;
            _cc.center = new Vector3(0f, _currentHeight * 0.5f, 0f);
            // Smooth the eye over step-ups on uneven ground so the view glides instead of snapping.
            float dy = transform.position.y - _lastY;
            _lastY = transform.position.y;
            if (_wasGrounded && dy > 0.01f && dy < 0.6f) _stepSmooth -= dy;
            _stepSmooth = Mathf.Lerp(_stepSmooth, 0f, 1f - Mathf.Exp(-12f * dt));
            if (CameraRoot != null) CameraRoot.localPosition = new Vector3(0f, _currentHeight - EyeOffsetFromTop + _stepSmooth, 0f);

            Vector3 wish = transform.right * move.x + transform.forward * move.y;
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            IsSprinting = sprintHeld && canSprint && move.y > 0.1f && !IsCrouching && !IsSwimming;
            float speed = IsSwimming ? SwimSpeed : IsCrouching ? CrouchSpeed : IsSprinting ? SprintSpeed : WalkSpeed;

            if (IsSwimming)
            {
                Vector3 target = wish * speed;
                float vertical = jumpHeld ? 2.2f : crouchHeld ? -2.2f : 0f;
                // Gentle buoyancy keeps the head at the surface when idle.
                float eye = transform.position.y + _cc.height - EyeOffsetFromTop;
                if (!jumpHeld && !crouchHeld) vertical = Mathf.Clamp((waterSurface + 0.15f - eye) * 2f, -1.5f, 1.5f);
                _velocity = Vector3.MoveTowards(_velocity, new Vector3(target.x, vertical, target.z), 10f * dt);
            }
            else
            {
                Vector3 horiz = new Vector3(_velocity.x, 0f, _velocity.z);
                Vector3 target = wish * speed;
                float accel = IsGrounded ? GroundAcceleration : AirAcceleration;
                horiz = Vector3.MoveTowards(horiz, target, accel * dt);
                _velocity.x = horiz.x;
                _velocity.z = horiz.z;

                if (IsGrounded && _velocity.y < 0f) _velocity.y = -2f;
                if (jumpPressed && IsGrounded && !IsCrouching)
                {
                    _velocity.y = Mathf.Sqrt(JumpHeight * -2f * Gravity);
                    Jumped?.Invoke();
                }
                _velocity.y += Gravity * dt;
            }

            float fallSpeed = -_velocity.y;
            var flags = _cc.Move(_velocity * dt);
            IsGrounded = (flags & CollisionFlags.Below) != 0;
            if ((flags & CollisionFlags.Above) != 0 && _velocity.y > 0f) _velocity.y = 0f;

            if (IsGrounded && !_wasGrounded && _airTime > 0.15f)
            {
                LastLandingSpeed = fallSpeed;
                Landed?.Invoke(fallSpeed);
            }
            _airTime = IsGrounded ? 0f : _airTime + dt;
            _wasGrounded = IsGrounded;
        }
    }
}
