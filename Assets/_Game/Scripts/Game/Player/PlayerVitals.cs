using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Health and stamina for the Phase 1 slice. Hunger/thirst arrive with the survival milestone (Phase 3).
    /// NOTE: currently simulated by the owning client (see KNOWN_ISSUES.md); damage authority moves to the host
    /// when hostile environment damage beyond falling is introduced.
    /// </summary>
    public sealed class PlayerVitals : MonoBehaviour
    {
        public float MaxHealth = 100f;
        public float MaxStamina = 100f;
        public float SprintCostPerSecond = 14f;
        public float SwimCostPerSecond = 6f;
        public float JumpCost = 8f;
        public float StaminaRegenPerSecond = 22f;
        public float StaminaRegenDelay = 0.8f;
        public float HealthRegenPerSecond = 0.6f;
        [Tooltip("Landing speed (m/s) above which fall damage applies.")]
        public float SafeFallSpeed = 13f;
        public float FallDamagePerMs = 6f;

        public float Health { get; private set; }
        public float Stamina { get; private set; }
        public bool Exhausted { get; private set; }
        public event System.Action Died;

        private float _regenBlockedUntil;

        private void Awake() { Health = MaxHealth; Stamina = MaxStamina; }

        public void ResetVitals() { Health = MaxHealth; Stamina = MaxStamina; Exhausted = false; }

        public void Tick(bool sprinting, bool swimming, float dt)
        {
            float cost = (sprinting ? SprintCostPerSecond : 0f) + (swimming ? SwimCostPerSecond : 0f);
            if (cost > 0f)
            {
                Stamina = Mathf.Max(0f, Stamina - cost * dt);
                _regenBlockedUntil = Time.time + StaminaRegenDelay;
            }
            else if (Time.time >= _regenBlockedUntil)
                Stamina = Mathf.Min(MaxStamina, Stamina + StaminaRegenPerSecond * dt);

            if (Stamina <= 0.5f) Exhausted = true;
            else if (Stamina > MaxStamina * 0.25f) Exhausted = false;

            if (Health > 0f) Health = Mathf.Min(MaxHealth, Health + HealthRegenPerSecond * dt);
        }

        public void SpendJump() { Stamina = Mathf.Max(0f, Stamina - JumpCost); _regenBlockedUntil = Time.time + StaminaRegenDelay; }

        public void OnLanded(float speed)
        {
            if (speed <= SafeFallSpeed) return;
            ApplyDamage((speed - SafeFallSpeed) * FallDamagePerMs);
        }

        public void ApplyDamage(float amount)
        {
            if (Health <= 0f || amount <= 0f) return;
            Health = Mathf.Max(0f, Health - amount);
            if (Health <= 0f) Died?.Invoke();
        }
    }
}
