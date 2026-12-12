using System.Collections.Generic;
using System.Linq;
using FromNothing.Items;
using FromNothing.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace FromNothing.Tests
{
    internal sealed class FakeEnv : IPlacementEnvironment
    {
        public float Height;
        public float WaterBelowX = -1f;
        public Rect DepositArea = new Rect(50, 50, 3, 3);
        public float DepositRemaining = 100f;
        public int OreItem;
        public float Daylight { get; set; } = 1f;
        public float Wind { get; set; } = 0.5f;
        public float GroundHeight(float x, float z) => x < WaterBelowX ? -2f : Height;
        public bool IsWater(float x, float z) => x < WaterBelowX;
        public bool IsBlockedByFeature(Rect area) => false;
        public bool TryFindDeposit(Rect area, out ulong id, out int ore) { id = 77; ore = OreItem; return area.Overlaps(DepositArea) && DepositRemaining >= 1f; }
        public float ExtractFromDeposit(ulong id, float amount) { float a = Mathf.Min(amount, DepositRemaining); DepositRemaining -= a; return a; }
    }

    public class FactoryTests
    {
        private ItemDatabase _db;
        private FakeEnv _env;
        private Factory _f;
        private ItemDefinition _log, _plank, _ore, _ingot, _coal;
        private BuildableDefinition _belt, _chest, _sawmill, _wheel, _shaft, _gear, _inserter, _pipe, _tank, _pump, _solar, _battery, _lamp, _pole, _controller, _foundation, _wall, _drill, _furnace;

        private static ItemDefinition Item(string id, int stack = 50, float fuel = 0f)
        {
            var d = ScriptableObject.CreateInstance<ItemDefinition>(); d.Id = id; d.DisplayName = id; d.MaxStack = stack; d.FuelSeconds = fuel; return d;
        }

        private static BuildableDefinition B(string id, System.Action<BuildableDefinition> cfg)
        {
            var b = ScriptableObject.CreateInstance<BuildableDefinition>(); b.Id = id; b.DisplayName = id; b.Size = Vector3Int.one; cfg(b); return b;
        }

        private static RecipeDefinition R(string id, string cat, float secs, ItemAmount[] ins, ItemAmount[] outs, int heat = 0)
        {
            var r = ScriptableObject.CreateInstance<RecipeDefinition>(); r.Id = id; r.MachineCategory = cat; r.CraftSeconds = secs; r.Inputs = ins; r.Outputs = outs; r.Station = CraftingStation.Machine; r.HeatTier = heat; return r;
        }

        [SetUp]
        public void SetUp()
        {
            _log = Item("log", 20, 10f); _plank = Item("plank"); _ore = Item("iron_ore"); _ingot = Item("iron_ingot"); _coal = Item("coal", 50, 20f);
            _db = ScriptableObject.CreateInstance<ItemDatabase>();
            _db.SetContent(new List<ItemDefinition> { _log, _plank, _ore, _ingot, _coal },
                new List<RecipeDefinition>
                {
                    R("saw", "sawmill", 1f, new[] { new ItemAmount(_log, 1) }, new[] { new ItemAmount(_plank, 4) }),
                    R("smelt", "furnace", 1f, new[] { new ItemAmount(_ore, 1) }, new[] { new ItemAmount(_ingot, 1) }, 2),
                });
            _belt = B("belt", b => { b.Category = BuildCategory.Logistics; b.Transport = TransportRole.Conveyor; b.TransportRate = 8f; });
            _inserter = B("inserter", b => { b.Category = BuildCategory.Logistics; b.Transport = TransportRole.Inserter; b.TransportRate = 4f; });
            _chest = B("chest", b => { b.Category = BuildCategory.Storage; b.StorageSlots = 4; });
            _sawmill = B("sawmill", b => { b.Category = BuildCategory.Mechanical; b.Machine = new MachineSpec { RecipeCategory = "sawmill", Speed = 1f, InputSlots = 2, OutputSlots = 2 }; b.Mechanical = MechanicalRole.Consumer; b.MechanicalPower = 10f; });
            _furnace = B("furnace", b => { b.Category = BuildCategory.Station; b.Machine = new MachineSpec { RecipeCategory = "furnace", Speed = 1f, InputSlots = 3, OutputSlots = 2, BurnsFuel = true, HeatTier = 2 }; });
            _wheel = B("wheel", b => { b.Category = BuildCategory.Mechanical; b.Mechanical = MechanicalRole.Generator; b.MechanicalPower = 20f; b.Rpm = 30f; b.Source = GeneratorSource.None; });
            _shaft = B("shaft", b => { b.Category = BuildCategory.Mechanical; b.Mechanical = MechanicalRole.Shaft; });
            _gear = B("gear", b => { b.Category = BuildCategory.Mechanical; b.Mechanical = MechanicalRole.Gearbox; b.Rpm = 2f; });
            _pipe = B("pipe", b => { b.Category = BuildCategory.Fluid; b.Fluid = FluidRole.Pipe; b.FluidCapacity = 100f; });
            _tank = B("tank", b => { b.Category = BuildCategory.Fluid; b.Fluid = FluidRole.Tank; b.FluidCapacity = 1000f; });
            _pump = B("pump", b => { b.Category = BuildCategory.Fluid; b.Fluid = FluidRole.Pump; b.FluidCapacity = 50f; b.PumpRate = 100f; b.PumpFluid = "water"; });
            _solar = B("solar", b => { b.Category = BuildCategory.Electrical; b.Electrical = ElectricalRole.Generator; b.ElectricalPower = 10f; b.Source = GeneratorSource.Solar; });
            _battery = B("battery", b => { b.Category = BuildCategory.Electrical; b.Electrical = ElectricalRole.Battery; b.ElectricalPower = 20f; b.BatteryCapacity = 100f; });
            _lamp = B("lamp", b => { b.Category = BuildCategory.Electrical; b.Electrical = ElectricalRole.Consumer; b.ElectricalPower = 5f; b.Machine = new MachineSpec { RecipeCategory = "sawmill", Speed = 1f, InputSlots = 1, OutputSlots = 1 }; });
            _pole = B("pole", b => { b.Category = BuildCategory.Electrical; b.Electrical = ElectricalRole.Pole; b.PoleRange = 8f; });
            _controller = B("controller", b => { b.Category = BuildCategory.Logic; b.IsController = true; });
            _foundation = B("foundation", b => { b.Category = BuildCategory.Structure; b.IsFoundation = true; b.Size = new Vector3Int(2, 1, 2); });
            _wall = B("wall", b => { b.Category = BuildCategory.Structure; b.Size = new Vector3Int(2, 2, 1); });
            _drill = B("drill", b => { b.Category = BuildCategory.Extraction; b.Extractor = ExtractorKind.OreDrill; b.NeedsDeposit = true; b.ExtractInterval = 1f; b.Machine = new MachineSpec { OutputSlots = 1 }; });
            _env = new FakeEnv { OreItem = 3 };
            _f = new Factory(_db, _env);
        }

        private Entity Place(BuildableDefinition d, int x, int z, int rot = 0, int y = 0)
        {
            var res = _f.TryPlace(d, new Vector3Int(x, y, z), rot, out var e);
            Assert.AreEqual(PlaceResult.Ok, res, $"place {d.Id} at {x},{y},{z}");
            return e;
        }

        private int Id(ItemDefinition d) => _db.GetId(d);

        private void Run(float seconds) { for (float t = 0; t < seconds; t += 0.1f) _f.Tick(0.1f); }

        [Test]
        public void Placement_RejectsOverlap_AndRemovalReturnsContents()
        {
            var c = Place(_chest, 10, 10);
            Assert.AreEqual(PlaceResult.Occupied, _f.TryPlace(_belt, new Vector3Int(10, 0, 10), 0, out _));
            c.Input.TryAdd(Id(_log), 7);
            var back = new List<ItemStack>();
            Assert.AreEqual(RemoveResult.Ok, _f.TryRemove(c.Id, back));
            Assert.AreEqual(7, back.Sum(s => s.Count));
            Assert.AreEqual(PlaceResult.Ok, _f.TryPlace(_belt, new Vector3Int(10, 0, 10), 0, out _));
        }

        [Test]
        public void StructuralSupport_FloatingRejected_StackedAllowed_SupportCannotBeRemoved()
        {
            Assert.AreEqual(PlaceResult.NoSupport, _f.TryPlace(_wall, new Vector3Int(20, 3, 20), 0, out _));
            var g = Place(_foundation, 20, 20, 0, -1);   // foundations sit one cell into the ground
            var f = Place(_foundation, 20, 20, 0, 0);    // a raised platform stacked on it
            var w = Place(_wall, 20, 20, 0, 1);
            Assert.AreEqual(RemoveResult.SupportsOthers, _f.TryRemove(f.Id, new List<ItemStack>()));
            Assert.AreEqual(RemoveResult.Ok, _f.TryRemove(w.Id, new List<ItemStack>()));
            Assert.AreEqual(RemoveResult.Ok, _f.TryRemove(f.Id, new List<ItemStack>()));
            Assert.AreEqual(RemoveResult.Ok, _f.TryRemove(g.Id, new List<ItemStack>()));
        }

        [Test]
        public void ConveyorChain_DeliversIntoChest_WithoutLosingItems()
        {
            for (int z = 0; z < 6; z++) Place(_belt, 5, z);
            var chest = Place(_chest, 5, 6);
            var first = _f.Entities.Values.First(e => e.Origin == new Vector3Int(5, 0, 0));
            int injected = 0;
            for (int i = 0; i < 40; i++) { if (_f.Accept(first, null, Id(_log), 0)) injected++; _f.Tick(0.1f); }
            Run(10f);
            int onBelts = _f.Entities.Values.Sum(e => e.Belt.Count);
            int inChest = chest.Input.CountOf(Id(_log));
            Assert.AreEqual(injected, onBelts + inChest, "items conserved");
            Assert.AreEqual(4 * 20, chest.Input.SpaceFor(Id(_log)) + inChest, "chest accounting");
            Assert.Greater(inChest, 0);
        }

        [Test]
        public void Backpressure_FullChest_StopsBelt_NoLoss()
        {
            Place(_belt, 5, 0);
            var chest = Place(_chest, 5, 1);
            chest.Input.TryAdd(Id(_log), 80); // full
            var belt = _f.At(new Vector3Int(5, 0, 0));
            int n = 0;
            for (int i = 0; i < 10; i++) { if (_f.Accept(belt, null, Id(_log), 0)) n++; Run(1f); }
            Assert.AreEqual(n, belt.Belt.Count);
            Assert.LessOrEqual(belt.Belt.Count, 4);
            Assert.AreEqual(80, chest.Input.CountOf(Id(_log)));
        }

        [Test]
        public void WaterWheelPoweredSawmill_ProcessesLogs_ToChestViaInserter()
        {
            Place(_wheel, 0, 0);
            Place(_shaft, 1, 0);
            var saw = Place(_sawmill, 2, 0);          // faces +Z: outputs onto belt at (2,0,1)
            Place(_belt, 2, 1);
            var chest = Place(_chest, 2, 2);
            saw.Input.TryAdd(Id(_log), 5);
            Run(20f);
            Assert.AreEqual(0, saw.Input.CountOf(Id(_log)));
            int planks = chest.Input.CountOf(Id(_plank)) + saw.Output.CountOf(Id(_plank)) + _f.Entities.Values.Sum(e => e.Belt.Count(b => b.ItemId == Id(_plank)));
            Assert.AreEqual(20, planks, "5 logs -> 20 planks exactly");
            Assert.Greater(chest.Input.CountOf(Id(_plank)), 0);
            Assert.AreEqual(20f, _f.MechNetworks[saw.MechNet].Supply, 0.01f);
        }

        [Test]
        public void PowerNetworks_FollowOneMetreSteps()
        {
            Place(_wheel, 0, 0);
            Place(_shaft, 1, 0);
            Place(_foundation, 2, 0, 0, -1);       // set into the ground ...
            Place(_foundation, 2, 0, 0, 0);        // ... and a second one stacked on it: top at y 1
            var saw = Place(_sawmill, 2, 0, 0, 1); // sits on the foundation, one level higher than the shaft
            saw.Input.TryAdd(Id(_log), 1);
            Run(2f);
            Assert.GreaterOrEqual(saw.MechNet, 0);
            Assert.AreEqual(0, saw.Input.CountOf(Id(_log)), "stepped machine still receives shaft power");
        }

        [Test]
        public void Machine_WithoutPower_DoesNotProduce()
        {
            var saw = Place(_sawmill, 2, 0);
            saw.Input.TryAdd(Id(_log), 2);
            Run(5f);
            Assert.AreEqual(2, saw.Input.CountOf(Id(_log)));
            Assert.AreEqual(MachineStatus.NoPower, saw.Status);
        }

        [Test]
        public void Overload_SlowsMachines_Proportionally()
        {
            var wheel = Place(_wheel, 0, 0);   // 20 kW
            var a = Place(_sawmill, 1, 0);     // 10 kW
            var b = Place(_sawmill, 2, 0);
            var c = Place(_sawmill, 3, 0);
            var d = Place(_sawmill, 4, 0);     // 40 kW demand
            foreach (var s in new[] { a, b, c, d }) s.Input.TryAdd(Id(_log), 2);
            Run(0.3f);
            Assert.AreEqual(0.5f, a.PowerFactor, 0.02f);
            Assert.AreEqual(MachineStatus.LowPower, a.Status);
        }

        [Test]
        public void ConflictingGearRatios_JamNetwork_Safely()
        {
            // Two generators at 30 rpm joined through a 2:1 gearbox on one side -> inconsistent loop -> jam.
            Place(_wheel, 0, 0);
            Place(_gear, 1, 0, 1);  // faces +X; output side at (2,0,0)
            Place(_shaft, 2, 0);
            Place(_wheel, 3, 0);
            var saw = Place(_sawmill, 2, 1);
            saw.Input.TryAdd(Id(_log), 1);
            Run(2f);
            Assert.IsTrue(_f.MechNetworks[saw.MechNet].Jammed);
            Assert.AreEqual(1, saw.Input.CountOf(Id(_log)), "jammed network must not process");
        }

        [Test]
        public void Furnace_BurnsFuel_AndRespectsHeatTier()
        {
            var fur = Place(_furnace, 0, 0);
            fur.Input.TryAdd(Id(_ore), 3);
            Run(3f);
            Assert.AreEqual(MachineStatus.NoFuel, fur.Status);
            fur.Input.TryAdd(Id(_coal), 1);
            Run(5f);
            Assert.AreEqual(3, fur.Output.CountOf(Id(_ingot)));
            Assert.AreEqual(0, fur.Input.CountOf(Id(_coal)));
        }

        [Test]
        public void Fluids_PumpFillsTank_MassConserved_NoMixing()
        {
            _env.WaterBelowX = 1f; // water at x < 1
            Place(_pump, 1, 0);
            Place(_pipe, 2, 0);
            var tank = Place(_tank, 3, 0);
            Run(3f);
            float total = _f.TotalFluid("water");
            Assert.Greater(total, 100f);
            Assert.LessOrEqual(total, 100f + 50f + 1000f + 0.01f);
            // Inject steam into the tank directly: network becomes mixed and stops flowing.
            tank.FluidIn += 10f; tank.FluidInType = "steam";
            float before = _f.TotalFluid("water") + _f.TotalFluid("steam");
            Run(1f);
            Assert.IsTrue(_f.FluidNetworks[tank.FluidNetIn].Mixed);
            Assert.AreEqual(before, _f.TotalFluid("water") + _f.TotalFluid("steam"), 0.01f);
        }

        [Test]
        public void Electrical_BatteryChargesByDay_DischargesAtNight()
        {
            var solar = Place(_solar, 0, 0);
            Place(_pole, 3, 0);
            var bat = Place(_battery, 6, 0);
            var lamp = Place(_lamp, 8, 0);
            lamp.Input.TryAdd(Id(_log), 20); // gives the consumer work so it draws power
            _env.Daylight = 1f;
            Run(10f);
            Assert.Greater(bat.BatteryCharge, 0f);
            float charged = bat.BatteryCharge;
            _env.Daylight = 0f;
            Run(2f);
            Assert.Less(bat.BatteryCharge, charged);
            Assert.AreEqual(1f, lamp.PowerFactor, 0.01f, "battery covers the night load");
            Assert.AreEqual(solar.ElecNet, bat.ElecNet);
        }

        [Test]
        public void LogicController_DisablesInput_WhenStorageAboveThreshold()
        {
            Place(_belt, 5, 0);
            var chest = Place(_chest, 5, 1);
            var belt = _f.At(new Vector3Int(5, 0, 0));
            var ctrl = Place(_controller, 7, 7);
            ctrl.Rule.SourceA = chest.Id; ctrl.Rule.MetricA = LogicMetric.StorageFill; ctrl.Rule.CompareA = LogicCompare.Greater; ctrl.Rule.ThresholdA = 0.7f;
            ctrl.Rule.Action = LogicAction.DisableWhenTrue; ctrl.Rule.Targets.Add(belt.Id);
            Run(0.2f);
            Assert.IsTrue(belt.Enabled);
            chest.Input.TryAdd(Id(_log), 60); // 3/4 slots
            Run(0.2f);
            Assert.IsFalse(belt.Enabled);
            Assert.AreEqual(1, ctrl.SwitchCount);
        }

        [Test]
        public void OreDrill_ExtractsFromFiniteDeposit()
        {
            var d = Place(_drill, 50, 50);
            Run(5.5f);
            Assert.AreEqual(5, d.Output.CountOf(3));
            Assert.AreEqual(95f, _env.DepositRemaining, 0.001f);
            Assert.AreEqual(PlaceResult.NeedsDeposit, _f.TryPlace(_drill, new Vector3Int(10, 0, 10), 0, out _));
        }

        [Test]
        public void Progression_UnlocksOnMilestones_InOrder()
        {
            var t1 = ScriptableObject.CreateInstance<TechnologyDefinition>(); t1.Id = "t1"; t1.Age = 1;
            var t2 = ScriptableObject.CreateInstance<TechnologyDefinition>(); t2.Id = "t2"; t2.Age = 2; t2.Prerequisites = new[] { "t1" };
            t2.Milestones = new[] { new Milestone { Kind = MilestoneKind.ObtainItem, TargetId = "plank", Amount = 10 } };
            _db.SetBuildContent(new List<BuildableDefinition>(), new List<TechnologyDefinition> { t1, t2 });
            var p = new ProgressionService(_db, _f);
            p.Evaluate();
            Assert.IsTrue(p.IsUnlocked("t1"));
            Assert.IsFalse(p.IsUnlocked("t2"));
            p.RecordObtained(Id(_plank), 9);
            p.Evaluate();
            Assert.IsFalse(p.IsUnlocked("t2"));
            p.RecordObtained(Id(_plank), 1);
            p.Evaluate();
            Assert.IsTrue(p.IsUnlocked("t2"));
            Assert.AreEqual(2, p.CurrentAge);
        }
    }
}
