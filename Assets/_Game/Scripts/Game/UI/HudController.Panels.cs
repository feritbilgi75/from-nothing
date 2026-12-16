using System.Collections.Generic;
using System.Linq;
using FromNothing.Items;
using FromNothing.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace FromNothing.Game
{
    public sealed partial class HudController
    {
        private VisualElement _buildPanel, _buildGrid, _buildTabs, _inspectPanel, _inspectBody, _overviewPanel, _overviewBody, _handbookPanel;
        private Label _inspectTitle, _inspectStatus;
        private VisualElement _inspectProgress;
        private BuildCategory _buildCategory = BuildCategory.Structure;
        private Entity _inspected;
        private float _overviewTimer;

        public bool AnyPanelOpen => IsOpen(_buildPanel) || IsOpen(_inspectPanel) || IsOpen(_overviewPanel) || IsOpen(_handbookPanel);
        private static bool IsOpen(VisualElement e) => e != null && !e.ClassListContains("fn-hidden");

        private void SetPanel(VisualElement panel, bool open)
        {
            if (panel == null || IsOpen(panel) == open) return;
            Toggle(panel, open);
            if (open) { UiState.Push(); Context?.Audio?.PlayUi(SfxId.UiOpen); }
            else { UiState.Pop(); Context?.Audio?.PlayUi(SfxId.UiClose); }
        }

        public void CloseAllPanels()
        {
            SetPanel(_buildPanel, false);
            SetPanel(_inspectPanel, false);
            SetPanel(_overviewPanel, false);
            SetPanel(_handbookPanel, false);
            if (_inspected != null) { _inspected = null; _player?.Net.RequestInspect(0); }
        }

        private void BuildPanels()
        {
            // ---------------- build menu
            _buildPanel = Add(_root, new VisualElement(), "fn-overlay", "fn-hidden");
            var bcard = Add(_buildPanel, new VisualElement(), "fn-panel", "fn-wide-card");
            var head = Add(bcard, new VisualElement(), "fn-row");
            Add(head, new Label("Construction"), "fn-h2", "fn-grow");
            Add(head, new Label("R rotate · LMB place · RMB cancel · hold X to deconstruct"), "fn-muted");
            _buildTabs = Add(bcard, new VisualElement(), "fn-tabs");
            foreach (BuildCategory c in System.Enum.GetValues(typeof(BuildCategory)))
            {
                var cat = c;
                var tab = MakeButton(_buildTabs, Pretty(c.ToString()), () => { _buildCategory = cat; RefreshBuildMenu(); }, "fn-tab", "fn-button-small");
                tab.userData = c;
            }
            _buildGrid = Add(bcard, new ScrollView(), "fn-build-grid");

            // ---------------- inspect
            _inspectPanel = Add(_root, new VisualElement(), "fn-overlay", "fn-hidden");
            var icard = Add(_inspectPanel, new VisualElement(), "fn-panel", "fn-wide-card");
            var ihead = Add(icard, new VisualElement(), "fn-row");
            _inspectTitle = Add(ihead, new Label(""), "fn-h2", "fn-grow");
            MakeButton(ihead, "Close", CloseAllPanels, "fn-button-secondary", "fn-button-small");
            _inspectStatus = Add(icard, new Label(""), "fn-label");
            var prog = Add(icard, new VisualElement(), "fn-bar");
            _inspectProgress = Add(prog, new VisualElement(), "fn-bar-fill", "fn-bar-fill--progress");
            _inspectBody = Add(icard, new ScrollView(), "fn-inspect-body");

            // ---------------- production overview
            _overviewPanel = Add(_root, new VisualElement(), "fn-overlay", "fn-hidden");
            var ocard = Add(_overviewPanel, new VisualElement(), "fn-panel", "fn-wide-card");
            var ohead = Add(ocard, new VisualElement(), "fn-row");
            Add(ohead, new Label("Production Overview"), "fn-h2", "fn-grow");
            MakeButton(ohead, "Close", CloseAllPanels, "fn-button-secondary", "fn-button-small");
            _overviewBody = Add(ocard, new ScrollView(), "fn-inspect-body");

            BuildHandbook();
        }

        private static string Pretty(string s)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++) { if (i > 0 && char.IsUpper(s[i])) sb.Append(' '); sb.Append(s[i]); }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ build menu

        public void ToggleBuildMenu()
        {
            if (_player == null) return;
            bool open = !IsOpen(_buildPanel);
            CloseAllPanels();
            if (_inventoryOpen) SetInventory(false);
            if (open) { RefreshBuildMenu(); SetPanel(_buildPanel, true); }
        }

        private void RefreshBuildMenu()
        {
            _buildGrid.Clear();
            foreach (var t in _buildTabs.Children()) t.EnableInClassList("fn-tab--active", (BuildCategory)t.userData == _buildCategory);
            var db = Context.Database.Items;
            var inv = _player.Net.Inventory;
            foreach (var b in db.Buildables)
            {
                if (b == null || b.Category != _buildCategory) continue;
                bool unlocked = Context.Progression == null || Context.Progression.IsUnlocked(b.RequiredTech);
                var card = Add(_buildGrid, new VisualElement(), "fn-build-card");
                if (!unlocked) card.AddToClassList("fn-build-card--locked");
                var icon = Add(card, new VisualElement(), "fn-build-icon");
                if (b.Icon != null) icon.style.backgroundImage = new StyleBackground(b.Icon);
                Add(card, new Label(b.DisplayName), "fn-recipe-name");
                if (!unlocked)
                {
                    var tech = db.GetTech(b.RequiredTech);
                    Add(card, new Label("Requires: " + (tech != null ? tech.DisplayName : b.RequiredTech)), "fn-muted");
                    continue;
                }
                var costs = Add(card, new VisualElement(), "fn-recipe-inputs");
                bool afford = true;
                foreach (var c in b.Cost)
                {
                    int have = inv.CountOf(db.GetId(c.Item));
                    var chip = Add(costs, new VisualElement(), "fn-ingredient");
                    var ii = Add(chip, new VisualElement(), "fn-ingredient-icon");
                    if (c.Item.Icon != null) ii.style.backgroundImage = new StyleBackground(c.Item.Icon);
                    Add(chip, new Label($"{have}/{c.Count}"), "fn-ingredient-text");
                    if (have < c.Count) { chip.AddToClassList("fn-ingredient--missing"); afford = false; }
                }
                if (!afford) card.AddToClassList("fn-build-card--poor");
                var def = b;
                card.RegisterCallback<PointerDownEvent>(_ =>
                {
                    Context.Audio?.PlayUi(SfxId.UiClick);
                    SetPanel(_buildPanel, false);
                    _player.Builder.Select(def);
                });
                card.RegisterCallback<PointerEnterEvent>(_ => SetTooltip(def.DisplayName, def.Description, card.worldBound));
                card.RegisterCallback<PointerLeaveEvent>(_ => HideTooltip());
            }
        }

        // ------------------------------------------------------------------ inspect

        public void OpenInspect(Entity e)
        {
            if (_player == null || e == null) return;
            if (e.Def.IsMonitor) { ToggleOverview(); return; }
            CloseAllPanels();
            _inspected = e;
            _player.Net.RequestInspect(e.Id);
            RebuildInspect();
            SetPanel(_inspectPanel, true);
        }

        private readonly List<SlotView> _inspectIn = new List<SlotView>();
        private readonly List<SlotView> _inspectOut = new List<SlotView>();

        private void RebuildInspect()
        {
            var e = _inspected;
            if (e == null) return;
            var db = Context.Database.Items;
            _inspectBody.Clear();
            _inspectIn.Clear(); _inspectOut.Clear(); _inspectPack.Clear();
            _inspectTitle.text = e.Def.DisplayName;
            Add(_inspectBody, new Label(e.Def.Description), "fn-muted");

            // Crafting stations: craft on the station itself, every recipe with what it needs.
            int automationFrom = -1;
            if (e.Def.Category == BuildCategory.Station && !string.IsNullOrEmpty(e.Def.Machine.RecipeCategory))
            {
                var list = UnlockedRecipes(e.Def.Machine.RecipeCategory, true);
                Add(_inspectBody, new Label(e.Def.Machine.BurnsFuel
                    ? "Craft here: uses materials from your pack and burns fuel from your pack (sticks, logs, charcoal, coal)."
                    : "Craft here: uses materials from your pack."), "fn-label");
                if (list.Count == 0) Add(_inspectBody, new Label("Nothing to make here yet: discover more in the Handbook (H)."), "fn-muted");
                foreach (int i in list) AddRecipeRow(_inspectBody, i, true);
                RefreshRecipeRows(_inspectBody);
                automationFrom = _inspectBody.childCount;
            }

            int inSlots = Mathf.Max(e.Def.StorageSlots, e.Def.Machine.InputSlots);
            if (inSlots > 0)
            {
                Add(_inspectBody, new Label(e.IsMachine ? "Input (click a pack item below to insert)" : "Storage"), "fn-label");
                var grid = Add(_inspectBody, new VisualElement(), "fn-grid");
                for (int i = 0; i < inSlots; i++) { var sv = MakeMiniSlot(grid, i); int idx = i; sv.Root.RegisterCallback<PointerDownEvent>(_ => _player.Net.RequestTake(false, idx)); _inspectIn.Add(sv); }
            }
            if (e.Def.Machine.OutputSlots > 0)
            {
                Add(_inspectBody, new Label("Output (click to take)"), "fn-label");
                var grid = Add(_inspectBody, new VisualElement(), "fn-grid");
                for (int i = 0; i < e.Def.Machine.OutputSlots; i++) { var sv = MakeMiniSlot(grid, i); int idx = i; sv.Root.RegisterCallback<PointerDownEvent>(_ => _player.Net.RequestTake(true, idx)); _inspectOut.Add(sv); }
            }
            if (inSlots > 0)
            {
                Add(_inspectBody, new Label("Your pack (click to insert one stack)"), "fn-label");
                var grid = Add(_inspectBody, new VisualElement(), "fn-grid");
                for (int i = 0; i < SessionServer.InventorySlots; i++)
                {
                    var sv = MakeMiniSlot(grid, i);
                    int idx = i;
                    sv.Root.RegisterCallback<PointerDownEvent>(ev => _player.Net.RequestPut(idx, ev.button == 1 ? 1 : 999));
                    sv.Root.userData = "pack";
                    _inspectPack.Add(sv);
                }
            }

            if (e.IsMachine)
            {
                var recipes = new List<(int index, RecipeDefinition def)>();
                for (int i = 0; i < db.Recipes.Count; i++)
                {
                    var r = db.Recipes[i];
                    if (r != null && r.MachineCategory == e.Def.Machine.RecipeCategory && (Context.Progression == null || Context.Progression.IsUnlocked(r.RequiredTech))) recipes.Add((i, r));
                }
                var names = new List<string> { "Automatic (first possible)" };
                names.AddRange(recipes.Select(r => RecipeLabel(r.def)));
                int current = recipes.FindIndex(r => r.index == e.SelectedRecipe) + 1;
                var dd = Add(_inspectBody, new DropdownField("Recipe", names, Mathf.Max(0, current)), "fn-field");
                dd.RegisterValueChangedCallback(_ => _player.Net.RequestSetRecipe(dd.index <= 0 ? -1 : recipes[dd.index - 1].index));
            }

            if (e.Def.Transport == TransportRole.Filter || e.Def.Transport == TransportRole.Inserter)
            {
                var items = db.Items.Where(i => i != null).ToList();
                var names = new List<string> { "Any item" };
                names.AddRange(items.Select(i => i.DisplayName));
                int cur = e.FilterItem == 0 ? 0 : items.IndexOf(db.Get(e.FilterItem)) + 1;
                var dd = Add(_inspectBody, new DropdownField(e.Def.Transport == TransportRole.Filter ? "Sort to the left" : "Only move", names, Mathf.Max(0, cur)), "fn-field");
                dd.RegisterValueChangedCallback(_ => _player.Net.RequestSetFilter(dd.index <= 0 ? 0 : db.GetId(items[dd.index - 1])));
            }

            if (e.Def.IsController) BuildRuleEditor(e);

            // Pick the piece back up: refunds its cost and returns what is inside.
            ulong pickId = e.Id;
            MakeButton(_inspectBody, "Pick up (refund materials) · or hold X while looking at it", () => { _player.Net.RequestRemove(pickId); CloseAllPanels(); });

            var toggle = Add(_inspectBody, new Toggle("Enabled") { value = e.Enabled }, "fn-toggle");
            toggle.RegisterValueChangedCallback(ev => _player.Net.RequestSetEnabled(ev.newValue));
            if (automationFrom >= 0)
            {
                // Slots and recipe choice for belts/inserters stay available, folded away.
                var moved = _inspectBody.Children().Skip(automationFrom).ToList();
                var fold = new Foldout { text = "Automation (belts & inserters)", value = false };
                fold.AddToClassList("fn-label");
                foreach (var m in moved) fold.Add(m);
                _inspectBody.Add(fold);
            }
            RefreshInspect();
        }

        private readonly List<SlotView> _inspectPack = new List<SlotView>();

        private string RecipeLabel(RecipeDefinition r)
        {
            string ins = string.Join(" + ", r.Inputs.Select(i => $"{i.Count} {i.Item.DisplayName}"));
            if (!r.FluidInput.IsEmpty) ins += (ins.Length > 0 ? " + " : "") + $"{r.FluidInput.Liters:0} L {r.FluidInput.Fluid}";
            string outs = string.Join(" + ", r.Outputs.Select(i => $"{i.Count} {i.Item.DisplayName}"));
            if (!r.FluidOutput.IsEmpty) outs += (outs.Length > 0 ? " + " : "") + $"{r.FluidOutput.Liters:0} L {r.FluidOutput.Fluid}";
            return $"{r.DisplayName}: {ins} → {outs} ({r.CraftSeconds:0.#}s)";
        }

        private SlotView MakeMiniSlot(VisualElement parent, int index)
        {
            var root = Add(parent, new VisualElement(), "fn-slot", "fn-slot--mini");
            var sv = new SlotView { Index = index, Root = root };
            sv.Icon = Add(root, new VisualElement { pickingMode = PickingMode.Ignore }, "fn-slot-icon");
            sv.Fallback = Add(root, new Label("") { pickingMode = PickingMode.Ignore }, "fn-slot-fallback");
            sv.Count = Add(root, new Label("") { pickingMode = PickingMode.Ignore }, "fn-slot-count");
            sv.Durability = Add(root, new VisualElement { pickingMode = PickingMode.Ignore }, "fn-slot-durability");
            sv.DurabilityFill = Add(sv.Durability, new VisualElement { pickingMode = PickingMode.Ignore }, "fn-slot-durability-fill");
            return sv;
        }

        private void RefreshInspect()
        {
            if (_inspected == null || _player == null) return;
            var db = Context.Database.Items;
            var inIn = _player.Net.InspectInput; var inOut = _player.Net.InspectOutput;
            for (int i = 0; i < _inspectIn.Count; i++) FillSlot(_inspectIn[i], inIn != null && i < inIn.SlotCount ? inIn[i] : default, db);
            for (int i = 0; i < _inspectOut.Count; i++) FillSlot(_inspectOut[i], inOut != null && i < inOut.SlotCount ? inOut[i] : default, db);
            for (int i = 0; i < _inspectPack.Count; i++) FillSlot(_inspectPack[i], _player.Net.Inventory[i], db);
        }

        private string StatusText(Entity e)
        {
            var f = Context.Factory;
            var parts = new List<string> { Pretty(e.Status.ToString()) };
            if (e.Def.Mechanical != MechanicalRole.None && e.MechNet >= 0 && e.MechNet < f.MechNetworks.Count)
            {
                var n = f.MechNetworks[e.MechNet];
                parts.Add($"Shaft network: {n.Supply * n.LossFactor:0.#}/{n.Demand:0.#} kW, {e.Rpm:0} rpm{(n.Jammed ? " — JAMMED (conflicting gear ratios)" : "")}");
            }
            else if (e.Def.Mechanical == MechanicalRole.Consumer) parts.Add("Needs a shaft connection to a mechanical generator");
            if (e.Def.Electrical != ElectricalRole.None && e.ElecNet >= 0 && e.ElecNet < f.ElecNetworks.Count)
            {
                var n = f.ElecNetworks[e.ElecNet];
                parts.Add($"Grid: {n.Generation:0.#} kW generated / {n.Demand:0.#} kW demand · storage {n.BatteryCharge:0}/{n.BatteryCapacity:0} kJ");
            }
            else if (e.Def.Electrical == ElectricalRole.Consumer) parts.Add("Not connected to a power grid (place a pole nearby)");
            if (e.Def.FluidCapacity > 0f) parts.Add($"Fluid: {e.FluidIn + e.FluidOut:0} / {e.Def.FluidCapacity:0} L {(e.FluidInType ?? e.FluidOutType ?? "")}");
            if (e.Def.Electrical == ElectricalRole.Battery) parts.Add($"Charge {e.BatteryCharge:0}/{e.Def.BatteryCapacity:0} kJ");
            if (e.Def.EmitsLight)
            {
                // light burns at Light.FuelRate: show in-game hours of light left (50 real s = 1 in-game hour)
                float hours = e.Def.Light.FuelRate > 0f ? e.FuelRemaining / e.Def.Light.FuelRate / (GameContext.DayLengthSeconds / 24f) : 0f;
                parts.Add(!e.Enabled ? "Put out (switch on to relight)" : e.Lit ? $"Burning · about {hours:0.0} in-game hours of light left in the flame (more fuel in the slots)" : "Out of fuel: add sticks or logs");
            }
            else if (e.Def.Machine.BurnsFuel) parts.Add(e.FuelRemaining > 0f ? $"Burning: {e.FuelRemaining:0}s left" : "Add fuel (logs, charcoal, coal)");
            if (e.Def.Category == BuildCategory.Farming && e.EnvironmentFactor < 1f) parts.Add("Not irrigated: grows at 45% speed (build near water or pipe water in)");
            return string.Join("  ·  ", parts);
        }

        // ------------------------------------------------------------------ logic rule editor

        private void BuildRuleEditor(Entity c)
        {
            var f = Context.Factory;
            var nearby = f.Entities.Values.Where(x => x != c && (x.VisualPosition - c.VisualPosition).sqrMagnitude < 40f * 40f).OrderBy(x => (x.VisualPosition - c.VisualPosition).sqrMagnitude).Take(40).ToList();
            var names = nearby.Select(x => $"{x.Def.DisplayName} #{x.Id} ({(x.VisualPosition - c.VisualPosition).magnitude:0}m)").ToList();
            var rule = c.Rule ?? new ControllerRule();
            Add(_inspectBody, new Label("Controller rule  —  IF condition THEN switch targets"), "fn-label");
            var metrics = System.Enum.GetNames(typeof(LogicMetric)).Select(Pretty).ToList();
            var srcA = Add(_inspectBody, new DropdownField("Sensor A", names, Mathf.Max(0, nearby.FindIndex(x => x.Id == rule.SourceA))), "fn-field");
            var mA = Add(_inspectBody, new DropdownField("Reads", metrics, (int)rule.MetricA), "fn-field");
            var cA = Add(_inspectBody, new DropdownField("Is", new List<string> { "greater than", "less than" }, (int)rule.CompareA), "fn-field");
            var tA = Add(_inspectBody, new Slider("Threshold", 0f, 1f) { value = Mathf.Clamp01(rule.ThresholdA), showInputField = true }, "fn-slider");
            var comb = Add(_inspectBody, new DropdownField("Combine", new List<string> { "Single condition", "AND", "OR", "XOR" }, (int)rule.Combine), "fn-field");
            var srcB = Add(_inspectBody, new DropdownField("Sensor B", names, Mathf.Max(0, nearby.FindIndex(x => x.Id == rule.SourceB))), "fn-field");
            var mB = Add(_inspectBody, new DropdownField("Reads", metrics, (int)rule.MetricB), "fn-field");
            var cB = Add(_inspectBody, new DropdownField("Is", new List<string> { "greater than", "less than" }, (int)rule.CompareB), "fn-field");
            var tB = Add(_inspectBody, new Slider("Threshold", 0f, 1f) { value = Mathf.Clamp01(rule.ThresholdB), showInputField = true }, "fn-slider");
            var act = Add(_inspectBody, new DropdownField("Then", new List<string> { "ENABLE targets while true", "DISABLE targets while true" }, (int)rule.Action), "fn-field");
            Add(_inspectBody, new Label("Targets"), "fn-label");
            var targetBox = Add(_inspectBody, new VisualElement(), "fn-target-list");
            var toggles = new List<(Toggle t, ulong id)>();
            foreach (var x in nearby.Take(16))
            {
                var t = Add(targetBox, new Toggle($"{x.Def.DisplayName} #{x.Id}") { value = rule.Targets.Contains(x.Id) }, "fn-toggle");
                toggles.Add((t, x.Id));
            }
            Add(_inspectBody, new Label("Ratios use 0–1 (e.g. 0.9 = 90% full). Item count / working read raw values."), "fn-hint");
            MakeButton(_inspectBody, "Apply Rule", () =>
            {
                if (nearby.Count == 0) { ShowToast("Build machines nearby first.", ToastKind.Warning); return; }
                var r = new ControllerRule
                {
                    SourceA = nearby[Mathf.Clamp(srcA.index, 0, nearby.Count - 1)].Id, MetricA = (LogicMetric)mA.index, CompareA = (LogicCompare)cA.index, ThresholdA = tA.value,
                    Combine = (LogicCombine)comb.index,
                    SourceB = nearby[Mathf.Clamp(srcB.index, 0, nearby.Count - 1)].Id, MetricB = (LogicMetric)mB.index, CompareB = (LogicCompare)cB.index, ThresholdB = tB.value,
                    Action = (LogicAction)act.index,
                };
                foreach (var (t, id) in toggles) if (t.value) r.Targets.Add(id);
                _player.Net.RequestSetRule(r);
                c.Rule = r;
            });
        }

        // ------------------------------------------------------------------ production overview

        public void ToggleOverview()
        {
            if (_player == null) return;
            bool open = !IsOpen(_overviewPanel);
            CloseAllPanels();
            if (open) { RefreshOverview(); SetPanel(_overviewPanel, true); }
        }

        private void RefreshOverview()
        {
            var f = Context.Factory;
            var db = Context.Database.Items;
            _overviewBody.Clear();
            if (f == null) return;
            bool host = Session.Server != null;
            Add(_overviewBody, new Label(host ? "Live data from the host simulation." : "Client view: machine states are replicated; detailed rates are tracked on the host."), "fn-muted");

            Add(_overviewBody, new Label("Power"), "fn-h2");
            for (int i = 0; i < f.MechNetworks.Count; i++)
            {
                var n = f.MechNetworks[i];
                Add(_overviewBody, new Label($"Shaft network {i + 1}: {n.Supply * n.LossFactor:0.#} kW available, {n.Demand:0.#} kW demand, satisfaction {n.Satisfaction:P0}{(n.Jammed ? " — JAMMED" : "")}"), "fn-label");
            }
            for (int i = 0; i < f.ElecNetworks.Count; i++)
            {
                var n = f.ElecNetworks[i];
                Add(_overviewBody, new Label($"Grid {i + 1}: {n.Generation:0.#} kW generated, {n.Demand:0.#} kW demand, {n.Satisfaction:P0} satisfied, batteries {n.BatteryCharge:0}/{n.BatteryCapacity:0} kJ"), "fn-label");
            }
            if (f.MechNetworks.Count == 0 && f.ElecNetworks.Count == 0) Add(_overviewBody, new Label("No power networks yet."), "fn-muted");

            Add(_overviewBody, new Label("Machines"), "fn-h2");
            var byStatus = f.Entities.Values.Where(e => e.IsMachine || e.Def.Extractor != ExtractorKind.None).GroupBy(e => e.Status).OrderByDescending(g => g.Count());
            foreach (var g in byStatus) Add(_overviewBody, new Label($"{Pretty(g.Key.ToString())}: {g.Count()}"), "fn-label");
            var shortages = f.Entities.Values.Where(e => e.Status == MachineStatus.MissingInputs || e.Status == MachineStatus.NoPower || e.Status == MachineStatus.NoFuel || e.Status == MachineStatus.OutputBlocked)
                .GroupBy(e => e.Def.DisplayName + " — " + Pretty(e.Status.ToString())).Take(12);
            foreach (var g in shortages) Add(_overviewBody, new Label($"⚠ {g.Key} ×{g.Count()}"), "fn-warning");

            if (host)
            {
                Add(_overviewBody, new Label("Items per minute (last 60 s)"), "fn-h2");
                foreach (int item in f.Stats.TrackedItems.OrderByDescending(i => f.Stats.ProducedPerMinute(i)).Take(24))
                {
                    var d = db.Get(item);
                    if (d == null) continue;
                    Add(_overviewBody, new Label($"{d.DisplayName}: +{f.Stats.ProducedPerMinute(item):0} produced / −{f.Stats.ConsumedPerMinute(item):0} consumed"), "fn-label");
                }
                Add(_overviewBody, new Label($"Items moved by logistics: {f.Stats.ItemsTransported} · Logic switches: {f.Stats.LogicSwitches}"), "fn-muted");
                var stored = new Dictionary<int, int>();
                foreach (var e in f.Entities.Values)
                {
                    if (e.Def.Category != BuildCategory.Storage || e.Input == null) continue;
                    for (int i = 0; i < e.Input.SlotCount; i++) { var s = e.Input[i]; if (!s.IsEmpty) { stored.TryGetValue(s.ItemId, out int n); stored[s.ItemId] = n + s.Count; } }
                }
                if (stored.Count > 0)
                {
                    Add(_overviewBody, new Label("Storage levels"), "fn-h2");
                    foreach (var kv in stored.OrderByDescending(k => k.Value).Take(20)) Add(_overviewBody, new Label($"{db.Get(kv.Key)?.DisplayName}: {kv.Value}"), "fn-label");
                }
            }
        }

        // ------------------------------------------------------------------ per-frame HUD extras

        private void UpdatePanels()
        {
            if (_inspected != null && IsOpen(_inspectPanel))
            {
                if (Context.Factory == null || !Context.Factory.TryGet(_inspected.Id, out var e)) { CloseAllPanels(); return; }
                // Hand-crafting stations: the automation status ("Missing Inputs") only confuses; hide it.
                bool station = e.Def.Category == BuildCategory.Station;
                Toggle(_inspectStatus, !station);
                Toggle(_inspectProgress.parent, !station);
                _inspectStatus.text = StatusText(e);
                _inspectProgress.style.width = Length.Percent(Mathf.Clamp01(e.Progress) * 100f);
            }
            if (IsOpen(_overviewPanel))
            {
                _overviewTimer += Time.deltaTime;
                if (_overviewTimer > 1f) { _overviewTimer = 0f; RefreshOverview(); }
            }
        }

        private void UpdateHudExtras()
        {
            UpdateObjective();
            float tod = Context.TimeOfDay;
            int minutes = (int)(tod * 24f * 60f);
            _clock.text = $"Day {Context.DayNumber}  ·  {minutes / 60:00}:{minutes % 60:00}  ·  Age {Context.Progression?.CurrentAge ?? 1}";
            var b = _player.Builder;
            string hint = null;
            if (b.DeconstructTarget != null) hint = $"Picking up {b.DeconstructTarget.Entity.Def.DisplayName}… {b.DeconstructProgress:P0}";
            else if (b.Active) hint = b.Valid ? $"Placing {b.Selected.DisplayName} — LMB place · R rotate · RMB cancel · hold X to pick up" : $"{b.Selected.DisplayName}: {b.Reason}";
            else if (_player.Interactor.FishingState != null) hint = _player.Interactor.FishingState;
            else if (_player.Interactor.HeldHint != null) hint = _player.Interactor.HeldHint;
            _hint.text = hint ?? "";
            Toggle(_hint, hint != null);
            Toggle(_goal, Context.GoalAchieved);
        }

        public void ShowGoal()
        {
            ShowToast("Contact established! Your communication station reached the outside world.");
            Context.Audio?.PlayUi(SfxId.TechUnlocked);
        }

        private void OnTechUnlocked(TechnologyDefinition t)
        {
            var unlocks = UnlockNames(t);
            ShowToast($"Discovered: {t.DisplayName} (Age {t.Age})" + (unlocks.Count > 0 ? "\nNew: " + string.Join(", ", unlocks.Take(5)) + (unlocks.Count > 5 ? "…" : "") : ""));
            _objectiveKey = null;
            Context.Audio?.PlayUi(SfxId.TechUnlocked);
            BuildRecipeList();
            if (IsOpen(_buildPanel)) RefreshBuildMenu();
        }

        private void OnActionResult(ActionResult r, string context)
        {
            switch (r)
            {
                case ActionResult.Ok:
                    if (context == "fish") { ShowToast("+1 Fish"); Context.Audio?.PlayUi(SfxId.Pickup); }
                    else if (context == "remove") Context.Audio?.PlayUi(SfxId.Remove);
                    else if (context == "rule") ShowToast("Controller rule applied.");
                    else if (context == "torch_out") ShowToast("Your torch has burned out.", ToastKind.Warning);
                    return;
                case ActionResult.CannotAfford: ShowToast("Missing materials.", ToastKind.Warning); break;
                case ActionResult.Locked: ShowToast("Not yet discovered — see the Handbook (H).", ToastKind.Warning); break;
                case ActionResult.NoRoom: ShowToast("Not enough room in your pack.", ToastKind.Warning); break;
                case ActionResult.SupportsOthers: ShowToast("Something rests on it — remove that first.", ToastKind.Warning); break;
                case ActionResult.TooFar: ShowToast("Too far away.", ToastKind.Warning); break;
                case ActionResult.NoWater: ShowToast(context == "fishing" ? "Cast into open water." : "There's no water in it.", ToastKind.Warning); break;
                case ActionResult.NotEdible: ShowToast("You can't eat that.", ToastKind.Warning); break;
                case ActionResult.Cooldown: return;
                case ActionResult.Invalid:
                    if (context == "put") ShowToast("This machine can't use that item.", ToastKind.Warning);
                    else if (context == "torch_nofire") ShowToast("Hold the torch to a burning campfire or standing torch to light it.", ToastKind.Warning);
                    else if (context == "torch_none") ShowToast("Hold a torch to light it.", ToastKind.Warning);
                    else return;
                    break;
                default: ShowToast(Pretty(r.ToString()), ToastKind.Warning); break;
            }
            Context.Audio?.PlayUi(SfxId.Denied);
        }
    }
}
