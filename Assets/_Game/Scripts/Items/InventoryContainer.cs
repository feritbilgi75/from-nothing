using System;

namespace FromNothing.Items
{
    /// <summary>
    /// Slot-based container with all-or-nothing operations. Every mutating method either fully succeeds or leaves
    /// the container untouched, so items can never be duplicated or lost by a partially-applied operation.
    /// Authority: on a networked session only the host mutates player/world containers; clients hold read-only mirrors.
    /// </summary>
    public sealed class InventoryContainer
    {
        private readonly ItemStack[] _slots;
        private readonly IItemCatalog _catalog;

        public int SlotCount => _slots.Length;
        /// <summary>Increments on every successful mutation (used for change detection and replication).</summary>
        public int Version { get; private set; }
        public event Action<InventoryContainer> Changed;

        public InventoryContainer(int slotCount, IItemCatalog catalog)
        {
            if (slotCount <= 0) throw new ArgumentOutOfRangeException(nameof(slotCount));
            _slots = new ItemStack[slotCount];
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        }

        public ItemStack this[int slot] => _slots[slot];

        private void Commit() { Version++; Changed?.Invoke(this); }

        public int CountOf(int itemId)
        {
            int n = 0;
            foreach (var s in _slots) if (!s.IsEmpty && s.ItemId == itemId) n += s.Count;
            return n;
        }

        private bool CanMerge(in ItemStack slot, int itemId, int durability)
            => !slot.IsEmpty && slot.ItemId == itemId && slot.Durability == durability;

        private int DefaultDurability(int itemId, int durability) => durability >= 0 ? durability : _catalog.GetMaxDurability(itemId);

        /// <summary>How many of this item could be inserted right now.</summary>
        public int SpaceFor(int itemId, int durability = -1)
        {
            if (!_catalog.IsValid(itemId)) return 0;
            durability = DefaultDurability(itemId, durability);
            int max = _catalog.GetMaxStack(itemId);
            long space = 0;
            foreach (var s in _slots)
            {
                if (s.IsEmpty) space += max;
                else if (CanMerge(s, itemId, durability)) space += Math.Max(0, max - s.Count);
            }
            return (int)Math.Min(space, int.MaxValue);
        }

        /// <summary>Adds all of <paramref name="count"/> or nothing.</summary>
        public bool TryAdd(int itemId, int count, int durability = -1)
        {
            if (count <= 0 || !_catalog.IsValid(itemId)) return false;
            durability = DefaultDurability(itemId, durability);
            if (SpaceFor(itemId, durability) < count) return false;
            AddInternal(itemId, count, durability);
            Commit();
            return true;
        }

        private void AddInternal(int itemId, int count, int durability)
        {
            int max = _catalog.GetMaxStack(itemId);
            for (int i = 0; i < _slots.Length && count > 0; i++)
            {
                if (!CanMerge(_slots[i], itemId, durability)) continue;
                int add = Math.Min(max - _slots[i].Count, count);
                if (add <= 0) continue;
                _slots[i].Count += add;
                count -= add;
            }
            for (int i = 0; i < _slots.Length && count > 0; i++)
            {
                if (!_slots[i].IsEmpty) continue;
                int add = Math.Min(max, count);
                _slots[i] = new ItemStack(itemId, add, durability);
                count -= add;
            }
            if (count != 0) throw new InvalidOperationException("AddInternal called without sufficient space");
        }

        /// <summary>Removes exactly <paramref name="count"/> or nothing.</summary>
        public bool TryRemove(int itemId, int count)
        {
            if (count <= 0 || CountOf(itemId) < count) return false;
            RemoveInternal(itemId, count);
            Commit();
            return true;
        }

        private void RemoveInternal(int itemId, int count)
        {
            for (int i = _slots.Length - 1; i >= 0 && count > 0; i--)
            {
                if (_slots[i].IsEmpty || _slots[i].ItemId != itemId) continue;
                int take = Math.Min(_slots[i].Count, count);
                _slots[i].Count -= take;
                count -= take;
                if (_slots[i].Count == 0) _slots[i] = ItemStack.Empty;
            }
        }

        /// <summary>
        /// Moves up to <paramref name="amount"/> from a slot into a slot of <paramref name="target"/> (may be this).
        /// Merges compatible stacks, moves into empty slots, or swaps whole stacks. Never partially applies.
        /// </summary>
        public bool TryMove(int fromSlot, InventoryContainer target, int toSlot, int amount)
        {
            target ??= this;
            if (fromSlot < 0 || fromSlot >= _slots.Length || toSlot < 0 || toSlot >= target._slots.Length) return false;
            if (ReferenceEquals(target, this) && fromSlot == toSlot) return false;
            var src = _slots[fromSlot];
            if (src.IsEmpty || amount <= 0) return false;
            amount = Math.Min(amount, src.Count);
            var dst = target._slots[toSlot];
            int max = _catalog.GetMaxStack(src.ItemId);

            if (dst.IsEmpty)
            {
                target._slots[toSlot] = new ItemStack(src.ItemId, amount, src.Durability);
                _slots[fromSlot].Count -= amount;
                if (_slots[fromSlot].Count == 0) _slots[fromSlot] = ItemStack.Empty;
            }
            else if (dst.ItemId == src.ItemId && dst.Durability == src.Durability)
            {
                int add = Math.Min(amount, max - dst.Count);
                if (add <= 0) return false;
                target._slots[toSlot].Count += add;
                _slots[fromSlot].Count -= add;
                if (_slots[fromSlot].Count == 0) _slots[fromSlot] = ItemStack.Empty;
            }
            else
            {
                // Different items: only a whole-stack swap is allowed.
                if (amount != src.Count) return false;
                target._slots[toSlot] = src;
                _slots[fromSlot] = dst;
            }
            Commit();
            if (!ReferenceEquals(target, this)) target.Commit();
            return true;
        }

