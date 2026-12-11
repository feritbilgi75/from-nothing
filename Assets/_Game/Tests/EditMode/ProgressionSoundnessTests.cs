using System.Collections.Generic;
using System.Linq;
using FromNothing.Gameplay;
using FromNothing.Items;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FromNothing.Tests
{
    /// <summary>
    /// Static playthrough of the real game data without cheats: starting from what can be gathered by hand, repeatedly
    /// unlock every technology whose milestones are achievable with only the recipes, affordable stations, power and
    /// fluids that earlier technologies provide. Fails on any dead end in the technology tree.
    /// </summary>
    public class ProgressionSoundnessTests
    {
        private ItemDatabase _db;
        private ResourceCatalog _nodes;

        [SetUp]
        public void Load()
        {
            _db = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Game/Data/ItemDatabase.asset");
            _nodes = AssetDatabase.LoadAssetAtPath<ResourceCatalog>("Assets/_Game/Data/ResourceCatalog.asset");
            if (_db == null || _nodes == null) Assert.Ignore("Game data not built yet (run From Nothing ▸ Build ▸ Rebuild All Content).");
        }

        private sealed class State
        {
            public readonly HashSet<string> Techs = new HashSet<string>();
            public readonly HashSet<ItemDefinition> Items = new HashSet<ItemDefinition>();
            public readonly HashSet<ItemDefinition> MachineMade = new HashSet<ItemDefinition>();
            public readonly HashSet<string> Fluids = new HashSet<string>();
            public readonly HashSet<BuildableDefinition> Buildable = new HashSet<BuildableDefinition>();
            public bool Mech, Elec, Conveyor, Logic;
        }

        private bool Unlocked(State s, string tech) => string.IsNullOrEmpty(tech) || s.Techs.Contains(tech);
        private bool Has(State s, ItemAmount[] cost) => cost.All(c => s.Items.Contains(c.Item));
        private bool HasTool(State s, string tag) => string.IsNullOrEmpty(tag) || s.Items.Any(i => i.Tool.HasTag(tag));

        private bool Powered(State s, BuildableDefinition b) =>
            (b.Mechanical != MechanicalRole.Consumer || s.Mech) && (b.Electrical != ElectricalRole.Consumer || s.Elec);

        private bool GeneratorWorks(State s, BuildableDefinition b)
        {
            switch (b.Source)
            {
                case GeneratorSource.Steam: return s.Fluids.Contains("steam");
                case GeneratorSource.Fuel: return true; // sticks/logs are always gatherable
                case GeneratorSource.Mechanical: return s.Mech;
                default: return true;
            }
        }

        /// <summary>Closure of everything obtainable with the current technologies.</summary>
        private void Expand(State s)
        {
            bool changed = true;
            while (changed)
            {
                changed = false;
                bool Add(ItemDefinition i) => i != null && s.Items.Add(i);

                foreach (var n in _nodes.Nodes)
                {
                    bool can = string.IsNullOrEmpty(n.RequiredToolTag) || n.HandDamage > 0f || HasTool(s, n.RequiredToolTag);
                    if (!can) continue;
                    foreach (var y in n.PerHitYield.Concat(n.DepletionYield)) changed |= Add(y.Item);
                }
                if (HasTool(s, "fishing")) changed |= Add(_db.Items.First(i => i.Id == "raw_fish"));

                foreach (var b in _db.Buildables)
                {
                    if (!Unlocked(s, b.RequiredTech) || !Has(s, b.Cost) || s.Buildable.Contains(b)) continue;
                    s.Buildable.Add(b); changed = true;
                }
                foreach (var b in s.Buildable.ToList())
                {
                    if (b.Mechanical == MechanicalRole.Generator && GeneratorWorks(s, b) && !s.Mech) { s.Mech = true; changed = true; }
                    if (b.Electrical == ElectricalRole.Generator && GeneratorWorks(s, b) && !s.Elec) { s.Elec = true; changed = true; }
                    if (b.Fluid == FluidRole.Pump && Powered(s, b)) changed |= s.Fluids.Add(b.PumpFluid);
                    if (b.Transport == TransportRole.Conveyor && !s.Conveyor) { s.Conveyor = true; changed = true; }
                    if (b.IsController && Powered(s, b) && !s.Logic) { s.Logic = true; changed = true; }
                    if (b.Extractor == ExtractorKind.FishTrap && b.Produces != null) { changed |= Add(b.Produces); changed |= s.MachineMade.Add(b.Produces); }
                }

                foreach (var r in _db.Recipes)
                {
                    if (!Unlocked(s, r.RequiredTech) || !Has(s, r.Inputs)) continue;
                    if (!r.FluidInput.IsEmpty && !s.Fluids.Contains(r.FluidInput.Fluid)) continue;
                    bool hand = string.IsNullOrEmpty(r.MachineCategory);
                    bool machine = !hand && s.Buildable.Any(b => b.Machine.RecipeCategory == r.MachineCategory && b.Machine.HeatTier >= r.HeatTier && Powered(s, b));
                    if (!hand && !machine) continue;
                    foreach (var o in r.Outputs) { changed |= Add(o.Item); if (machine) changed |= s.MachineMade.Add(o.Item); }
                    if (!r.FluidOutput.IsEmpty) changed |= s.Fluids.Add(r.FluidOutput.Fluid);
                }
            }
        }

        private bool Achievable(State s, Milestone m)
        {
            ItemDefinition Item() => _db.Items.FirstOrDefault(i => i.Id == m.TargetId);
            switch (m.Kind)
            {
                case MilestoneKind.None: return true;
                case MilestoneKind.ObtainItem: return s.Items.Contains(Item());
                case MilestoneKind.MachineProduce: return s.MachineMade.Contains(Item());
                case MilestoneKind.PlaceBuildable: return s.Buildable.Any(b => b.Id == m.TargetId);
                case MilestoneKind.MechanicalPower: return s.Mech;
                case MilestoneKind.ElectricalPower: return s.Elec;
                case MilestoneKind.TransportItems: return s.Conveyor;
                case MilestoneKind.LogicSwitches: return s.Logic;
                default: return false;
            }
        }

        [Test]
        public void EveryTechnology_IsReachable_WithoutCheats()
        {
            var s = new State();
            var order = new List<string>();
            bool progress = true;
            while (progress)
            {
                progress = false;
                Expand(s);
                foreach (var t in _db.Technologies)
                {
                    if (s.Techs.Contains(t.Id) || !t.Prerequisites.All(s.Techs.Contains)) continue;
                    if (!t.Milestones.All(m => Achievable(s, m))) continue;
                    s.Techs.Add(t.Id); order.Add($"A{t.Age} {t.Id}");
                    progress = true;
                }
            }
            var missing = _db.Technologies.Where(t => !s.Techs.Contains(t.Id)).Select(t =>
                $"{t.Id}: prereqs ok={t.Prerequisites.All(s.Techs.Contains)} failing milestones=[{string.Join("; ", t.Milestones.Where(m => !Achievable(s, m)).Select(m => m.Description))}]").ToList();
            Debug.Log("Unlock order: " + string.Join(" → ", order));
            Assert.IsEmpty(missing, "Unreachable technologies:\n" + string.Join("\n", missing));
            Assert.IsTrue(s.Items.Any(i => i.Id == "signal_log"), "The final transmission must be producible");
        }

        [Test]
        public void EveryAgeHasContent_AndEveryRecipeAndBuildableIsGatedByARealTech()
        {
            var techIds = new HashSet<string>(_db.Technologies.Select(t => t.Id));
            for (int age = 1; age <= 8; age++) Assert.IsTrue(_db.Technologies.Any(t => t.Age == age), $"Age {age} has no technologies");
            foreach (var r in _db.Recipes) Assert.IsTrue(string.IsNullOrEmpty(r.RequiredTech) || techIds.Contains(r.RequiredTech), $"Recipe {r.Id} references unknown tech {r.RequiredTech}");
            foreach (var b in _db.Buildables)
            {
                Assert.IsTrue(string.IsNullOrEmpty(b.RequiredTech) || techIds.Contains(b.RequiredTech), $"Buildable {b.Id} references unknown tech {b.RequiredTech}");
                Assert.IsNotNull(b.Prefab, $"Buildable {b.Id} has no prefab");
                if (!string.IsNullOrEmpty(b.Machine.RecipeCategory))
                    Assert.IsTrue(_db.Recipes.Any(r => r.MachineCategory == b.Machine.RecipeCategory), $"Machine {b.Id} has no recipes for '{b.Machine.RecipeCategory}'");
            }
            foreach (var t in _db.Technologies) foreach (var p in t.Prerequisites) Assert.IsTrue(techIds.Contains(p), $"{t.Id} prerequisite {p} unknown");
        }
    }
}
