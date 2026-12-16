using System;
using System.Collections.Generic;
using System.Linq;
using FromNothing.Game;
using FromNothing.Gameplay;
using FromNothing.Items;
using FromNothing.World;
using UnityEditor;
using UnityEngine;

namespace FromNothing.EditorTools
{
    public static partial class ContentBuilder
    {
        private static T Asset<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a == null) { a = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(a, path); }
            return a;
        }

        private static readonly Dictionary<string, ItemDefinition> I = new Dictionary<string, ItemDefinition>();
        private static readonly List<ItemDefinition> ItemOrder = new List<ItemDefinition>();
        private static readonly List<RecipeDefinition> RecipeOrder = new List<RecipeDefinition>();
        private static readonly List<BuildableDefinition> BuildOrder = new List<BuildableDefinition>();
        private static readonly List<TechnologyDefinition> TechOrder = new List<TechnologyDefinition>();

        private static ItemDefinition Item(string id, string name, string desc, ItemCategory cat, int stack, float weight = 1f,
            ToolProperties tool = default, float food = 0f, float water = 0f, float fuel = 0f, string tech = null, params string[] tags)
        {
            var d = Asset<ItemDefinition>($"{DataDir}/Items/Item_{id}.asset");
            d.Id = id; d.DisplayName = name; d.Description = desc; d.Category = cat; d.MaxStack = stack; d.Weight = weight;
            d.Tool = tool; d.Nutrition = food; d.Hydration = water; d.FuelSeconds = fuel; d.RequiredTech = tech; d.Tags = tags;
            if (ItemPrefabs.TryGetValue(id, out var model)) d.WorldModel = model;
            var icon = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconDir}/Icon_{id}.png");
            if (icon != null) d.Icon = icon;
            EditorUtility.SetDirty(d);
            I[id] = d;
            ItemOrder.Add(d);
            return d;
        }

        private static ItemAmount[] A(params object[] pairs)
        {
            var list = new List<ItemAmount>();
            for (int i = 0; i < pairs.Length; i += 2) list.Add(new ItemAmount(I[(string)pairs[i + 1]], (int)pairs[i]));
            return list.ToArray();
        }

        private static RecipeDefinition Recipe(string id, string name, string category, float seconds, string tech, ItemAmount[] ins, ItemAmount[] outs,
            int heat = 0, FluidAmount fluidIn = default, FluidAmount fluidOut = default)
        {
            var r = Asset<RecipeDefinition>($"{DataDir}/Recipes/Recipe_{id}.asset");
            r.Id = id; r.DisplayName = name; r.MachineCategory = category; r.CraftSeconds = seconds; r.RequiredTech = tech;
            r.Station = string.IsNullOrEmpty(category) ? CraftingStation.Hand : CraftingStation.Machine;
            r.Inputs = ins; r.Outputs = outs; r.HeatTier = heat; r.FluidInput = fluidIn; r.FluidOutput = fluidOut;
            EditorUtility.SetDirty(r);
            RecipeOrder.Add(r);
            return r;
        }

        private static BuildableDefinition Build(string id, string name, BuildCategory cat, Vector3Int size, string tech, ItemAmount[] cost, string desc, Action<BuildableDefinition> roles = null)
        {
            var b = Asset<BuildableDefinition>($"{DataDir}/Buildables/Build_{id}.asset");
            // Reset role fields so rebuilds never keep stale configuration.
            b.Machine = default; b.Transport = TransportRole.None; b.Mechanical = MechanicalRole.None; b.Electrical = ElectricalRole.None; b.Fluid = FluidRole.None;
            b.Source = GeneratorSource.None; b.Extractor = ExtractorKind.None; b.StorageSlots = 0; b.TransportRate = 0; b.MechanicalPower = 0; b.Rpm = 0;
            b.ElectricalPower = 0; b.BatteryCapacity = 0; b.PoleRange = 0; b.FluidCapacity = 0; b.PumpRate = 0; b.PumpFluid = "water"; b.IsFoundation = false;
            b.NeedsSupport = true; b.NeedsWater = false; b.NeedsDeposit = false; b.IsController = false; b.IsMonitor = false; b.IsCommunicationStation = false;
            b.Produces = null; b.Consumes = null; b.WorkRadius = 0; b.ExtractInterval = 4; b.Capacity = 0; b.Light = default; b.SleepQuality = 0f;
            b.Id = id; b.DisplayName = name; b.Category = cat; b.Size = size; b.RequiredTech = tech; b.Cost = cost; b.Description = desc;
            b.Prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabBuild}/Build_{id}.prefab");
            var icon = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconDir}/Icon_b_{id}.png");
            if (icon != null) b.Icon = icon;
            roles?.Invoke(b);
            EditorUtility.SetDirty(b);
            BuildOrder.Add(b);
            return b;
        }

        private static MachineSpec Mach(string cat, float speed, int ins, int outs, bool fuel = false, int heat = 0)
            => new MachineSpec { RecipeCategory = cat, Speed = speed, InputSlots = ins, OutputSlots = outs, BurnsFuel = fuel, HeatTier = heat };

        private static Milestone MS(MilestoneKind kind, string target, float amount, string desc) => new Milestone { Kind = kind, TargetId = target, Amount = amount, Description = desc };

        private static TechnologyDefinition Tech(string id, string name, int age, string[] prereq, string desc, string notes, params Milestone[] ms)
        {
            var t = Asset<TechnologyDefinition>($"{DataDir}/Technologies/Tech_{id}.asset");
            t.Id = id; t.DisplayName = name; t.Age = age; t.Prerequisites = prereq ?? new string[0]; t.Description = desc; t.EngineeringNotes = notes; t.Milestones = ms;
            EditorUtility.SetDirty(t);
            TechOrder.Add(t);
            return t;
        }

        private static ResourceNodeDefinition DefineNode(string id, string name, FeatureKind kind, int species, NodeInteraction interaction, string verb,
            float hp, string tool, float handDamage, ItemAmount[] perHit, ItemAmount[] depletion, float respawn, bool keepVisible, bool consumeHeld = false)
        {
            var n = Asset<ResourceNodeDefinition>($"{DataDir}/Resources/Node_{id}.asset");
            n.Id = id; n.DisplayName = name; n.Kind = kind; n.Species = species; n.Interaction = interaction; n.Verb = verb; n.MaxHealth = hp;
            n.RequiredToolTag = tool; n.HandDamage = handDamage; n.PerHitYield = perHit ?? new ItemAmount[0]; n.DepletionYield = depletion ?? new ItemAmount[0];
            n.RespawnSeconds = respawn; n.KeepVisibleWhenDepleted = keepVisible; n.ToolWearPerHit = 1; n.ConsumeHeldItem = consumeHeld;
            EditorUtility.SetDirty(n);
            return n;
        }

        private static ToolProperties Tool(float power, int uses, params string[] tags) => new ToolProperties { Tags = tags, Power = power, MaxDurability = uses };
        private static ToolProperties Feed() => new ToolProperties { Tags = new[] { "feed" }, Power = 1f, MaxDurability = 0 };

        public static void BuildData()
        {
            System.IO.Directory.CreateDirectory(DataDir + "/Buildables");
            System.IO.Directory.CreateDirectory(DataDir + "/Technologies");
            AssetDatabase.Refresh();
            if (ItemPrefabs.Count == 0)
                foreach (var p in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabItems }).Select(AssetDatabase.GUIDToAssetPath))
                    ItemPrefabs[System.IO.Path.GetFileNameWithoutExtension(p).Replace("Item_", "")] = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            I.Clear(); ItemOrder.Clear(); RecipeOrder.Clear(); BuildOrder.Clear(); TechOrder.Clear();

            // =============================================================== ITEMS
            // Age 1 — Stone
            Item("stick", "Stick", "A straight, dry branch. The start of almost every tool.", ItemCategory.Resource, 50, 0.3f, fuel: 4f, tags: "wood");
            Item("stone", "Stone", "A hand-sized stone. Heavy, hard and useful.", ItemCategory.Resource, 40, 1f, tags: "stone");
            Item("log", "Log", "A section of tree trunk. Building material and slow-burning fuel.", ItemCategory.Resource, 20, 4f, fuel: 20f, tags: "wood");
            Item("plant_fiber", "Plant Fibre", "Tough stems that can be twisted into cordage.", ItemCategory.Resource, 60, 0.1f, tags: "fiber");
            Item("berries", "Wild Berries", "Sweet and a little tart. Animals love them too.", ItemCategory.Food, 30, 0.1f, Feed(), food: 8f, water: 2f, tags: "food");
            Item("cordage", "Cordage", "Plant fibre twisted into a strong cord. Binds heads to handles.", ItemCategory.Material, 30, 0.1f);
            Item("stone_axe", "Stone Axe", "A sharpened stone lashed to a handle. Fells trees and hunts.", ItemCategory.Tool, 1, 2f, Tool(34f, 60, "axe"));
            Item("stone_pickaxe", "Stone Pickaxe", "A pointed stone head on a sturdy handle. Breaks rock and ore.", ItemCategory.Tool, 1, 2.5f, Tool(30f, 80, "pickaxe"));
            Item("fishing_rod", "Fishing Rod", "Cast into open water, wait for the bite, then reel in.", ItemCategory.Tool, 1, 1f, Tool(1f, 40, "fishing"));
            Item("raw_fish", "Raw Fish", "Fresh from the water. Better cooked.", ItemCategory.Food, 20, 0.5f, food: 6f);
            Item("cooked_fish", "Cooked Fish", "Flaky and filling.", ItemCategory.Food, 20, 0.5f, food: 24f, water: 2f);
            Item("raw_meat", "Raw Meat", "Stylised butcher's cut. Cook it first.", ItemCategory.Food, 20, 0.6f, food: 6f);
            Item("cooked_meat", "Cooked Meat", "Hearty and warm.", ItemCategory.Food, 20, 0.6f, food: 30f);
            Item("plank", "Plank", "Sawn timber: floors, crates and machine frames.", ItemCategory.Material, 50, 1f, fuel: 8f);
            Item("sapling", "Sapling", "A young tree. Plant it in a tree plot to grow timber.", ItemCategory.Resource, 20, 0.4f);
            // Age 2 — Agricultural
            Item("wheat_seeds", "Wheat Seeds", "Plant in a crop plot.", ItemCategory.Resource, 50, 0.05f);
            Item("wheat", "Wheat", "Golden grain. Mill it into flour or feed it to animals.", ItemCategory.Resource, 50, 0.2f, food: 3f);
            Item("carrot_seeds", "Carrot Seeds", "Plant in a crop plot.", ItemCategory.Resource, 50, 0.05f);
            Item("carrot", "Carrot", "Crunchy and sweet, straight from the soil.", ItemCategory.Food, 30, 0.2f, food: 12f, water: 4f);
            Item("clay", "Clay", "Soft earth from riverbanks and shores. Fire it into bricks.", ItemCategory.Resource, 40, 1f);
            Item("brick", "Brick", "Fired clay. Heat-proof walls for kilns and furnaces.", ItemCategory.Material, 50, 1.2f);
            Item("charcoal", "Charcoal", "Wood baked without air. Burns hot and clean.", ItemCategory.Resource, 50, 0.3f, fuel: 40f);
            Item("animal_feed", "Animal Feed", "Mixed grain that keeps livestock happy. Hold it to tame wild animals.", ItemCategory.Material, 50, 0.4f, Feed());
            Item("sheep", "Sheep", "A tame sheep, ready for a pen.", ItemCategory.Resource, 4, 30f);
            Item("cow", "Cow", "A tame cow, ready for a pen.", ItemCategory.Resource, 4, 60f);
            Item("wool", "Wool", "Soft fleece: sails, insulation and comfort.", ItemCategory.Material, 50, 0.2f);
            Item("milk", "Milk", "Fresh and nourishing.", ItemCategory.Food, 20, 0.5f, food: 8f, water: 25f);
            Item("flour", "Flour", "Finely milled wheat.", ItemCategory.Material, 50, 0.3f);
            Item("bread", "Bread", "Warm bread from the campfire.", ItemCategory.Food, 20, 0.3f, food: 28f);
            Item("wood_chips", "Wood Chips", "Sawmill byproduct. Quick kindling.", ItemCategory.Resource, 60, 0.1f, fuel: 3f);
            // Age 3 — Metal
            Item("copper_ore", "Copper Ore", "Green-streaked rock rich in copper.", ItemCategory.Resource, 40, 1.5f);
            Item("tin_ore", "Tin Ore", "Pale, heavy ore. Alloy it with copper.", ItemCategory.Resource, 40, 1.5f);
            Item("iron_ore", "Iron Ore", "Rust-red rock. Needs a hot furnace.", ItemCategory.Resource, 40, 1.8f);
            Item("coal", "Coal", "Black fuel from the mountains. Also a source of carbon.", ItemCategory.Resource, 50, 1f, fuel: 60f);
            Item("quartz", "Quartz", "Clear crystal. Glass and, much later, silicon.", ItemCategory.Resource, 40, 1f);
            Item("copper_ingot", "Copper Ingot", "Soft, conductive metal.", ItemCategory.Material, 50, 1f);
            Item("tin_ingot", "Tin Ingot", "Hardens copper into bronze.", ItemCategory.Material, 50, 1f);
            Item("bronze_ingot", "Bronze Ingot", "The first true engineering alloy.", ItemCategory.Material, 50, 1f);
            Item("iron_ingot", "Iron Ingot", "Strong, workable metal.", ItemCategory.Material, 50, 1.2f);
            Item("iron_plate", "Iron Plate", "Hammered sheet for machine housings.", ItemCategory.Component, 50, 1f);
            Item("iron_rod", "Iron Rod", "Axles, handles and pins.", ItemCategory.Component, 50, 0.5f);
            Item("gear", "Gear", "Transmits rotation. The heart of every mechanism.", ItemCategory.Component, 50, 0.6f);
            Item("glass", "Glass", "Clear panes from melted quartz.", ItemCategory.Material, 50, 0.6f);
            Item("iron_axe", "Iron Axe", "Bites deep: fells trees in two swings.", ItemCategory.Tool, 1, 2f, Tool(55f, 220, "axe"), tech: "t_iron");
            Item("iron_pickaxe", "Iron Pickaxe", "Makes short work of rock and ore.", ItemCategory.Tool, 1, 2.5f, Tool(60f, 260, "pickaxe"), tech: "t_iron");
            // Age 5+ — Industrial
            Item("steel_ingot", "Steel Ingot", "Iron refined with carbon. Strong and tough.", ItemCategory.Material, 50, 1.2f);
            Item("steel_plate", "Steel Plate", "Pressed steel for advanced machines.", ItemCategory.Component, 50, 1f);
            Item("copper_wire", "Copper Wire", "Carries electricity.", ItemCategory.Component, 100, 0.1f);
            Item("electric_motor", "Electric Motor", "Turns electricity into motion.", ItemCategory.Component, 50, 2f);
            Item("battery_cell", "Battery Cell", "Stores electrical energy.", ItemCategory.Component, 50, 1f);
            Item("relay", "Relay", "An electrically operated switch: the first step toward logic.", ItemCategory.Component, 50, 0.2f);
            Item("silicon", "Silicon", "Purified from quartz in an arc furnace.", ItemCategory.Material, 50, 0.4f);
            Item("circuit_board", "Circuit Board", "Etched copper paths on a board.", ItemCategory.Component, 50, 0.2f);
            Item("processor", "Processor", "Thinks very, very fast.", ItemCategory.Component, 50, 0.1f);
            Item("radio_module", "Radio Module", "Sends and receives signals over great distances.", ItemCategory.Component, 20, 0.5f);
            Item("signal_log", "Signal Log", "Proof of contact: a record of the transmission answered from beyond the horizon.", ItemCategory.Component, 10, 0.1f);
            // Night survival (appended: stable item order)
            Item("torch", "Torch", "A dry stick wrapped in plant fibre. Light it at a burning fire (right-click while holding it); burns about six in-game hours.", ItemCategory.Tool, 1, 0.4f, Tool(1f, 300, "light"));

            // =============================================================== RECIPES
            // Hand
            Recipe("cordage", "Cordage", null, 1f, null, A(3, "plant_fiber"), A(1, "cordage"));
            Recipe("stone_axe", "Stone Axe", null, 2f, null, A(2, "stick", 2, "stone", 1, "cordage"), A(1, "stone_axe"));
            Recipe("torch", "Torch", null, 2f, "t_firemaking", A(1, "stick", 2, "plant_fiber"), A(1, "torch"));
            Recipe("stone_pickaxe", "Stone Pickaxe", null, 2f, null, A(2, "stick", 3, "stone", 1, "cordage"), A(1, "stone_pickaxe"));
            Recipe("fishing_rod", "Fishing Rod", null, 2f, null, A(2, "stick", 2, "cordage"), A(1, "fishing_rod"));
            // Workbench
            Recipe("planks", "Planks", "workbench", 2f, "t_firemaking", A(1, "log"), A(2, "plank"));
            Recipe("animal_feed", "Animal Feed", "workbench", 2f, "t_husbandry", A(2, "wheat"), A(3, "animal_feed"));
            Recipe("iron_axe", "Iron Axe", "workbench", 4f, "t_iron", A(2, "iron_rod", 2, "iron_ingot", 1, "plank"), A(1, "iron_axe"));
            Recipe("iron_pickaxe", "Iron Pickaxe", "workbench", 4f, "t_iron", A(2, "iron_rod", 3, "iron_ingot", 1, "plank"), A(1, "iron_pickaxe"));
            // Campfire
            Recipe("cook_fish", "Cooked Fish", "campfire", 4f, "t_firemaking", A(1, "raw_fish"), A(1, "cooked_fish"), 1);
            Recipe("cook_meat", "Cooked Meat", "campfire", 5f, "t_firemaking", A(1, "raw_meat"), A(1, "cooked_meat"), 1);
            Recipe("bread", "Bread", "campfire", 6f, "t_mechanisation", A(2, "flour"), A(1, "bread"), 1);
            // Kiln
            Recipe("charcoal", "Charcoal", "kiln", 8f, "t_pottery", A(2, "log"), A(3, "charcoal"), 1);
            Recipe("brick", "Bricks", "kiln", 6f, "t_pottery", A(2, "clay"), A(2, "brick"), 1);
            // Furnace
            Recipe("copper_ingot", "Copper Ingot", "furnace", 4f, "t_smelting", A(1, "copper_ore"), A(1, "copper_ingot"), 2);
            Recipe("tin_ingot", "Tin Ingot", "furnace", 4f, "t_smelting", A(1, "tin_ore"), A(1, "tin_ingot"), 2);
            Recipe("bronze", "Bronze", "furnace", 6f, "t_bronze", A(3, "copper_ingot", 1, "tin_ingot"), A(4, "bronze_ingot"), 2);
            Recipe("iron_ingot", "Iron Ingot", "furnace", 6f, "t_iron", A(2, "iron_ore"), A(1, "iron_ingot"), 2);
            Recipe("glass", "Glass", "furnace", 5f, "t_iron", A(2, "quartz"), A(1, "glass"), 2);
            // Anvil (manual metalwork) and presses (powered metalwork)
            foreach (var cat in new[] { "anvil", "press" })
            {
                string sfx = cat == "anvil" ? "" : "_press";
                Recipe("bronze_gear" + sfx, "Bronze Gear", cat, 6f, "t_bronze", A(2, "bronze_ingot"), A(1, "gear"));
                Recipe("iron_plate" + sfx, "Iron Plate", cat, 4f, "t_metalwork", A(1, "iron_ingot"), A(1, "iron_plate"));
                Recipe("iron_rod" + sfx, "Iron Rods", cat, 3f, "t_metalwork", A(1, "iron_ingot"), A(2, "iron_rod"));
                Recipe("iron_gear" + sfx, "Iron Gear", cat, 5f, "t_metalwork", A(2, "iron_ingot"), A(1, "gear"));
                Recipe("copper_wire" + sfx, "Copper Wire", cat, 2f, "t_steam", A(1, "copper_ingot"), A(3, "copper_wire"));
                Recipe("steel_plate" + sfx, "Steel Plate", cat, 4f, "t_steel", A(1, "steel_ingot"), A(1, "steel_plate"));
            }
            // Mechanical processing
            Recipe("saw_logs", "Saw Logs", "sawmill", 3f, "t_mechanisation", A(1, "log"), A(6, "plank", 2, "wood_chips"));
            Recipe("mill_wheat", "Mill Wheat", "mill", 2f, "t_mechanisation", A(2, "wheat"), A(1, "flour"));
            // Steam
            Recipe("boil_water", "Boil Water", "boil", 0.5f, "t_steam", new ItemAmount[0], new ItemAmount[0], 1, new FluidAmount("water", 10f), new FluidAmount("steam", 10f));
            Recipe("steel", "Steel", "blast", 6f, "t_steel", A(2, "iron_ingot", 1, "coal"), A(1, "steel_ingot"), 3);
            Recipe("blast_iron", "Blast Iron", "blast", 4f, "t_steel", A(2, "iron_ore", 1, "coal"), A(2, "iron_ingot"), 3);
            Recipe("blast_copper", "Blast Copper", "blast", 2f, "t_steel", A(2, "copper_ore"), A(2, "copper_ingot"), 3);
            // Electrical
            Recipe("arc_steel", "Arc Steel", "arc", 3f, "t_motors", A(2, "iron_ingot"), A(1, "steel_ingot"), 4);
            Recipe("silicon", "Silicon", "arc", 6f, "t_robotics", A(2, "quartz", 1, "coal"), A(1, "silicon"), 4);
            Recipe("arc_glass", "Arc Glass", "arc", 2f, "t_motors", A(2, "quartz"), A(2, "glass"), 4);
            Recipe("asm_wire", "Copper Wire (fast)", "assembler", 1f, "t_motors", A(1, "copper_ingot"), A(3, "copper_wire"));
            Recipe("electric_motor", "Electric Motor", "assembler", 5f, "t_motors", A(2, "iron_plate", 4, "copper_wire", 1, "gear"), A(1, "electric_motor"));
            Recipe("battery_cell", "Battery Cell", "assembler", 4f, "t_renewables", A(1, "copper_ingot", 1, "iron_plate", 2, "coal"), A(1, "battery_cell"));
            Recipe("relay", "Relay", "assembler", 3f, "t_logistics", A(2, "copper_wire", 1, "iron_plate"), A(1, "relay"));
            Recipe("asm_gear", "Gear (assembly)", "assembler", 2f, "t_motors", A(1, "steel_ingot"), A(2, "gear"));
            // Information
            Recipe("circuit_board", "Circuit Board", "electronics", 5f, "t_electronics", A(1, "silicon", 3, "copper_wire", 1, "glass"), A(1, "circuit_board"));
            Recipe("processor", "Processor", "electronics", 8f, "t_computing", A(2, "circuit_board", 2, "silicon", 4, "copper_wire"), A(1, "processor"));
            Recipe("radio_module", "Radio Module", "electronics", 10f, "t_communication", A(3, "circuit_board", 6, "copper_wire", 2, "steel_plate"), A(1, "radio_module"));
            Recipe("transmit", "Transmit Signal", "uplink", 30f, "t_communication", A(5, "radio_module", 10, "processor"), A(1, "signal_log"));
            // Farming, animals, fishing, processing
            Recipe("grow_wheat", "Grow Wheat", "crop", 45f, "t_agriculture", A(1, "wheat_seeds"), A(3, "wheat", 2, "wheat_seeds"));
            Recipe("grow_carrot", "Grow Carrots", "crop", 60f, "t_agriculture", A(1, "carrot_seeds"), A(3, "carrot", 2, "carrot_seeds"));
            Recipe("grow_tree", "Grow Tree", "tree_plot", 120f, "t_agriculture", A(1, "sapling"), A(4, "log", 2, "sapling"));
            Recipe("shear_sheep", "Shear Sheep", "pen", 40f, "t_husbandry", A(1, "sheep", 2, "animal_feed"), A(1, "sheep", 2, "wool"), 0, new FluidAmount("water", 5f));
            Recipe("milk_cow", "Milk Cow", "pen", 50f, "t_husbandry", A(1, "cow", 3, "animal_feed"), A(1, "cow", 2, "milk"), 0, new FluidAmount("water", 8f));
            Recipe("breed_sheep", "Breed Sheep", "pen", 90f, "t_husbandry", A(2, "sheep", 6, "animal_feed"), A(3, "sheep"), 0, new FluidAmount("water", 10f));
            Recipe("breed_cow", "Breed Cattle", "pen", 120f, "t_husbandry", A(2, "cow", 8, "animal_feed"), A(3, "cow"), 0, new FluidAmount("water", 15f));
            Recipe("process_sheep", "Process Sheep", "butcher", 6f, "t_husbandry", A(1, "sheep"), A(3, "raw_meat", 1, "wool"));
            Recipe("process_cow", "Process Cow", "butcher", 8f, "t_husbandry", A(1, "cow"), A(5, "raw_meat"));
            Recipe("breed_fish", "Breed Fish", "fishfarm", 60f, "t_food_security", A(2, "raw_fish", 1, "animal_feed"), A(3, "raw_fish"));

            // =============================================================== GATHERING RULES
            var nodes = new List<ResourceNodeDefinition>
            {
                DefineNode("tree", "Tree", FeatureKind.Tree, -1, NodeInteraction.Hit, "Chop", 100f, "axe", 0f, null, A(3, "log", 2, "stick", 1, "sapling"), 2400f, true),
                DefineNode("rock", "Boulder", FeatureKind.Rock, -1, NodeInteraction.Hit, "Mine", 120f, "pickaxe", 0f, A(1, "stone"), A(3, "stone"), 3600f, false),
                DefineNode("berry_bush", "Berry Bush", FeatureKind.BerryBush, -1, NodeInteraction.Pickup, "Pick", 1f, "", 0f, null, A(3, "berries", 1, "carrot_seeds"), 600f, true),
                DefineNode("fiber_plant", "Fibrous Plant", FeatureKind.FiberPlant, -1, NodeInteraction.Pickup, "Gather", 1f, "", 0f, null, A(2, "plant_fiber", 1, "wheat_seeds"), 900f, false),
                DefineNode("loose_stick", "Stick", FeatureKind.LooseStick, -1, NodeInteraction.Pickup, "Pick up", 1f, "", 0f, null, A(1, "stick"), 1200f, false),
                DefineNode("loose_stone", "Stone", FeatureKind.LooseStone, -1, NodeInteraction.Pickup, "Pick up", 1f, "", 0f, null, A(1, "stone"), 1200f, false),
            };
            string[] oreNames = { "Copper", "Tin", "Iron", "Coal", "Clay", "Quartz" };
            string[] oreItems = { "copper_ore", "tin_ore", "iron_ore", "coal", "clay", "quartz" };
            for (int i = 0; i < 6; i++)
                nodes.Add(DefineNode("ore_" + oreItems[i], oreNames[i] + " Deposit", FeatureKind.OreDeposit, i, NodeInteraction.Hit, i == 4 ? "Dig" : "Mine", 2000f, "pickaxe", i == 4 ? 25f : 0f, A(1, oreItems[i]), null, 7200f, false));
            nodes.Add(DefineNode("wild_sheep", "Wild Sheep", FeatureKind.WildAnimal, (int)AnimalSpecies.Sheep, NodeInteraction.Hit, "Tame (offer food)", 40f, "feed", 0f, null, A(1, "sheep"), 1800f, false, true));
            nodes[nodes.Count - 1].HuntToolTag = "axe"; nodes[nodes.Count - 1].HuntYield = A(3, "raw_meat", 2, "wool");
            nodes.Add(DefineNode("wild_cow", "Wild Cattle", FeatureKind.WildAnimal, (int)AnimalSpecies.Cow, NodeInteraction.Hit, "Tame (offer food)", 60f, "feed", 0f, null, A(1, "cow"), 1800f, false, true));
            nodes[nodes.Count - 1].HuntToolTag = "axe"; nodes[nodes.Count - 1].HuntYield = A(5, "raw_meat");
            nodes.Add(DefineNode("wild_boar", "Wild Boar", FeatureKind.WildAnimal, (int)AnimalSpecies.Pig, NodeInteraction.Hit, "Hunt", 60f, "axe", 0f, null, A(4, "raw_meat"), 1500f, false));
            var recognise = new Dictionary<string, string>
            {
                ["tree"] = "Any standing tree. Fell it with an axe; saplings and stumps give nothing.",
                ["rock"] = "Large grey boulders standing proud of the ground. Mossy half-buried rocks are only scenery.",
                ["berry_bush"] = "A rounded bush hung with dark berry clusters; picked bushes stay bare until they regrow.",
                ["fiber_plant"] = "Stinging nettle: a patch of tall, straight stems (knee to waist high) with paired, saw-edged leaves. Ferns, which spread low and flat, are only scenery.",
                ["loose_stick"] = "A single straight stick lying on the ground (not a heap of brushwood).",
                ["loose_stone"] = "A loose, hand-sized grey stone sitting on top of the ground.",
            };
            foreach (var n in nodes) if (n != null && recognise.TryGetValue(n.Id, out var txt)) { n.Recognise = txt; EditorUtility.SetDirty(n); }
            var catalog = Asset<ResourceCatalog>($"{DataDir}/ResourceCatalog.asset");
            catalog.SetContent(nodes);
            EditorUtility.SetDirty(catalog);

            BuildBuildableData();
            BuildTechnologies();

            var itemDb = Asset<ItemDatabase>($"{DataDir}/ItemDatabase.asset");
            itemDb.SetContent(new List<ItemDefinition>(ItemOrder), new List<RecipeDefinition>(RecipeOrder));
            itemDb.SetBuildContent(new List<BuildableDefinition>(BuildOrder), new List<TechnologyDefinition>(TechOrder));
            EditorUtility.SetDirty(itemDb);

            BuildVisualCatalog();

            var gameDb = Asset<GameDatabase>($"{DataDir}/GameDatabase.asset");
            gameDb.Items = itemDb;
            gameDb.Resources = catalog;
            gameDb.Visuals = AssetDatabase.LoadAssetAtPath<FeatureVisualCatalog>($"{DataDir}/FeatureVisualCatalog.asset");
            gameDb.TerrainMaterial = M("M_Terrain");
            gameDb.WaterMaterial = M("M_Water");
            gameDb.GhostMaterial = M("M_Ghost");
            gameDb.OreItems = oreItems.Select(o => I[o]).ToArray();
            gameDb.FishItem = I["raw_fish"];
            gameDb.Sfx = AssetDatabase.LoadAssetAtPath<SfxLibrary>($"{DataDir}/SfxLibrary.asset");
            EditorUtility.SetDirty(gameDb);
            AssetDatabase.SaveAssets();
        }

        private static void BuildBuildableData()
        {
            const BuildCategory S = BuildCategory.Structure;
            // ---------------- Age 1–2 structures & stations
            Build("foundation_wood", "Timber Foundation", S, new Vector3Int(2, 1, 2), "t_firemaking", A(3, "log"), "A level 2×2 m platform on stilts. Build on top of it on uneven ground.", b => b.IsFoundation = true);
            Build("floor_wood", "Timber Floor", S, new Vector3Int(2, 1, 2), "t_firemaking", A(2, "plank"), "A thin plank floor; needs support from walls or foundations.");
            Build("wall_wood", "Timber Wall", S, new Vector3Int(2, 3, 1), "t_firemaking", A(2, "log", 2, "stick"), "A 2 m wall of rough timber.");
            Build("doorway_wood", "Timber Doorway", S, new Vector3Int(2, 3, 1), "t_firemaking", A(2, "log"), "A wall with an open doorway.");
            Build("window_wood", "Timber Window", S, new Vector3Int(2, 3, 1), "t_firemaking", A(2, "log", 1, "cordage"), "A wall with a window opening.");
            Build("roof_wood", "Tiled Roof", S, new Vector3Int(2, 1, 2), "t_firemaking", A(2, "log", 4, "plant_fiber"), "A pitched roof section.");
            Build("stairs_wood", "Timber Stairs", S, new Vector3Int(2, 2, 2), "t_firemaking", A(3, "plank"), "Climbs one storey over 2 m.");
            Build("fence_wood", "Fence", S, new Vector3Int(2, 1, 1), "t_firemaking", A(3, "stick", 1, "cordage"), "Keeps paths tidy.");
            Build("campfire", "Campfire", BuildCategory.Station, Vector3Int.one, "t_firemaking", A(5, "stone", 3, "stick"), "Cooks food. Add fuel (sticks, logs, charcoal) and raw food.",
                b => { b.Machine = Mach("campfire", 1f, 3, 3, true, 1);
                       b.Light = new LightSpec { Range = 12f, Intensity = 2.6f, Color = new Color(1f, 0.62f, 0.3f), FuelRate = 0.1f, FlameHeight = 0.32f, FlameScale = 1.3f }; });
            Build("workbench", "Workbench", BuildCategory.Station, new Vector3Int(2, 1, 1), "t_firemaking", A(3, "log", 2, "cordage"), "Saws planks and assembles tools.",
                b => b.Machine = Mach("workbench", 1f, 4, 2));
            Build("chest_wood", "Chest", BuildCategory.Storage, Vector3Int.one, "t_firemaking", A(4, "log", 2, "cordage"), "Stores 12 stacks.", b => b.StorageSlots = 12);
            Build("fish_trap", "Fish Trap", BuildCategory.Fishing, Vector3Int.one, "t_camp", A(6, "stick", 4, "cordage"), "Place at the water's edge; it slowly catches fish.",
                b => { b.Extractor = ExtractorKind.FishTrap; b.NeedsWater = true; b.ExtractInterval = 45f; b.Produces = I["raw_fish"]; b.Machine = new MachineSpec { OutputSlots = 4 }; });
            // ---------------- Age 2 agriculture
            Build("kiln", "Kiln", BuildCategory.Station, new Vector3Int(2, 2, 2), "t_pottery", A(10, "clay", 6, "stone"), "Fires clay into bricks and bakes wood into charcoal. Needs fuel.",
                b => b.Machine = Mach("kiln", 1f, 4, 4, true, 1));
            Build("crop_plot", "Crop Plot", BuildCategory.Farming, new Vector3Int(2, 1, 2), "t_agriculture", A(2, "plank", 4, "plant_fiber"),
                "Plant seeds; harvest crops and more seeds. Grows at full speed when irrigated (water within 3 m or piped water).",
                b => { b.Machine = Mach("crop", 1f, 2, 4); b.FluidCapacity = 40f; });
            Build("tree_plot", "Tree Plot", BuildCategory.Farming, new Vector3Int(2, 1, 2), "t_agriculture", A(2, "plank", 2, "stone"), "Grows saplings into timber and more saplings.",
                b => b.Machine = Mach("tree_plot", 1f, 2, 4));
            Build("well", "Well", BuildCategory.Fluid, new Vector3Int(2, 2, 2), "t_irrigation", A(12, "stone", 4, "plank", 2, "cordage"), "Draws 2 L/s of fresh groundwater into connected troughs and pipes.",
                b => { b.Fluid = FluidRole.Pump; b.PumpRate = 2f; b.FluidCapacity = 50f; b.PumpFluid = "water"; });
            Build("wooden_trough_pipe", "Wooden Channel", BuildCategory.Fluid, Vector3Int.one, "t_irrigation", A(2, "plank"), "Carries water between wells, troughs, plots and pens.",
                b => { b.Fluid = FluidRole.Pipe; b.FluidCapacity = 50f; });
            Build("water_trough", "Water Trough", BuildCategory.Fluid, new Vector3Int(2, 1, 1), "t_irrigation", A(6, "plank"), "Holds 200 L of water. Drink from it (E) — automated water supply!",
                b => { b.Fluid = FluidRole.Tank; b.FluidCapacity = 200f; });
            Build("animal_pen", "Animal Pen", BuildCategory.Animals, new Vector3Int(4, 1, 4), "t_husbandry", A(12, "plank", 4, "cordage"),
                "Shelter for tamed sheep and cattle. Needs feed and piped water; produces wool and milk, or breeds new animals.",
                b => { b.Machine = Mach("pen", 1f, 4, 4); b.FluidCapacity = 60f; });
            Build("butcher", "Butcher's Block", BuildCategory.Station, new Vector3Int(2, 1, 1), "t_husbandry", A(4, "plank", 4, "stone"), "Processes livestock into meat and wool (stylised, non-graphic).",
                b => b.Machine = Mach("butcher", 1f, 2, 4));
            Build("fish_farm", "Fish Farm", BuildCategory.Fishing, new Vector3Int(3, 1, 3), "t_food_security", A(10, "plank", 6, "cordage", 4, "brick"), "Aquaculture: breeds fish with feed. Place beside water.",
                b => { b.Machine = Mach("fishfarm", 1f, 3, 4); b.NeedsWater = true; });
            // ---------------- Age 3 metal
            Build("furnace", "Furnace", BuildCategory.Station, new Vector3Int(2, 2, 2), "t_smelting", A(16, "brick", 8, "stone"), "Smelts ore into metal (heat tier 2). Burns fuel; coal and charcoal last longest.",
                b => b.Machine = Mach("furnace", 1f, 4, 2, true, 2));
            Build("anvil", "Anvil", BuildCategory.Station, Vector3Int.one, "t_bronze", A(5, "bronze_ingot", 4, "stone"), "Hand-forges gears, plates and rods. Slow but needs no power.",
                b => b.Machine = Mach("anvil", 0.6f, 3, 2));
            // ---------------- Age 4 mechanical
            Build("water_wheel", "Water Wheel", BuildCategory.Mechanical, new Vector3Int(2, 3, 1), "t_waterpower", A(10, "plank", 4, "gear", 2, "iron_rod"),
                "12 kW at 24 rpm when placed in moving water. More water contact, more power.",
                b => { b.Mechanical = MechanicalRole.Generator; b.MechanicalPower = 12f; b.Rpm = 24f; b.Source = GeneratorSource.WaterFlow; b.NeedsWater = true; b.NeedsSupport = false; });
            Build("shaft", "Shaft", BuildCategory.Mechanical, Vector3Int.one, "t_waterpower", A(1, "iron_rod", 1, "plank"), "Carries rotation to every touching mechanical part.",
                b => b.Mechanical = MechanicalRole.Shaft);
            Build("gearbox_up", "Gearbox ×2", BuildCategory.Mechanical, Vector3Int.one, "t_waterpower", A(2, "gear", 1, "iron_plate"), "Front side turns twice as fast as the back.",
                b => { b.Mechanical = MechanicalRole.Gearbox; b.Rpm = 2f; });
            Build("gearbox_down", "Gearbox ×½", BuildCategory.Mechanical, Vector3Int.one, "t_waterpower", A(2, "gear", 1, "iron_plate"), "Front side turns at half the speed of the back.",
                b => { b.Mechanical = MechanicalRole.Gearbox; b.Rpm = 0.5f; });
            Build("windmill", "Windmill", BuildCategory.Mechanical, new Vector3Int(2, 6, 2), "t_mech_pumping", A(16, "plank", 4, "gear", 4, "wool"), "10 kW at 20 rpm, more on high ground and in strong wind.",
                b => { b.Mechanical = MechanicalRole.Generator; b.MechanicalPower = 10f; b.Rpm = 20f; b.Source = GeneratorSource.Wind; });
            Build("sawmill", "Mechanical Sawmill", BuildCategory.Mechanical, new Vector3Int(2, 2, 3), "t_mechanisation", A(6, "plank", 4, "iron_plate", 2, "gear"),
                "Saws logs into 6 planks plus wood chips. Needs 6 kW of shaft power.",
                b => { b.Machine = Mach("sawmill", 1f, 2, 4); b.Mechanical = MechanicalRole.Consumer; b.MechanicalPower = 6f; });
            Build("grain_mill", "Grain Mill", BuildCategory.Mechanical, new Vector3Int(2, 3, 2), "t_mechanisation", A(8, "brick", 2, "gear", 4, "plank"), "Grinds wheat into flour. Needs 5 kW.",
                b => { b.Machine = Mach("mill", 1f, 2, 2); b.Mechanical = MechanicalRole.Consumer; b.MechanicalPower = 5f; });
            Build("mech_press", "Mechanical Press", BuildCategory.Mechanical, new Vector3Int(2, 2, 2), "t_mech_pumping", A(6, "iron_plate", 2, "gear", 2, "iron_rod"), "Presses plates, rods, gears and wire. Needs 8 kW.",
                b => { b.Machine = Mach("press", 1f, 2, 2); b.Mechanical = MechanicalRole.Consumer; b.MechanicalPower = 8f; });
            Build("mech_pump", "Mechanical Pump", BuildCategory.Fluid, Vector3Int.one, "t_mech_pumping", A(3, "iron_plate", 1, "gear"), "Pumps 20 L/s from adjacent water. Needs 4 kW.",
                b => { b.Fluid = FluidRole.Pump; b.PumpRate = 20f; b.FluidCapacity = 100f; b.NeedsWater = true; b.Mechanical = MechanicalRole.Consumer; b.MechanicalPower = 4f; });
            Build("conveyor_wood", "Conveyor Belt", BuildCategory.Logistics, Vector3Int.one, "t_mechanisation", A(2, "plank", 1, "iron_rod"), "Moves 2 items/s toward the tile it faces. Machines drop output onto it.",
                b => { b.Transport = TransportRole.Conveyor; b.TransportRate = 2f; });
            Build("crate", "Crate", BuildCategory.Storage, Vector3Int.one, "t_mechanisation", A(6, "plank", 2, "iron_rod"), "Stores 24 stacks.", b => b.StorageSlots = 24);
            // ---------------- Age 5 steam
            Build("iron_pipe", "Iron Pipe", BuildCategory.Fluid, Vector3Int.one, "t_steam", A(1, "iron_plate"), "Carries 100 L of water or steam. One fluid per network.",
                b => { b.Fluid = FluidRole.Pipe; b.FluidCapacity = 100f; });
            Build("valve", "Valve", BuildCategory.Fluid, Vector3Int.one, "t_steam", A(2, "iron_plate", 1, "gear"), "A pipe that only connects while enabled (logic-controllable).",
                b => { b.Fluid = FluidRole.Valve; b.FluidCapacity = 100f; });
            Build("fluid_tank", "Fluid Tank", BuildCategory.Fluid, new Vector3Int(2, 3, 2), "t_steam", A(10, "iron_plate"), "Stores 4000 L.", b => { b.Fluid = FluidRole.Tank; b.FluidCapacity = 4000f; });
            Build("boiler", "Boiler", BuildCategory.Fluid, new Vector3Int(2, 2, 2), "t_steam", A(12, "iron_plate", 8, "brick"),
                "Burns fuel to boil water (back face) into steam (front face), 20 L/s.",
                b => { b.Machine = Mach("boil", 1f, 2, 0, true, 1); b.FluidCapacity = 200f; });
            Build("steam_engine", "Steam Engine", BuildCategory.Mechanical, new Vector3Int(2, 2, 2), "t_steam", A(10, "iron_plate", 4, "gear", 4, "iron_rod"),
                "Turns steam (back face) into up to 40 kW of shaft power at 60 rpm.",
                b => { b.Mechanical = MechanicalRole.Generator; b.MechanicalPower = 40f; b.Rpm = 60f; b.Source = GeneratorSource.Steam; b.FluidCapacity = 200f; });
            Build("blast_furnace", "Blast Furnace", BuildCategory.Station, new Vector3Int(2, 4, 2), "t_steel", A(20, "brick", 10, "iron_plate"), "Heat tier 3: makes steel and smelts ore faster.",
                b => b.Machine = Mach("blast", 1f, 4, 2, true, 3));
            Build("steam_drill", "Steam Drill", BuildCategory.Extraction, new Vector3Int(2, 2, 2), "t_steel", A(10, "iron_plate", 6, "gear", 4, "steel_ingot"),
                "Place over an ore deposit; mines one ore every 3 s with 15 kW of shaft power.",
                b => { b.Extractor = ExtractorKind.OreDrill; b.NeedsDeposit = true; b.ExtractInterval = 3f; b.Machine = new MachineSpec { OutputSlots = 4 }; b.Mechanical = MechanicalRole.Consumer; b.MechanicalPower = 15f; });
            Build("steam_hammer", "Steam Hammer", BuildCategory.Mechanical, new Vector3Int(2, 2, 2), "t_steam_industry", A(8, "steel_plate", 4, "gear"), "A press running 2.5× faster. Needs 12 kW.",
                b => { b.Machine = Mach("press", 2.5f, 2, 2); b.Mechanical = MechanicalRole.Consumer; b.MechanicalPower = 12f; });
            Build("foundation_steel", "Steel Foundation", S, new Vector3Int(2, 1, 2), "t_steel", A(2, "steel_plate", 2, "brick"), "Industrial flooring for factories.", b => b.IsFoundation = true);
            Build("wall_steel", "Steel Wall", S, new Vector3Int(2, 3, 1), "t_steel", A(3, "steel_plate"), "Industrial wall panel.");
            Build("window_steel", "Steel Window", S, new Vector3Int(2, 3, 1), "t_steel", A(2, "steel_plate", 2, "glass"), "Industrial wall with glazing.");
            Build("doorway_steel", "Steel Doorway", S, new Vector3Int(2, 3, 1), "t_steel", A(2, "steel_plate"), "Industrial wall with a doorway.");
            // ---------------- Age 6 electrical
            Build("power_pole", "Power Pole", BuildCategory.Electrical, new Vector3Int(1, 6, 1), "t_electricity", A(2, "log", 2, "copper_wire"), "Connects everything electrical within 12 m.",
                b => { b.Electrical = ElectricalRole.Pole; b.PoleRange = 12f; });
            Build("dynamo", "Dynamo", BuildCategory.Electrical, Vector3Int.one, "t_electricity", A(4, "iron_plate", 10, "copper_wire", 2, "gear"), "Converts 20 kW of shaft power into 18 kW of electricity.",
                b => { b.Mechanical = MechanicalRole.Consumer; b.MechanicalPower = 20f; b.Electrical = ElectricalRole.Generator; b.ElectricalPower = 18f; b.Source = GeneratorSource.Mechanical; });
            Build("fuel_generator", "Fuel Generator", BuildCategory.Electrical, new Vector3Int(2, 2, 1), "t_electricity", A(8, "iron_plate", 12, "copper_wire", 2, "gear"), "Burns fuel for 30 kW of electricity.",
                b => { b.Electrical = ElectricalRole.Generator; b.ElectricalPower = 30f; b.Source = GeneratorSource.Fuel; b.Machine = new MachineSpec { InputSlots = 2 }; });
            Build("steam_turbine", "Steam Turbine", BuildCategory.Electrical, new Vector3Int(3, 2, 2), "t_motors", A(12, "steel_plate", 20, "copper_wire", 4, "gear"), "Turns steam (back face) into up to 120 kW of electricity.",
                b => { b.Electrical = ElectricalRole.Generator; b.ElectricalPower = 120f; b.Source = GeneratorSource.Steam; b.FluidCapacity = 400f; });
            Build("assembler", "Assembler", BuildCategory.Electrical, new Vector3Int(2, 2, 2), "t_motors", A(6, "steel_plate", 4, "gear", 20, "copper_wire"), "Builds components: wire, motors, relays, cells. 20 kW.",
                b => { b.Machine = Mach("assembler", 1f, 6, 2); b.Electrical = ElectricalRole.Consumer; b.ElectricalPower = 20f; });
            Build("arc_furnace", "Arc Furnace", BuildCategory.Electrical, new Vector3Int(2, 2, 2), "t_motors", A(12, "brick", 6, "steel_plate", 20, "copper_wire"), "Heat tier 4: silicon, fast steel and glass. 60 kW.",
                b => { b.Machine = Mach("arc", 1.5f, 4, 2, false, 4); b.Electrical = ElectricalRole.Consumer; b.ElectricalPower = 60f; });
            Build("electric_pump", "Electric Pump", BuildCategory.Fluid, Vector3Int.one, "t_motors", A(2, "electric_motor", 3, "iron_plate"), "Pumps 50 L/s from adjacent water. 8 kW.",
                b => { b.Fluid = FluidRole.Pump; b.PumpRate = 50f; b.FluidCapacity = 100f; b.NeedsWater = true; b.Electrical = ElectricalRole.Consumer; b.ElectricalPower = 8f; });
            Build("electric_drill", "Electric Drill", BuildCategory.Extraction, new Vector3Int(2, 3, 2), "t_motors", A(3, "electric_motor", 8, "steel_plate", 4, "gear"), "Mines one ore every 1.5 s. 25 kW.",
                b => { b.Extractor = ExtractorKind.OreDrill; b.NeedsDeposit = true; b.ExtractInterval = 1.5f; b.Machine = new MachineSpec { OutputSlots = 4 }; b.Electrical = ElectricalRole.Consumer; b.ElectricalPower = 25f; });
            Build("conveyor_fast", "Fast Conveyor", BuildCategory.Logistics, Vector3Int.one, "t_motors", A(2, "iron_plate", 2, "copper_wire"), "Moves 6 items/s.",
                b => { b.Transport = TransportRole.Conveyor; b.TransportRate = 6f; });
            Build("wind_turbine", "Wind Turbine", BuildCategory.Electrical, new Vector3Int(2, 12, 2), "t_renewables", A(12, "steel_plate", 4, "electric_motor", 10, "copper_wire"), "40 kW in good wind.",
                b => { b.Electrical = ElectricalRole.Generator; b.ElectricalPower = 40f; b.Source = GeneratorSource.Wind; });
            Build("battery_bank", "Battery Bank", BuildCategory.Electrical, new Vector3Int(2, 2, 1), "t_renewables", A(10, "battery_cell", 4, "steel_plate"), "Stores 2000 kJ; charges and discharges up to 40 kW.",
                b => { b.Electrical = ElectricalRole.Battery; b.BatteryCapacity = 2000f; b.ElectricalPower = 40f; });
            // ---------------- Age 7 automation
            Build("inserter", "Inserter", BuildCategory.Logistics, Vector3Int.one, "t_logistics", A(2, "iron_plate", 1, "electric_motor", 1, "relay"), "Moves 1.5 items/s from behind to in front. 2 kW. Optional item filter.",
                b => { b.Transport = TransportRole.Inserter; b.TransportRate = 1.5f; b.Electrical = ElectricalRole.Consumer; b.ElectricalPower = 2f; });
            Build("splitter", "Splitter", BuildCategory.Logistics, Vector3Int.one, "t_logistics", A(2, "iron_plate", 2, "gear", 1, "relay"), "Distributes items front, left and right in turn.",
                b => { b.Transport = TransportRole.Splitter; b.TransportRate = 6f; });
            Build("sorter", "Sorter", BuildCategory.Logistics, Vector3Int.one, "t_logistics", A(2, "iron_plate", 2, "relay"), "Sends the chosen item left; everything else continues forward.",
                b => { b.Transport = TransportRole.Filter; b.TransportRate = 6f; });
            Build("logic_controller", "Logic Controller", BuildCategory.Logic, Vector3Int.one, "t_control", A(4, "relay", 2, "iron_plate", 6, "copper_wire"),
                "IF sensor conditions THEN enable/disable machines. Reads storage, batteries, fluids, power, item counts and daylight. 1 kW.",
                b => { b.IsController = true; b.Electrical = ElectricalRole.Consumer; b.ElectricalPower = 1f; });
            Build("robot_arm", "Robot Arm", BuildCategory.Logistics, Vector3Int.one, "t_robotics", A(2, "steel_plate", 2, "electric_motor", 2, "relay"), "A fast inserter: 5 items/s. 6 kW.",
                b => { b.Transport = TransportRole.Inserter; b.TransportRate = 5f; b.Electrical = ElectricalRole.Consumer; b.ElectricalPower = 6f; });
            Build("harvester", "Automatic Harvester", BuildCategory.Farming, new Vector3Int(2, 3, 2), "t_robotics", A(6, "steel_plate", 3, "electric_motor", 4, "relay"),
                "Every 3 s collects produce from plots, pens, traps and fish farms within 12 m and replants or feeds them from its store. 8 kW.",
                b => { b.Extractor = ExtractorKind.Harvester; b.WorkRadius = 12f; b.ExtractInterval = 3f; b.Machine = new MachineSpec { OutputSlots = 12 }; b.Electrical = ElectricalRole.Consumer; b.ElectricalPower = 8f; });
            // ---------------- Age 8 information
            Build("electronics_assembler", "Electronics Assembler", BuildCategory.Electrical, new Vector3Int(2, 2, 2), "t_electronics", A(8, "steel_plate", 4, "electric_motor", 10, "relay", 4, "glass"),
                "Etches circuit boards, processors and radio modules. 40 kW.",
                b => { b.Machine = Mach("electronics", 1f, 6, 2); b.Electrical = ElectricalRole.Consumer; b.ElectricalPower = 40f; });
            Build("computer_terminal", "Computer Terminal", BuildCategory.Logic, new Vector3Int(2, 2, 1), "t_computing", A(4, "processor", 4, "glass", 6, "steel_plate"),
                "Centralised factory monitoring: opens the production overview from anywhere on the grid. 10 kW.",
                b => { b.IsMonitor = true; b.Electrical = ElectricalRole.Consumer; b.ElectricalPower = 10f; });
            Build("solar_panel", "Solar Panel", BuildCategory.Electrical, new Vector3Int(2, 1, 2), "t_computing", A(4, "silicon", 4, "glass", 2, "steel_plate", 4, "copper_wire"), "12 kW in full sun.",
                b => { b.Electrical = ElectricalRole.Generator; b.ElectricalPower = 12f; b.Source = GeneratorSource.Solar; });
            Build("warehouse", "Warehouse", BuildCategory.Storage, new Vector3Int(3, 2, 2), "t_computing", A(20, "steel_plate", 4, "iron_rod"), "Stores 60 stacks.", b => b.StorageSlots = 60);
            Build("conveyor_express", "Express Conveyor", BuildCategory.Logistics, Vector3Int.one, "t_computing", A(2, "steel_plate", 1, "electric_motor"), "Moves 12 items/s.",
                b => { b.Transport = TransportRole.Conveyor; b.TransportRate = 12f; });
            Build("communication_station", "Communication Station", BuildCategory.Special, new Vector3Int(3, 14, 3), "t_communication",
                A(40, "steel_plate", 20, "processor", 30, "copper_wire", 10, "glass", 20, "brick"),
                "The goal of your journey. Power it with 150 kW and feed it radio modules and processors to transmit a signal beyond the horizon.",
                b => { b.Machine = Mach("uplink", 1f, 8, 1); b.Electrical = ElectricalRole.Consumer; b.ElectricalPower = 150f; b.IsCommunicationStation = true; });
            // Night survival (appended: stable buildable order)
            Build("standing_torch", "Standing Torch", BuildCategory.Station, Vector3Int.one, "t_firemaking", A(2, "stick", 2, "plant_fiber"),
                "A pole torch for paths and camps. Put sticks or logs in it: a log burns about four in-game hours. Switch it off to put it out.",
                b => { b.StorageSlots = 2; b.Light = new LightSpec { Range = 9f, Intensity = 1.8f, Color = new Color(1f, 0.6f, 0.28f), FuelRate = 0.1f, FlameHeight = 1.62f, FlameScale = 0.6f }; });
            Build("bedroll", "Primitive Bedroll", BuildCategory.Station, new Vector3Int(1, 1, 2), "t_firemaking", A(8, "plant_fiber", 2, "stick"),
                "A woven fibre sleeping mat. Lie down between 19:00 and 05:00 to sleep until morning (in multiplayer, once everyone is in bed).",
                b => b.SleepQuality = 0.6f);
        }

        private static void BuildTechnologies()
        {
            var O = MilestoneKind.ObtainItem; var P = MilestoneKind.PlaceBuildable; var MP = MilestoneKind.MachineProduce;
            Tech("t_survival", "Survival Instincts", 1, null, "Gather sticks, stones and fibre. Twist cordage and lash together your first stone tools.",
                "Everything starts by hand. Look for loose sticks and stones on the ground, pull fibrous plants, and keep an eye out for berry bushes.");
            Tech("t_firemaking", "Fire & Shelter", 1, new[] { "t_survival" }, "Master fire and timber framing: campfires, workbenches, chests and simple buildings.",
                "Fire needs fuel: sticks burn briefly, logs much longer. Foundations level uneven ground; walls and roofs need support from below or beside.",
                MS(O, "log", 6, "Gather 6 logs"));
            Tech("t_camp", "Primitive Camp", 1, new[] { "t_firemaking" }, "MILESTONE — establish a functioning camp: fire, storage and a raised floor.",
                "A camp is the seed of a settlement. Fish traps set at the shoreline will feed you while you work.",
                MS(P, "campfire", 1, "Build a campfire"), MS(P, "chest_wood", 1, "Build a chest"), MS(P, "foundation_wood", 2, "Build 2 timber foundations"));
            Tech("t_agriculture", "Agriculture", 2, new[] { "t_camp" }, "Domesticate plants: crop plots for wheat and carrots, tree plots for timber.",
                "Wild fibrous plants drop wheat seeds; berry bushes carrot seeds. Plots near water grow at full speed.",
                MS(O, "wheat_seeds", 3, "Collect 3 wheat seeds"));
            Tech("t_pottery", "Pottery & Kilns", 2, new[] { "t_camp" }, "Fire clay into bricks and bake wood into charcoal.",
                "Clay is found in red deposits along shores, riverbanks and damp meadows — you can dig it by hand.",
                MS(O, "clay", 10, "Dig 10 clay"));
            Tech("t_irrigation", "Irrigation", 2, new[] { "t_agriculture" }, "Wells, wooden channels and troughs bring water to fields, animals and you.",
                "A well lifts groundwater anywhere. Channels connect to everything touching them; one fluid per network.",
                MS(O, "wheat", 20, "Harvest 20 wheat"));
            Tech("t_husbandry", "Animal Husbandry", 2, new[] { "t_irrigation" }, "Tame sheep and cattle with food, keep them in pens, and breed them.",
                "Hold berries or animal feed and click a wild sheep or cow to tame it. Pens need feed and piped water.",
                MS(O, "wheat", 30, "Harvest 30 wheat"));
            Tech("t_food_security", "Food Security", 2, new[] { "t_husbandry" }, "MILESTONE — sustainable food production from fields and flocks.",
                "When food arrives on its own, the next age can begin: metal.",
                MS(MP, "wheat", 40, "Grow 40 wheat in crop plots"), MS(O, "wool", 4, "Obtain 4 wool"));
            Tech("t_smelting", "Smelting", 3, new[] { "t_food_security", "t_pottery" }, "Brick furnaces smelt copper and tin ore.",
                "Copper deposits glow orange-green; tin is pale silver. Furnaces burn fuel — charcoal and coal last far longer than wood.",
                MS(O, "copper_ore", 10, "Mine 10 copper ore"));
            Tech("t_bronze", "Bronze Working", 3, new[] { "t_smelting" }, "Alloy copper and tin into bronze; forge the first gears on an anvil.",
                "Bronze = 3 copper + 1 tin. Gears are the language of every machine that follows.",
                MS(O, "copper_ingot", 10, "Smelt 10 copper ingots"), MS(O, "tin_ingot", 3, "Smelt 3 tin ingots"));
            Tech("t_iron", "Ironworking", 3, new[] { "t_bronze" }, "Smelt iron and quartz glass; craft iron tools.",
                "Iron ore is rust-red, usually in highlands and mountains. Iron tools are twice as strong.",
                MS(O, "bronze_ingot", 8, "Make 8 bronze ingots"));
            Tech("t_metalwork", "Mechanical Components", 3, new[] { "t_iron" }, "MILESTONE — produce iron plates, rods and gears.",
                "Plates house machines, rods become axles, gears transmit power.",
                MS(O, "iron_ingot", 20, "Smelt 20 iron ingots"), MS(O, "gear", 4, "Forge 4 gears"));
            Tech("t_waterpower", "Water Power", 4, new[] { "t_metalwork" }, "Water wheels, shafts and gearboxes.",
                "Set a water wheel in the shallows and run shafts to your machines. Each part costs a little power; gearboxes change speed.",
                MS(O, "gear", 8, "Obtain 8 gears"));
            Tech("t_mechanisation", "Mechanisation", 4, new[] { "t_waterpower" }, "Powered sawmills and grain mills, conveyor belts and crates.",
                "Machines drop finished goods onto a conveyor in front of them. Belts never delete items — they back up when blocked.",
                MS(MilestoneKind.MechanicalPower, null, 5, "Generate 5 kW of shaft power"));
            Tech("t_mech_pumping", "Pumps & Presses", 4, new[] { "t_mechanisation" }, "Mechanical pumps, presses and windmills.",
                "Pumps fill channels and tanks; presses make plates and gears much faster than an anvil.",
                MS(MP, "plank", 50, "Saw 50 planks with machines"));
            Tech("t_production_line", "Production Line", 4, new[] { "t_mech_pumping" }, "MILESTONE — operate a mechanically powered production line.",
                "Design it your way: generators, shafts, machines and belts working together without your hands.",
                MS(MP, "plank", 200, "Produce 200 planks by machine"), MS(MilestoneKind.TransportItems, null, 200, "Move 200 items on conveyors"));
            Tech("t_steam", "Steam Power", 5, new[] { "t_production_line" }, "Boilers, steam engines, iron pipes, tanks and valves; copper wire.",
                "Boiler back face takes water, front face outputs steam. Steam engines drink steam from their back face.",
                MS(O, "iron_plate", 30, "Make 30 iron plates"));
            Tech("t_steel", "Steel", 5, new[] { "t_steam" }, "Blast furnaces, steel, steam drills and industrial buildings.",
                "Steel needs heat tier 3 and coal. Steam drills sit on deposits and mine without rest.",
                MS(MilestoneKind.MechanicalPower, null, 30, "Generate 30 kW of shaft power"));
            Tech("t_steam_industry", "Steam Industry", 5, new[] { "t_steel" }, "MILESTONE — a steam-powered industrial production system.",
                "When steam drives your drills and hammers, electricity is the next frontier.",
                MS(MilestoneKind.MechanicalPower, null, 60, "Generate 60 kW of shaft power"), MS(O, "steel_ingot", 30, "Produce 30 steel ingots"));
            Tech("t_electricity", "Electricity", 6, new[] { "t_steam_industry" }, "Dynamos, fuel generators and power poles.",
                "Poles connect everything within range into one grid. Dynamos convert shaft power into electricity.",
                MS(O, "copper_wire", 30, "Make 30 copper wire"));
            Tech("t_motors", "Electric Motors", 6, new[] { "t_electricity" }, "Assemblers, arc furnaces, electric pumps and drills, fast conveyors, steam turbines.",
                "Electric machines slow down when the grid is short of power. Watch the production overview (P).",
                MS(MilestoneKind.ElectricalPower, null, 20, "Generate 20 kW of electricity"));
            Tech("t_renewables", "Renewable Energy", 6, new[] { "t_motors" }, "Wind turbines and battery banks.",
                "Batteries absorb surplus and cover shortfalls. Pair them with wind and, later, solar.",
                MS(O, "electric_motor", 8, "Build 8 electric motors"));
            Tech("t_grid", "Power Grid", 6, new[] { "t_renewables" }, "MILESTONE — a functioning electrical grid and powered production.",
                "Automation needs dependable power.",
                MS(MilestoneKind.ElectricalPower, null, 80, "Generate 80 kW of electricity"));
            Tech("t_logistics", "Logistics", 7, new[] { "t_grid" }, "Inserters, splitters, sorters and relays.",
                "Inserters take from the entity behind them and deliver in front; set a filter to move only one item.",
                MS(MilestoneKind.TransportItems, null, 1500, "Move 1500 items on conveyors"));
            Tech("t_control", "Control Systems", 7, new[] { "t_logistics" }, "Logic controllers that read sensors and switch machines.",
                "Example: IF storage above 90% THEN disable the input belt. IF battery below 20% THEN enable the fuel generator.",
                MS(O, "relay", 20, "Assemble 20 relays"));
            Tech("t_robotics", "Robotics", 7, new[] { "t_control" }, "Robot arms, automatic harvesters; silicon refining.",
                "Harvesters collect from farms, pens and traps and replant them — whole resource chains without hands.",
                MS(MilestoneKind.LogicSwitches, null, 5, "Let controllers switch 5 times"));
            Tech("t_self_sustaining", "Self-Sustaining Industry", 7, new[] { "t_robotics" }, "MILESTONE — a self-sustaining automated production chain.",
                "The machines now feed themselves. Time to make them think.",
                MS(MP, "wheat", 300, "Grow 300 wheat by machine"), MS(MP, "iron_ingot", 300, "Smelt 300 iron ingots by machine"));
            Tech("t_electronics", "Electronics", 8, new[] { "t_self_sustaining" }, "Electronics assemblers and circuit boards.",
                "Silicon from quartz, wire from copper, glass from quartz: everything comes together.",
                MS(O, "silicon", 20, "Refine 20 silicon"));
            Tech("t_computing", "Computing", 8, new[] { "t_electronics" }, "Processors, computer terminals, solar panels, warehouses and express conveyors.",
                "Computer terminals give you the production overview anywhere on the grid.",
                MS(O, "circuit_board", 20, "Make 20 circuit boards"));
            Tech("t_communication", "Communication", 8, new[] { "t_computing" }, "FINAL — radio modules and the communication station.",
                "Build the station, power it with 150 kW and feed it radio modules and processors. Then listen.",
                MS(O, "processor", 10, "Make 10 processors"), MS(MilestoneKind.ElectricalPower, null, 200, "Generate 200 kW of electricity"));
        }

        private static void BuildVisualCatalog()
        {
            if (ResourcePrefabs.Count == 0)
                foreach (var p in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabRes }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(x => x))
                {
                    var key = System.IO.Path.GetFileNameWithoutExtension(p);
                    key = key.Substring(0, key.LastIndexOf('_'));
                    var list = ResourcePrefabs.TryGetValue(key, out var arr) ? arr.ToList() : new List<GameObject>();
                    list.Add(AssetDatabase.LoadAssetAtPath<GameObject>(p));
                    ResourcePrefabs[key] = list.ToArray();
                }
            GameObject[] R(string key) => ResourcePrefabs.TryGetValue(key, out var a) ? a : new GameObject[0];
            GameObject First(string key) => R(key).FirstOrDefault();
            var visuals = Asset<FeatureVisualCatalog>($"{DataDir}/FeatureVisualCatalog.asset");
            visuals.Entries = new List<FeatureVisualCatalog.Entry>
            {
                new FeatureVisualCatalog.Entry { Kind = FeatureKind.Tree, Species = (int)TreeSpecies.Common, Prefabs = R("Tree_Common"), DepletedPrefab = First("Tree_Stump") },
                new FeatureVisualCatalog.Entry { Kind = FeatureKind.Tree, Species = (int)TreeSpecies.Birch, Prefabs = R("Tree_Birch"), DepletedPrefab = First("Tree_Stump") },
                new FeatureVisualCatalog.Entry { Kind = FeatureKind.Tree, Species = (int)TreeSpecies.Pine, Prefabs = R("Tree_Pine"), DepletedPrefab = R("Tree_Stump").LastOrDefault() },
                new FeatureVisualCatalog.Entry { Kind = FeatureKind.Tree, Species = (int)TreeSpecies.Palm, Prefabs = R("Tree_Palm"), DepletedPrefab = First("Tree_Stump") },
                new FeatureVisualCatalog.Entry { Kind = FeatureKind.Rock, Species = 0, Prefabs = R("Rock") },
                new FeatureVisualCatalog.Entry { Kind = FeatureKind.Rock, Species = 1, Prefabs = R("Rock_Moss") },
                new FeatureVisualCatalog.Entry { Kind = FeatureKind.Bush, Species = -1, Prefabs = R("Bush"), InstancedDecor = true },
                new FeatureVisualCatalog.Entry { Kind = FeatureKind.BerryBush, Species = -1, Prefabs = R("BerryBush"), DepletedPrefab = First("BerryBush_Picked") },
                new FeatureVisualCatalog.Entry { Kind = FeatureKind.FiberPlant, Species = -1, Prefabs = R("FiberPlant") },
                new FeatureVisualCatalog.Entry { Kind = FeatureKind.LooseStick, Species = -1, Prefabs = R("LooseStick") },
                new FeatureVisualCatalog.Entry { Kind = FeatureKind.LooseStone, Species = -1, Prefabs = R("LooseStone") },
                new FeatureVisualCatalog.Entry { Kind = FeatureKind.Grass, Species = -1, Prefabs = R("Grass"), InstancedDecor = true },
                new FeatureVisualCatalog.Entry { Kind = FeatureKind.Flower, Species = -1, Prefabs = R("Flower"), InstancedDecor = true },
            };
            string[] ores = { "Copper", "Tin", "Iron", "Coal", "Clay", "Quartz" };
            for (int i = 0; i < ores.Length; i++) visuals.Entries.Add(new FeatureVisualCatalog.Entry { Kind = FeatureKind.OreDeposit, Species = i, Prefabs = R("Ore_" + ores[i]) });
            visuals.Entries.Add(new FeatureVisualCatalog.Entry { Kind = FeatureKind.WildAnimal, Species = (int)AnimalSpecies.Sheep, Prefabs = R("Animal_Sheep") });
            visuals.Entries.Add(new FeatureVisualCatalog.Entry { Kind = FeatureKind.WildAnimal, Species = (int)AnimalSpecies.Cow, Prefabs = R("Animal_Cow") });
            visuals.Entries.Add(new FeatureVisualCatalog.Entry { Kind = FeatureKind.WildAnimal, Species = (int)AnimalSpecies.Pig, Prefabs = R("Animal_Pig") });
            EditorUtility.SetDirty(visuals);
        }

        public static void BuildAudioLibrary()
        {
            const string IS = "Assets/ThirdParty/Kenney_ImpactSounds/Audio/";
            const string US = "Assets/ThirdParty/Kenney_InterfaceSounds/Audio/";
            const string MJ = "Assets/ThirdParty/Kenney_MusicJingles/Audio/";
            AudioClip[] Clips(string dir, string prefix, int from, int to, int digits)
            {
                var l = new List<AudioClip>();
                for (int i = from; i <= to; i++)
                {
                    var c = AssetDatabase.LoadAssetAtPath<AudioClip>($"{dir}{prefix}{i.ToString().PadLeft(digits, '0')}.ogg");
                    if (c != null) l.Add(c);
                }
                return l.ToArray();
            }
            AudioClip[] Find(string folder, string contains)
            {
                if (!AssetDatabase.IsValidFolder(folder.TrimEnd('/'))) return new AudioClip[0];
                return AssetDatabase.FindAssets("t:AudioClip", new[] { folder.TrimEnd('/') }).Select(AssetDatabase.GUIDToAssetPath)
                    .Where(p => p.ToLowerInvariant().Contains(contains)).Take(4).Select(AssetDatabase.LoadAssetAtPath<AudioClip>).ToArray();
            }
            SfxLibrary.Entry E(SfxId id, AudioClip[] clips, float vol, float pMin = 0.93f, float pMax = 1.07f, int prio = 128)
                => new SfxLibrary.Entry { Id = id, Clips = clips, Volume = vol, PitchRange = new Vector2(pMin, pMax), Priority = prio };

            var lib = Asset<SfxLibrary>($"{DataDir}/SfxLibrary.asset");
            lib.Entries = new[]
            {
                E(SfxId.ChopWood, Clips(IS, "impactWood_medium_", 0, 4, 3), 0.85f, 0.9f, 1.05f, 160),
                E(SfxId.HitRock, Clips(IS, "impactMining_", 0, 4, 3), 0.8f, 0.92f, 1.08f, 160),
                E(SfxId.HitSoft, Clips(IS, "impactSoft_medium_", 0, 4, 3), 0.55f),
                E(SfxId.TreeFall, Clips(IS, "impactWood_heavy_", 0, 4, 3), 1f, 0.55f, 0.7f, 200),
                E(SfxId.Footstep, Clips(IS, "footstep_grass_", 0, 4, 3), 0.32f, 0.9f, 1.1f, 40),
                E(SfxId.Jump, Clips(IS, "impactSoft_medium_", 0, 4, 3), 0.25f, 1.1f, 1.2f, 40),
                E(SfxId.ToolBreak, Clips(IS, "impactPlank_medium_", 0, 4, 3), 0.9f, 0.8f, 0.9f, 220),
                E(SfxId.Place, Clips(IS, "impactPlank_medium_", 0, 4, 3), 0.7f, 0.95f, 1.1f, 150),
                E(SfxId.Remove, Clips(IS, "impactPunch_medium_", 0, 4, 3), 0.6f),
                E(SfxId.FishBite, Clips(IS, "impactGeneric_light_", 0, 4, 3), 0.9f, 1.1f, 1.3f, 200),
                E(SfxId.Pickup, Clips(US, "drop_", 1, 4, 3), 0.45f, 1.0f, 1.15f, 120),
                E(SfxId.Craft, Clips(US, "confirmation_", 1, 4, 3), 0.55f),
                E(SfxId.UiClick, Clips(US, "click_", 1, 5, 3), 0.45f),
                E(SfxId.UiHover, Clips(US, "tick_", 1, 4, 3), 0.18f, 1f, 1.1f),
                E(SfxId.UiOpen, Clips(US, "open_", 1, 4, 3), 0.4f),
                E(SfxId.UiClose, Clips(US, "close_", 1, 4, 3), 0.4f),
                E(SfxId.Denied, Clips(US, "error_", 1, 4, 3), 0.35f),
                E(SfxId.Eat, Clips(IS, "impactSoft_heavy_", 0, 4, 3), 0.4f, 1.2f, 1.4f),
                E(SfxId.Drink, Clips(US, "drop_", 1, 4, 3), 0.4f, 0.7f, 0.8f),
                E(SfxId.TechUnlocked, Find(MJ, "jingles_pizzi"), 0.7f, 1f, 1f, 255),
            };
            EditorUtility.SetDirty(lib);
            var gameDb = AssetDatabase.LoadAssetAtPath<GameDatabase>($"{DataDir}/GameDatabase.asset");
            if (gameDb != null) { gameDb.Sfx = lib; EditorUtility.SetDirty(gameDb); }
        }
    }
}
