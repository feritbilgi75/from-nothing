using System.Collections.Generic;
using System.Globalization;
using FromNothing.Gameplay;
using FromNothing.Items;
using FromNothing.Simulation;
using FromNothing.World;
using UnityEngine;

namespace FromNothing.Persistence
{
    /// <summary>Converts authoritative runtime state to/from save DTOs. Call capture between simulation ticks.</summary>
    public static class WorldSerializer
    {
        public static string U(ulong v) => v.ToString(CultureInfo.InvariantCulture);
        public static ulong U(string s) => ulong.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0UL;

        // ------------------------------------------------------------------ inventories
        public static List<StackSave> Stacks(InventoryContainer inv, ItemDatabase db)
        {
            var list = new List<StackSave>();
            if (inv == null) return list;
            for (int i = 0; i < inv.SlotCount; i++)
            {
                var s = inv[i];
                if (s.IsEmpty) continue;
                list.Add(new StackSave { Slot = i, Item = db.Get(s.ItemId).Id, Count = s.Count, Durability = s.Durability });
            }
            return list;
        }

        public static void LoadStacks(InventoryContainer inv, List<StackSave> saved, ItemDatabase db, List<string> warnings)
        {
            if (inv == null || saved == null) return;
            var snap = new ItemStack[inv.SlotCount];
            foreach (var s in saved)
            {
                int id = db.GetId(s.Item);
                if (id == 0) { warnings?.Add($"Unknown item '{s.Item}' dropped from save."); continue; }
                if (s.Slot < 0 || s.Slot >= snap.Length) { warnings?.Add($"Slot {s.Slot} out of range."); continue; }
                snap[s.Slot] = new ItemStack(id, Mathf.Clamp(s.Count, 1, db.GetMaxStack(id)), Mathf.Max(0, s.Durability));
            }
            if (!inv.LoadSnapshot(snap)) warnings?.Add("Inventory snapshot rejected.");
        }

        // ------------------------------------------------------------------ world nodes
        public static void CaptureNodes(WorldStateStore store, WorldSave save)
        {
            save.Nodes.Clear();
            foreach (var kv in store.All)
                save.Nodes.Add(new NodeSave { Id = U(kv.Key), Health = kv.Value.Health, Depleted = kv.Value.Depleted, DepletedAt = kv.Value.DepletedAt, Kind = (int)kv.Value.Kind, Species = kv.Value.Species, Cx = kv.Value.ChunkX, Cz = kv.Value.ChunkZ });
        }

        public static void RestoreNodes(WorldStateStore store, WorldSave save)
        {
            store.Clear();
            foreach (var n in save.Nodes)
                store.Set(U(n.Id), new NodeState { Health = n.Health, Depleted = n.Depleted, DepletedAt = n.DepletedAt, Kind = (FeatureKind)n.Kind, Species = (byte)n.Species, ChunkX = n.Cx, ChunkZ = n.Cz });
        }

        // ------------------------------------------------------------------ factory
        public static void CaptureFactory(Factory f, WorldSave save)
        {
            var db = f.Database;
            save.Entities.Clear();
            save.NextEntityId = U(f.NextId);
            foreach (var e in f.Entities.Values)
            {
                var s = new EntitySave
                {
                    Id = U(e.Id), Def = e.Def.Id, X = e.Origin.x, Y = e.Origin.y, Z = e.Origin.z, Rot = e.Rotation,
                    Vx = e.VisualPosition.x, Vy = e.VisualPosition.y, Vz = e.VisualPosition.z,
                    Input = Stacks(e.Input, db), Output = Stacks(e.Output, db),
                    SelectedRecipe = e.SelectedRecipe >= 0 ? db.GetRecipe(e.SelectedRecipe)?.Id : null,
                    ActiveRecipe = e.ActiveRecipe >= 0 ? db.GetRecipe(e.ActiveRecipe)?.Id : null,
                    Progress = e.Progress, Enabled = e.Enabled, Fuel = e.FuelRemaining, FuelMax = e.FuelMax,
                    SplitCursor = e.SplitCursor, FilterItem = e.FilterItem != 0 ? db.Get(e.FilterItem)?.Id : null,
                    Timer = e.Timer, TransportTimer = e.TransportTimer, Battery = e.BatteryCharge,
                    FluidIn = e.FluidIn, FluidOut = e.FluidOut, FluidInType = e.FluidInType, FluidOutType = e.FluidOutType,
                    DepositId = U(e.DepositId), LogicOutput = e.LogicOutput, SwitchCount = e.SwitchCount,
                };
                foreach (var b in e.Belt) s.Belt.Add(new BeltSave { Item = db.Get(b.ItemId).Id, Durability = b.Durability, Position = b.Position });
                if (e.Rule != null)
                {
                    var r = e.Rule;
                    s.HasRule = true;
                    s.Rule = new RuleSave
                    {
                        SourceA = U(r.SourceA), MetricA = (int)r.MetricA, CompareA = (int)r.CompareA, ThresholdA = r.ThresholdA, ItemA = r.ItemA != 0 ? db.Get(r.ItemA)?.Id : null,
                        Combine = (int)r.Combine,
                        SourceB = U(r.SourceB), MetricB = (int)r.MetricB, CompareB = (int)r.CompareB, ThresholdB = r.ThresholdB, ItemB = r.ItemB != 0 ? db.Get(r.ItemB)?.Id : null,
                        Action = (int)r.Action,
                    };
                    foreach (var t in r.Targets) s.Rule.Targets.Add(U(t));
                }
                save.Entities.Add(s);
            }
            var st = f.Stats;
            save.Stats = new StatsSave { ItemsTransported = st.ItemsTransported, LogicSwitches = st.LogicSwitches, PeakMechanical = st.PeakMechanical, PeakElectrical = st.PeakElectrical };
            foreach (var kv in st.MachineProduced) save.Stats.MachineProduced.Add(new ItemCountSave { Item = db.Get(kv.Key).Id, Count = kv.Value });
        }

