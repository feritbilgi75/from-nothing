using System.Collections.Generic;
using FromNothing.Items;

namespace FromNothing.Tests
{
    /// <summary>Asset-free item catalogue for inventory tests.</summary>
    internal sealed class TestCatalog : IItemCatalog
    {
        private readonly Dictionary<int, (int stack, int durability)> _items = new Dictionary<int, (int, int)>();
        public TestCatalog Add(int id, int stack, int durability = 0) { _items[id] = (stack, durability); return this; }
        public int GetMaxStack(int itemId) => _items.TryGetValue(itemId, out var v) ? v.stack : 0;
        public int GetMaxDurability(int itemId) => _items.TryGetValue(itemId, out var v) ? v.durability : 0;
        public bool IsValid(int itemId) => _items.ContainsKey(itemId);

        public static TestCatalog Standard() => new TestCatalog().Add(1, 50).Add(2, 50).Add(3, 20).Add(4, 1, 60).Add(5, 10);
    }
}
