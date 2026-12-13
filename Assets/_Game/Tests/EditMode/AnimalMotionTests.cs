using System.Collections.Generic;
using System.Linq;
using FromNothing.Core;
using FromNothing.World;
using NUnit.Framework;
using UnityEngine;

namespace FromNothing.Tests
{
    /// <summary>Wild animals roam deterministically: same answer everywhere, bounded, continuous, never in the sea.</summary>
    public class AnimalMotionTests
    {
        private static List<FeatureInstance> Animals(WorldGenerator g)
        {
            var list = new List<FeatureInstance>();
            for (int cz = 10; cz < 22 && list.Count < 20; cz++)
                for (int cx = 10; cx < 22 && list.Count < 20; cx++)
                    list.AddRange(g.GenerateFeatures(new ChunkCoord(cx, cz), FeatureKind.WildAnimal));
            return list;
        }

        [Test]
        public void WildAnimalsExist_AndRoamWithinRadius_OnLand_Deterministically()
        {
            var st = WorldGenSettings.Default(4242); st.GeneratorVersion = WorldGenSettings.LegacyGeneratorVersion; var g = new WorldGenerator(st);
            var animals = Animals(g);
            Assert.Greater(animals.Count, 5, "expected wildlife in the central chunks");
            int moved = 0;
            foreach (var a in animals)
            {
                var home = new Vector2(a.Position.x, a.Position.z);
                float maxFromHome = 0f;
                Vector3? prev = null;
                for (double t = 0; t < 600; t += 0.25)
                {
                    var p = AnimalMotion.Evaluate(a, t, g);
                    var again = AnimalMotion.Evaluate(a, t, g);
                    Assert.AreEqual(p.Position, again.Position, "same inputs must give the same pose");
                    float d = (new Vector2(p.Position.x, p.Position.z) - home).magnitude;
                    maxFromHome = Mathf.Max(maxFromHome, d);
                    Assert.LessOrEqual(d, AnimalMotion.Radius + 0.01f);
                    Assert.Greater(g.Sample(p.Position.x, p.Position.z).Height, -0.6f, "animal walked into deep water");
                    if (prev.HasValue)
                        Assert.Less((p.Position - prev.Value).magnitude, 2.5f, "pose must be continuous (no teleports)");
                    prev = p.Position;
                }
                if (maxFromHome > 1f) moved++;
            }
            Assert.Greater(moved, animals.Count / 2, "most animals should actually wander");
        }
    }
}