        private static int RecipeIndex(ItemDatabase db, string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < db.Recipes.Count; i++) if (db.Recipes[i] != null && db.Recipes[i].Id == id) return i;
            return -1;
        }

        public static void RestoreFactory(Factory f, WorldSave save, List<string> warnings)
        {
            var db = f.Database;
            foreach (var s in save.Entities)
            {
                var def = db.GetBuildable(s.Def);
                if (def == null) { warnings.Add($"Unknown buildable '{s.Def}' skipped."); continue; }
                var e = f.Restore(def, U(s.Id), new Vector3Int(s.X, s.Y, s.Z), s.Rot, new Vector3(s.Vx, s.Vy, s.Vz));
                LoadStacks(e.Input, s.Input, db, warnings);
                LoadStacks(e.Output, s.Output, db, warnings);
                e.SelectedRecipe = RecipeIndex(db, s.SelectedRecipe);
                e.ActiveRecipe = RecipeIndex(db, s.ActiveRecipe);
                e.Progress = s.Progress; e.Enabled = s.Enabled; e.FuelRemaining = s.Fuel; e.FuelMax = s.FuelMax;
                e.SplitCursor = s.SplitCursor; e.FilterItem = db.GetId(s.FilterItem); e.Timer = s.Timer; e.TransportTimer = s.TransportTimer;
                e.BatteryCharge = s.Battery; e.FluidIn = s.FluidIn; e.FluidOut = s.FluidOut; e.FluidInType = s.FluidInType; e.FluidOutType = s.FluidOutType;
                e.DepositId = U(s.DepositId); e.LogicOutput = s.LogicOutput; e.SwitchCount = s.SwitchCount;
                foreach (var b in s.Belt)
                {
                    int id = db.GetId(b.Item);
                    if (id != 0) e.Belt.Add(new BeltItem { ItemId = id, Durability = b.Durability, Position = b.Position });
                }
                if (s.HasRule && s.Rule != null)
                {
                    var r = s.Rule;
                    e.Rule = new ControllerRule
                    {
                        SourceA = U(r.SourceA), MetricA = (LogicMetric)r.MetricA, CompareA = (LogicCompare)r.CompareA, ThresholdA = r.ThresholdA, ItemA = db.GetId(r.ItemA),
                        Combine = (LogicCombine)r.Combine,
                        SourceB = U(r.SourceB), MetricB = (LogicMetric)r.MetricB, CompareB = (LogicCompare)r.CompareB, ThresholdB = r.ThresholdB, ItemB = db.GetId(r.ItemB),
                        Action = (LogicAction)r.Action,
                    };
                    foreach (var t in r.Targets) e.Rule.Targets.Add(U(t));
                }
            }
            f.NextId = System.Math.Max(f.NextId, U(save.NextEntityId));
            f.Stats.ItemsTransported = save.Stats.ItemsTransported;
            f.Stats.LogicSwitches = save.Stats.LogicSwitches;
            f.Stats.PeakMechanical = save.Stats.PeakMechanical;
            f.Stats.PeakElectrical = save.Stats.PeakElectrical;
            foreach (var c in save.Stats.MachineProduced) { int id = db.GetId(c.Item); if (id != 0) f.Stats.MachineProduced[id] = c.Count; }
            f.MarkTopologyDirty(); // caches are rebuilt; connections restored before the first tick
        }

        // ------------------------------------------------------------------ progression
        public static void CaptureProgression(ProgressionService p, ItemDatabase db, WorldSave save)
        {
            save.UnlockedTech = new List<string>(p.Unlocked);
            save.Obtained.Clear();
            foreach (var kv in p.Obtained) save.Obtained.Add(new ItemCountSave { Item = db.Get(kv.Key).Id, Count = kv.Value });
            save.CommunicationEstablished = p.CommunicationEstablished;
        }

        public static void RestoreProgression(ProgressionService p, ItemDatabase db, WorldSave save)
        {
            foreach (var t in save.UnlockedTech) p.ForceUnlock(t);
            foreach (var c in save.Obtained) { int id = db.GetId(c.Item); if (id != 0) p.Obtained[id] = c.Count; }
            p.CommunicationEstablished = save.CommunicationEstablished;
        }
    }
}
