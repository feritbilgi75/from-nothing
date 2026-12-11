using System.Collections.Generic;
using FromNothing.Items;

namespace FromNothing.Simulation
{
    /// <summary>Production accounting for milestones, the production overview and diagnostics.</summary>
    public sealed class FactoryStats
    {
        public readonly Dictionary<int, double> MachineProduced = new Dictionary<int, double>();
        public readonly Dictionary<int, double> Consumed = new Dictionary<int, double>();
        public readonly Dictionary<string, int> PlacedCounts = new Dictionary<string, int>();
        public readonly Dictionary<string, double> FluidProduced = new Dictionary<string, double>();
        public readonly Dictionary<string, double> FluidConsumed = new Dictionary<string, double>();
        public long ItemsTransported;
        public long LogicSwitches;
        public float MechanicalNow, ElectricalNow, PeakMechanical, PeakElectrical;

        // Rolling per-minute rates (12 buckets × 5 s).
        private readonly Dictionary<int, double[]> _producedBuckets = new Dictionary<int, double[]>();
        private readonly Dictionary<int, double[]> _consumedBuckets = new Dictionary<int, double[]>();
        private int _bucket;
        private float _bucketTimer;
        private float _mechAcc, _elecAcc;

        public void OnPlaced(BuildableDefinition d) { PlacedCounts.TryGetValue(d.Id, out int n); PlacedCounts[d.Id] = n + 1; }
        public void OnRemoved(BuildableDefinition d) { PlacedCounts.TryGetValue(d.Id, out int n); PlacedCounts[d.Id] = System.Math.Max(0, n - 1); }

        public void OnMachineProduced(int item, int count)
        {
            MachineProduced.TryGetValue(item, out double v); MachineProduced[item] = v + count;
            Bucket(_producedBuckets, item)[_bucket] += count;
        }

        public void OnConsumed(int item, int count)
        {
            Consumed.TryGetValue(item, out double v); Consumed[item] = v + count;
            Bucket(_consumedBuckets, item)[_bucket] += count;
        }

        public void OnFluidProduced(string f, float l) { FluidProduced.TryGetValue(f, out double v); FluidProduced[f] = v + l; }
        public void OnFluidConsumed(string f, float l) { FluidConsumed.TryGetValue(f, out double v); FluidConsumed[f] = v + l; }
        public void OnTransported() => ItemsTransported++;
        public void OnLogicSwitch() => LogicSwitches++;
        public void OnMechanical(float kw) => _mechAcc += kw;
        public void OnElectrical(float kw) => _elecAcc += kw;

        private static double[] Bucket(Dictionary<int, double[]> d, int item)
        {
            if (!d.TryGetValue(item, out var b)) d[item] = b = new double[12];
            return b;
        }

        public void EndTick(float dt, Factory f)
        {
            MechanicalNow = _mechAcc; ElectricalNow = _elecAcc;
            if (MechanicalNow > PeakMechanical) PeakMechanical = MechanicalNow;
            if (ElectricalNow > PeakElectrical) PeakElectrical = ElectricalNow;
            _mechAcc = 0f; _elecAcc = 0f;
            _bucketTimer += dt;
            if (_bucketTimer >= 5f)
            {
                _bucketTimer = 0f;
                _bucket = (_bucket + 1) % 12;
                foreach (var b in _producedBuckets.Values) b[_bucket] = 0;
                foreach (var b in _consumedBuckets.Values) b[_bucket] = 0;
            }
        }

        public double ProducedPerMinute(int item) { if (!_producedBuckets.TryGetValue(item, out var b)) return 0; double s = 0; foreach (var v in b) s += v; return s; }
        public double ConsumedPerMinute(int item) { if (!_consumedBuckets.TryGetValue(item, out var b)) return 0; double s = 0; foreach (var v in b) s += v; return s; }
        public IEnumerable<int> TrackedItems { get { var set = new HashSet<int>(_producedBuckets.Keys); set.UnionWith(_consumedBuckets.Keys); return set; } }
    }
}
