using System.Collections.Generic;
using FromNothing.Items;
using UnityEngine;

namespace FromNothing.Simulation
{
    public sealed partial class Factory
    {
        public const float BeltSpacing = 0.25f;

        private static bool IsBelt(Entity e) =>
            e.Def.Transport == TransportRole.Conveyor || e.Def.Transport == TransportRole.Splitter || e.Def.Transport == TransportRole.Filter;

        private void TickTransport(float dt)
        {
            foreach (var e in _entities.Values)
            {
                switch (e.Def.Transport)
                {
                    case TransportRole.Conveyor:
                    case TransportRole.Splitter:
                    case TransportRole.Filter:
                        TickBelt(e, dt);
                        break;
                    case TransportRole.Inserter:
                        TickInserter(e, dt);
                        break;
                }
                // Machines, drills, traps and harvesters push finished goods onto a conveyor in front of them.
                if (e.Output != null && e.Def.Transport == TransportRole.None) PushOutputForward(e);
            }
        }

        private void TickBelt(Entity e, float dt)
        {
            if (!e.Enabled) return;
            float speed = Mathf.Max(0.1f, e.Def.TransportRate) * BeltSpacing; // tiles per second
            float advance = speed * dt;
            // Front item first; each item may not pass the one ahead.
            float limit = 1f;
            for (int i = 0; i < e.Belt.Count; i++)
            {
                var b = e.Belt[i];
                b.Position = Mathf.Min(b.Position + advance, limit);
                e.Belt[i] = b;
                limit = b.Position - BeltSpacing;
            }
            if (e.Belt.Count == 0) return;
            var front = e.Belt[0];
            if (front.Position < 1f) return;

            var target = PickBeltTarget(e, front.ItemId);
            if (target != null && Accept(target, e, front.ItemId, front.Durability))
            {
                e.Belt.RemoveAt(0);
                Stats.OnTransported();
            }
        }

        private Entity PickBeltTarget(Entity e, int itemId)
        {
            var front = Near(e.FrontCell, e);
            switch (e.Def.Transport)
            {
                case TransportRole.Splitter:
                {
                    var options = new[] { front, Near(e.Origin + BuildGrid.Left(e.Rotation), e), Near(e.Origin + BuildGrid.Right(e.Rotation), e) };
                    for (int k = 0; k < 3; k++)
                    {
                        int idx = (e.SplitCursor + k) % 3;
                        var t = options[idx];
                        if (t != null && CanAccept(t, e, itemId)) { e.SplitCursor = (idx + 1) % 3; return t; }
                    }
                    return null;
                }
                case TransportRole.Filter:
                    if (e.FilterItem != 0 && itemId == e.FilterItem) return Near(e.Origin + BuildGrid.Left(e.Rotation), e);
                    return front;
                default:
                    return front;
            }
        }

        private void TickInserter(Entity e, float dt)
        {
            if (!e.Enabled) { e.Status = MachineStatus.Disabled; return; }
            e.WantsPower = e.Def.Electrical == ElectricalRole.Consumer;
            float factor = e.WantsPower ? e.PowerFactor : 1f;
            if (factor <= 0.001f) { e.Status = MachineStatus.NoPower; return; }
            e.TransportTimer += dt * factor;
            float interval = 1f / Mathf.Max(0.1f, e.Def.TransportRate);
            if (e.TransportTimer < interval) { if (e.Status != MachineStatus.Working) e.Status = MachineStatus.Idle; return; }
            var src = Near(e.BackCell, e);
            var dst = Near(e.FrontCell, e);
            if (src == null || dst == null) { e.Status = MachineStatus.Idle; e.TransportTimer = interval; return; }
            if (TryMoveOne(src, dst, e.FilterItem)) { e.TransportTimer = 0f; e.Status = MachineStatus.Working; Stats.OnTransported(); }
            else { e.Status = MachineStatus.OutputBlocked; e.TransportTimer = interval; }
        }

        /// <summary>Moves one item from src to dst if (and only if) dst accepts it. Never loses or duplicates.</summary>
        public bool TryMoveOne(Entity src, Entity dst, int filter = 0)
        {
            if (IsBelt(src))
            {
                if (src.Belt.Count == 0) return false;
                var b = src.Belt[0];
                if (b.Position < 0.5f || (filter != 0 && b.ItemId != filter)) return false;
                if (!Accept(dst, src, b.ItemId, b.Durability)) return false;
                src.Belt.RemoveAt(0);
                return true;
            }
            // Machines give from Output; storage (no machine) gives from Input.
            var inv = src.Output ?? (src.IsMachine ? null : src.Input);
            if (inv == null) return false;
            for (int i = 0; i < inv.SlotCount; i++)
            {
                var s = inv[i];
                if (s.IsEmpty || (filter != 0 && s.ItemId != filter)) continue;
                if (!CanAccept(dst, src, s.ItemId)) continue;
                if (inv.TryTakeFromSlot(i, 1, out var taken))
                {
                    if (Accept(dst, src, taken.ItemId, taken.Durability)) return true;
                    inv.TryAdd(taken.ItemId, 1, taken.Durability); // CanAccept said yes; restore defensively.
                }
            }
            return false;
        }

        private void PushOutputForward(Entity e)
        {
            var target = Near(e.FrontCell, e);
            if (target == null || !IsBelt(target)) return;
            for (int i = 0; i < e.Output.SlotCount; i++)
            {
                var s = e.Output[i];
                if (s.IsEmpty || !CanAccept(target, e, s.ItemId)) continue;
                if (e.Output.TryTakeFromSlot(i, 1, out var taken)) Accept(target, e, taken.ItemId, taken.Durability);
                return;
            }
        }
    }
}
