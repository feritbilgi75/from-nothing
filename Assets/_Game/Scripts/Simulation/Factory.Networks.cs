using System.Collections.Generic;
using FromNothing.Items;
using UnityEngine;

namespace FromNothing.Simulation
{
    public sealed class MechanicalNetwork
    {
        public readonly List<Entity> Members = new List<Entity>();
        public float Supply, Demand, Satisfaction = 1f, LossFactor = 1f;
        public bool Jammed;
        public int Transmission;
    }

    public sealed class ElectricalNetwork
    {
        public readonly List<Entity> Members = new List<Entity>();
        public float Generation, Demand, Satisfaction = 1f, BatteryCharge, BatteryCapacity, BatteryFlow;
    }

    public sealed class FluidNetwork
    {
        public readonly List<Entity> Storage = new List<Entity>();
        public readonly List<(Entity e, bool output)> Ports = new List<(Entity, bool)>();
        public float Capacity;
        public string Type;
        public bool Mixed;
        public float Amount;
    }

    public sealed partial class Factory
    {
        /// <summary>Litres of steam per kJ of work (simplified, internally consistent).</summary>
        public const float SteamPerKJ = 0.5f;
        public const float TransmissionLossPerPart = 0.012f;

        public readonly List<MechanicalNetwork> MechNetworks = new List<MechanicalNetwork>();
        public readonly List<ElectricalNetwork> ElecNetworks = new List<ElectricalNetwork>();
        public readonly List<FluidNetwork> FluidNetworks = new List<FluidNetwork>();

