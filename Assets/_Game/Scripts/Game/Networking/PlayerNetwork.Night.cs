using FromNothing.Gameplay;
using FromNothing.Simulation;
using Unity.Netcode;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Torch and sleep requests. The host owns the truth: whether a player's torch burns (and which slot it is in), how
    /// long it has left (the torch item's durability = seconds of flame, saved with the inventory) and who is asleep.
    /// </summary>
    public sealed partial class PlayerNetwork
    {
        public const string TorchItemId = "torch";
        public const float IgniteReach = 3.5f;
        private const float BurnStep = 5f; // durability (seconds) charged every 5 s, so the inventory is not resent every frame

        public readonly NetworkVariable<bool> TorchLit = new NetworkVariable<bool>();
        public readonly NetworkVariable<int> TorchSlot = new NetworkVariable<int>(-1);
        private float _burnTimer;

        /// <summary>All spawned player objects (local and remote), for client-side torch light.</summary>
        public static readonly System.Collections.Generic.List<PlayerNetwork> All = new System.Collections.Generic.List<PlayerNetwork>();
        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() => All.Remove(this);

        /// <summary>Owner side: last sleep reply (Ok = lying down) and whether this player is currently asleep.</summary>
        public bool Sleeping { get; private set; }
        public ulong SleepBed { get; private set; }
        public static event System.Action<SleepResult> SleepReply;

        private bool IsTorch(int slot)
        {
            if (_record == null || slot < 0 || slot >= _record.Inventory.SlotCount) return false;
            var st = _record.Inventory[slot];
            return !st.IsEmpty && _ctx.Database.Items.Get(st.ItemId)?.Id == TorchItemId && st.Durability > 0;
        }

        /// <summary>Nearest burning fire (campfire, standing torch, any lit light source) within reach, host side.</summary>
        public static bool FireNear(GameContext ctx, Vector3 pos, float reach)
        {
            if (ctx?.Factory == null) return false;
            foreach (var e in ctx.Factory.Entities.Values)
                if (e.Lit && e.Def.EmitsLight && (e.VisualPosition - pos).sqrMagnitude <= reach * reach) return true;
            return false;
        }

        private void TickTorchServer(float dt)
        {
            if (!TorchLit.Value) return;
            if (!IsTorch(TorchSlot.Value)) { TorchLit.Value = false; TorchSlot.Value = -1; return; }
            _burnTimer += dt;
            if (_burnTimer < BurnStep) return;
            _burnTimer -= BurnStep;
            _record.Inventory.TryWearTool(TorchSlot.Value, (int)BurnStep, out bool burnedOut);
            if (burnedOut) { TorchLit.Value = false; TorchSlot.Value = -1; Reply(ActionResult.Ok, "torch_out"); }
        }

        public void RequestIgniteTorch(int slot) => IgniteRpc(slot);
        public void RequestExtinguishTorch() => ExtinguishRpc();
        public void RequestSleep(ulong bed) => SleepRpc(bed);
        public void RequestGetUp() => GetUpRpc();

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void IgniteRpc(int slot)
        {
            if (_record == null) return;
            if (!IsTorch(slot)) { Reply(ActionResult.Invalid, "torch_none"); return; }
            if (!FireNear(_ctx, transform.position, IgniteReach)) { Reply(ActionResult.Invalid, "torch_nofire"); return; }
            TorchSlot.Value = slot; TorchLit.Value = true; _burnTimer = 0f;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ExtinguishRpc() { TorchLit.Value = false; TorchSlot.Value = -1; }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SleepRpc(ulong bed)
        {
            if (_record == null || Server == null) return;
            var r = Server.RequestSleep(_record, bed, transform.position);
            SleepReplyRpc((byte)r, bed);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void GetUpRpc()
        {
            if (_record == null || Server == null) return;
            Server.CancelSleep(_record);
            SleepReplyRpc((byte)SleepResult.NotSleeping, 0);
        }

        [Rpc(SendTo.Owner)]
        private void SleepReplyRpc(byte result, ulong bed)
        {
            var r = (SleepResult)result;
            if (r == SleepResult.Ok || r == SleepResult.AlreadySleeping) { Sleeping = true; SleepBed = bed; }
            else if (r == SleepResult.NotSleeping) Sleeping = false;
            SleepReply?.Invoke(r);
        }

        /// <summary>Owner side: the host advanced the night or cancelled it.</summary>
        public void ClearSleeping() { Sleeping = false; }
    }
}
