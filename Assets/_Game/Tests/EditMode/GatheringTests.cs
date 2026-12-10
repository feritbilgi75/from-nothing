using System.Collections.Generic;
using FromNothing.Core;
using FromNothing.Gameplay;
using FromNothing.Items;
using FromNothing.World;
using NUnit.Framework;
using UnityEngine;

namespace FromNothing.Tests
{
    public class GatheringTests
    {
        private sealed class FakeLookup : IFeatureLookup
        {
            public readonly Dictionary<ulong, FeatureInstance> Map = new Dictionary<ulong, FeatureInstance>();
            public bool TryGetFeature(ulong id, ChunkCoord chunk, out FeatureInstance f) => Map.TryGetValue(id, out f);
        }

        private ItemDatabase _db;
        private ResourceCatalog _catalog;
        private ItemDefinition _log, _stone, _axe, _stick;
        private FakeLookup _lookup;
        private WorldStateStore _store;
        private GatheringService _svc;

        [SetUp]
        public void SetUp()
        {
            _log = Item("log", 20); _stone = Item("stone", 50); _stick = Item("stick", 50);
            _axe = Item("stone_axe", 1); _axe.Tool = new ToolProperties { Tags = new[] { "axe" }, Power = 34, MaxDurability = 3 };
            _db = ScriptableObject.CreateInstance<ItemDatabase>();
            _db.SetContent(new List<ItemDefinition> { _log, _stone, _axe, _stick }, new List<RecipeDefinition>());

            var tree = ScriptableObject.CreateInstance<ResourceNodeDefinition>();
            tree.Kind = FeatureKind.Tree; tree.MaxHealth = 100; tree.RequiredToolTag = "axe"; tree.HandDamage = 0;
            tree.DepletionYield = new[] { new ItemAmount(_log, 3) };
            var stone = ScriptableObject.CreateInstance<ResourceNodeDefinition>();
            stone.Kind = FeatureKind.LooseStone; stone.Interaction = NodeInteraction.Pickup; stone.MaxHealth = 1;
            stone.DepletionYield = new[] { new ItemAmount(_stone, 1) };
            stone.RespawnSeconds = 60f;
            _catalog = ScriptableObject.CreateInstance<ResourceCatalog>();
            _catalog.SetContent(new List<ResourceNodeDefinition> { tree, stone });

            _lookup = new FakeLookup();
            _lookup.Map[1] = new FeatureInstance { Id = 1, Kind = FeatureKind.Tree, Position = new Vector3(10, 0, 10), Scale = 1 };
            _lookup.Map[2] = new FeatureInstance { Id = 2, Kind = FeatureKind.LooseStone, Position = new Vector3(12, 0, 10), Scale = 1 };
            _store = new WorldStateStore();
            _svc = new GatheringService(_store, _lookup, _catalog, _db);
        }

        private static ItemDefinition Item(string id, int stack)
        {
            var d = ScriptableObject.CreateInstance<ItemDefinition>();
            d.Id = id; d.MaxStack = stack;
            return d;
        }

        private InventoryContainer NewInventory() => new InventoryContainer(4, _db);

        [Test]
        public void TwoPlayers_CannotClaimSameExhaustedNode()
        {
            var a = NewInventory(); var b = NewInventory();
            var pos = new Vector3(11, 0, 10);
            Assert.AreEqual(GatherStatus.Depleted, _svc.TryGather(2, default, pos, a, -1, 0).Status);
            Assert.AreEqual(GatherStatus.AlreadyDepleted, _svc.TryGather(2, default, pos, b, -1, 0.01).Status);
            Assert.AreEqual(1, a.CountOf(_db.GetId(_stone)) + b.CountOf(_db.GetId(_stone)));
        }

        [Test]
        public void Tree_RequiresAxe_AndYieldsOnlyOnDepletion()
        {
            var inv = NewInventory();
            var pos = new Vector3(9, 0, 10);
            Assert.AreEqual(GatherStatus.ToolRequired, _svc.TryGather(1, default, pos, inv, 0, 0).Status);
            inv.TryAdd(_db.GetId(_axe), 1);
            Assert.AreEqual(GatherStatus.Damaged, _svc.TryGather(1, default, pos, inv, 0, 0).Status);
            Assert.AreEqual(GatherStatus.Damaged, _svc.TryGather(1, default, pos, inv, 0, 0).Status);
            var final = _svc.TryGather(1, default, pos, inv, 0, 0);
            Assert.AreEqual(GatherStatus.Depleted, final.Status);
            Assert.IsTrue(final.ToolBroke, "3 durability axe should break on 3rd hit");
            Assert.AreEqual(3, inv.CountOf(_db.GetId(_log)));
        }

        [Test]
        public void OutOfReach_IsRejected()
        {
            var inv = NewInventory();
            var r = _svc.TryGather(2, default, new Vector3(100, 0, 100), inv, -1, 0);
            Assert.AreEqual(GatherStatus.OutOfReach, r.Status);
            Assert.IsFalse(_store.TryGet(2, out _));
        }

        [Test]
        public void FullInventory_LeavesNodeUntouched()
        {
            var inv = new InventoryContainer(1, _db);
            inv.TryAdd(_db.GetId(_log), 20);
            var r = _svc.TryGather(2, default, new Vector3(11, 0, 10), inv, -1, 0);
            Assert.AreEqual(GatherStatus.InventoryFull, r.Status);
            Assert.IsFalse(_store.TryGet(2, out _));
        }

        [Test]
        public void DepletedNode_RegrowsOnlyAfterRespawnTime()
        {
            var inv = NewInventory();
            var pos = new Vector3(11, 0, 10);
            Assert.AreEqual(GatherStatus.Depleted, _svc.TryGather(2, default, pos, inv, -1, 0).Status);
            Assert.IsEmpty(_svc.ProcessRegrowth(30));
            Assert.AreEqual(GatherStatus.AlreadyDepleted, _svc.TryGather(2, default, pos, inv, -1, 31).Status);
            CollectionAssert.AreEqual(new ulong[] { 2 }, _svc.ProcessRegrowth(61));
            Assert.AreEqual(GatherStatus.Depleted, _svc.TryGather(2, default, pos, inv, -1, 62).Status);
            Assert.AreEqual(2, inv.CountOf(_db.GetId(_stone)));
            // Trees have no respawn configured and stay depleted.
        }

        [Test]
        public void UnknownNode_IsRejected()
        {
            Assert.AreEqual(GatherStatus.UnknownNode, _svc.TryGather(999, default, Vector3.zero, NewInventory(), -1, 0).Status);
        }
    }
}
