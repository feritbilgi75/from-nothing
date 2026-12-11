#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Linq;
using System.Text;
using FromNothing.Simulation;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Development-only helpers for automated playtests (editor / development builds only; never in release).
    /// Cheats here bypass progression and must not be used to verify progression itself.
    /// </summary>
    public static class DevTools
    {
        private static GameContext Ctx => GameContext.Current;
        private static SessionServer Server => NetworkSession.Instance != null ? NetworkSession.Instance.Server : null;

        public static string FactoryReport()
        {
            var f = Ctx?.Factory;
            if (f == null) return "no factory";
            var db = Ctx.Database.Items;
            var sb = new StringBuilder();
            sb.AppendLine($"entities={f.Entities.Count} mechNets={f.MechNetworks.Count} elecNets={f.ElecNetworks.Count} fluidNets={f.FluidNetworks.Count}");
            foreach (var e in f.Entities.Values)
            {
                string inv = e.Input != null ? string.Join(",", e.Input.Snapshot().Where(s => !s.IsEmpty).Select(s => $"{db.Get(s.ItemId).Id}x{s.Count}")) : "";
                string outv = e.Output != null ? string.Join(",", e.Output.Snapshot().Where(s => !s.IsEmpty).Select(s => $"{db.Get(s.ItemId).Id}x{s.Count}")) : "";
                sb.AppendLine($"#{e.Id} {e.Def.Id} @{e.Origin} r{e.Rotation} {e.Status} pf={e.PowerFactor:F2} rpm={e.Rpm:F0} mech={e.MechNet} elec={e.ElecNet} fluid={e.FluidIn:F0}/{e.FluidOut:F0} belt={e.Belt.Count} in[{inv}] out[{outv}] prog={e.Progress:F2}");
            }
            foreach (var n in f.MechNetworks) sb.AppendLine($"mech supply={n.Supply:F1} loss={n.LossFactor:F3} demand={n.Demand:F1} sat={n.Satisfaction:F2} jammed={n.Jammed}");
            foreach (var n in f.ElecNetworks) sb.AppendLine($"elec gen={n.Generation:F1} demand={n.Demand:F1} sat={n.Satisfaction:F2} batt={n.BatteryCharge:F0}/{n.BatteryCapacity:F0}");
            foreach (var n in f.FluidNetworks) sb.AppendLine($"fluid {n.Type} {n.Amount:F0}/{n.Capacity:F0} mixed={n.Mixed}");
            sb.AppendLine("machine produced: " + string.Join(", ", f.Stats.MachineProduced.Select(kv => $"{db.Get(kv.Key).Id}={kv.Value}")));
            return sb.ToString();
        }

        public static void UnlockAll()
        {
            foreach (var t in Ctx.Database.Items.Technologies) Ctx.Progression.ForceUnlock(t.Id);
        }

        public static void Give(string itemId, int count)
        {
            var rec = Server?.ForClient(NetworkSession.Instance.Net.LocalClientId);
            int id = Ctx.Database.Items.GetId(itemId);
            if (rec != null && id != 0) rec.Inventory.TryAdd(id, count);
        }

        public static string Place(string buildId, int x, int z, int rot)
        {
            var f = Ctx.Factory;
            var def = Ctx.Database.Items.GetBuildable(buildId);
            var rec = Server.ForClient(NetworkSession.Instance.Net.LocalClientId);
            var o = new Vector3Int(x, 0, z);
            o.y = f.GroundCellY(o, def, rot);
            var r = Server.Place(rec, Ctx.Database.Items.GetBuildableIndex(def), o, rot, PlayerNetwork.Local.transform.position);
            return $"{buildId} at {o} r{rot}: {r}";
        }

        public static void PutInto(ulong entityId, string itemId, int count)
        {
            if (Ctx.Factory.TryGet(entityId, out var e) && e.Input != null) e.Input.TryAdd(Ctx.Database.Items.GetId(itemId), count);
        }

        /// <summary>Moves the local player to look at a world point from a given offset.</summary>
        public static void LookAt(Vector3 point, Vector3 offset, float pitch = 15f)
        {
            var p = PlayerNetwork.Local;
            var target = point + offset;
            target.y = Mathf.Max(Ctx.Generator.SurfaceHeight(target.x, target.z), 0f) + 0.2f;
            p.Controller.Motor.Teleport(target);
            var d = point - target;
            p.Controller.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, pitch);
        }

        public static Vector3 EntityPosition(string buildId)
        {
            var e = Ctx.Factory.Entities.Values.FirstOrDefault(x => x.Def.Id == buildId);
            return e != null ? e.VisualPosition : Vector3.zero;
        }

        public static ulong EntityId(string buildId)
        {
            var e = Ctx.Factory.Entities.Values.FirstOrDefault(x => x.Def.Id == buildId);
            return e != null ? e.Id : 0;
        }
    }
}
#endif
