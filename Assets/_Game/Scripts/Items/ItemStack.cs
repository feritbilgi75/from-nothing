using System;

namespace FromNothing.Items
{
    /// <summary>
    /// Mutable runtime stack. ItemId 0 means empty. Item ids are 1-based indices into the <see cref="ItemDatabase"/>
    /// for this build; persistence uses the stable string id instead.
    /// </summary>
    [Serializable]
    public struct ItemStack : IEquatable<ItemStack>
    {
        public int ItemId;
        public int Count;
        /// <summary>Remaining uses for tools; 0 for non-durable items.</summary>
        public int Durability;

        public static readonly ItemStack Empty = default;
        public bool IsEmpty => ItemId == 0 || Count <= 0;

        public ItemStack(int itemId, int count, int durability = 0)
        {
            ItemId = itemId; Count = count; Durability = durability;
        }

        public bool Equals(ItemStack o) => ItemId == o.ItemId && Count == o.Count && Durability == o.Durability;
        public override bool Equals(object obj) => obj is ItemStack s && Equals(s);
        public override int GetHashCode() => unchecked((ItemId * 397) ^ (Count * 31) ^ Durability);
        public override string ToString() => IsEmpty ? "[empty]" : $"[{ItemId} x{Count} d{Durability}]";
    }

    /// <summary>Minimal catalogue interface so inventory logic is testable without assets.</summary>
    public interface IItemCatalog
    {
        int GetMaxStack(int itemId);
        int GetMaxDurability(int itemId);
        bool IsValid(int itemId);
    }
}
