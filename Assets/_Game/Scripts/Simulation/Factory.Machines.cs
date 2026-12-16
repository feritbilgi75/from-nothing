using System.Collections.Generic;
using FromNothing.Items;
using UnityEngine;

namespace FromNothing.Simulation
{
    public sealed partial class Factory
    {
        private readonly Dictionary<string, List<(int index, RecipeDefinition def, ResolvedRecipe r)>> _recipeCache = new Dictionary<string, List<(int, RecipeDefinition, ResolvedRecipe)>>();

        /// <summary>Technology gate supplied by the progression service (null = everything allowed).</summary>
        public System.Func<string, bool> IsTechUnlocked;

        private bool Unlocked(string tech) => string.IsNullOrEmpty(tech) || IsTechUnlocked == null || IsTechUnlocked(tech);

        public List<(int index, RecipeDefinition def, ResolvedRecipe r)> RecipesFor(string category)
        {
            if (string.IsNullOrEmpty(category)) return null;
            if (_recipeCache.TryGetValue(category, out var list)) return list;
            list = new List<(int, RecipeDefinition, ResolvedRecipe)>();
            for (int i = 0; i < _db.Recipes.Count; i++)
            {
                var d = _db.Recipes[i];
                if (d == null || d.MachineCategory != category) continue;
                if (ResolvedRecipe.TryResolve(d, _db, out var rr)) list.Add((i, d, rr));
            }
            _recipeCache[category] = list;
            return list;
        }

        /// <summary>True if the machine can use this item (recipe input or fuel). Prevents junk clogging inputs.</summary>
        public bool MachineWants(Entity e, int itemId)
        {
            var def = _db.Get(itemId);
            if (e.Def.Machine.BurnsFuel && def != null && def.FuelSeconds > 0f) return true;
            var recipes = RecipesFor(e.Def.Machine.RecipeCategory);
            if (recipes == null) return false;
            foreach (var (index, rd, r) in recipes)
            {
                if (e.SelectedRecipe >= 0 && index != e.SelectedRecipe) continue;
                foreach (var (item, _) in r.Inputs) if (item == itemId) return true;
            }
            return false;
        }

        private static bool HasInputs(InventoryContainer inv, in ResolvedRecipe r)
        {
            if (inv == null) return r.Inputs.Length == 0;
            foreach (var (item, count) in r.Inputs) if (inv.CountOf(item) < count) return false;
            return true;
        }

        private bool OutputsFit(Entity e, in ResolvedRecipe r)
        {
            if (r.Outputs.Length == 0) return true;
            if (e.Output == null) return false;
            var scratch = e.Output.Clone();
            foreach (var (item, count) in r.Outputs) if (!scratch.TryAdd(item, count)) return false;
            return true;
        }

        private float MachinePowerFactor(Entity e)
        {
            float f = 1f;
            if (e.Def.Mechanical == MechanicalRole.Consumer) f = Mathf.Min(f, e.PowerFactor);
            if (e.Def.Electrical == ElectricalRole.Consumer) f = Mathf.Min(f, e.PowerFactor);
            return f;
        }

        private bool TryRefuel(Entity e)
        {
            if (e.Input == null) return false;
            for (int i = 0; i < e.Input.SlotCount; i++)
            {
                var s = e.Input[i];
                if (s.IsEmpty) continue;
                var d = _db.Get(s.ItemId);
                if (d == null || d.FuelSeconds <= 0f) continue;
                // Do not burn an item the active recipe needs (e.g. logs into a sawmill-furnace hybrid).
                if (e.ActiveRecipe >= 0 && RecipeUses(e.ActiveRecipe, s.ItemId)) continue;
                if (e.Input.TryRemove(s.ItemId, 1))
                {
                    e.FuelRemaining += d.FuelSeconds;
                    e.FuelMax = d.FuelSeconds;
                    Stats.OnConsumed(s.ItemId, 1);
                    return true;
                }
            }
            return false;
        }

