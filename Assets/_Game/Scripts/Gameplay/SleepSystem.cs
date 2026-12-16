using System;
using System.Collections.Generic;

namespace FromNothing.Gameplay
{
    /// <summary>
    /// Sleep rules on the world clock (no second clock): time of day = (worldTime / dayLength + offset) mod 1, exactly
    /// as GameContext.TimeOfDay. Sleeping is allowed from <see cref="EarliestHour"/> until <see cref="LatestHour"/>
    /// (crossing midnight) and always wakes at <see cref="WakeHour"/> of the following morning.
    /// </summary>
    public sealed class SleepRules
    {
        public float EarliestHour = 19f;
        public float LatestHour = 5f;
        public float WakeHour = 6f;
        public double DayLength;
        public double Offset;

        public SleepRules(double dayLength, double offset) { DayLength = dayLength; Offset = offset; }

        public double TimeOfDay(double worldTime)
        {
            double t = (worldTime / DayLength + Offset) % 1.0;
            return t < 0 ? t + 1.0 : t;
        }

        public double Hour(double worldTime) => TimeOfDay(worldTime) * 24.0;

        public bool CanSleepAt(double worldTime)
        {
            double h = Hour(worldTime);
            return EarliestHour > LatestHour ? (h >= EarliestHour || h < LatestHour) : (h >= EarliestHour && h < LatestHour);
        }

        /// <summary>World seconds from <paramref name="worldTime"/> to the next wake time (always &gt; 0 inside the window).</summary>
        public double SecondsUntilWake(double worldTime)
        {
            double now = TimeOfDay(worldTime), wake = WakeHour / 24.0;
            double frac = wake - now;
            if (frac <= 0) frac += 1.0;
            return frac * DayLength;
        }

        /// <summary>Day number (1-based) as shown by the HUD: the day changes at midnight of the world clock.</summary>
        public int Day(double worldTime) => (int)Math.Floor(worldTime / DayLength + Offset) + 1;
    }

    public enum SleepState : byte { Awake = 0, Sleeping = 1 }

    public enum SleepResult : byte { Ok, NotNight, TooFarFromBed, NotABed, BedTaken, Hungry, Thirsty, AlreadySleeping, NotSleeping }

    /// <summary>
    /// Host-side multiplayer sleep coordination. Players lie down (Sleeping) or are Awake; disconnected players are
    /// removed. When every connected player is sleeping (or the configurable fraction), exactly one skip is produced:
    /// <see cref="TryConsumeSkip"/> clears all sleepers so a duplicate message cannot advance time twice.
    /// Nothing here is saved: sleep requests are transient session state.
    /// </summary>
    public sealed class SleepCoordinator
    {
        private readonly HashSet<string> _connected = new HashSet<string>();
        private readonly Dictionary<string, ulong> _sleeping = new Dictionary<string, ulong>(); // player -> bed entity
        public float RequiredFraction = 1f;
        public int SkipsPerformed { get; private set; }

        public int ConnectedCount => _connected.Count;
        public int SleepingCount => _sleeping.Count;
        public bool IsSleeping(string player) => _sleeping.ContainsKey(player);
        public IEnumerable<string> Sleepers => _sleeping.Keys;

        public void Join(string player) { if (!string.IsNullOrEmpty(player)) _connected.Add(player); }
        public void Leave(string player) { _connected.Remove(player); _sleeping.Remove(player); }

        public bool BedOccupied(ulong bed, string except)
        {
            foreach (var kv in _sleeping) if (kv.Value == bed && kv.Key != except) return true;
            return false;
        }

        public SleepResult LieDown(string player, ulong bed)
        {
            if (!_connected.Contains(player)) _connected.Add(player);
            if (_sleeping.ContainsKey(player)) return SleepResult.AlreadySleeping; // duplicate message: no effect
            if (BedOccupied(bed, player)) return SleepResult.BedTaken;
            _sleeping[player] = bed;
            return SleepResult.Ok;
        }

        public SleepResult GetUp(string player) => _sleeping.Remove(player) ? SleepResult.Ok : SleepResult.NotSleeping;

        public int Required => _connected.Count == 0 ? 1 : Math.Max(1, (int)Math.Ceiling(_connected.Count * Math.Min(1f, Math.Max(0.01f, RequiredFraction)) - 1e-6));

        public bool AllReady => _sleeping.Count > 0 && _sleeping.Count >= Required;

        /// <summary>If everyone required is asleep: returns the sleepers (with their beds), clears the state, counts one skip.</summary>
        public bool TryConsumeSkip(out List<KeyValuePair<string, ulong>> sleepers)
        {
            sleepers = null;
            if (!AllReady) return false;
            sleepers = new List<KeyValuePair<string, ulong>>(_sleeping);
            _sleeping.Clear();
            SkipsPerformed++;
            return true;
        }

        /// <summary>Night ended without a skip (e.g. time passed 05:00): everyone gets up.</summary>
        public List<string> CancelAll()
        {
            var l = new List<string>(_sleeping.Keys);
            _sleeping.Clear();
            return l;
        }
    }

    /// <summary>Survival effect of a night's sleep (applied by the owning client, which owns its vitals).</summary>
    public static class SleepEffects
    {
        /// <summary>Hunger/thirst drain while asleep, as a fraction of the awake rate.</summary>
        public const float DrainFactor = 0.35f;
        /// <summary>Sleep never drains below this (no starvation death loop right after waking).</summary>
        public const float Floor = 15f;
        /// <summary>Too hungry / thirsty to fall asleep below this.</summary>
        public const float MinToSleep = 20f;

        public static (float hunger, float thirst) After(float hunger, float thirst, float hungerPerMinute, float thirstPerMinute, double seconds)
        {
            float minutes = (float)(seconds / 60.0);
            float h = hunger - hungerPerMinute * minutes * DrainFactor;
            float t = thirst - thirstPerMinute * minutes * DrainFactor;
            return (Math.Max(Math.Min(hunger, Floor), h), Math.Max(Math.Min(thirst, Floor), t));
        }
    }
}
