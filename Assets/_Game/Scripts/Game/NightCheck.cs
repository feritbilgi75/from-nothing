using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using FromNothing.Gameplay;
using FromNothing.World;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Standalone night-survival verification through the real request paths (craft RPC, put-into-machine RPC, torch
    /// ignite/extinguish RPCs, sleep RPC): -fnNight seed outDir (singleplayer host) and -fnSleepHost / -fnSleepJoin
    /// (two real players). Writes night_check.md / sleep reports. Placement uses the server place call (as the build tool).
    /// </summary>
    public static class NightCheck
    {
        private static readonly StringBuilder Log = new StringBuilder();
        private static int _fail;
        private static void Check(bool ok, string what) { if (!ok) _fail++; Log.AppendLine($"- {(ok ? "PASS" : "FAIL")} {what}"); }
        private static SleepRules Rules => SessionServer.Rules;

        private static void SetHour(double hour)
        {
            var s = NetworkSession.Instance.Server;
            double day = System.Math.Floor(s.WorldTime / GameContext.DayLengthSeconds);
            double frac = hour / 24.0 - GameContext.TimeOfDayOffset; if (frac < 0) frac += 1.0;
            s.WorldTime = (day + frac) * GameContext.DayLengthSeconds;
        }

        private static IEnumerator Shot(string dir, string name)
        {
            yield return new WaitForSecondsRealtime(0.4f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null; yield return null;
        }

        private static int Count(PlayerRecord r, string id)
        {
            var db = GameContext.Current.Database.Items; int n = 0, iid = db.GetId(id);
            for (int i = 0; i < r.Inventory.SlotCount; i++) if (r.Inventory[i].ItemId == iid) n += r.Inventory[i].Count;
            return n;
        }

        private static int SlotOf(PlayerRecord r, string id)
        {
            int iid = GameContext.Current.Database.Items.GetId(id);
            for (int i = 0; i < SessionServer.HotbarSlots; i++) if (r.Inventory[i].ItemId == iid) return i;
            return -1;
        }

        private static void Face(PlayerController pl, Vector3 target, float pitchBias = 0f)
        {
            var d = target - pl.Camera.transform.position;
            pl.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg + pitchBias);
        }

        private static Simulation.Entity Placed(string id, Vector3Int near)
            => GameContext.Current.Factory.Entities.Values.Where(e => e.Def.Id == id).OrderBy(e => (e.Origin - near).sqrMagnitude).FirstOrDefault();

        private static IEnumerator PutFuel(PlayerNetwork net, PlayerRecord rec, ulong entity, string item, int count)
        {
            // walk up to it first (the host checks reach for every put)
            if (GameContext.Current.Factory.TryGet(entity, out var target))
            {
                var p = target.VisualPosition + new Vector3(1.4f, 0f, 0f);
                p.y = GameContext.Current.Generator.SurfaceHeight(p.x, p.z) + 0.2f;
                net.Controller.Motor.Teleport(p);
                yield return new WaitForSecondsRealtime(0.5f);
            }
            net.RequestInspect(entity);
            yield return new WaitForSecondsRealtime(0.4f);
            int slot = -1, iid = GameContext.Current.Database.Items.GetId(item);
            for (int i = 0; i < rec.Inventory.SlotCount; i++) if (rec.Inventory[i].ItemId == iid) { slot = i; break; }
            if (slot >= 0) net.RequestPut(slot, count);
            yield return new WaitForSecondsRealtime(0.5f);
        }

        public static IEnumerator RunSingle(string dir)
        {
            Directory.CreateDirectory(dir);
            Log.Clear(); _fail = 0;
            var ctx = GameContext.Current;
            var server = NetworkSession.Instance.Server;
            var net = PlayerNetwork.Local; var pl = net.Controller;
            var rec = server.Players.First();
            Log.AppendLine("# Night survival check (standalone, real request paths)");
            float t0 = Time.realtimeSinceStartup;
            while (!ctx.Streamer.IsReadyAt(pl.transform.position) && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            yield return new WaitForSecondsRealtime(5f);
            DevTools.UnlockAll(); // only so first-age buildables can be placed without first completing the milestones

            // camp site at the edge of the nearest forest
            if (!ctx.Streamer.NearestStanding(pl.transform.position, FeatureKind.Tree, out var tree)) { Check(false, "no tree"); yield break; }
            var campCentre = tree.Position + new Vector3(5f, 0f, 3f);
            int cx = Mathf.RoundToInt(campCentre.x), cz = Mathf.RoundToInt(campCentre.z);
            pl.Motor.Teleport(new Vector3(cx - 3, ctx.Generator.SurfaceHeight(cx - 3, cz - 3) + 0.2f, cz - 3));
            yield return new WaitForSecondsRealtime(1.5f);
            SetHour(22.0);
            yield return new WaitForSecondsRealtime(2f);
            Face(pl, tree.Position + Vector3.up * 1.5f);
            yield return Shot(dir, "night_2200_no_torch");

            // 1. craft a torch (craft RPC, real recipe)
            DevTools.Give("stick", 4); DevTools.Give("plant_fiber", 6);
            yield return new WaitForSecondsRealtime(0.5f);
            int ri = ctx.Database.Items.Recipes.ToList().FindIndex(r => r.Id == "torch");
            int sticks0 = Count(rec, "stick"), fibre0 = Count(rec, "plant_fiber");
            net.RequestCraft(ri);
            yield return new WaitForSecondsRealtime(3f);
            Check(Count(rec, "torch") == 1 && Count(rec, "stick") == sticks0 - 1 && Count(rec, "plant_fiber") == fibre0 - 2, $"torch crafted by hand from 1 stick + 2 fibre (sticks {sticks0}->{Count(rec, "stick")}, fibre {fibre0}->{Count(rec, "plant_fiber")})");

            // 2. campfire with a log
            foreach (var c in ctx.Database.Items.GetBuildable("campfire").Cost) DevTools.Give(c.Item.Id, c.Count);
            Log.AppendLine("- place " + DevTools.Place("campfire", cx, cz, 0));
            var fire = Placed("campfire", new Vector3Int(cx, 0, cz));
            DevTools.Give("log", 3);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return PutFuel(net, rec, fire.Id, "log", 2);
            yield return new WaitForSecondsRealtime(1f);
            Check(fire.Lit, $"campfire burns after logs are put in (fuel {fire.FuelRemaining:F1}s, logs left inside {fire.Input.CountOf(ctx.Database.Items.GetId("log"))})");
            pl.Motor.Teleport(new Vector3(cx - 4, ctx.Generator.SurfaceHeight(cx - 4, cz - 4) + 0.2f, cz - 4));
            yield return new WaitForSecondsRealtime(1.2f);
            Face(pl, fire.VisualPosition + Vector3.up * 0.3f, 6f);
            yield return Shot(dir, "campfire_2200");

            // 3. torch: refused away from fire, lit next to it, burns, put out, stow
            int ts = SlotOf(rec, "torch");
            pl.SelectSlot(ts);
            yield return new WaitForSecondsRealtime(0.6f);
            pl.Motor.Teleport(new Vector3(cx - 15, ctx.Generator.SurfaceHeight(cx - 15, cz) + 0.2f, cz));
            yield return new WaitForSecondsRealtime(0.8f);
            net.RequestIgniteTorch(ts);
            yield return new WaitForSecondsRealtime(0.8f);
            Check(!net.TorchLit.Value, "torch cannot be lit away from a fire");
            pl.Motor.Teleport(new Vector3(cx + 1.6f, ctx.Generator.SurfaceHeight(cx + 1.6f, cz) + 0.2f, cz));
            yield return new WaitForSecondsRealtime(0.8f);
            net.RequestIgniteTorch(ts);
            yield return new WaitForSecondsRealtime(0.8f);
            Check(net.TorchLit.Value && net.TorchSlot.Value == ts, "torch lit at the campfire (right-click path)");
            pl.SetLook(pl.transform.eulerAngles.y + 150f, 8f);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot(dir, "torch_lit_in_hand");
            int dur0 = rec.Inventory[ts].Durability;
            // into the forest with the torch
            var deep = tree.Position + new Vector3(-2.5f, 0f, -1.5f);
            pl.Motor.Teleport(new Vector3(deep.x, ctx.Generator.SurfaceHeight(deep.x, deep.z) + 0.2f, deep.z));
            yield return new WaitForSecondsRealtime(1.5f);
            Face(pl, tree.Position + new Vector3(-6f, 1.2f, -6f));
            yield return Shot(dir, "night_2200_torch_forest");
            Face(pl, tree.Position + Vector3.up * 1.2f);
            yield return Shot(dir, "night_2200_torch_trunk");
            Log.AppendLine($"- active fire lights {NightLights.Instance?.ActiveLights}, flames {NightLights.Instance?.ActiveFlames}");
            yield return new WaitForSecondsRealtime(11f);
            int dur1 = rec.Inventory[ts].Durability;
            Check(dur1 < dur0 && dur0 - dur1 <= 15, $"torch burns its fuel (durability {dur0} -> {dur1} in ~14 s)");
            Log.AppendLine($"- torch: max {ctx.Database.Items.GetMaxDurability(ctx.Database.Items.GetId("torch"))} s of flame = {ctx.Database.Items.GetMaxDurability(ctx.Database.Items.GetId("torch")) / (GameContext.DayLengthSeconds / 24f):0.#} in-game hours");
            net.RequestExtinguishTorch();
            yield return new WaitForSecondsRealtime(0.6f);
            Check(!net.TorchLit.Value, "torch put out (right-click path)");
            int dur2 = rec.Inventory[ts].Durability;
            yield return new WaitForSecondsRealtime(6f);
            Check(rec.Inventory[ts].Durability == dur2, "no fuel used while out");

            // 4. standing torch with sticks, on the path
            foreach (var c in ctx.Database.Items.GetBuildable("standing_torch").Cost) DevTools.Give(c.Item.Id, c.Count);
            Log.AppendLine("- place " + DevTools.Place("standing_torch", cx + 4, cz - 2, 0));
            var st = Placed("standing_torch", new Vector3Int(cx + 4, 0, cz - 2));
            DevTools.Give("stick", 3);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return PutFuel(net, rec, st.Id, "stick", 3);
            yield return new WaitForSecondsRealtime(1f);
            Check(st.Lit, "standing torch burns with sticks inside");
            // 5. bedroll
            foreach (var c in ctx.Database.Items.GetBuildable("bedroll").Cost) DevTools.Give(c.Item.Id, c.Count);
            Log.AppendLine("- place " + DevTools.Place("bedroll", cx - 2, cz + 2, 0));
            var bed = Placed("bedroll", new Vector3Int(cx - 2, 0, cz + 2));
            Check(bed != null && bed.Def.IsBed, "bedroll placed");
            // a crop plot and a fuelled kiln to watch over the night
            foreach (var c in ctx.Database.Items.GetBuildable("crop_plot").Cost) DevTools.Give(c.Item.Id, c.Count);
            Log.AppendLine("- place " + DevTools.Place("crop_plot", cx + 6, cz + 4, 0));
            var crop = Placed("crop_plot", new Vector3Int(cx + 6, 0, cz + 4));
            DevTools.Give("wheat_seeds", 1);
            yield return new WaitForSecondsRealtime(0.4f);
            if (crop != null) yield return PutFuel(net, rec, crop.Id, "wheat_seeds", 1);
            pl.Motor.Teleport(new Vector3(cx + 7, ctx.Generator.SurfaceHeight(cx + 7, cz - 7) + 0.2f, cz - 7));
            yield return new WaitForSecondsRealtime(1.2f);
            Face(pl, new Vector3(cx, ctx.Generator.SurfaceHeight(cx, cz) + 0.6f, cz + 1));
            yield return Shot(dir, "camp_2200_lights");

            // 6. sleep: refused by day, accepted at night, single skip to 06:00
            SetHour(13.0);
            yield return new WaitForSecondsRealtime(0.6f);
            pl.Motor.Teleport(bed.VisualPosition + new Vector3(1.2f, 0.3f, 0f));
            yield return new WaitForSecondsRealtime(0.8f);
            SleepResult last = SleepResult.NotABed;
            System.Action<SleepResult> h = r => last = r;
            PlayerNetwork.SleepReply += h;
            net.RequestSleep(bed.Id);
            yield return new WaitForSecondsRealtime(0.8f);
            Check(last == SleepResult.NotNight && !net.Sleeping, $"sleeping at 13:00 is refused with a reason ({last})");
            SetHour(22.0);
            yield return new WaitForSecondsRealtime(1f);
            Face(pl, bed.VisualPosition);
            yield return null;
            Log.AppendLine($"- bed prompt at 22:00: [{pl.Interactor.PromptKey}] {pl.Interactor.Prompt}");
            double before = server.WorldTime; int dayBefore = Rules.Day(before);
            int seeds0 = crop != null ? crop.Input.CountOf(ctx.Database.Items.GetId("wheat_seeds")) : -1;
            float stFuel0 = st.FuelRemaining; int stSticks0 = st.Input.CountOf(ctx.Database.Items.GetId("stick"));
            float hunger0 = pl.Vitals.Hunger, health0 = pl.Vitals.Health;
            int skips0 = server.Sleep.SkipsPerformed;
            net.RequestSleep(bed.Id);
            yield return new WaitForSecondsRealtime(1.0f);
            yield return Shot(dir, "sleep_fade");
            float w0 = Time.realtimeSinceStartup;
            while (server.Sleep.SkipsPerformed == skips0 && Time.realtimeSinceStartup - w0 < 10f) yield return null;
            yield return new WaitForSecondsRealtime(2.5f);
            PlayerNetwork.SleepReply -= h;
            var skip = server.LastSkip;
            Check(server.Sleep.SkipsPerformed == skips0 + 1, "exactly one skip");
            double wakeHour = skip.HasValue ? Rules.Hour(skip.Value.WorldTimeAfter) : -1;
            Check(System.Math.Abs(wakeHour - 6.0) < 0.01, $"woke at 06:00 (22:00 + {(skip.HasValue ? skip.Value.Seconds / 50.0 : 0):F2} h = {wakeHour:F2}; clock now {Rules.Hour(server.WorldTime):F2}, a few real seconds later)");
            Check(Rules.Day(server.WorldTime) == dayBefore + 1, $"day counter {dayBefore} -> {Rules.Day(server.WorldTime)}");
            Check(!net.Sleeping, "player is awake again");
            Check(pl.Vitals.Stamina >= pl.Vitals.MaxStamina - 0.5f && pl.Vitals.Hunger < hunger0 && pl.Vitals.Health <= health0 + 0.01f, $"vitals: stamina full, hunger {hunger0:F0}->{pl.Vitals.Hunger:F0}, health unchanged {health0:F0}->{pl.Vitals.Health:F0}");
            var standDist = new Vector2(pl.transform.position.x - bed.VisualPosition.x, pl.transform.position.z - bed.VisualPosition.z).magnitude;
            Check(standDist > 0.8f && standDist < 2.5f && !Physics.CheckCapsule(pl.transform.position + Vector3.up * 0.5f, pl.transform.position + Vector3.up * 1.5f, 0.25f, ~(1 << pl.gameObject.layer), QueryTriggerInteraction.Ignore), $"woke beside the bed on free ground ({standDist:F2} m)");
            if (skip.HasValue) Log.AppendLine($"- catch-up: {skip.Value.Steps} steps in {skip.Value.HostMilliseconds:F1} ms on the host");
            if (crop != null)
                Check(crop.Output.CountOf(ctx.Database.Items.GetId("wheat")) == 3 && seeds0 == 1, $"crop plot grew overnight (1 seed -> {crop.Output.CountOf(ctx.Database.Items.GetId("wheat"))} wheat, {crop.Output.CountOf(ctx.Database.Items.GetId("wheat_seeds"))} seeds), no more than the seed allows");
            Check(!st.Lit && st.Input.CountOf(ctx.Database.Items.GetId("stick")) == 0, $"standing torch burned its {stSticks0} sticks overnight and went out (fuel {stFuel0:F0}s -> {st.FuelRemaining:F0}s)");
            Check(!Rules.CanSleepAt(server.WorldTime), "a second request now is refused (no double skip)");
            Face(pl, new Vector3(cx, ctx.Generator.SurfaceHeight(cx, cz) + 0.6f, cz));
            yield return Shot(dir, "wake_0600");
            // 7. save (same safe path the game uses)
            bool saved = server.Save(out string err);
            Check(saved, "world saved after the night " + (err ?? ""));
            Log.AppendLine($"worldId={server.WorldId}");
            Log.AppendLine($"RESULT failures={_fail}");
            File.WriteAllText(Path.Combine(dir, "night_check.md"), Log.ToString());
        }

        // ------------------------------------------------------------------ two players

        public static IEnumerator SleepHost(string report)
        {
            Log.Clear(); _fail = 0;
            var ctx = GameContext.Current; var server = NetworkSession.Instance.Server;
            var net = PlayerNetwork.Local; var pl = net.Controller;
            yield return new WaitForSecondsRealtime(3f);
            DevTools.UnlockAll();
            var sp = ctx.SpawnPoint;
            int cx = Mathf.RoundToInt(sp.x) + 4, cz = Mathf.RoundToInt(sp.z) + 4;
            for (int i = 0; i < 2; i++) { foreach (var c in ctx.Database.Items.GetBuildable("bedroll").Cost) DevTools.Give(c.Item.Id, c.Count); Log.AppendLine("- place " + DevTools.Place("bedroll", cx + i * 3, cz, 0)); }
            float w = Time.realtimeSinceStartup;
            while (NetworkSession.Instance.Net.ConnectedClientsIds.Count < 2 && Time.realtimeSinceStartup - w < 120f) yield return null;
            Check(NetworkSession.Instance.Net.ConnectedClientsIds.Count == 2, "two players connected");
            yield return new WaitForSecondsRealtime(12f);
            SetHour(21.0);
            double before = server.WorldTime;
            // phase 1: the client lies down alone (1/2: no skip) and cancels
            float w1 = Time.realtimeSinceStartup; int maxSeen = 0; bool backToZero = false;
            while (Time.realtimeSinceStartup - w1 < 40f)
            {
                maxSeen = Mathf.Max(maxSeen, server.Sleep.SleepingCount);
                if (maxSeen >= 1 && server.Sleep.SleepingCount == 0) { backToZero = true; break; }
                yield return null;
            }
            Check(maxSeen == 1 && backToZero && server.Sleep.SkipsPerformed == 0, $"client alone in bed: 1/2, no skip; it got up again (cancel)");
            yield return new WaitForSecondsRealtime(4f); // let the client observe 0/2 before the host lies down
            // phase 2: host lies down, then the client
            var beds = ctx.Factory.Entities.Values.Where(e => e.Def.IsBed).OrderBy(e => e.Origin.x).ToList();
            pl.Motor.Teleport(beds[0].VisualPosition + new Vector3(0f, 0.3f, -1.2f));
            yield return new WaitForSecondsRealtime(1f);
            net.RequestSleep(beds[0].Id);
            yield return new WaitForSecondsRealtime(0.6f);
            Check(server.Sleep.SleepingCount == 1 && server.Sleep.Required == 2, $"host asleep, waiting 1/2 (HUD: '{HudController.Instance?.SleepStatusText?.Replace("\n", " / ")}')");
            yield return Shot(Path.GetDirectoryName(report), "mp_host_waiting");
            float w2 = Time.realtimeSinceStartup;
            while (server.Sleep.SkipsPerformed == 0 && Time.realtimeSinceStartup - w2 < 60f) yield return null;
            Check(server.Sleep.SkipsPerformed == 1, $"night skipped exactly once when both slept (skips {server.Sleep.SkipsPerformed})");
            yield return new WaitForSecondsRealtime(6f);
            Check(server.Sleep.SkipsPerformed == 1, "no duplicate skip afterwards");
            Check(!net.Sleeping, "host awake");
            Log.AppendLine($"host: worldTime {before:F1} -> {server.WorldTime:F1}, day {Rules.Day(before)} -> {Rules.Day(server.WorldTime)}");
            Log.AppendLine($"hostHour={Rules.Hour(server.WorldTime):F1} hostDay={Rules.Day(server.WorldTime)}");
            Log.AppendLine($"RESULT failures={_fail}");
            File.WriteAllText(report, Log.ToString());
            yield return new WaitForSecondsRealtime(10f);
        }

        public static IEnumerator SleepJoin(string report)
        {
            Log.Clear(); _fail = 0;
            var ctx = GameContext.Current;
            var net = PlayerNetwork.Local; var pl = net.Controller;
            float w = Time.realtimeSinceStartup;
            while (!SessionServer.Rules.CanSleepAt(ctx.WorldTime) && Time.realtimeSinceStartup - w < 90f) yield return null;
            yield return new WaitForSecondsRealtime(1f);
            var ws = WorldSync.Instance;
            var beds = ctx.Factory.Entities.Values.Where(e => e.Def.IsBed).OrderBy(e => e.Origin.x).ToList();
            Check(beds.Count == 2, "client sees both bedrolls");
            pl.Motor.Teleport(beds[1].VisualPosition + new Vector3(0f, 0.3f, -1.2f));
            yield return new WaitForSecondsRealtime(1.2f);
            SleepResult last = SleepResult.NotABed;
            System.Action<SleepResult> h = r => last = r;
            PlayerNetwork.SleepReply += h;
            net.RequestSleep(beds[1].Id);
            net.RequestSleep(beds[1].Id); // duplicate message: no effect
            yield return new WaitForSecondsRealtime(1.2f);
            Check(net.Sleeping && ws.SleepersNow.Value == 1 && ws.SleepersNeeded.Value == 2, $"client in bed alone: {ws.SleepersNow.Value}/{ws.SleepersNeeded.Value} (HUD: '{HudController.Instance?.SleepStatusText?.Replace("\n", " / ")}')");
            yield return Shot(Path.GetDirectoryName(report), "mp_client_waiting");
            net.RequestGetUp();
            yield return new WaitForSecondsRealtime(1.2f);
            Check(!net.Sleeping && ws.SleepersNow.Value == 0, "client got up (cancel)");
            // wait for the host to lie down, then sleep
            float w1 = Time.realtimeSinceStartup;
            while (ws.SleepersNow.Value < 1 && Time.realtimeSinceStartup - w1 < 40f) yield return null;
            Check(ws.SleepersNow.Value == 1, "client sees the host asleep (1/2)");
            net.RequestSleep(beds[0].Id); // the host's bed
            yield return new WaitForSecondsRealtime(0.8f);
            Check(last == SleepResult.BedTaken || last == SleepResult.TooFarFromBed, $"cannot use the occupied / distant bed ({last})");
            double before = ctx.WorldTime; bool woke = false; double skipped = 0; bool mine = false;
            System.Action<double, int, bool> onWake = (s, d, m) => { woke = true; skipped = s; mine = m; };
            WorldSync.WokeUp += onWake;
            net.RequestSleep(beds[1].Id);
            float w2 = Time.realtimeSinceStartup;
            while (!woke && Time.realtimeSinceStartup - w2 < 30f) yield return null;
            yield return new WaitForSecondsRealtime(2f);
            WorldSync.WokeUp -= onWake; PlayerNetwork.SleepReply -= h;
            Check(woke && mine, $"client woke with the host (skipped {skipped:F0} s)");
            Check(!net.Sleeping, "client awake");
            double hour = SessionServer.Rules.Hour(ctx.WorldTime);
            Check(System.Math.Abs(hour - 6.0) < 0.15, $"client clock at 06:00 (hour {hour:F2}, read 2 s after waking)");
            Log.AppendLine($"client: worldTime {before:F1} -> {ctx.WorldTime:F1}");
            Log.AppendLine($"clientHour={hour:F1} clientDay={SessionServer.Rules.Day(ctx.WorldTime)}");
            Log.AppendLine($"RESULT failures={_fail}");
            File.WriteAllText(report, Log.ToString());
        }
    }
}
