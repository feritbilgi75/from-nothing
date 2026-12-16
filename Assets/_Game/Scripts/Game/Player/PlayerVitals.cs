using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Health, stamina, hunger and thirst. Simulated by the owning client (see KNOWN_ISSUES.md); eating and drinking
    /// are host-validated (food items / water are removed authoritatively). Difficulty scales decay; Relaxed disables
    /// starvation damage so builders can focus on engineering.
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

        [Header("Survival")]
        public float MaxHunger = 100f;
        public float MaxThirst = 100f;
        [Tooltip("Points lost per minute at Normal difficulty.")]
        public float HungerPerMinute = 2.2f;
        public float ThirstPerMinute = 3.2f;
        public float StarvationDamagePerSecond = 0.6f;

        public float Health { get; private set; }
        public float Stamina { get; private set; }
        public float Hunger { get; private set; }
        public float Thirst { get; private set; }
        public bool Exhausted { get; private set; }
        public event System.Action Died;

        private float _regenBlockedUntil;

        private void Awake() { Health = MaxHealth; Stamina = MaxStamina; Hunger = MaxHunger; Thirst = MaxThirst; }

        public void ResetVitals() { Health = MaxHealth; Stamina = MaxStamina; Hunger = Mathf.Max(Hunger, 50f); Thirst = Mathf.Max(Thirst, 50f); Exhausted = false; }

        public void Restore(float health, float hunger, float thirst)
        {
            Health = Mathf.Clamp(health, 1f, MaxHealth);
            Hunger = Mathf.Clamp(hunger, 0f, MaxHunger);
            Thirst = Mathf.Clamp(thirst, 0f, MaxThirst);
        }

        /// <summary>A night's sleep: stamina restored, hunger/thirst drained at a reduced rate (never below the floor),
        /// health untouched (no healing exploit).</summary>
        public void ApplySleep(double seconds)
        {
            var (h, t) = FromNothing.Gameplay.SleepEffects.After(Hunger, Thirst, HungerPerMinute, ThirstPerMinute, seconds);
            Hunger = h; Thirst = t; Stamina = MaxStamina; Exhausted = false;
        }

        public void Eat(float nutrition, float hydration)
        {
            Hunger = Mathf.Min(MaxHunger, Hunger + nutrition);
            Thirst = Mathf.Min(MaxThirst, Thirst + hydration);
        }

        public static float DifficultyScale(string difficulty)
        {
            switch (difficulty)
            {
                case "Relaxed": return 0.5f;
                case "Hard": return 1.5f;
                default: return 1f;
            }
        }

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

            string diff = GameContext.Current != null ? GameContext.Current.Difficulty : "Normal";
            float scale = DifficultyScale(diff);
            Hunger = Mathf.Max(0f, Hunger - HungerPerMinute * scale * dt / 60f);
            Thirst = Mathf.Max(0f, Thirst - ThirstPerMinute * scale * dt / 60f);

            bool starving = Hunger <= 0f || Thirst <= 0f;
            if (starving && diff != "Relaxed") ApplyDamage(StarvationDamagePerSecond * scale * dt);
            else if (Health > 0f && Hunger > 30f && Thirst > 30f) Health = Mathf.Min(MaxHealth, Health + HealthRegenPerSecond * dt);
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
