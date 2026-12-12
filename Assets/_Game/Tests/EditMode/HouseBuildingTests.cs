using System.Collections.Generic;
using FromNothing.Items;
using FromNothing.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FromNothing.Tests
{
    /// <summary>House pieces fit together: perpendicular walls share a corner cell, parallel walls never overlap.</summary>
    public class HouseBuildingTests
    {
        [Test]
        public void Walls_CloseCorners_OnFoundations()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Game/Data/ItemDatabase.asset");
            if (db == null) Assert.Ignore("Game data not built.");
            var f = new Factory(db, new FakeEnv { Height = 1f });   // foundations sit one cell into the ground
            var foundation = db.GetBuildable("foundation_wood");
            var wall = db.GetBuildable("wall_wood");
            var door = db.GetBuildable("doorway_wood");
            Assert.IsTrue(Factory.IsWallPiece(wall) && Factory.IsWallPiece(door));
            Assert.IsFalse(Factory.IsWallPiece(foundation));

            // 4×4 m room: four foundations, eight wall pieces around the edge (north row z=3, south row z=0, ...).
            for (int x = 0; x <= 2; x += 2)
            for (int z = 0; z <= 2; z += 2)
                Assert.AreEqual(PlaceResult.Ok, f.TryPlace(foundation, new Vector3Int(x, 0, z), 0, out _));
            Assert.AreEqual(PlaceResult.Ok, f.TryPlace(wall, new Vector3Int(0, 1, 3), 0, out var north1));
            Assert.AreEqual(PlaceResult.Ok, f.TryPlace(wall, new Vector3Int(2, 1, 3), 0, out _));
            Assert.AreEqual(PlaceResult.Ok, f.TryPlace(door, new Vector3Int(0, 1, 0), 2, out _));
            Assert.AreEqual(PlaceResult.Ok, f.TryPlace(wall, new Vector3Int(2, 1, 0), 2, out _));
            Assert.AreEqual(PlaceResult.Ok, f.TryPlace(wall, new Vector3Int(3, 1, 0), 1, out _), "east wall shares the south-east corner");
            Assert.AreEqual(PlaceResult.Ok, f.TryPlace(wall, new Vector3Int(3, 1, 2), 1, out _), "east wall shares the north-east corner");
            Assert.AreEqual(PlaceResult.Ok, f.TryPlace(wall, new Vector3Int(0, 1, 0), 3, out _));
            Assert.AreEqual(PlaceResult.Ok, f.TryPlace(wall, new Vector3Int(0, 1, 2), 3, out var west2));

            // A parallel wall can never overlap another one, and a third piece cannot squeeze into a shared corner.
            Assert.AreEqual(PlaceResult.Occupied, f.TryPlace(wall, new Vector3Int(1, 1, 3), 0, out _));
            Assert.AreEqual(PlaceResult.Occupied, f.TryPlace(wall, new Vector3Int(3, 1, 3), 1, out _));

            // Removing one corner wall leaves the other still occupying the corner.
            var returned = new List<ItemStack>();
            Assert.AreEqual(RemoveResult.Ok, f.TryRemove(north1.Id, returned));
            Assert.AreSame(west2, f.At(new Vector3Int(0, 1, 3)), "north-west corner now belongs to the west wall");
            Assert.AreSame(west2, f.At(new Vector3Int(0, 3, 3)));
            Assert.AreEqual(PlaceResult.Ok, f.TryPlace(wall, new Vector3Int(0, 1, 3), 0, out _), "the removed wall can be placed again");
        }

        [Test]
        public void Foundation_TakesNeighbourHeight_OnSlope()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Game/Data/ItemDatabase.asset");
            if (db == null) Assert.Ignore("Game data not built.");
            var env = new FakeEnv();
            var f = new Factory(db, env);
            var foundation = db.GetBuildable("foundation_wood");
            Assert.AreEqual(PlaceResult.Ok, f.TryPlace(foundation, new Vector3Int(0, -1, 0), 0, out _), "floor level with the ground");
            Assert.AreEqual(PlaceResult.NoSupport, f.TryPlace(foundation, new Vector3Int(4, 0, 0), 0, out _), "a 1 m ledge is not allowed on flat ground");
            env.Height = -1.2f;   // the ground falls away: next tiles are one metre lower
            Assert.AreEqual(PlaceResult.Ok, f.TryPlace(foundation, new Vector3Int(2, -1, 0), 0, out _), "level with its neighbour, on stilts");
            Assert.AreEqual(PlaceResult.NoSupport, f.TryPlace(foundation, new Vector3Int(6, -1, 0), 0, out _), "no neighbour: must sit on the ground");
        }
    }
}
