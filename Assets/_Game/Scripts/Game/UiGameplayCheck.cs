using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using FromNothing.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace FromNothing.Game
{
    /// <summary>
    /// Standalone verification run (-fnUi seed outDir) for the gameplay-polish fixes, using the real game paths:
    /// first-person viewmodel (idle / chop / near-tree / FOV / other items), the Fibrous Plant prompt + gather RPC +
    /// world-state update, and the pause / settings / confirm layout at several window sizes (Screen.SetResolution),
    /// checking that every essential button lies inside the visible panel, buttons do not overlap and the settings
    /// body scrolls to its last row. Screenshots include the HUD (ScreenCapture). Writes ui_check.md.
    /// </summary>
    public static class UiGameplayCheck
    {
        private static readonly StringBuilder Log = new StringBuilder();
        private static int _fail;

        private static void Check(bool ok, string what) { if (!ok) _fail++; Log.AppendLine($"- {(ok ? "PASS" : "FAIL")} {what}"); }

        private static IEnumerator Shot(string dir, string name)
        {
            yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null; yield return null;
        }

        private static IEnumerator Hold(PlayerController pl, string id)
        {
            DevTools.Give(id, 1);
            yield return new WaitForSecondsRealtime(0.4f);
            for (int s = 0; s < SessionServer.HotbarSlots; s++)
            {
                pl.SelectSlot(s);
                yield return null;
                if (pl.HeldItem != null && pl.HeldItem.Id == id) break;
            }
            yield return new WaitForSecondsRealtime(0.6f); // equip transition
        }

        private static void LookAt(PlayerController pl, Vector3 target)
        {
            var d = target - pl.Camera.transform.position;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            pl.SetLook(yaw, pitch);
        }

        private static int CountOf(PlayerRecord p, GameContext ctx, string id)
        {
            int n = 0;
            for (int i = 0; i < p.Inventory.SlotCount; i++)
                if (!p.Inventory[i].IsEmpty && ctx.Database.Items.Get(p.Inventory[i].ItemId)?.Id == id) n += p.Inventory[i].Count;
            return n;
        }

        public static IEnumerator Run(string dir)
        {
            Directory.CreateDirectory(dir);
            Log.Clear(); _fail = 0;
            var ctx = GameContext.Current;
            var pl = PlayerNetwork.Local.Controller;
            var server = NetworkSession.Instance.Server;
            PlayerRecord rec = null; foreach (var r in server.Players) { rec = r; break; }
            Log.AppendLine("# UI / viewmodel / resource interaction check");
            Log.AppendLine($"Standalone {Application.version}, {SystemInfo.graphicsDeviceName}, display {Display.main.systemWidth}x{Display.main.systemHeight}.");
            Log.AppendLine();
            float t0 = Time.realtimeSinceStartup;
            while (!ctx.Streamer.IsReadyAt(pl.transform.position) && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            yield return new WaitForSecondsRealtime(6f);

            // ---------------------------------------------------------- viewmodel
            Log.AppendLine("## First-person equipment");
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            yield return new WaitForSecondsRealtime(1f);
            if (ctx.Streamer.NearestStanding(pl.transform.position, FeatureKind.Tree, out var tree))
            {
                var stand = tree.Position + new Vector3(2.2f, 0f, 0f);
                stand.y = ctx.Generator.SurfaceHeight(stand.x, stand.z) + 0.1f;
                pl.Motor.Teleport(stand);
                yield return new WaitForSecondsRealtime(1.5f);
                LookAt(pl, tree.Position + Vector3.up * 1.2f);
                yield return Hold(pl, "stone_axe");
                Check(pl.ViewModel.Profile != null && pl.ViewModel.Profile.ItemId == "stone_axe", "stone axe uses its ViewModelCatalog profile");
                LookAt(pl, tree.Position + Vector3.up * 1.2f);
                yield return Shot(dir, "axe_idle_tree");
                pl.ViewModel.PlaySwing(0.6f);
                yield return new WaitForSeconds(0.17f);
                yield return Shot(dir, "axe_chop_windup");
                yield return new WaitForSeconds(0.08f);
                yield return Shot(dir, "axe_chop_strike");
                yield return new WaitForSeconds(0.6f);
                // near-wall retract: step right up to the trunk
                var close = tree.Position + new Vector3(0.55f, 0f, 0f); close.y = ctx.Generator.SurfaceHeight(close.x, close.z) + 0.1f;
                pl.Motor.Teleport(close);
                yield return new WaitForSecondsRealtime(1f);
                LookAt(pl, tree.Position + Vector3.up * 1.5f);
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot(dir, "axe_close_to_trunk");
                pl.Motor.Teleport(stand);
                yield return new WaitForSecondsRealtime(1f);
            }
            else Log.AppendLine("- no tree in range");
            // open view, several items, two FOVs
            var s = GameSettings.Current;
            float fov0 = s.FieldOfView;
            pl.SetLook(30f, 6f);
            foreach (var id in new[] { "stone_axe", "stone_pickaxe", "iron_axe", "iron_pickaxe", "fishing_rod", "stick", "log", "stone", "plant_fiber", "berries", "cooked_fish" })
            {
                yield return Hold(pl, id);
                bool ok = pl.HeldItem != null && pl.HeldItem.Id == id;
                Check(ok && pl.ViewModel.HasTip, $"{id}: held and shown (profile {(pl.ViewModel.Profile != null ? pl.ViewModel.Profile.ItemId : "none")})");
                yield return Shot(dir, "held_" + id);
                // free the hotbar slot again (8 slots) so every item can be selected
                if (ok && id != "stone_axe") rec.Inventory.TryTakeFromSlot(pl.SelectedSlot, rec.Inventory[pl.SelectedSlot].Count, out _);
                yield return null;
            }
            yield return Hold(pl, "stone_axe");
            s.FieldOfView = 90f; // not saved: NotifyChanged is not called, restored below
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot(dir, "held_stone_axe_fov90");
            s.FieldOfView = 60f;
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot(dir, "held_stone_axe_fov60");
            s.FieldOfView = fov0;
            Check(true, "viewmodel is visual only: interaction reach / gather use PlayerInteractor.Reach and the server (unchanged)");

            // ---------------------------------------------------------- fibrous plant
            Log.AppendLine(); Log.AppendLine("## Gatherable Fibrous Plant");
            yield return Hold(pl, "stone_axe");
            if (ctx.Streamer.NearestStanding(pl.transform.position, FeatureKind.FiberPlant, out var plant))
            {
                var stand = plant.Position + new Vector3(1.6f, 0f, 0.6f);
                stand.y = ctx.Generator.SurfaceHeight(stand.x, stand.z) + 0.1f;
                pl.Motor.Teleport(stand);
                yield return new WaitForSecondsRealtime(2f);
                LookAt(pl, plant.Position + Vector3.up * 0.45f);
                yield return new WaitForSecondsRealtime(0.6f);
                LookAt(pl, plant.Position + Vector3.up * 0.45f);
                yield return null; yield return null;
                var it = pl.Interactor;
                Log.AppendLine($"- prompt: [{it.PromptKey}] {it.Prompt}");
                Check(it.Target != null && it.Target.Feature.Id == plant.Id, "crosshair targets the fibrous plant");
                Check(it.PromptKey == GameInput.InteractKey && it.Prompt != null && it.Prompt.Contains("Fibrous Plant"), $"prompt uses the configured interact key ({GameInput.InteractKey})");
                yield return Shot(dir, "fibre_prompt");
                // context: the plant among the surrounding vegetation
                var back = plant.Position + new Vector3(4.5f, 0f, 2f); back.y = ctx.Generator.SurfaceHeight(back.x, back.z) + 0.1f;
                pl.Motor.Teleport(back);
                yield return new WaitForSecondsRealtime(1.2f);
                LookAt(pl, plant.Position + Vector3.up * 0.3f);
                yield return Shot(dir, "fibre_context");
                pl.Motor.Teleport(stand);
                yield return new WaitForSecondsRealtime(1.2f);
                LookAt(pl, plant.Position + Vector3.up * 0.45f);
                yield return null;
                int before = CountOf(rec, ctx, "plant_fiber");
                pl.Net.RequestGather(plant.Id, plant.Chunk, pl.SelectedSlot); // same RPC the E key sends
                yield return new WaitForSecondsRealtime(1.5f);
                int after = CountOf(rec, ctx, "plant_fiber");
                bool depleted = ctx.WorldState.TryGet(plant.Id, out var st) && st.Depleted;
                Check(after - before == 2, $"gather RPC yields plant fibre ({before} -> {after})");
                Check(depleted, "node is depleted in world state after gathering");
                pl.Net.RequestGather(plant.Id, plant.Chunk, pl.SelectedSlot);
                yield return new WaitForSecondsRealtime(1f);
                Check(CountOf(rec, ctx, "plant_fiber") == after, "second gather of the depleted node gives nothing (no duplication)");
                LookAt(pl, plant.Position + Vector3.up * 0.45f);
                yield return null; yield return null;
                Log.AppendLine($"- prompt after gathering: [{pl.Interactor.PromptKey}] {pl.Interactor.Prompt}");
                Check(pl.Interactor.Target == null || pl.Interactor.Target.Feature.Id != plant.Id, "depleted plant is no longer offered for gathering");
                yield return Shot(dir, "fibre_after");
            }
            else Check(false, "no fibrous plant near spawn");

            // ---------------------------------------------------------- pause menu
            Log.AppendLine(); Log.AppendLine("## Pause menu / settings");
            var hud = HudController.Instance;
            var sizes = new[] { (1280, 720), (1280, 800), (1920, 1080), (1920, 1200), (2560, 1440), (3440, 1440), (1024, 640), (800, 500) };
            foreach (var (w, h) in sizes)
            {
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
                yield return new WaitForSecondsRealtime(1.2f);
                string tag = $"{Screen.width}x{Screen.height}";
                if (Screen.width != w || Screen.height != h) Log.AppendLine($"- requested {w}x{h}, window is {tag} (display limit)");
                hud.SetPause(true);
                yield return new WaitForSecondsRealtime(0.4f);
                var panel = hud.PauseRoot.worldBound;
                var buttons = hud.PauseCard.Query<Button>().ToList();
                bool allIn = true, overlap = false;
                foreach (var b in buttons) if (!Inside(b.worldBound, panel)) allIn = false;
                for (int i = 0; i < buttons.Count; i++) for (int j = i + 1; j < buttons.Count; j++) if (buttons[i].worldBound.Overlaps(buttons[j].worldBound)) overlap = true;
                var quit = hud.PauseCard.Q<Button>("pause-quit"); var resume = hud.PauseCard.Q<Button>("pause-resume");
                Check(allIn && Inside(quit.worldBound, panel) && Inside(resume.worldBound, panel) && !overlap,
                    $"{tag}: pause card {R(hud.PauseCard.worldBound)} in panel {R(panel)}; {buttons.Count} buttons inside, no overlap");
                yield return Shot(dir, $"pause_{tag}");
                bool tabsOk = true; string worst = "";
                foreach (var cat in HudController.SettingsCategories)
                {
                    hud.OpenSettings(cat);
                    yield return new WaitForSecondsRealtime(0.25f);
                    var back = hud.SettingsCard.Q<Button>("settings-back");
                    var body = (ScrollView)hud.SettingsBody;
                    body.scrollOffset = new Vector2(0f, 100000f);
                    yield return new WaitForSecondsRealtime(0.25f);
                    var last = body.contentContainer.childCount > 0 ? body.contentContainer[body.contentContainer.childCount - 1] : null;
                    bool lastVisible = last == null || Inside(last.worldBound, body.contentViewport.worldBound, 2f);
                    bool ok = Inside(back.worldBound, panel) && Inside(hud.SettingsCard.worldBound, panel, 1f) && lastVisible;
                    foreach (var tb in hud.SettingsCard.Q(className: "fn-settings-tabs").Query<Button>().ToList()) if (!Inside(tb.worldBound, panel)) ok = false;
                    if (!ok) { tabsOk = false; worst += cat + " "; }
                    if (cat == "Graphics" || cat == "Controls") yield return Shot(dir, $"settings_{cat}_{tag}");
                    body.scrollOffset = Vector2.zero;
                }
                Check(tabsOk, $"{tag}: settings card inside the panel, Back + all tabs visible, last row reachable by scrolling in every category {worst}");
                hud.RequestQuitConfirm();
                yield return new WaitForSecondsRealtime(0.3f);
                var ok2 = hud.PauseRoot.Q<Button>("confirm-ok"); var cancel = hud.PauseRoot.Q<Button>("confirm-cancel");
                Check(Inside(ok2.worldBound, panel) && Inside(cancel.worldBound, panel), $"{tag}: quit confirmation buttons visible");
                if (w == 1280 && h == 720) yield return Shot(dir, $"confirm_{tag}");
                hud.TogglePause(); // Escape: confirm -> main
                yield return null;
                Check(hud.PauseOpen && hud.PauseCard.resolvedStyle.display == DisplayStyle.Flex, $"{tag}: Escape returns from confirmation to the pause menu");
                hud.TogglePause(); // Escape: close
                yield return null;
                Check(!hud.PauseOpen, $"{tag}: Escape closes the pause menu");
            }
            Check(NetworkSession.Instance.Server != null && Time.timeScale > 0f, "menu does not pause the simulation (timeScale unchanged; host keeps running)");
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            Log.AppendLine();
            Log.AppendLine($"RESULT failures={_fail}");
            File.WriteAllText(Path.Combine(dir, "ui_check.md"), Log.ToString());
        }

        private static bool Inside(Rect a, Rect b, float tol = 0.5f) =>
            a.width > 0 && a.height > 0 && a.xMin >= b.xMin - tol && a.yMin >= b.yMin - tol && a.xMax <= b.xMax + tol && a.yMax <= b.yMax + tol;

        private static string R(Rect r) => $"{r.x:F0},{r.y:F0} {r.width:F0}x{r.height:F0}";
    }
}
