using System;
using System.Collections.Generic;
using FromNothing.Gameplay;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Host-authoritative sleep: players lie down on a bed entity at night; when every connected player sleeps the world
    /// clock advances exactly once to the next 06:00 and the factory catches up in bounded fixed steps (machines still
    /// need their inputs, fuel, water and power; outputs still need room), regrowth runs, then the world is saved.
    /// </summary>
    public sealed partial class SessionServer
    {
        public readonly SleepCoordinator Sleep = new SleepCoordinator();
        public static readonly SleepRules Rules = new SleepRules(GameContext.DayLengthSeconds, GameContext.TimeOfDayOffset);
        public const float BedReach = 4.5f;
        /// <summary>Catch-up step and cap: 550 s of night = 1100 steps of 0.5 s (a fraction of a second on the host).</summary>
        public const float CatchUpStep = 0.5f;
        public const int MaxCatchUpSteps = 4000;

        public struct SleepSkip
        {
            public double Seconds;
            public int DayBefore, DayAfter;
            public List<KeyValuePair<string, ulong>> Sleepers;
            public int Steps;
            public float HostMilliseconds;
            public double WorldTimeAfter;
        }

        /// <summary>Raised on the host after a successful skip (networking wakes the clients).</summary>
        public event Action<SleepSkip> SleptThrough;
        /// <summary>Raised when sleepers were sent back up without a skip (morning came, bed removed).</summary>
        public event Action<List<string>> SleepCancelled;
        public SleepSkip? LastSkip { get; private set; }

        public SleepResult RequestSleep(PlayerRecord p, ulong bedId, Vector3 playerPos)
        {
            if (p == null) return SleepResult.NotABed;
            if (Sleep.IsSleeping(p.PlayerId)) return SleepResult.AlreadySleeping;
            if (Factory == null || !Factory.TryGet(bedId, out var bed) || !bed.Def.IsBed) return SleepResult.NotABed;
            var centre = new Vector3(bed.VisualPosition.x, playerPos.y, bed.VisualPosition.z);
            if ((centre - playerPos).sqrMagnitude > BedReach * BedReach) return SleepResult.TooFarFromBed;
            if (!Rules.CanSleepAt(WorldTime)) return SleepResult.NotNight;
            if (p.HasVitals && p.Hunger < SleepEffects.MinToSleep) return SleepResult.Hungry;
            if (p.HasVitals && p.Thirst < SleepEffects.MinToSleep) return SleepResult.Thirsty;
            return Sleep.LieDown(p.PlayerId, bedId);
        }

        public SleepResult CancelSleep(PlayerRecord p) => p == null ? SleepResult.NotSleeping : Sleep.GetUp(p.PlayerId);

        /// <summary>Everyone must have been in bed this long (real seconds) so the screens can fade to black first.</summary>
        public const float FallAsleepSeconds = 2f;
        private float _allAsleepFor;

        private void TickSleep(float dt)
        {
            if (Sleep.SleepingCount == 0) { _allAsleepFor = 0f; return; }
            // The night ended (or the clock was moved) while people waited: everybody gets up.
            if (!Rules.CanSleepAt(WorldTime)) { _allAsleepFor = 0f; var up = Sleep.CancelAll(); SleepCancelled?.Invoke(up); return; }
            if (!Sleep.AllReady) { _allAsleepFor = 0f; return; }
            _allAsleepFor += dt;
            if (_allAsleepFor < FallAsleepSeconds) return;
            _allAsleepFor = 0f;
            if (Sleep.TryConsumeSkip(out var sleepers)) PerformSkip(sleepers);
        }

        /// <summary>Advances world time by <paramref name="seconds"/> with bounded simulation catch-up. Host only.</summary>
        public int AdvanceTime(double seconds)
        {
            if (seconds <= 0) return 0;
            int steps = Mathf.Clamp(Mathf.CeilToInt((float)(seconds / CatchUpStep)), 1, MaxCatchUpSteps);
            float step = (float)(seconds / steps);
            for (int i = 0; i < steps; i++) Factory?.Tick(step);
            WorldTime += seconds;
            Gathering.ProcessRegrowth(WorldTime);
            Progression.Evaluate();
            return steps;
        }

        private void PerformSkip(List<KeyValuePair<string, ulong>> sleepers)
        {
            double seconds = Rules.SecondsUntilWake(WorldTime);
            var skip = new SleepSkip { Seconds = seconds, DayBefore = Rules.Day(WorldTime), Sleepers = sleepers };
            var sw = System.Diagnostics.Stopwatch.StartNew();
            skip.Steps = AdvanceTime(seconds);
            skip.HostMilliseconds = (float)sw.Elapsed.TotalMilliseconds;
            skip.DayAfter = Rules.Day(WorldTime);
            skip.WorldTimeAfter = WorldTime;
            LastSkip = skip;
            Debug.Log($"[Sleep] skipped {seconds:F0}s (day {skip.DayBefore} -> {skip.DayAfter}) in {skip.Steps} steps, {skip.HostMilliseconds:F1} ms");
            SleptThrough?.Invoke(skip);
            Save(out _); // a night is worth an autosave (same safe save path, same slot)
        }
    }
}
