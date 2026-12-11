using System;
using System.Collections.Generic;
using FromNothing.Items;
using UnityEngine;

namespace FromNothing.Simulation
{
    /// <summary>
    /// Shared (per-world) technology progression driven by demonstrated achievements. Host-authoritative;
    /// clients receive the unlocked set. Previous technologies remain usable forever.
    /// </summary>
    public sealed class ProgressionService
    {
        private readonly ItemDatabase _db;
        private readonly Factory _factory;
        private readonly HashSet<string> _unlocked = new HashSet<string>();
        public readonly Dictionary<int, double> Obtained = new Dictionary<int, double>();

        public bool CommunicationEstablished { get; set; }
        public IReadOnlyCollection<string> Unlocked => _unlocked;
        public event Action<TechnologyDefinition> TechUnlocked;

        public ProgressionService(ItemDatabase db, Factory factory)
        {
            _db = db; _factory = factory;
            if (_factory != null) _factory.IsTechUnlocked = IsUnlocked;
        }

        public bool IsUnlocked(string techId) => string.IsNullOrEmpty(techId) || _unlocked.Contains(techId);

        public void ForceUnlock(string techId)
        {
            if (string.IsNullOrEmpty(techId) || !_unlocked.Add(techId)) return;
            var t = _db.GetTech(techId);
            if (t != null) TechUnlocked?.Invoke(t);
        }

        /// <summary>Items obtained by any means (gathering, crafting, machines). Called by the host.</summary>
        public void RecordObtained(int item, int count)
        {
            if (item == 0 || count <= 0) return;
            Obtained.TryGetValue(item, out double v);
            Obtained[item] = v + count;
        }

        public float Progress(in Milestone m)
        {
            if (m.Amount <= 0f) return 1f;
            double have = 0;
            switch (m.Kind)
            {
                case MilestoneKind.None: return 1f;
                case MilestoneKind.ObtainItem:
                {
                    int id = _db.GetId(m.TargetId);
                    Obtained.TryGetValue(id, out have);
                    if (_factory != null && _factory.Stats.MachineProduced.TryGetValue(id, out double mp)) have += mp;
                    break;
                }
                case MilestoneKind.MachineProduce:
                    if (_factory != null) _factory.Stats.MachineProduced.TryGetValue(_db.GetId(m.TargetId), out have);
                    break;
                case MilestoneKind.PlaceBuildable:
                    if (_factory != null && _factory.Stats.PlacedCounts.TryGetValue(m.TargetId, out int n)) have = n;
                    break;
                case MilestoneKind.MechanicalPower: have = _factory?.Stats.PeakMechanical ?? 0; break;
                case MilestoneKind.ElectricalPower: have = _factory?.Stats.PeakElectrical ?? 0; break;
                case MilestoneKind.TransportItems: have = _factory?.Stats.ItemsTransported ?? 0; break;
                case MilestoneKind.LogicSwitches: have = _factory?.Stats.LogicSwitches ?? 0; break;
            }
            return Mathf.Clamp01((float)(have / m.Amount));
        }

        public bool PrerequisitesMet(TechnologyDefinition t)
        {
            foreach (var p in t.Prerequisites) if (!_unlocked.Contains(p)) return false;
            return true;
        }

        public bool Completed(TechnologyDefinition t)
        {
            foreach (var m in t.Milestones) if (Progress(m) < 1f) return false;
            return true;
        }

        /// <summary>Unlocks every technology whose prerequisites and milestones are satisfied. Returns newly unlocked.</summary>
        public List<TechnologyDefinition> Evaluate()
        {
            var newly = new List<TechnologyDefinition>();
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (var t in _db.Technologies)
                {
                    if (t == null || _unlocked.Contains(t.Id) || !PrerequisitesMet(t) || !Completed(t)) continue;
                    _unlocked.Add(t.Id);
                    newly.Add(t);
                    TechUnlocked?.Invoke(t);
                    changed = true;
                }
            }
            return newly;
        }

        public int CurrentAge
        {
            get
            {
                int age = 1;
                foreach (var t in _db.Technologies) if (t != null && _unlocked.Contains(t.Id)) age = Mathf.Max(age, t.Age);
                return age;
            }
        }
    }
}