        private bool RecipeUses(int recipeIndex, int itemId)
        {
            var d = _db.GetRecipe(recipeIndex);
            if (d == null) return false;
            foreach (var i in d.Inputs) if (_db.GetId(i.Item) == itemId) return true;
            return false;
        }

        /// <summary>
        /// Light sources burn fuel from their own inventory while enabled (campfire, standing torch). A machine that already
        /// burned fuel for a recipe this tick (cooking campfire) is not charged twice. No fuel or disabled = dark.
        /// </summary>
        private void TickLights(float dt)
        {
            foreach (var e in _entities.Values)
            {
                var L = e.Def.Light;
                if (L.Range <= 0f) continue;
                bool pureLight = !e.IsMachine;
                if (!e.Enabled) { e.Lit = false; if (pureLight) e.Status = MachineStatus.Disabled; continue; }
                bool burnedForRecipe = e.Def.Machine.BurnsFuel && (e.Status == MachineStatus.Working || e.Status == MachineStatus.LowPower);
                if (!burnedForRecipe)
                {
                    if (e.FuelRemaining <= 0f && !TryRefuel(e)) { e.Lit = false; if (pureLight) e.Status = MachineStatus.NoFuel; continue; }
                    e.FuelRemaining = Mathf.Max(0f, e.FuelRemaining - dt * Mathf.Max(0f, L.FuelRate));
                }
                e.Lit = e.FuelRemaining > 0f || burnedForRecipe;
                if (pureLight) e.Status = e.Lit ? MachineStatus.Working : MachineStatus.NoFuel;
            }
        }

