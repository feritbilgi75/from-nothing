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

        private static ItemDefinition DefineItem(string id, string name, string desc, ItemCategory cat, int stack, float weight,
            ToolProperties tool = default, float nutrition = 0, float hydration = 0, params string[] tags)
        {
            var d = Asset<ItemDefinition>($"{DataDir}/Items/Item_{id}.asset");
            d.Id = id; d.DisplayName = name; d.Description = desc; d.Category = cat; d.MaxStack = stack; d.Weight = weight;
            d.Tool = tool; d.Nutrition = nutrition; d.Hydration = hydration; d.Tags = tags;
            if (ItemPrefabs.TryGetValue(id, out var model)) d.WorldModel = model;
            var icon = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconDir}/Icon_{id}.png");
            if (icon != null) d.Icon = icon;
            EditorUtility.SetDirty(d);
            return d;
        }

        private static RecipeDefinition DefineRecipe(string id, string name, CraftingStation station, float seconds, ItemAmount[] inputs, ItemAmount[] outputs)
        {
            var r = Asset<RecipeDefinition>($"{DataDir}/Recipes/Recipe_{id}.asset");
            r.Id = id; r.DisplayName = name; r.Station = station; r.CraftSeconds = seconds; r.Inputs = inputs; r.Outputs = outputs;
            EditorUtility.SetDirty(r);
            return r;
        }

        private static ResourceNodeDefinition DefineNode(string id, string name, FeatureKind kind, NodeInteraction interaction, string verb,
            float hp, string tool, float handDamage, ItemAmount[] perHit, ItemAmount[] depletion, float respawn, bool keepVisible)
        {
            var n = Asset<ResourceNodeDefinition>($"{DataDir}/Resources/Node_{id}.asset");
            n.Id = id; n.DisplayName = name; n.Kind = kind; n.Interaction = interaction; n.Verb = verb; n.MaxHealth = hp;
            n.RequiredToolTag = tool; n.HandDamage = handDamage; n.PerHitYield = perHit ?? new ItemAmount[0]; n.DepletionYield = depletion ?? new ItemAmount[0];
            n.RespawnSeconds = respawn; n.KeepVisibleWhenDepleted = keepVisible; n.ToolWearPerHit = 1;
            EditorUtility.SetDirty(n);
            return n;
        }

        private static ItemAmount A(ItemDefinition d, int n) => new ItemAmount(d, n);

        public static void BuildData()
        {
            if (ItemPrefabs.Count == 0)
                foreach (var p in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabItems }).Select(AssetDatabase.GUIDToAssetPath))
                    ItemPrefabs[System.IO.Path.GetFileNameWithoutExtension(p).Replace("Item_", "")] = AssetDatabase.LoadAssetAtPath<GameObject>(p);

            // ---------------- items (Stone Age slice)
            var stick = DefineItem("stick", "Stick", "A straight, dry branch. The start of almost every tool.", ItemCategory.Resource, 50, 0.3f, tags: "wood");
            var stone = DefineItem("stone", "Stone", "A hand-sized stone. Heavy, hard, and useful.", ItemCategory.Resource, 40, 1f, tags: "stone");
            var log = DefineItem("log", "Log", "A section of tree trunk. Raw material for building and fuel.", ItemCategory.Resource, 20, 4f, tags: new[] { "wood", "fuel" });
            var fiber = DefineItem("plant_fiber", "Plant Fibre", "Tough stems that can be twisted into cordage.", ItemCategory.Resource, 60, 0.1f, tags: "fiber");
            var berries = DefineItem("berries", "Wild Berries", "Sweet and a little tart. Edible (eating arrives with the survival milestone).", ItemCategory.Food, 30, 0.1f, nutrition: 8f, hydration: 2f, tags: "food");
            var cordage = DefineItem("cordage", "Cordage", "Plant fibre twisted into a strong cord. Binds heads to handles.", ItemCategory.Material, 30, 0.1f, tags: "binding");
            var axe = DefineItem("stone_axe", "Stone Axe", "A sharpened stone lashed to a handle. Fells trees.", ItemCategory.Tool, 1, 2f,
                new ToolProperties { Tags = new[] { "axe" }, Power = 34f, MaxDurability = 60 }, tags: "tool");
            var pick = DefineItem("stone_pickaxe", "Stone Pickaxe", "A pointed stone head on a sturdy handle. Breaks rock.", ItemCategory.Tool, 1, 2.5f,
                new ToolProperties { Tags = new[] { "pickaxe" }, Power = 30f, MaxDurability = 80 }, tags: "tool");

            // ---------------- recipes
            var rCord = DefineRecipe("cordage", "Cordage", CraftingStation.Hand, 1f, new[] { A(fiber, 3) }, new[] { A(cordage, 1) });
            var rAxe = DefineRecipe("stone_axe", "Stone Axe", CraftingStation.Hand, 2f, new[] { A(stick, 2), A(stone, 2), A(cordage, 1) }, new[] { A(axe, 1) });
            var rPick = DefineRecipe("stone_pickaxe", "Stone Pickaxe", CraftingStation.Hand, 2f, new[] { A(stick, 2), A(stone, 3), A(cordage, 1) }, new[] { A(pick, 1) });

            var itemDb = Asset<ItemDatabase>($"{DataDir}/ItemDatabase.asset");
            itemDb.SetContent(new List<ItemDefinition> { stick, stone, log, fiber, berries, cordage, axe, pick }, new List<RecipeDefinition> { rCord, rAxe, rPick });
            EditorUtility.SetDirty(itemDb);

            // ---------------- resource nodes (gathering rules)
            var nodes = new List<ResourceNodeDefinition>
            {
                DefineNode("tree", "Tree", FeatureKind.Tree, NodeInteraction.Hit, "Chop", 100f, "axe", 0f, null, new[] { A(log, 3), A(stick, 2) }, 2400f, true),
                DefineNode("rock", "Boulder", FeatureKind.Rock, NodeInteraction.Hit, "Mine", 120f, "pickaxe", 0f, new[] { A(stone, 1) }, new[] { A(stone, 3) }, 3600f, false),
                DefineNode("berry_bush", "Berry Bush", FeatureKind.BerryBush, NodeInteraction.Pickup, "Pick", 1f, "", 0f, null, new[] { A(berries, 3) }, 600f, true),
                DefineNode("fiber_plant", "Fibrous Plant", FeatureKind.FiberPlant, NodeInteraction.Pickup, "Gather", 1f, "", 0f, null, new[] { A(fiber, 2) }, 900f, false),
                DefineNode("loose_stick", "Stick", FeatureKind.LooseStick, NodeInteraction.Pickup, "Pick up", 1f, "", 0f, null, new[] { A(stick, 1) }, 1200f, false),
                DefineNode("loose_stone", "Stone", FeatureKind.LooseStone, NodeInteraction.Pickup, "Pick up", 1f, "", 0f, null, new[] { A(stone, 1) }, 1200f, false),
            };
            var catalog = Asset<ResourceCatalog>($"{DataDir}/ResourceCatalog.asset");
            catalog.SetContent(nodes);
            EditorUtility.SetDirty(catalog);

            // ---------------- visuals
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
            EditorUtility.SetDirty(visuals);

            var gameDb = Asset<GameDatabase>($"{DataDir}/GameDatabase.asset");
            gameDb.Items = itemDb;
            gameDb.Resources = catalog;
            gameDb.Visuals = visuals;
            gameDb.TerrainMaterial = M("M_Terrain");
            gameDb.WaterMaterial = M("M_Water");
            gameDb.Sfx = AssetDatabase.LoadAssetAtPath<SfxLibrary>($"{DataDir}/SfxLibrary.asset");
            EditorUtility.SetDirty(gameDb);
            AssetDatabase.SaveAssets();
        }

        public static void BuildAudioLibrary()
        {
            const string IS = "Assets/ThirdParty/Kenney_ImpactSounds/Audio/";
            const string US = "Assets/ThirdParty/Kenney_InterfaceSounds/Audio/";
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
                E(SfxId.Pickup, Clips(US, "drop_", 1, 4, 3), 0.45f, 1.0f, 1.15f, 120),
                E(SfxId.Craft, Clips(US, "confirmation_", 1, 4, 3), 0.55f),
                E(SfxId.UiClick, Clips(US, "click_", 1, 5, 3), 0.45f),
                E(SfxId.UiHover, Clips(US, "tick_", 1, 4, 3), 0.18f, 1f, 1.1f),
                E(SfxId.UiOpen, Clips(US, "open_", 1, 4, 3), 0.4f),
                E(SfxId.UiClose, Clips(US, "close_", 1, 4, 3), 0.4f),
                E(SfxId.Denied, Clips(US, "error_", 1, 4, 3), 0.35f),
            };
            EditorUtility.SetDirty(lib);
            var gameDb = AssetDatabase.LoadAssetAtPath<GameDatabase>($"{DataDir}/GameDatabase.asset");
            if (gameDb != null) { gameDb.Sfx = lib; EditorUtility.SetDirty(gameDb); }
        }
    }
}
