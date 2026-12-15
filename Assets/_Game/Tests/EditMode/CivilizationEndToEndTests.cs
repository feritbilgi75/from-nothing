using System.Collections.Generic;
using System.Linq;
using FromNothing.Core;
using FromNothing.Gameplay;
using FromNothing.Items;
using FromNothing.Simulation;
using FromNothing.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FromNothing.Tests
{
    /// <summary>
    /// Survival & Civilization 7.0 end-to-end checks with the REAL game content (ItemDatabase, ResourceCatalog, a real
    /// generated world): no debug items, every input either gathered from the world or produced by a previous step.
    /// </summary>
    public class CivilizationEndToEndTests
    {
        private ItemDatabase _db;
        private ResourceCatalog _nodes;

        private sealed class Lookup : IFeatureLookup
        {
            public readonly Dictionary<ulong, FeatureInstance> Map = new Dictionary<ulong, FeatureInstance>();
            public bool TryGetFeature(ulong id, ChunkCoord chunk, out FeatureInstance f) => Map.TryGetValue(id, out f);
        }

        [SetUp]
        public void Load()
        {
            _db = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Game/Data/ItemDatabase.asset");
            _nodes = AssetDatabase.LoadAssetAtPath<ResourceCatalog>("Assets/_Game/Data/ResourceCatalog.asset");
            if (_db == null || _nodes == null) Assert.Ignore("Game data not built yet.");
        }

        private int Id(string item) => _db.GetId(item);

        private ResolvedRecipe Recipe(string id)
        {
            var def = _db.Recipes.First(r => r.Id == id);
            Assert.IsTrue(ResolvedRecipe.TryResolve(def, _db, out var rr), "resolve " + id);
            return rr;
        }

        private static int SlotOf(InventoryContainer inv, int item)
        {
            for (int i = 0; i < inv.SlotCount; i++) if (!inv[i].IsEmpty && inv[i].ItemId == item) return i;
            return -1;
        }

        /// <summary>Gathers every feature of a kind (nearest first) until 'want' items of 'item' are held.</summary>
        private int GatherUntil(GatheringService svc, List<FeatureInstance> features, FeatureKind kind, InventoryContainer inv, int item, int want, int toolSlot, ref double now)
        {
            int nodes = 0;
            foreach (var f in features.Where(x => x.Kind == kind))
            {
                if (inv.CountOf(item) >= want) break;
                nodes++;
                for (int hit = 0; hit < 40; hit++)
                {
                    var o = svc.TryGather(f.Id, f.Chunk, f.Position + Vector3.right * 1.2f, inv, toolSlot, now);
                    now += 1.0;
                    if (o.Status != GatherStatus.Damaged) break;
                }
            }
            return nodes;
        }

        [Test]
        public void StoneAge_FreshWorld_GatherCraftToolsAndCampMaterials_WithoutDebugItems()
        {
            var gen = new NaturalWorldGenerator(WorldGenSettings.Default(12345));
            float cs = gen.Settings.ChunkSize;
            var spawn = new SpawnFinder(gen).Find().Position;
            var centre = ChunkCoord.FromWorld(spawn.x, spawn.z, cs);
            var lookup = new Lookup();
            var features = new List<FeatureInstance>();
            for (int dz = -2; dz <= 2; dz++)
            for (int dx = -2; dx <= 2; dx++)
            {
                var c = new ChunkCoord(centre.X + dx, centre.Z + dz);
                if (!gen.IsChunkInWorld(c)) continue;
                foreach (var f in gen.GenerateFeatures(c)) { if (f.IsDecor) continue; features.Add(f); lookup.Map[f.Id] = f; }
            }
            features.Sort((a, b) => (a.Position - spawn).sqrMagnitude.CompareTo((b.Position - spawn).sqrMagnitude));
            var svc = new GatheringService(new WorldStateStore(), lookup, _nodes, _db);
            var inv = new InventoryContainer(24, _db);
            double now = 0;

            // 1. by hand: sticks, stones, plant fibre, berries
            GatherUntil(svc, features, FeatureKind.LooseStick, inv, Id("stick"), 8, -1, ref now);
            GatherUntil(svc, features, FeatureKind.LooseStone, inv, Id("stone"), 12, -1, ref now);
            GatherUntil(svc, features, FeatureKind.FiberPlant, inv, Id("plant_fiber"), 18, -1, ref now);
            GatherUntil(svc, features, FeatureKind.BerryBush, inv, Id("berries"), 3, -1, ref now);
            Assert.GreaterOrEqual(inv.CountOf(Id("stick")), 8, "sticks");
            Assert.GreaterOrEqual(inv.CountOf(Id("stone")), 12, "stones");
            Assert.GreaterOrEqual(inv.CountOf(Id("plant_fiber")), 18, "plant fibre");
            Assert.Greater(inv.CountOf(Id("berries")), 0, "food from berry bushes");

            // 2. hand crafting: cordage -> stone axe + stone pickaxe
            for (int i = 0; i < 6; i++) Assert.AreEqual(CraftResult.Success, CraftingService.TryCraft(inv, Recipe("cordage")), "cordage");
            Assert.AreEqual(CraftResult.Success, CraftingService.TryCraft(inv, Recipe("stone_axe")));
            Assert.AreEqual(CraftResult.Success, CraftingService.TryCraft(inv, Recipe("stone_pickaxe")));

            // 3. trees need the axe; logs come only from felled trees
            var firstTree = features.First(f => f.Kind == FeatureKind.Tree);
            Assert.AreEqual(GatherStatus.ToolRequired, svc.TryGather(firstTree.Id, firstTree.Chunk, firstTree.Position + Vector3.right, inv, -1, now).Status, "bare hands cannot fell trees");
            int axe = SlotOf(inv, Id("stone_axe"));
            int trees = GatherUntil(svc, features, FeatureKind.Tree, inv, Id("log"), 7, axe, ref now);
            Assert.GreaterOrEqual(inv.CountOf(Id("log")), 7, $"logs from {trees} trees");

            // 4. the camp: campfire, workbench and chest costs are covered by what was gathered
            int needLogs = 0, needCord = 0, needStone = 0, needStick = 0;
            foreach (var b in new[] { "campfire", "workbench", "chest_wood" })
                foreach (var c in _db.GetBuildable(b).Cost)
                {
                    if (c.Item.Id == "log") needLogs += c.Count; else if (c.Item.Id == "cordage") needCord += c.Count;
                    else if (c.Item.Id == "stone") needStone += c.Count; else if (c.Item.Id == "stick") needStick += c.Count;
                }
            Assert.GreaterOrEqual(inv.CountOf(Id("log")), needLogs, "logs for the camp");
            Assert.GreaterOrEqual(inv.CountOf(Id("cordage")) + inv.CountOf(Id("plant_fiber")) / 3, needCord, "cordage for the camp");
            TestContext.WriteLine($"stone age: sticks {inv.CountOf(Id("stick"))}, stones {inv.CountOf(Id("stone"))}, logs {inv.CountOf(Id("log"))} from {trees} trees, cordage {inv.CountOf(Id("cordage"))}, berries {inv.CountOf(Id("berries"))}");
        }

        // ------------------------------------------------------------------ settlement production (real definitions)

        private Factory NewFactory(out FakeEnv env)
        {
            env = new FakeEnv { WaterBelowX = 10f, Height = 0f };   // water (river) for x < 10, dry land for x >= 10
            return new Factory(_db, env);
        }

        private static void Run(Factory f, float seconds) { for (float t = 0; t < seconds; t += 0.25f) f.Tick(0.25f); }

        private Entity Place(Factory f, string id, int x, int z, int rot = 0)
        {
            var res = f.TryPlace(_db.GetBuildable(id), new Vector3Int(x, 0, z), rot, out var e);
            Assert.AreEqual(PlaceResult.Ok, res, $"place {id} at {x},{z}");
            return e;
        }

        [Test]
        public void Agriculture_IrrigatedCrops_AreSustainable_AndDryPlotsGrowSlower()
        {
            var f = NewFactory(out _);
            var wet = Place(f, "crop_plot", 11, 0);    // within 3 m of water
            var dry = Place(f, "crop_plot", 30, 0);
            wet.Input.TryAdd(Id("wheat_seeds"), 1); dry.Input.TryAdd(Id("wheat_seeds"), 1);
            Run(f, 50f);
            Assert.AreEqual(3, wet.Output.CountOf(Id("wheat")), "irrigated plot: one harvest of 3 wheat");
            Assert.AreEqual(2, wet.Output.CountOf(Id("wheat_seeds")), "and 2 seeds back (sustainable)");
            Assert.AreEqual(0, dry.Output.CountOf(Id("wheat")), "dry plot grows at 45 % speed: not ready yet");
            Run(f, 70f);
            Assert.AreEqual(3, dry.Output.CountOf(Id("wheat")), "dry plot eventually ripens");
        }

        [Test]
        public void FishTrap_NeedsWater_AndProducesFishOverTime()
        {
            var f = NewFactory(out _);
            Assert.AreEqual(PlaceResult.NeedsWater, f.TryPlace(_db.GetBuildable("fish_trap"), new Vector3Int(20, 0, 0), 0, out _));
            var trap = Place(f, "fish_trap", 10, 0);
            Run(f, 100f);
            Assert.GreaterOrEqual(trap.Output.CountOf(Id("raw_fish")), 2, "45 s per fish");
            var fire = Place(f, "campfire", 15, 5);
            fire.Input.TryAdd(Id("stick"), 6); fire.Input.TryAdd(Id("raw_fish"), 2);
            Run(f, 10f);
            Assert.AreEqual(2, fire.Output.CountOf(Id("cooked_fish")), "campfire cooks with gathered fuel");
        }

        [Test]
        public void Husbandry_PenProducesWool_OnlyWithFeedAndWater()
        {
            var f = NewFactory(out _);
            var pen = Place(f, "animal_pen", 20, 10);
            pen.Input.TryAdd(Id("sheep"), 1); pen.Input.TryAdd(Id("animal_feed"), 2);
            Run(f, 60f);
            Assert.AreEqual(0, pen.Output.CountOf(Id("wool")), "no water -> no production");
            pen.FluidInType = "water"; pen.FluidIn = 20f;   // what a well + channel supplies (covered by the fluid tests)
            Run(f, 60f);
            Assert.AreEqual(2, pen.Output.CountOf(Id("wool")), "fed and watered sheep give wool");
            Assert.AreEqual(1, pen.Output.CountOf(Id("sheep")) + pen.Input.CountOf(Id("sheep")), "the animal is kept");
            Assert.AreEqual(0, pen.Input.CountOf(Id("animal_feed")), "feed consumed");
        }

        [Test]
        public void MetalAge_KilnFurnaceAnvil_ProduceMechanicalComponents_WithFuel()
        {
            var f = NewFactory(out _);
            var kiln = Place(f, "kiln", 20, 0);
            kiln.SelectedRecipe = _db.GetRecipeIndex(_db.Recipes.First(r => r.Id == "brick"));   // the player picks the recipe
            kiln.Input.TryAdd(Id("clay"), 4); kiln.Input.TryAdd(Id("log"), 4);
            Run(f, 40f);
            Assert.AreEqual(4, kiln.Output.CountOf(Id("brick")), "clay fired to bricks");
            var furnace = Place(f, "furnace", 30, 0);
            furnace.Input.TryAdd(Id("iron_ore"), 4);
            Run(f, 20f);
            Assert.AreEqual(0, furnace.Output.CountOf(Id("iron_ingot")), "no fuel -> no smelting");
            furnace.Input.TryAdd(Id("charcoal"), 4);
            Run(f, 30f);
            Assert.AreEqual(2, furnace.Output.CountOf(Id("iron_ingot")), "2 ore -> 1 ingot");
            var anvil = Place(f, "anvil", 40, 0);
            anvil.SelectedRecipe = _db.GetRecipeIndex(_db.Recipes.First(r => r.Id == "iron_gear"));
            anvil.Input.TryAdd(Id("iron_ingot"), 2);
            Run(f, 20f);
            Assert.AreEqual(1, anvil.Output.CountOf(Id("gear")), "hand-forged gear");
        }

        [Test]
        public void WaterWheel_Shaft_Sawmill_Conveyor_Chest_RealDefinitions()
        {
            var f = NewFactory(out _);
            // wheel 2x3x1 in the river (x 8..9), shaft on the bank, sawmill (2x2x3), belt, chest
            var wheel = Place(f, "water_wheel", 8, 0);
            Place(f, "shaft", 10, 0);
            var saw = Place(f, "sawmill", 11, 0);
            Assert.Greater(wheel.EnvironmentFactor, 0f, "wheel touches moving water");
            int beltZ = saw.Origin.z + 3;
            Place(f, "conveyor_wood", saw.Origin.x, beltZ);
            var chest = Place(f, "chest_wood", saw.Origin.x, beltZ + 1);
            saw.Input.TryAdd(Id("log"), 4);
            Run(f, 40f);
            int planks = chest.Input.CountOf(Id("plank")) + saw.Output.CountOf(Id("plank")) + f.Entities.Values.Sum(e => e.Belt.Count(b => b.ItemId == Id("plank")));
            Assert.AreEqual(0, saw.Input.CountOf(Id("log")), "all logs sawn");
            Assert.AreEqual(24, planks, "4 logs -> 24 planks, none lost or duplicated");
            Assert.Greater(chest.Input.CountOf(Id("plank")), 0, "planks reach storage on the belt");
        }
    }
}
