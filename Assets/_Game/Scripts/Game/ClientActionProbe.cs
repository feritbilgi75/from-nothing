#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Linq;
using FromNothing.Items;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Development-only automation for multiplayer verification: run in a joined client with
    /// <c>-fnClientProbe full</c> (gather, craft, place, remove through the normal request RPCs) or
    /// <c>-fnClientProbe report</c> (only log the restored position and inventory, for reconnect tests).
    /// Every line is prefixed with [Probe] in Player.log. It only sends the same intentions a player can send.
    /// </summary>
    public sealed class ClientActionProbe : MonoBehaviour
    {
        private string _mode;
        private int _pendingAction = -1; // ActionResult byte, -1 = waiting
        private string _pendingContext;

        public static void StartIfRequested()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-fnClientProbe")
                {
                    var go = new GameObject("ClientActionProbe");
                    DontDestroyOnLoad(go);
                    go.AddComponent<ClientActionProbe>()._mode = args[i + 1];
                }
        }

        private static void Log(string s) => Debug.Log("[Probe] " + s);

        private static string Inv(InventoryContainer inv)
        {
            var db = GameContext.Current.Database.Items;
            var parts = inv.Snapshot().Where(s => !s.IsEmpty).GroupBy(s => s.ItemId).Select(g => $"{db.Get(g.Key).Id}x{g.Sum(s => s.Count)}");
            return "{" + string.Join(",", parts) + "}";
        }

        private IEnumerator Start()
        {
            while (PlayerNetwork.Local == null) yield return null;
            yield return new WaitForSeconds(5f);
            var net = PlayerNetwork.Local;
            var ctx = GameContext.Current;
            var db = ctx.Database.Items;
            Log($"spawned client={net.OwnerClientId} pos={net.transform.position} inv={Inv(net.Inventory)}");
            if (_mode != "full")
            {
                // Diagnostics for the reconnect path: is the local player placed, is terrain ready under it?
                for (int i = 0; i < 10; i++)
                {
                    var c = net.Controller;
                    Log($"diag placed={c.Placed} worldReady={ctx.WorldReady} readyAt={(ctx.Streamer != null && ctx.Streamer.IsReadyAt(net.transform.position))} " +
                        $"chunks={ctx.Streamer?.LoadedChunkCount} pos={net.transform.position} health={c.Vitals.Health:F0} local={(PlayerNetwork.Local == net)} owner={net.IsOwner} spawned={net.IsSpawned}");
                    yield return new WaitForSeconds(2f);
                }
                yield break;
            }

            net.GatherResult += (s, id, y, broke) => Log($"gather node={id} status={s} yields={string.Join(",", y.Select(t => db.Get(t.Item1)?.Id + "x" + t.Item2))}");
            net.CraftResultReceived += (r, i) => Log($"craft {db.GetRecipe(i)?.Id}: {r}");
            net.ActionResultReceived += (r, c) => { _pendingAction = (int)r; _pendingContext = c; Log($"action {c}: {r}"); };

            // 1) Gather: nearest node that bare hands can work.
            FeatureView view = null;
            for (float t = 0; t < 30f && view == null; t += 1f)
            {
                view = FindObjectsByType<FeatureView>()
                    .Where(v => v.Definition != null && !v.ShowingDepleted && v.Definition.name.Contains("loose_stick"))
                    .OrderBy(v => (v.transform.position - net.transform.position).sqrMagnitude).FirstOrDefault();
                if (view == null) yield return new WaitForSeconds(1f);
            }
            if (view == null) Log("gather: no hand-workable node loaded");
            else
            {
                var p = view.transform.position;
                DevTools.LookAt(p, new Vector3(1.6f, 0f, 0f), 20f);
                yield return new WaitForSeconds(1.5f);
                Log($"gather target {view.Definition.name} id={view.Feature.Id} at {p}");
                for (int i = 0; i < 10; i++) { net.RequestGather(view.Feature.Id, view.Feature.Chunk, -1); yield return new WaitForSeconds(0.5f); }
                yield return new WaitForSeconds(1f);
                Log($"after gather inv={Inv(net.Inventory)}");
            }

            // 2) Craft: first hand recipe the mirror inventory can pay for (host re-validates).
            var recipe = db.Recipes.FirstOrDefault(r => r.Station == CraftingStation.Hand && r.Inputs.Length > 0 &&
                r.Inputs.All(a => a.Item != null && net.Inventory.CountOf(db.GetId(a.Item)) >= a.Count));
            if (recipe == null) Log("craft: nothing affordable by hand");
            else { net.RequestCraft(db.GetRecipeIndex(recipe)); yield return new WaitForSeconds(1.5f); Log($"after craft inv={Inv(net.Inventory)}"); }

            // 3) Place: wait (up to 90 s) until some buildable is affordable, e.g. after the host grants materials.
            BuildableDefinition def = null;
            for (float t = 0; t < 90f && def == null; t += 1f)
            {
                def = db.Buildables.Where(b => b.Cost.Length > 0 && (string.IsNullOrEmpty(b.RequiredTech) || ctx.Progression.IsUnlocked(b.RequiredTech)))
                    .FirstOrDefault(b => b.Cost.All(c => net.Inventory.CountOf(db.GetId(c.Item)) >= c.Count));
                if (def == null) yield return new WaitForSeconds(1f);
            }
            if (def == null) { Log("place: nothing affordable after 90 s"); yield break; }
            Log($"place candidate {def.Id} inv={Inv(net.Inventory)}");

            var me = net.transform.position;
            var fwd = net.transform.forward; fwd.y = 0; fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
            Vector3Int placed = default; bool ok = false;
            for (int attempt = 0; attempt < 8 && !ok; attempt++)
            {
                var dir = Quaternion.Euler(0, attempt * 45f, 0) * fwd;
                var c = me + dir * 4f;
                var o = new Vector3Int(Mathf.FloorToInt(c.x), 0, Mathf.FloorToInt(c.z));
                o.y = ctx.Factory.GroundCellY(o, def, 0);
                _pendingAction = -1;
                net.RequestPlace(db.GetBuildableIndex(def), o, 0);
                for (float w = 0; w < 3f && _pendingAction < 0; w += 0.1f) yield return new WaitForSeconds(0.1f);
                if (_pendingAction == (int)ActionResult.Ok) { ok = true; placed = o; }
            }
            if (!ok) { Log("place: every attempt rejected"); yield break; }
            yield return new WaitForSeconds(2f);
            var e = ctx.Factory.At(placed);
            Log($"mirror after place: {(e != null ? $"#{e.Id} {e.Def.Id} @{e.Origin}" : "MISSING")} inv={Inv(net.Inventory)}");
            if (e == null) yield break;

            // 4) Remove it again: refund must arrive and the mirror must drop the entity.
            ulong id = e.Id;
            _pendingAction = -1;
            net.RequestRemove(id);
            for (float w = 0; w < 3f && _pendingAction < 0; w += 0.1f) yield return new WaitForSeconds(0.1f);
            yield return new WaitForSeconds(2f);
            Log($"mirror after remove: {(ctx.Factory.TryGet(id, out _) ? "STILL PRESENT" : "gone")} inv={Inv(net.Inventory)}");

            // 5) Place a final one to leave in the world (checked by the host and after reconnect).
            _pendingAction = -1;
            net.RequestPlace(db.GetBuildableIndex(def), placed, 0);
            for (float w = 0; w < 3f && _pendingAction < 0; w += 0.1f) yield return new WaitForSeconds(0.1f);
            yield return new WaitForSeconds(1f);
            Log($"final place {def.Id} @{placed}; inv={Inv(net.Inventory)}; done");
        }
    }
}
#endif