        // ------------------------------------------------------------------ union-find
        private readonly Dictionary<int, int> _uf = new Dictionary<int, int>();
        private int Find(int a) { while (_uf[a] != a) { _uf[a] = _uf[_uf[a]]; a = _uf[a]; } return a; }
        private void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) _uf[a] = b; }

        private static bool IsFluidStorage(Entity e) => e.Def.Fluid == FluidRole.Pipe || e.Def.Fluid == FluidRole.Tank || e.Def.Fluid == FluidRole.Pump || (e.Def.Fluid == FluidRole.Valve && e.Enabled);
        private static bool HasFluidPorts(Entity e) => e.Def.Fluid == FluidRole.None && e.Def.FluidCapacity > 0f;

        /// <summary>
        /// Entities touching a cell's six faces. Horizontal neighbours tolerate a ±1 m step so networks follow
        /// uneven ground (same rule as conveyors).
        /// </summary>
        private IEnumerable<(Entity e, Vector3Int cell)> Touching(Vector3Int c, Entity self)
        {
            foreach (var d in BuildGrid.All6)
            {
                var n = At(c + d);
                if (n != null && n != self) { yield return (n, c + d); continue; }
                if (d.y != 0) continue;
                n = At(c + d + Vector3Int.up);
                if (n != null && n != self) { yield return (n, c + d + Vector3Int.up); continue; }
                n = At(c + d + Vector3Int.down);
                if (n != null && n != self) yield return (n, c + d + Vector3Int.down);
            }
        }

        private static bool CoversLoose(Entity e, Vector3Int cell)
            => e.Cells.Contains(cell) || e.Cells.Contains(cell + Vector3Int.up) || e.Cells.Contains(cell + Vector3Int.down);

        public void RebuildNetworks()
        {
            var list = new List<Entity>(_entities.Values);
            var index = new Dictionary<Entity, int>();
            for (int i = 0; i < list.Count; i++) index[list[i]] = i;

            // ---------------- mechanical
            _uf.Clear();
            foreach (var e in list) if (e.Def.Mechanical != MechanicalRole.None) _uf[index[e]] = index[e];
            foreach (var e in list)
            {
                if (e.Def.Mechanical == MechanicalRole.None) continue;
                foreach (var c in e.Cells)
                foreach (var (n, _) in Touching(c, e))
                    if (n.Def.Mechanical != MechanicalRole.None) Union(index[e], index[n]);
            }
            MechNetworks.Clear();
            var mechRoots = new Dictionary<int, int>();
            foreach (var e in list)
            {
                e.MechNet = -1;
                if (e.Def.Mechanical == MechanicalRole.None) continue;
                int root = Find(index[e]);
                if (!mechRoots.TryGetValue(root, out int net)) { net = MechNetworks.Count; mechRoots[root] = net; MechNetworks.Add(new MechanicalNetwork()); }
                e.MechNet = net;
                MechNetworks[net].Members.Add(e);
                if (e.Def.Mechanical == MechanicalRole.Shaft || e.Def.Mechanical == MechanicalRole.Gearbox) MechNetworks[net].Transmission++;
            }
            foreach (var net in MechNetworks) PropagateRpm(net);

            // ---------------- electrical (adjacency + pole range)
            _uf.Clear();
            var elec = new List<Entity>();
            foreach (var e in list) if (e.Def.Electrical != ElectricalRole.None) { _uf[index[e]] = index[e]; elec.Add(e); }
            foreach (var e in elec)
            {
                foreach (var c in e.Cells)
                foreach (var (n, _) in Touching(c, e))
                    if (n.Def.Electrical != ElectricalRole.None) Union(index[e], index[n]);
                if (e.Def.Electrical != ElectricalRole.Pole) continue;
                float r = e.Def.PoleRange;
                foreach (var o in elec)
                {
                    if (o == e) continue;
                    float range = o.Def.Electrical == ElectricalRole.Pole ? Mathf.Max(r, o.Def.PoleRange) : r;
                    if ((o.VisualPosition - e.VisualPosition).sqrMagnitude <= range * range) Union(index[e], index[o]);
                }
            }
            ElecNetworks.Clear();
            var elecRoots = new Dictionary<int, int>();
            foreach (var e in list)
            {
                e.ElecNet = -1;
                if (e.Def.Electrical == ElectricalRole.None) continue;
                int root = Find(index[e]);
                if (!elecRoots.TryGetValue(root, out int net)) { net = ElecNetworks.Count; elecRoots[root] = net; ElecNetworks.Add(new ElectricalNetwork()); }
                e.ElecNet = net;
                ElecNetworks[net].Members.Add(e);
            }

            // ---------------- fluids: node id = entityIndex * 2 + side (0 = in / single, 1 = out)
            _uf.Clear();
            foreach (var e in list)
            {
                int i = index[e];
                if (IsFluidStorage(e)) _uf[i * 2] = i * 2;
                else if (HasFluidPorts(e)) { _uf[i * 2] = i * 2; _uf[i * 2 + 1] = i * 2 + 1; }
            }
            foreach (var e in list)
            {
                if (!IsFluidStorage(e)) continue;
                foreach (var c in e.Cells)
                foreach (var (n, _) in Touching(c, e))
                {
                    int node = FluidNodeFacing(n, c, index);
                    if (node >= 0) Union(index[e] * 2, node);
                }
            }
            // Machine-to-machine direct fluid connections (e.g. boiler output face touching an engine input face).
            foreach (var e in list)
            {
                if (!HasFluidPorts(e)) continue;
                var n = Near(e.FrontCell, e);
                if (n != null && n != e && HasFluidPorts(n))
                {
                    int node = FluidNodeFacing(n, e.FrontCell - BuildGrid.Dir(e.Rotation), index);
                    if (node >= 0) Union(index[e] * 2 + 1, node);
                }
            }
            FluidNetworks.Clear();
            var fluidRoots = new Dictionary<int, int>();
            int NetFor(int node)
            {
                int root = Find(node);
                if (!fluidRoots.TryGetValue(root, out int net)) { net = FluidNetworks.Count; fluidRoots[root] = net; FluidNetworks.Add(new FluidNetwork()); }
                return net;
            }
            foreach (var e in list)
            {
                e.FluidNetIn = e.FluidNetOut = -1;
                int i = index[e];
                if (IsFluidStorage(e))
                {
                    int net = NetFor(i * 2);
                    e.FluidNetIn = net;
                    FluidNetworks[net].Storage.Add(e);
                    FluidNetworks[net].Capacity += e.Def.FluidCapacity;
                }
                else if (HasFluidPorts(e))
                {
                    e.FluidNetIn = NetFor(i * 2);
                    e.FluidNetOut = NetFor(i * 2 + 1);
                    FluidNetworks[e.FluidNetIn].Ports.Add((e, false));
                    FluidNetworks[e.FluidNetOut].Ports.Add((e, true));
                }
            }
        }

        /// <summary>Which fluid node of <paramref name="n"/> faces the neighbouring cell <paramref name="from"/>?</summary>
        private int FluidNodeFacing(Entity n, Vector3Int from, Dictionary<Entity, int> index)
        {
            int i = index[n];
            if (IsFluidStorage(n)) return i * 2;
            if (!HasFluidPorts(n)) return -1;
            if (n.BackCell == from || (n.BackCell + Vector3Int.up) == from || (n.BackCell + Vector3Int.down) == from) return i * 2;
            if (n.FrontCell == from || (n.FrontCell + Vector3Int.up) == from || (n.FrontCell + Vector3Int.down) == from) return i * 2 + 1;
            return -1;
        }

        // ------------------------------------------------------------------ mechanical

        private void PropagateRpm(MechanicalNetwork net)
        {
            net.Jammed = false;
            var rpm = new Dictionary<Entity, float>();
            var queue = new Queue<Entity>();
            foreach (var g in net.Members)
            {
                if (g.Def.Mechanical != MechanicalRole.Generator || rpm.ContainsKey(g)) continue;
                rpm[g] = g.Def.Rpm > 0f ? g.Def.Rpm : 60f;
                queue.Enqueue(g);
                while (queue.Count > 0)
                {
                    var a = queue.Dequeue();
                    foreach (var c in a.Cells)
                    foreach (var (b, _) in Touching(c, a))
                    {
                        if (b.Def.Mechanical == MechanicalRole.None) continue;
                        float side = rpm[a];
                        if (a.Def.Mechanical == MechanicalRole.Gearbox && CoversLoose(b, a.FrontCell)) side *= Mathf.Max(0.01f, a.Def.Rpm);
                        float into = side;
                        if (b.Def.Mechanical == MechanicalRole.Gearbox && CoversLoose(a, b.FrontCell)) into /= Mathf.Max(0.01f, b.Def.Rpm);
                        // Generators impose their own nominal speed: a different driven speed is a gear conflict.
                        if (b.Def.Mechanical == MechanicalRole.Generator)
                        {
                            float nominal = b.Def.Rpm > 0f ? b.Def.Rpm : 60f;
                            if (Mathf.Abs(nominal - into) > nominal * 0.01f + 0.01f) net.Jammed = true;
                        }
                        if (rpm.TryGetValue(b, out float existing))
                        {
                            if (Mathf.Abs(existing - into) > existing * 0.01f + 0.01f) net.Jammed = true;
                            continue;
                        }
                        rpm[b] = into;
                        queue.Enqueue(b);
                    }
                }
            }
            foreach (var m in net.Members) m.Rpm = rpm.TryGetValue(m, out float r) ? r : 0f;
        }

        private float GeneratorAvailable(Entity g, float nominal, float dt)
        {
            switch (g.Def.Source)
            {
                case GeneratorSource.WaterFlow: return nominal * g.EnvironmentFactor;
                case GeneratorSource.Wind: return nominal * g.EnvironmentFactor * Mathf.Lerp(0.35f, 1.15f, _env.Wind);
                case GeneratorSource.Solar: return nominal * _env.Daylight;
                case GeneratorSource.Steam:
                    if (g.FluidInType != "steam" || g.FluidIn <= 0f) return 0f;
                    return Mathf.Min(nominal, g.FluidIn / (SteamPerKJ * dt));
                case GeneratorSource.Fuel:
                    if (g.FuelRemaining <= 0f) TryRefuel(g);
                    return g.FuelRemaining > 0f ? nominal : 0f;
                case GeneratorSource.Mechanical: return nominal * g.PowerFactor;
                default: return nominal;
            }
        }

        private void ConsumeGeneratorInput(Entity g, float producedKw, float dt)
        {
            if (g.Def.Source == GeneratorSource.Steam) g.FluidIn = Mathf.Max(0f, g.FluidIn - producedKw * dt * SteamPerKJ);
            else if (g.Def.Source == GeneratorSource.Fuel && producedKw > 0f) g.FuelRemaining = Mathf.Max(0f, g.FuelRemaining - dt);
        }

        private void SolveMechanical(float dt)
        {
            foreach (var net in MechNetworks)
            {
                net.Supply = 0f; net.Demand = 0f;
                foreach (var m in net.Members)
                {
                    if (m.Def.Mechanical == MechanicalRole.Generator && m.Enabled) { m.GeneratedKw = GeneratorAvailable(m, m.Def.MechanicalPower, dt); net.Supply += m.GeneratedKw; }
                    else if (m.Def.Mechanical == MechanicalRole.Consumer && m.Enabled && (m.WantsPower || DynamoHasLoad(m))) net.Demand += m.Def.MechanicalPower;
                }
                net.LossFactor = Mathf.Pow(1f - TransmissionLossPerPart, net.Transmission);
                float eff = net.Supply * net.LossFactor;
                net.Satisfaction = net.Jammed ? 0f : net.Demand > 0f ? Mathf.Clamp01(eff / net.Demand) : 1f;
                float util = eff > 0f ? Mathf.Clamp01(net.Demand / eff) : 0f;
                foreach (var m in net.Members)
                {
                    if (m.Def.Mechanical == MechanicalRole.Consumer) m.PowerFactor = net.Satisfaction;
                    if (m.Def.Mechanical == MechanicalRole.Generator) ConsumeGeneratorInput(m, m.GeneratedKw * util, dt);
                    if (net.Jammed) m.Status = MachineStatus.Jammed;
                }
                Stats.OnMechanical(eff);
            }
            foreach (var e in _entities.Values)
                if (e.MechNet < 0 && e.Def.Mechanical == MechanicalRole.Consumer) e.PowerFactor = 0f;
        }

        private bool DynamoHasLoad(Entity m)
        {
            if (m.Def.Electrical != ElectricalRole.Generator || m.ElecNet < 0) return false;
            var en = ElecNetworks[m.ElecNet];
            return en.Demand > 0f || en.BatteryCharge < en.BatteryCapacity;
        }

        // ------------------------------------------------------------------ electrical

        private void SolveElectrical(float dt)
        {
            foreach (var net in ElecNetworks)
            {
                net.Generation = 0f; net.Demand = 0f; net.BatteryCharge = 0f; net.BatteryCapacity = 0f;
                foreach (var m in net.Members)
                {
                    if (!m.Enabled) continue;
                    switch (m.Def.Electrical)
                    {
                        case ElectricalRole.Generator: m.GeneratedKw = GeneratorAvailable(m, m.Def.ElectricalPower, dt); net.Generation += m.GeneratedKw; break;
                        case ElectricalRole.Consumer: if (m.WantsPower) net.Demand += m.Def.ElectricalPower; break;
                        case ElectricalRole.Battery: net.BatteryCharge += m.BatteryCharge; net.BatteryCapacity += m.Def.BatteryCapacity; break;
                    }
                }
                float deficit = net.Demand - net.Generation;
                float flow = 0f; // + charging, - discharging (kW)
                foreach (var b in net.Members)
                {
                    if (b.Def.Electrical != ElectricalRole.Battery || !b.Enabled) continue;
                    float rate = b.Def.ElectricalPower;
                    if (deficit > 0f)
                    {
                        float give = Mathf.Min(rate, deficit - (-flow), b.BatteryCharge / dt);
                        if (give > 0f) { b.BatteryCharge -= give * dt; flow -= give; }
                    }
                    else
                    {
                        float surplus = -deficit - flow;
                        float take = Mathf.Min(rate, surplus, (b.Def.BatteryCapacity - b.BatteryCharge) / dt);
                        if (take > 0f) { b.BatteryCharge += take * dt; flow += take; }
                    }
                }
                net.BatteryFlow = flow;
                float supplied = net.Generation - flow; // discharge adds (flow negative)
                net.Satisfaction = net.Demand > 0f ? Mathf.Clamp01(supplied / net.Demand) : 1f;
                float util = net.Generation > 0f ? Mathf.Clamp01((net.Demand + Mathf.Max(0f, flow)) / net.Generation) : 0f;
                foreach (var m in net.Members)
                {
                    if (m.Def.Electrical == ElectricalRole.Consumer) m.PowerFactor = net.Satisfaction;
                    else if (m.Def.Electrical == ElectricalRole.Generator) ConsumeGeneratorInput(m, m.GeneratedKw * util, dt);
                }
                Stats.OnElectrical(net.Generation);
            }
            foreach (var e in _entities.Values)
                if (e.ElecNet < 0 && e.Def.Electrical == ElectricalRole.Consumer) e.PowerFactor = 0f;
        }

        // ------------------------------------------------------------------ fluids

        private void SolveFluids(float dt)
        {
            foreach (var net in FluidNetworks)
            {
                // Determine fluid type; refuse to mix.
                net.Type = null; net.Mixed = false; net.Amount = 0f;
                foreach (var s in net.Storage)
                {
                    if (s.FluidIn <= 0.0001f) continue;
                    net.Amount += s.FluidIn;
                    if (net.Type == null) net.Type = s.FluidInType;
                    else if (net.Type != s.FluidInType) net.Mixed = true;
                }
                if (net.Mixed) continue;

                // Pumps add fluid.
                foreach (var p in net.Storage)
                {
                    if (p.Def.Fluid != FluidRole.Pump) continue;
                    p.WantsPower = p.Enabled && net.Amount < net.Capacity - 0.01f && (net.Type == null || net.Type == p.Def.PumpFluid);
                    if (!p.WantsPower) { p.Status = p.Enabled ? MachineStatus.OutputBlocked : MachineStatus.Disabled; continue; }
                    float factor = (p.Def.Mechanical == MechanicalRole.Consumer || p.Def.Electrical == ElectricalRole.Consumer) ? p.PowerFactor : 1f;
                    if (factor <= 0.001f) { p.Status = MachineStatus.NoPower; continue; }
                    float add = Mathf.Min(p.Def.PumpRate * dt * factor, net.Capacity - net.Amount);
                    AddFluid(net, p.Def.PumpFluid, add);
                    p.Status = MachineStatus.Working;
                    Stats.OnFluidProduced(p.Def.PumpFluid, add);
                }

                // Machine output ports push into the network; input ports pull.
                foreach (var (e, output) in net.Ports)
                {
                    if (output)
                    {
                        if (e.FluidOut <= 0f) continue;
                        if (net.Type != null && net.Type != e.FluidOutType) continue;
                        float push = Mathf.Min(e.FluidOut, net.Capacity - net.Amount);
                        if (push <= 0f) continue;
                        AddFluid(net, e.FluidOutType, push);
                        e.FluidOut -= push;
                    }
                }
                foreach (var (e, output) in net.Ports)
                {
                    if (output || net.Amount <= 0f || net.Type == null) continue;
                    if (!string.IsNullOrEmpty(e.FluidInType) && e.FluidIn > 0f && e.FluidInType != net.Type) continue;
                    if (!AcceptsFluid(e, net.Type)) continue;
                    float pull = Mathf.Min(e.Def.FluidCapacity - e.FluidIn, net.Amount);
                    if (pull <= 0f) continue;
                    RemoveFluid(net, pull);
                    e.FluidIn += pull;
                    e.FluidInType = net.Type;
                }
            }
        }

        private bool AcceptsFluid(Entity e, string fluid)
        {
            if (e.Def.Source == GeneratorSource.Steam) return fluid == "steam";
            if (e.Def.Machine.RecipeCategory == "crop") return fluid == "water";
            var recipes = RecipesFor(e.Def.Machine.RecipeCategory);
            if (recipes != null) foreach (var r in recipes) if (r.def.FluidInput.Fluid == fluid) return true;
            return false;
        }

        private static void AddFluid(FluidNetwork net, string type, float liters)
        {
            if (liters <= 0f) return;
            float free = net.Capacity - net.Amount;
            if (free <= 0f) return;
            foreach (var s in net.Storage)
            {
                float f = s.Def.FluidCapacity - s.FluidIn;
                if (f <= 0f) continue;
                float share = liters * (f / free);
                s.FluidIn += share;
                s.FluidInType = type;
            }
            net.Amount += liters;
            net.Type = type;
        }

        private static void RemoveFluid(FluidNetwork net, float liters)
        {
            if (net.Amount <= 0f) return;
            float k = Mathf.Clamp01(liters / net.Amount);
            foreach (var s in net.Storage) s.FluidIn -= s.FluidIn * k;
            net.Amount -= liters;
        }

        public float TotalFluid(string type)
        {
            float t = 0f;
            foreach (var e in _entities.Values)
            {
                if (e.FluidInType == type) t += e.FluidIn;
                if (e.FluidOutType == type) t += e.FluidOut;
            }
            return t;
        }
    }
}
