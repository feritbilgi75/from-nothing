using FromNothing.Items;
using UnityEngine;

namespace FromNothing.Simulation
{
    public sealed partial class Factory
    {
        /// <summary>Reads a numeric signal from an entity (sensor). Unknown sources read 0.</summary>
        public float ReadMetric(ulong source, LogicMetric metric, int item)
        {
            if (metric == LogicMetric.TimeOfDay) return _env.Daylight;
            if (!_entities.TryGetValue(source, out var e)) return 0f;
            switch (metric)
            {
                case LogicMetric.StorageFill:
                {
                    var inv = e.Output ?? e.Input;
                    return inv == null ? 0f : inv.FilledSlots() / (float)inv.SlotCount;
                }
                case LogicMetric.BatteryCharge:
                    if (e.Def.Electrical == ElectricalRole.Battery && e.Def.BatteryCapacity > 0f) return e.BatteryCharge / e.Def.BatteryCapacity;
                    if (e.ElecNet >= 0 && ElecNetworks[e.ElecNet].BatteryCapacity > 0f) return ElecNetworks[e.ElecNet].BatteryCharge / ElecNetworks[e.ElecNet].BatteryCapacity;
                    return 0f;
                case LogicMetric.FluidFill:
                    if (e.FluidNetIn >= 0 && IsFluidStorage(e)) { var n = FluidNetworks[e.FluidNetIn]; return n.Capacity > 0f ? n.Amount / n.Capacity : 0f; }
                    return e.Def.FluidCapacity > 0f ? (e.FluidIn + e.FluidOut) / e.Def.FluidCapacity : 0f;
                case LogicMetric.ItemCount:
                    return (e.Input?.CountOf(item) ?? 0) + (e.Output?.CountOf(item) ?? 0);
                case LogicMetric.PowerSatisfaction:
                    if (e.ElecNet >= 0) return ElecNetworks[e.ElecNet].Satisfaction;
                    if (e.MechNet >= 0) return MechNetworks[e.MechNet].Satisfaction;
                    return 0f;
                case LogicMetric.MachineWorking:
                    return e.Status == MachineStatus.Working ? 1f : 0f;
                default: return 0f;
            }
        }

        private bool Condition(ulong src, LogicMetric m, LogicCompare op, float threshold, int item)
        {
            float v = ReadMetric(src, m, item);
            return op == LogicCompare.Greater ? v > threshold : v < threshold;
        }

        public bool EvaluateRule(ControllerRule r)
        {
            if (r == null || r.MetricA == LogicMetric.None) return false;
            bool a = Condition(r.SourceA, r.MetricA, r.CompareA, r.ThresholdA, r.ItemA);
            if (r.Combine == LogicCombine.Single || r.MetricB == LogicMetric.None) return a;
            bool b = Condition(r.SourceB, r.MetricB, r.CompareB, r.ThresholdB, r.ItemB);
            switch (r.Combine)
            {
                case LogicCombine.And: return a && b;
                case LogicCombine.Or: return a || b;
                case LogicCombine.Xor: return a ^ b;
                default: return a;
            }
        }

        private void TickLogic()
        {
            foreach (var c in _entities.Values)
            {
                if (!c.Def.IsController || c.Rule == null) continue;
                if (!c.Enabled) { c.Status = MachineStatus.Disabled; continue; }
                if (c.Def.Electrical == ElectricalRole.Consumer)
                {
                    c.WantsPower = true;
                    if (c.PowerFactor < 0.5f) { c.Status = MachineStatus.NoPower; continue; }
                }
                bool result = EvaluateRule(c.Rule);
                c.Status = MachineStatus.Working;
                if (result != c.LogicOutput) { c.SwitchCount++; Stats.OnLogicSwitch(); }
                c.LogicOutput = result;
                bool enable = c.Rule.Action == LogicAction.EnableWhenTrue ? result : !result;
                foreach (var t in c.Rule.Targets)
                {
                    if (!_entities.TryGetValue(t, out var target) || target == c) continue;
                    if (target.Enabled != enable)
                    {
                        target.Enabled = enable;
                        if (target.Def.Fluid == FluidRole.Valve) _topologyDirty = true;
                    }
                }
            }
        }
    }
}
