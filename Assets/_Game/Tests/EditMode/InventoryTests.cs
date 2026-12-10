using System;
using FromNothing.Items;
using NUnit.Framework;

namespace FromNothing.Tests
{
    public class InventoryTests
    {
        private static InventoryContainer Inv(int slots = 6) => new InventoryContainer(slots, TestCatalog.Standard());

        [Test]
        public void Add_MergesAndRespectsMaxStack()
        {
            var inv = Inv(3);
            Assert.IsTrue(inv.TryAdd(1, 70));
            Assert.AreEqual(70, inv.CountOf(1));
            Assert.AreEqual(50, inv[0].Count);
            Assert.AreEqual(20, inv[1].Count);
            Assert.IsTrue(inv.ValidateState(out _));
        }

        [Test]
        public void Add_IsAllOrNothing()
        {
            var inv = Inv(2);
            Assert.IsTrue(inv.TryAdd(1, 90));
            int before = inv.Version;
            Assert.IsFalse(inv.TryAdd(1, 11));
            Assert.AreEqual(90, inv.CountOf(1));
            Assert.AreEqual(before, inv.Version);
        }

        [Test]
        public void InvalidTransactions_AreRejected()
        {
            var inv = Inv();
            Assert.IsFalse(inv.TryAdd(1, 0));
            Assert.IsFalse(inv.TryAdd(1, -5));
            Assert.IsFalse(inv.TryAdd(999, 1));
            Assert.IsFalse(inv.TryRemove(1, 1));
            inv.TryAdd(1, 3);
            Assert.IsFalse(inv.TryRemove(1, 4));
            Assert.AreEqual(3, inv.CountOf(1));
            Assert.IsFalse(inv.TryMove(0, null, 0, 1));
            Assert.IsFalse(inv.TryMove(0, null, 99, 1));
            Assert.IsFalse(inv.TryMove(-1, null, 2, 1));
        }

        [Test]
        public void MoveSplitMerge_ConserveItems()
        {
            var inv = Inv();
            inv.TryAdd(1, 40);
            inv.TryAdd(2, 10);
            Assert.IsTrue(inv.TrySplit(0));
            Assert.AreEqual(40, inv.CountOf(1));
            Assert.IsTrue(inv.TryMove(2, null, 0, 20)); // merge back (capped at 50)
            Assert.AreEqual(40, inv.CountOf(1));
            Assert.IsTrue(inv.TryMove(0, null, 1, inv[0].Count)); // swap whole stacks
            Assert.AreEqual(40, inv.CountOf(1));
            Assert.AreEqual(10, inv.CountOf(2));
            Assert.IsTrue(inv.ValidateState(out var err), err);
        }

        [Test]
        public void PartialMoveOntoDifferentItem_IsRejected()
        {
            var inv = Inv();
            inv.TryAdd(1, 10); inv.TryAdd(2, 10);
            Assert.IsFalse(inv.TryMove(0, null, 1, 5));
            Assert.AreEqual(10, inv.CountOf(1));
            Assert.AreEqual(10, inv.CountOf(2));
        }

        [Test]
        public void RandomOperations_NeverDuplicateOrLoseItems()
        {
            var rng = new Random(1234);
            var a = Inv(8); var b = Inv(5);
            a.TryAdd(1, 120); a.TryAdd(2, 77); a.TryAdd(3, 30);
            for (int step = 0; step < 5000; step++)
            {
                var src = rng.Next(2) == 0 ? a : b; var dst = rng.Next(2) == 0 ? a : b;
                switch (rng.Next(3))
                {
                    case 0: src.TryMove(rng.Next(src.SlotCount), dst, rng.Next(dst.SlotCount), rng.Next(-2, 60)); break;
                    case 1: src.TrySplit(rng.Next(src.SlotCount)); break;
                    case 2: src.TryMove(rng.Next(-1, src.SlotCount + 1), dst, rng.Next(-1, dst.SlotCount + 1), rng.Next(1, 10)); break;
                }
                Assert.AreEqual(120, a.CountOf(1) + b.CountOf(1));
                Assert.AreEqual(77, a.CountOf(2) + b.CountOf(2));
                Assert.AreEqual(30, a.CountOf(3) + b.CountOf(3));
                Assert.IsTrue(a.ValidateState(out var e1), e1);
                Assert.IsTrue(b.ValidateState(out var e2), e2);
            }
        }

