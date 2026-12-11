using System.Collections.Generic;
using System.IO;
using System.Linq;
using FromNothing.Gameplay;
using FromNothing.Items;
using FromNothing.Persistence;
using FromNothing.Simulation;
using FromNothing.World;
using NUnit.Framework;
using UnityEngine;

namespace FromNothing.Tests
{
    public class PersistenceTests
    {
        private string _dir;
        private ItemDatabase _db;
        private ItemDefinition _log;
        private BuildableDefinition _belt, _chest, _battery;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "fn_tests_" + System.Guid.NewGuid().ToString("N"));
            _log = ScriptableObject.CreateInstance<ItemDefinition>(); _log.Id = "log"; _log.MaxStack = 20;
            _belt = ScriptableObject.CreateInstance<BuildableDefinition>(); _belt.Id = "belt"; _belt.Size = Vector3Int.one; _belt.Transport = TransportRole.Conveyor; _belt.TransportRate = 8; _belt.Category = BuildCategory.Logistics;
            _chest = ScriptableObject.CreateInstance<BuildableDefinition>(); _chest.Id = "chest"; _chest.Size = Vector3Int.one; _chest.StorageSlots = 4; _chest.Category = BuildCategory.Storage;
            _battery = ScriptableObject.CreateInstance<BuildableDefinition>(); _battery.Id = "battery"; _battery.Size = Vector3Int.one; _battery.Electrical = ElectricalRole.Battery; _battery.BatteryCapacity = 100; _battery.ElectricalPower = 10; _battery.Category = BuildCategory.Electrical;
            _db = ScriptableObject.CreateInstance<ItemDatabase>();
            _db.SetContent(new List<ItemDefinition> { _log }, new List<RecipeDefinition>());
            _db.SetBuildContent(new List<BuildableDefinition> { _belt, _chest, _battery }, new List<TechnologyDefinition>());
        }

        [TearDown]
        public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        private Factory MakeFactory() => new Factory(_db, new FakeEnv());

        private WorldSave BuildSave(out Factory f, out WorldStateStore nodes)
        {
            f = MakeFactory();
            f.TryPlace(_belt, new Vector3Int(1, 0, 1), 0, out var belt);
            f.TryPlace(_chest, new Vector3Int(1, 0, 2), 0, out var chest);
            f.TryPlace(_battery, new Vector3Int(5, 0, 5), 0, out var bat);
            belt.Belt.Add(new BeltItem { ItemId = 1, Position = 0.4f });
            chest.Input.TryAdd(1, 13);
            bat.BatteryCharge = 42f;
            nodes = new WorldStateStore();
            nodes.Set(123456789012345UL, new NodeState { Health = 20, Depleted = true, DepletedAt = 99, Kind = FeatureKind.Tree, ChunkX = 3, ChunkZ = 4 });
            var save = new WorldSave { WorldId = "w1", Name = "Test", Seed = "42", GeneratorVersion = 2 };
            WorldSerializer.CaptureFactory(f, save);
            WorldSerializer.CaptureNodes(nodes, save);
            return save;
        }

        [Test]
        public void RoundTrip_PreservesFactoryAndWorldState_WithoutCreatingItems()
        {
            var save = BuildSave(out var f, out _);
            var repo = new FileWorldRepository(_dir);
            Assert.IsTrue(repo.Save(save, new WorldMeta { WorldId = "w1", Name = "Test" }, out var err), err);
            Assert.IsTrue(repo.TryLoad("w1", out var loaded, out err, out bool fromBackup), err);
            Assert.IsFalse(fromBackup);

            var f2 = MakeFactory();
            var warnings = new List<string>();
            WorldSerializer.RestoreFactory(f2, loaded, warnings);
            var nodes2 = new WorldStateStore();
            WorldSerializer.RestoreNodes(nodes2, loaded);
            Assert.IsEmpty(warnings);
            Assert.AreEqual(f.Entities.Count, f2.Entities.Count);
            int Logs(Factory x) => x.Entities.Values.Sum(e => (e.Input?.CountOf(1) ?? 0) + e.Belt.Count);
            Assert.AreEqual(Logs(f), Logs(f2), "no items created or destroyed");
            Assert.AreEqual(42f, f2.Entities.Values.First(e => e.Def == _battery).BatteryCharge);
            Assert.IsTrue(nodes2.TryGet(123456789012345UL, out var n) && n.Depleted, "destroyed objects stay destroyed");
            Assert.AreEqual(f.NextId, f2.NextId);
            // Connections are restored before simulation resumes: the belt still feeds the chest.
            for (int i = 0; i < 20; i++) f2.Tick(0.1f);
            Assert.AreEqual(14, f2.Entities.Values.First(e => e.Def == _chest).Input.CountOf(1));
        }

        [Test]
        public void CorruptedSave_FallsBackToBackup()
        {
            var save = BuildSave(out _, out _);
            var repo = new FileWorldRepository(_dir);
            Assert.IsTrue(repo.Save(save, new WorldMeta { WorldId = "w1" }, out _));
            save.Name = "Second";
            Assert.IsTrue(repo.Save(save, new WorldMeta { WorldId = "w1" }, out _)); // first becomes .bak
            var path = Path.Combine(_dir, "w1", "world.fnsave");
            var text = File.ReadAllText(path);
            File.WriteAllText(path, text.Replace("Second", "Hacked")); // payload changed -> checksum mismatch
            Assert.IsTrue(repo.TryLoad("w1", out var loaded, out var err, out bool fromBackup), err);
            Assert.IsTrue(fromBackup);
            Assert.AreEqual("Test", loaded.Name);
        }

        [Test]
        public void UnsupportedSchema_FailsSafely()
        {
            var save = BuildSave(out _, out _);
            save.SchemaVersion = WorldSave.CurrentSchema + 5;
            var repo = new FileWorldRepository(_dir);
            Assert.IsTrue(repo.Save(save, new WorldMeta { WorldId = "w1" }, out _));
            Assert.IsFalse(repo.TryLoad("w1", out var loaded, out var err, out _));
            Assert.IsNull(loaded);
            StringAssert.Contains("newer", err);
        }

        [Test]
        public void WorldList_ShowsSavedWorlds()
        {
            var repo = new FileWorldRepository(_dir);
            var save = BuildSave(out _, out _);
            repo.Save(save, new WorldMeta { WorldId = "w1", Name = "Coast", SavedAtUtc = "2026-01-01" }, out _);
            save.WorldId = "w2";
            repo.Save(save, new WorldMeta { WorldId = "w2", Name = "Bay", SavedAtUtc = "2026-02-01" }, out _);
            var list = repo.ListWorlds();
            Assert.AreEqual(2, list.Count);
            Assert.AreEqual("Bay", list[0].Name, "most recent first");
            Assert.IsTrue(repo.Delete("w1"));
            Assert.AreEqual(1, repo.ListWorlds().Count);
        }
    }
}