        private void TickMachines(float dt)
        {
            foreach (var e in _entities.Values)
            {
                if (!e.IsMachine) continue;
                var def = e.Def;
                e.WantsPower = false;
                if (!e.Enabled) { e.Status = MachineStatus.Disabled; continue; }

                var recipes = RecipesFor(def.Machine.RecipeCategory);
                if (recipes == null || recipes.Count == 0) { e.Status = MachineStatus.NoRecipe; continue; }

                // Choose a recipe: the selected one, else keep the active one while possible, else the first startable.
                (int index, RecipeDefinition def, ResolvedRecipe r) chosen = default;
                bool found = false;
                foreach (var cand in recipes)
                {
                    if (!Unlocked(cand.def.RequiredTech)) continue;
                    if (e.SelectedRecipe >= 0 && cand.index != e.SelectedRecipe) continue;
                    if (e.SelectedRecipe < 0 && e.Progress > 0f && e.ActiveRecipe >= 0 && cand.index != e.ActiveRecipe) continue;
                    bool fluidOk = cand.def.FluidInput.IsEmpty || (e.FluidInType == cand.def.FluidInput.Fluid && e.FluidIn >= cand.def.FluidInput.Liters);
                    if (HasInputs(e.Input, cand.r) && fluidOk) { chosen = cand; found = true; break; }
                    if (e.SelectedRecipe >= 0) { chosen = cand; break; }
                }
                if (!found)
                {
                    e.Status = e.SelectedRecipe >= 0 && chosen.def != null && !chosen.def.FluidInput.IsEmpty && e.FluidIn < chosen.def.FluidInput.Liters
                        ? MachineStatus.NoWater : MachineStatus.MissingInputs;
                    if (e.Progress <= 0f) e.ActiveRecipe = -1;
                    continue;
                }

                e.ActiveRecipe = chosen.index;
                if (chosen.def.HeatTier > def.Machine.HeatTier) { e.Status = MachineStatus.NeedsHeat; continue; }
                if (!OutputsFit(e, chosen.r)) { e.Status = MachineStatus.OutputBlocked; continue; }
                if (!chosen.def.FluidOutput.IsEmpty && (def.FluidCapacity - e.FluidOut < chosen.def.FluidOutput.Liters ||
                    (!string.IsNullOrEmpty(e.FluidOutType) && e.FluidOut > 0f && e.FluidOutType != chosen.def.FluidOutput.Fluid)))
                { e.Status = MachineStatus.OutputBlocked; continue; }

                e.WantsPower = true;
                float factor = MachinePowerFactor(e);
                if ((def.Mechanical == MechanicalRole.Consumer || def.Electrical == ElectricalRole.Consumer) && factor <= 0.001f)
                {
                    e.Status = e.MechNet < 0 && e.ElecNet < 0 ? MachineStatus.NoPower : (e.Status == MachineStatus.Jammed ? MachineStatus.Jammed : MachineStatus.NoPower);
                    continue;
                }
                if (def.Machine.BurnsFuel)
                {
                    if (e.FuelRemaining <= 0f && !TryRefuel(e)) { e.Status = MachineStatus.NoFuel; continue; }
                    e.FuelRemaining = Mathf.Max(0f, e.FuelRemaining - dt);
                }

                float env = e.EnvironmentFactor;
                if (def.Machine.RecipeCategory == "crop" && e.FluidInType == "water" && e.FluidIn > 0.05f)
                {
                    env = 1f; // piped irrigation
                    e.FluidIn = Mathf.Max(0f, e.FluidIn - 0.05f * dt);
                }
                float speed = Mathf.Max(0.01f, def.Machine.Speed) * factor * env;
                float duration = Mathf.Max(0.05f, chosen.def.CraftSeconds);
                e.Progress += dt * speed / duration;
                e.Status = factor < 0.99f ? MachineStatus.LowPower : MachineStatus.Working;
                if (e.Progress < 1f) continue;

                // Complete atomically: outputs were verified to fit, so both transactions succeed.
                var r = chosen.r;
                bool consumed = e.Input == null || e.Input.Transact(s => { foreach (var (item, count) in r.Inputs) if (!s.TryRemove(item, count)) return false; return true; });
                if (!consumed) { e.Status = MachineStatus.MissingInputs; e.Progress = 0f; continue; }
                foreach (var (item, count) in r.Inputs) Stats.OnConsumed(item, count);
                if (r.Outputs.Length > 0)
                {
                    e.Output.Transact(s => { foreach (var (item, count) in r.Outputs) if (!s.TryAdd(item, count)) return false; return true; });
                    foreach (var (item, count) in r.Outputs) Stats.OnMachineProduced(item, count);
                }
                if (!chosen.def.FluidInput.IsEmpty) { e.FluidIn -= chosen.def.FluidInput.Liters; Stats.OnFluidConsumed(chosen.def.FluidInput.Fluid, chosen.def.FluidInput.Liters); }
                if (!chosen.def.FluidOutput.IsEmpty) { e.FluidOut += chosen.def.FluidOutput.Liters; e.FluidOutType = chosen.def.FluidOutput.Fluid; }
                e.Progress = 0f;
                if (def.IsCommunicationStation) CommunicationEstablished?.Invoke(e);
            }
        }

        // ------------------------------------------------------------------ extractors

        private void TickExtractors(float dt)
        {
            foreach (var e in _entities.Values)
            {
                var def = e.Def;
                if (def.Extractor == ExtractorKind.None) continue;
                if (!e.Enabled) { e.Status = MachineStatus.Disabled; continue; }
                switch (def.Extractor)
                {
                    case ExtractorKind.OreDrill: TickDrill(e, dt); break;
                    case ExtractorKind.FishTrap: TickProducer(e, dt, 1f); break;
                    case ExtractorKind.Harvester: TickHarvester(e, dt); break;
                }
            }
        }