        [Test]
        public void ToolWear_BreaksTool()
        {
            var inv = Inv();
            inv.TryAdd(4, 1);
            Assert.AreEqual(60, inv[0].Durability);
            for (int i = 0; i < 59; i++) { inv.TryWearTool(0, 1, out bool broke); Assert.IsFalse(broke); }
            inv.TryWearTool(0, 1, out bool finalBreak);
            Assert.IsTrue(finalBreak);
            Assert.IsTrue(inv[0].IsEmpty);
        }

        [Test]
        public void LoadSnapshot_RejectsCorruptData()
        {
            var inv = Inv(2);
            Assert.IsFalse(inv.LoadSnapshot(new[] { new ItemStack(1, 51), ItemStack.Empty }));
            Assert.IsFalse(inv.LoadSnapshot(new[] { new ItemStack(77, 1), ItemStack.Empty }));
            Assert.IsFalse(inv.LoadSnapshot(new[] { ItemStack.Empty }));
            Assert.IsTrue(inv.LoadSnapshot(new[] { new ItemStack(1, 5), ItemStack.Empty }));
            Assert.AreEqual(5, inv.CountOf(1));
        }
    }

    public class CraftingTests
    {
        // stick=1, stone=2, fiber=3, axe=4, cordage=5
        private static readonly ResolvedRecipe Axe = new ResolvedRecipe(new[] { (1, 2), (2, 2), (5, 1) }, new[] { (4, 1) });

        [Test]
        public void Craft_ConsumesInputsExactlyOnce_AndProducesOutputs()
        {
            var inv = new InventoryContainer(6, TestCatalog.Standard());
            inv.TryAdd(1, 5); inv.TryAdd(2, 3); inv.TryAdd(5, 1);
            Assert.AreEqual(CraftResult.Success, CraftingService.TryCraft(inv, Axe));
            Assert.AreEqual(3, inv.CountOf(1));
            Assert.AreEqual(1, inv.CountOf(2));
            Assert.AreEqual(0, inv.CountOf(5));
            Assert.AreEqual(1, inv.CountOf(4));
            Assert.AreEqual(60, inv[Array.FindIndex(inv.Snapshot(), s => s.ItemId == 4)].Durability);
            Assert.AreEqual(CraftResult.MissingInputs, CraftingService.TryCraft(inv, Axe));
            Assert.AreEqual(3, inv.CountOf(1));
        }

        [Test]
        public void Craft_WithFullOutput_ChangesNothing()
        {
            var inv = new InventoryContainer(3, TestCatalog.Standard());
            // Inputs occupy slots fully; outputs (tool, stack 1) need an extra slot that doesn't exist after removal.
            inv.TryAdd(1, 50); inv.TryAdd(2, 50); inv.TryAdd(5, 10);
            var before = inv.Snapshot();
            Assert.AreEqual(CraftResult.OutputFull, CraftingService.TryCraft(inv, Axe));
            CollectionAssert.AreEqual(before, inv.Snapshot());
        }

        [Test]
        public void Craft_FreesSlotThenFits()
        {
            var inv = new InventoryContainer(3, TestCatalog.Standard());
            inv.TryAdd(1, 2); inv.TryAdd(2, 2); inv.TryAdd(5, 1);
            Assert.AreEqual(CraftResult.Success, CraftingService.TryCraft(inv, Axe));
            Assert.AreEqual(1, inv.CountOf(4));
        }
    }
}