        /// <summary>Splits half of a stack into the first empty slot.</summary>
        public bool TrySplit(int slot)
        {
            if (slot < 0 || slot >= _slots.Length) return false;
            var s = _slots[slot];
            if (s.IsEmpty || s.Count < 2) return false;
            int empty = Array.FindIndex(_slots, x => x.IsEmpty);
            if (empty < 0) return false;
            int half = s.Count / 2;
            return TryMove(slot, this, empty, half);
        }

        /// <summary>Removes and returns a whole slot (or part of it).</summary>
        public bool TryTakeFromSlot(int slot, int amount, out ItemStack taken)
        {
            taken = ItemStack.Empty;
            if (slot < 0 || slot >= _slots.Length || amount <= 0 || _slots[slot].IsEmpty) return false;
            amount = Math.Min(amount, _slots[slot].Count);
            taken = new ItemStack(_slots[slot].ItemId, amount, _slots[slot].Durability);
            _slots[slot].Count -= amount;
            if (_slots[slot].Count == 0) _slots[slot] = ItemStack.Empty;
            Commit();
            return true;
        }

        /// <summary>Applies wear to a tool. Returns false if the slot is not a durable tool.</summary>
        public bool TryWearTool(int slot, int wear, out bool broke)
        {
            broke = false;
            if (slot < 0 || slot >= _slots.Length) return false;
            var s = _slots[slot];
            if (s.IsEmpty || _catalog.GetMaxDurability(s.ItemId) <= 0) return false;
            s.Durability -= Math.Max(0, wear);
            if (s.Durability <= 0) { _slots[slot] = ItemStack.Empty; broke = true; }
            else _slots[slot] = s;
            Commit();
            return true;
        }

        /// <summary>
        /// Executes a transaction against a scratch copy and only commits if <paramref name="body"/> returns true.
        /// Used by crafting so that consuming inputs and producing outputs is atomic.
        /// </summary>
        public bool Transact(Func<InventoryContainer, bool> body)
        {
            var scratch = new InventoryContainer(_slots.Length, _catalog);
            Array.Copy(_slots, scratch._slots, _slots.Length);
            if (!body(scratch)) return false;
            Array.Copy(scratch._slots, _slots, _slots.Length);
            Commit();
            return true;
        }

        public ItemStack[] Snapshot() => (ItemStack[])_slots.Clone();

        /// <summary>Independent copy for dry-run checks (does not raise events on the original).</summary>
        public InventoryContainer Clone()
        {
            var c = new InventoryContainer(_slots.Length, _catalog);
            Array.Copy(_slots, c._slots, _slots.Length);
            return c;
        }

        public int FilledSlots()
        {
            int n = 0;
            foreach (var s in _slots) if (!s.IsEmpty) n++;
            return n;
        }

        /// <summary>Replaces content (e.g. client mirror update or save load). Rejects invalid data.</summary>
        public bool LoadSnapshot(ItemStack[] snapshot)
        {
            if (snapshot == null || snapshot.Length != _slots.Length) return false;
            foreach (var s in snapshot)
            {
                if (s.IsEmpty) continue;
                if (!_catalog.IsValid(s.ItemId) || s.Count < 0 || s.Count > _catalog.GetMaxStack(s.ItemId) || s.Durability < 0) return false;
            }
            for (int i = 0; i < _slots.Length; i++) _slots[i] = snapshot[i].IsEmpty ? ItemStack.Empty : snapshot[i];
            Commit();
            return true;
        }

        /// <summary>Consistency check used by tests and debug builds.</summary>
        public bool ValidateState(out string error)
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                var s = _slots[i];
                if (s.ItemId == 0 && s.Count != 0) { error = $"slot {i}: empty id with count {s.Count}"; return false; }
                if (s.IsEmpty) continue;
                if (s.Count < 0) { error = $"slot {i}: negative count"; return false; }
                if (!_catalog.IsValid(s.ItemId)) { error = $"slot {i}: invalid item {s.ItemId}"; return false; }
                if (s.Count > _catalog.GetMaxStack(s.ItemId)) { error = $"slot {i}: over max stack"; return false; }
            }
            error = null;
            return true;
        }
    }
}