        private void TickDrill(Entity e, float dt)
        {
            e.WantsPower = true;
            if (e.DepositId == 0 || !_env.TryFindDeposit(new Rect(e.Origin.x - 1, e.Origin.z - 1, BuildGrid.RotatedSize(e.Def.Size, e.Rotation).x + 2, BuildGrid.RotatedSize(e.Def.Size, e.Rotation).z + 2), out var dep, out int ore))
            { e.Status = MachineStatus.Depleted; e.WantsPower = false; return; }
            e.DepositId = dep;
            float factor = MachinePowerFactor(e);
            if (factor <= 0.001f) { e.Status = MachineStatus.NoPower; return; }
            if (e.Output == null || e.Output.SpaceFor(ore) <= 0) { e.Status = MachineStatus.OutputBlocked; e.WantsPower = false; return; }
            e.Status = factor < 0.99f ? MachineStatus.LowPower : MachineStatus.Working;
            e.Timer += dt * factor;
            float interval = Mathf.Max(0.2f, e.Def.ExtractInterval);
            if (e.Timer < interval) return;
            e.Timer -= interval;
            if (_env.ExtractFromDeposit(dep, 1f) >= 1f && e.Output.TryAdd(ore, 1)) Stats.OnMachineProduced(ore, 1);
        }

        private void TickProducer(Entity e, float dt, float factor)
        {
            int item = _db.GetId(e.Def.Produces);
            if (item == 0) { e.Status = MachineStatus.NoRecipe; return; }
            if (e.Output == null || e.Output.SpaceFor(item) <= 0) { e.Status = MachineStatus.OutputBlocked; return; }
            e.Status = MachineStatus.Working;
            e.Timer += dt * factor;
            float interval = Mathf.Max(0.5f, e.Def.ExtractInterval);
            if (e.Timer < interval) return;
            e.Timer -= interval;
            if (e.Output.TryAdd(item, 1)) Stats.OnMachineProduced(item, 1);
        }

        /// <summary>
        /// Collects outputs from farming / animal / fishing entities in range and replants empty crop plots with
        /// seeds it holds. Pure item moves between containers (conservation-safe).
        /// </summary>
        private void TickHarvester(Entity e, float dt)
        {
            e.WantsPower = e.Def.Mechanical == MechanicalRole.Consumer || e.Def.Electrical == ElectricalRole.Consumer;
            float factor = e.WantsPower ? MachinePowerFactor(e) : 1f;
            if (factor <= 0.001f) { e.Status = MachineStatus.NoPower; return; }
            e.Timer += dt * factor;
            if (e.Timer < Mathf.Max(0.5f, e.Def.ExtractInterval)) return;
            e.Timer = 0f;
            float r2 = e.Def.WorkRadius * e.Def.WorkRadius;
            bool moved = false, blocked = false;
            foreach (var t in _entities.Values)
            {
                if (t == e || (t.VisualPosition - e.VisualPosition).sqrMagnitude > r2) continue;
                var cat = t.Def.Category;
                if (cat != BuildCategory.Farming && cat != BuildCategory.Animals && cat != BuildCategory.Fishing) continue;
                // Collect
                if (t.Output != null)
                    for (int i = 0; i < t.Output.SlotCount; i++)
                    {
                        var s = t.Output[i];
                        if (s.IsEmpty) continue;
                        int n = Mathf.Min(s.Count, e.Output.SpaceFor(s.ItemId, s.Durability));
                        if (n <= 0) { blocked = true; continue; }
                        if (t.Output.TryTakeFromSlot(i, n, out var taken) && e.Output.TryAdd(taken.ItemId, taken.Count, taken.Durability)) moved = true;
                    }
                // Replant / feed: push held items the target wants.
                if (t.Input != null && t.IsMachine)
                    for (int i = 0; i < e.Output.SlotCount; i++)
                    {
                        var s = e.Output[i];
                        if (s.IsEmpty || !MachineWants(t, s.ItemId) || t.Input.CountOf(s.ItemId) >= 4) continue;
                        if (t.Input.SpaceFor(s.ItemId) > 0 && e.Output.TryTakeFromSlot(i, 1, out var seed) && t.Input.TryAdd(seed.ItemId, 1, seed.Durability)) moved = true;
                    }
            }
            e.Status = moved ? MachineStatus.Working : blocked ? MachineStatus.OutputBlocked : MachineStatus.Idle;
        }
    }
}
