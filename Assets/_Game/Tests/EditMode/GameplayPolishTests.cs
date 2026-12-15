using System.Collections.Generic;
using System.Linq;
using FromNothing.Game;
using FromNothing.Items;
using FromNothing.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FromNothing.Tests
{
    /// <summary>Gameplay polish: data-driven first-person viewmodel, gatherable fibrous plant identity.</summary>
    public class GameplayPolishTests
    {
        private ItemDatabase _db;
        private ViewModelCatalog _vm;

        [SetUp]
        public void Load()
        {
            _db = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Game/Data/ItemDatabase.asset");
            _vm = AssetDatabase.LoadAssetAtPath<ViewModelCatalog>("Assets/_Game/Resources/FN/ViewModelCatalog.asset");
            Assert.NotNull(_db); Assert.NotNull(_vm, "ViewModelCatalog not built");
        }

        private ItemDefinition Item(string id) => _db.Get(_db.GetId(id));

        [Test]
        public void EveryToolAndFood_HasItsOwnViewModelProfile()
        {
            foreach (var id in new[] { "stone_axe", "stone_pickaxe", "iron_axe", "iron_pickaxe", "fishing_rod", "stick", "log", "stone", "plant_fiber", "berries", "cooked_fish" })
            {
                Assert.NotNull(Item(id), id);
                var p = _vm.For(id);
                Assert.AreEqual(id, p.ItemId, $"{id} falls back to the generic profile");
            }
            Assert.AreEqual(ViewModelCatalog.Use.Chop, _vm.For("stone_axe").Use);
            Assert.AreEqual(ViewModelCatalog.Use.Mine, _vm.For("stone_pickaxe").Use);
            Assert.AreEqual(ViewModelCatalog.Use.Eat, _vm.For("berries").Use);
            Assert.AreSame(_vm.Fallback, _vm.For("no_such_item"));
        }

        [Test]
        public void StoneAxe_HeldAtRealSize_HeadUp_EdgeAwayFromPlayer()
        {
            var anchor = new GameObject("Anchor").transform;
            try
            {
                var def = Item("stone_axe");
                var go = (GameObject)Object.Instantiate(def.WorldModel, anchor);
                var p = _vm.For("stone_axe");
                ViewModel.Place(go.transform, p);
                Assert.AreEqual(1f, go.transform.localScale.x, 1e-4f, "stone axe must be shown at its real size (no shrink)");
                var rs = go.GetComponentsInChildren<Renderer>();
                var all = rs[0].bounds; foreach (var r in rs) all.Encapsulate(r.bounds);
                Assert.Greater(all.size.magnitude, 0.55f, "axe is ~0.6 m long");
                var head = rs.First(r => Under(r.transform, "rock_09")).bounds.center;
                // the haft runs up the assembly's local Y axis through its origin
                var asm = go.transform.Find("Model/Assembly");
                Assert.NotNull(asm);
                var lash = asm.TransformPoint(new Vector3(0f, asm.InverseTransformPoint(head).y, 0f));
                Assert.Greater(head.y, 0.3f, "head is above the hand (grip near the butt)");
                // Cutting edge = from the lashing (haft) out through the stone head: must not point back at the camera.
                var edge = (head - lash); edge.y = 0f; edge.Normalize();
                Assert.Less(edge.x, 0f, "edge leads toward screen-left (the direction of the chop)");
                Assert.Greater(edge.z, -0.2f, "edge does not face the player");
                // grip point at the anchor
                Assert.Less(Mathf.Abs(all.center.x), 0.15f);
                Assert.Less(all.min.y, 0.02f);
            }
            finally { Object.DestroyImmediate(anchor.gameObject); }
        }

        [Test]
        public void ViewModelPlacement_DoesNotTouchGameplayData()
        {
            var axe = Item("stone_axe");
            float durability = axe.Tool.MaxDurability;
            var anchor = new GameObject("Anchor").transform;
            try { ViewModel.Place(Object.Instantiate(axe.WorldModel, anchor).transform, _vm.For("stone_axe")); }
            finally { Object.DestroyImmediate(anchor.gameObject); }
            Assert.AreEqual(durability, axe.Tool.MaxDurability);
            Assert.AreEqual(Vector3.one, axe.WorldModel.transform.localScale, "prefab asset unchanged");
        }

        private static bool Under(Transform t, string name)
        {
            for (; t != null; t = t.parent) if (t.name.Contains(name)) return true;
            return false;
        }

        private static HashSet<Mesh> Meshes(GameObject go) =>
            new HashSet<Mesh>(go.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).Where(m => m != null));

        [Test]
        public void FibrousPlant_IsNettle_AndNoDecorationSharesItsMeshes()
        {
            var gdb = AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/_Game/Data/GameDatabase.asset");
            var visuals = gdb != null && gdb.Visuals != null ? gdb.Visuals : AssetDatabase.LoadAssetAtPath<FeatureVisualCatalog>("Assets/_Game/Data/FeatureVisualCatalog.asset");
            var fibre = visuals.Find(FeatureKind.FiberPlant, -1);
            Assert.NotNull(fibre); Assert.Greater(fibre.Prefabs.Length, 0);
            var fibreMeshes = new HashSet<Mesh>();
            foreach (var p in fibre.Prefabs)
            {
                Assert.IsTrue(p.GetComponentsInChildren<MeshFilter>(true).Any(f => f.sharedMesh != null && f.sharedMesh.name.Contains("nettle")), p.name + " is not the nettle model");
                Assert.NotNull(p.GetComponent<Collider>(), p.name + " has no interaction collider");
                fibreMeshes.UnionWith(Meshes(p));
            }
            // Decorative sources: scan props, bushes, flowers, grass.
            var scans = Resources.Load<ScanPropCatalog>("FN/ScanPropCatalog");
            Assert.NotNull(scans);
            foreach (var e in scans.Entries)
            {
                Assert.IsFalse(e.Id.Contains("nettle"), "nettle is scattered as decoration: " + e.Id);
                if (e.Prefab != null) Assert.IsFalse(Meshes(e.Prefab).Overlaps(fibreMeshes), "decor shares the fibre plant mesh: " + e.Id);
            }
            foreach (var kind in new[] { FeatureKind.Bush, FeatureKind.Flower, FeatureKind.Grass })
            {
                var d = visuals.Find(kind, -1);
                if (d == null) continue;
                foreach (var p in d.Prefabs) Assert.IsFalse(Meshes(p).Overlaps(fibreMeshes), $"{kind} shares the fibre plant mesh");
            }
        }
    }
}
