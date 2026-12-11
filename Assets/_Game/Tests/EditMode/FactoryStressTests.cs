using System.Diagnostics;
using System.IO;
using System.Linq;
using FromNothing.Items;
using FromNothing.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace FromNothing.Tests
{
    /// <summary>
    /// Simulation stress tests with the real game definitions: N production cells, each
    /// water wheel → sawmill → conveyor → chest (4 entities). Measures the host tick cost; budget at 10 Hz is 100 ms,
    /// we require far less so rendering, networking and gameplay keep the frame.
    /// </summary>
    public class FactoryStressTests
    {
        private static double RunScenario(int cells, out int entities, out double planks)
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Game/Data/ItemDatabase.asset");
            if (db == null) Assert.Ignore("Game data not built.");
            var f = new Factory(db, new FakeEnv());
            var wheel = db.GetBuildable("windmill");      // generator without water requirement in the fake env
            var saw = db.GetBuildable("sawmill");
            var belt = db.GetBuildable("conveyor_wood");
            var chest = db.GetBuildable("crate");
            int log = db.GetId("log");
            int perRow = 25;
            for (int i = 0; i < cells; i++)
            {
                int x = 10 + (i % perRow) * 6, z = 10 + (i / perRow) * 8;
                Assert.AreEqual(PlaceResult.Ok, f.TryPlace(wheel, new Vector3Int(x, 0, z), 0, out _));
                Assert.AreEqual(PlaceResult.Ok, f.TryPlace(saw, new Vector3Int(x + 2, 0, z), 0, out var s));
                Assert.AreEqual(PlaceResult.Ok, f.TryPlace(belt, new Vector3Int(x + 2, 0, z + 3), 0, out _));
                Assert.AreEqual(PlaceResult.Ok, f.TryPlace(chest, new Vector3Int(x + 2, 0, z + 4), 0, out _));
                s.Input.TryAdd(log, 20);
            }
            entities = f.Entities.Count;
            f.Tick(0.1f); // first tick builds the networks
            var sw = Stopwatch.StartNew();
            const int ticks = 100;
            for (int t = 0; t < ticks; t++) f.Tick(0.1f);
            sw.Stop();
            f.Stats.MachineProduced.TryGetValue(db.GetId("plank"), out planks);
            return sw.Elapsed.TotalMilliseconds / ticks;
        }

        [TestCase(100)]
        [TestCase(500)]
        [TestCase(1000)]
        public void TickCost_StaysWithinBudget(int cells)
        {
            double ms = RunScenario(cells, out int entities, out double planks);
            string line = $"{cells} cells / {entities} entities: {ms:F3} ms per tick (10 Hz budget 100 ms), planks produced in 10 s: {planks}";
            Debug.Log("[Stress] " + line);
            File.AppendAllText("Logs/FromNothing_Stress.txt", System.DateTime.Now.ToString("s") + " " + line + "\n");
            Assert.Greater(planks, 0, "machines must actually work under load");
            Assert.Less(ms, 25.0, "simulation tick too slow");
        }
    }
}
