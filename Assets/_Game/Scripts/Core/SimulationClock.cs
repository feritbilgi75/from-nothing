using System;

namespace FromNothing.Core
{
    public interface ISimulationClock
    {
        /// <summary>Fixed tick length in seconds.</summary>
        double TickInterval { get; }
        long Tick { get; }
        double SimulationTime { get; }
    }

    /// <summary>
    /// Accumulator-based fixed-step clock, independent of rendering frame rate.
    /// Call <see cref="Advance"/> once per frame with the real delta; it reports how many ticks to run.
    /// </summary>
    public sealed class FixedStepClock : ISimulationClock
    {
        private double _accumulator;
        public double TickInterval { get; }
        public long Tick { get; private set; }
        public double SimulationTime => Tick * TickInterval;
        public int MaxTicksPerFrame { get; set; } = 8;

        public FixedStepClock(double ticksPerSecond)
        {
            if (ticksPerSecond <= 0) throw new ArgumentOutOfRangeException(nameof(ticksPerSecond));
            TickInterval = 1.0 / ticksPerSecond;
        }

        public int Advance(double realDelta)
        {
            _accumulator += Math.Max(0, realDelta);
            int ticks = 0;
            while (_accumulator >= TickInterval && ticks < MaxTicksPerFrame)
            {
                _accumulator -= TickInterval;
                Tick++;
                ticks++;
            }
            if (ticks == MaxTicksPerFrame) _accumulator = 0; // drop backlog instead of spiralling
            return ticks;
        }

        public void SetTick(long tick) { Tick = tick; _accumulator = 0; }
    }
}
