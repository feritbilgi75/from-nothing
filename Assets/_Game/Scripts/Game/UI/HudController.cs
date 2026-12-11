using System.Collections.Generic;
using System.Linq;
using FromNothing.Core;
using FromNothing.Gameplay;
using FromNothing.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace FromNothing.Game
{
    public enum ToastKind { Info, Warning, Error }

    /// <summary>
    /// All screen UI (UI Toolkit): main menu, loading, HUD, inventory + crafting, pause/settings, toasts.
    /// Pure presenter: reads replicated state and sends intentions through <see cref="PlayerNetwork"/>.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class HudController : MonoBehaviour
    {
        public static HudController Instance { get; private set; }

        public NetworkSession Session;
        public GameContext Context;

        private VisualElement _root, _menu, _loading, _hud, _inventory, _pause, _crosshair, _prompt, _nodeHealth, _nodeHealthFill;
        private Label _promptKey, _promptText, _status, _session, _heldName, _loadingText;
        private VisualElement _hotbar, _grid, _recipes, _toasts, _tooltip, _ghost;
        private VisualElement _healthFill, _staminaFill, _hungerFill, _thirstFill;
        private Label _clock, _hint, _goal;
        private TextField _seedField, _nameField, _addressField;
        private readonly List<SlotView> _hotbarSlots = new List<SlotView>();
        private readonly List<SlotView> _invSlots = new List<SlotView>();

        private PlayerController _player;
        private int _dragFrom = -1;
        private bool _inventoryOpen, _pauseOpen;
        private int _lastInventoryVersion = -1;

        private sealed class SlotView
        {
            public int Index;
            public VisualElement Root, Icon, Durability, DurabilityFill;
            public Label Count, Fallback;
        }

        // ------------------------------------------------------------------ lifecycle

        private void Awake() => Instance = this;
        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void OnEnable()
        {
            _root = GetComponent<UIDocument>().rootVisualElement;
            _root.AddToClassList("fn-root");
            _root.Clear();
            BuildMenu();
            BuildLoading();
            BuildHud();
            BuildInventory();
            BuildPause();
            BuildPanels();
            _tooltip = new VisualElement { pickingMode = PickingMode.Ignore };
            _tooltip.AddToClassList("fn-tooltip");
            _tooltip.AddToClassList("fn-hidden");
            _root.Add(_tooltip);
            _ghost = new VisualElement { pickingMode = PickingMode.Ignore };
            _ghost.AddToClassList("fn-ghost");
            _ghost.AddToClassList("fn-hidden");
            _root.Add(_ghost);
            _root.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            _root.RegisterCallback<PointerUpEvent>(OnPointerUpRoot);
            if (Session != null) Session.StatusChanged += OnStatus;
            if (Session != null) Session.SessionEnded += OnSessionEnded;
            ShowScreen(Screen.Menu);
            // Command-line automation (multiplayer testing): -fnJoin <address>
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-fnJoin")
                {
                    string addr = args[i + 1];
                    _root.schedule.Execute(() => { _addressField.value = addr; StartSession(SessionMode.Client); }).StartingIn(1500);
                }
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            // -fnScreenshot <seconds>: self-capture for automated multiplayer verification.
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-fnScreenshot" && float.TryParse(args[i + 1], out float secs))
                {
                    string path = System.IO.Path.Combine(Application.persistentDataPath, "fn_screenshot.png");
                    _root.schedule.Execute(() => { ScreenCapture.CaptureScreenshot(path); Debug.Log("[Dev] screenshot " + path); }).StartingIn((long)(secs * 1000));
                }
            ClientActionProbe.StartIfRequested();
#endif
        }

        private void OnDisable()
        {
            if (Session != null) { Session.StatusChanged -= OnStatus; Session.SessionEnded -= OnSessionEnded; }
        }

        private enum Screen { Menu, Loading, Game }

        private void ShowScreen(Screen s)
        {
            Toggle(_menu, s == Screen.Menu);
            Toggle(_loading, s == Screen.Loading);
            Toggle(_hud, s == Screen.Game);
            if (s != Screen.Game) { SetInventory(false); SetPause(false); CloseAllPanels(); }
            if (s == Screen.Menu) { UnityEngine.Cursor.lockState = CursorLockMode.None; UnityEngine.Cursor.visible = true; }
        }

        private static void Toggle(VisualElement e, bool on) { if (on) e.RemoveFromClassList("fn-hidden"); else e.AddToClassList("fn-hidden"); }

        private static T Add<T>(VisualElement parent, T child, params string[] classes) where T : VisualElement
        {
            foreach (var c in classes) child.AddToClassList(c);
            parent.Add(child);
            return child;
        }

        private Button MakeButton(VisualElement parent, string text, System.Action onClick, params string[] extra)
        {
            var b = new Button(() => { Context?.Audio?.PlayUi(SfxId.UiClick); onClick(); }) { text = text };
            b.AddToClassList("fn-button");
            foreach (var c in extra) b.AddToClassList(c);
            b.RegisterCallback<PointerEnterEvent>(_ => { if (b.enabledSelf) Context?.Audio?.PlayUi(SfxId.UiHover); });
            parent.Add(b);
            return b;
        }

        // ------------------------------------------------------------------ main menu

        private void BuildMenu() => BuildMainMenu();

        private static ulong RandomSeed() => (ulong)Random.Range(1, int.MaxValue);

        private static ulong ParseSeed(string text)
        {
            text = (text ?? "").Trim();
            if (ulong.TryParse(text, out var n)) return n;
            return StableHash.FromString(text); // any text works as a seed
        }

        private void StartSession(SessionMode mode)
        {
            PlayerIdentity.DisplayName = _nameField.value;
            bool ok;
            switch (mode)
            {
                case SessionMode.Singleplayer: ok = Session.StartSingleplayer(ParseSeed(_seedField.value)); break;
                case SessionMode.Host: ok = Session.StartHost(ParseSeed(_seedField.value), NetworkSession.DefaultPort); break;
                default:
                    PlayerPrefs.SetString("fn.join.address", _addressField.value);
                    ok = Session.StartClient(_addressField.value, NetworkSession.DefaultPort);
                    break;
            }
            if (ok) { ShowScreen(Screen.Loading); _loadingText.text = mode == SessionMode.Client ? "Connecting…" : "Shaping the coastline…"; }
        }

        private void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnStatus(string s)
        {
            if (_status != null) _status.text = s;
            if (_loadingText != null && Session.Mode == SessionMode.Client) _loadingText.text = s;
        }

        private void OnSessionEnded()
        {
            ShowScreen(Screen.Menu);
            ShowMenuPage(_menuHome);
            UiState.Reset();
        }

        // ------------------------------------------------------------------ loading

        private void BuildLoading()
        {
            _loading = Add(_root, new VisualElement(), "fn-loading");
            _loadingText = Add(_loading, new Label("Shaping the coastline…"), "fn-loading-text");
        }

        // ------------------------------------------------------------------ HUD

        private void BuildHud()
        {
            _hud = Add(_root, new VisualElement { pickingMode = PickingMode.Ignore }, "fn-hud");
            _session = Add(_hud, new Label(""), "fn-session");
            _crosshair = Add(_hud, new VisualElement { pickingMode = PickingMode.Ignore }, "fn-crosshair");

            _prompt = Add(_hud, new VisualElement { pickingMode = PickingMode.Ignore }, "fn-prompt");
            var row = Add(_prompt, new VisualElement(), "fn-prompt-row");
            _promptKey = Add(row, new Label("E"), "fn-keycap");
            _promptText = Add(row, new Label(""), "fn-prompt-text");
            _nodeHealth = Add(_prompt, new VisualElement(), "fn-node-health");
            _nodeHealthFill = Add(_nodeHealth, new VisualElement(), "fn-node-health-fill");

            var vitals = Add(_hud, new VisualElement { pickingMode = PickingMode.Ignore }, "fn-vitals");
            Add(vitals, new Label("HEALTH"), "fn-bar-label");
            _healthFill = Add(Add(vitals, new VisualElement(), "fn-bar"), new VisualElement(), "fn-bar-fill", "fn-bar-fill--health");
            Add(vitals, new Label("STAMINA"), "fn-bar-label");
            _staminaFill = Add(Add(vitals, new VisualElement(), "fn-bar"), new VisualElement(), "fn-bar-fill", "fn-bar-fill--stamina");
            Add(vitals, new Label("FOOD"), "fn-bar-label");
            _hungerFill = Add(Add(vitals, new VisualElement(), "fn-bar"), new VisualElement(), "fn-bar-fill", "fn-bar-fill--hunger");
            Add(vitals, new Label("WATER"), "fn-bar-label");
            _thirstFill = Add(Add(vitals, new VisualElement(), "fn-bar"), new VisualElement(), "fn-bar-fill", "fn-bar-fill--thirst");
            _clock = Add(_hud, new Label(""), "fn-clock");
            _hint = Add(_hud, new Label("") { pickingMode = PickingMode.Ignore }, "fn-hint-bar");
            _goal = Add(_hud, new Label("Contact established. The outside world has heard you.") { pickingMode = PickingMode.Ignore }, "fn-goal", "fn-hidden");

            var bottom = Add(_hud, new VisualElement { pickingMode = PickingMode.Ignore }, "fn-bottom");
            _heldName = Add(bottom, new Label(""), "fn-held-name");
            _hotbar = Add(bottom, new VisualElement(), "fn-hotbar");
            for (int i = 0; i < SessionServer.HotbarSlots; i++) _hotbarSlots.Add(MakeSlot(_hotbar, i, true));

            BuildObjective();
            _toasts = Add(_hud, new VisualElement { pickingMode = PickingMode.Ignore }, "fn-toasts");
        }

        private SlotView MakeSlot(VisualElement parent, int index, bool showKey)
        {
            var root = Add(parent, new VisualElement(), "fn-slot");
            var sv = new SlotView { Index = index, Root = root };
            sv.Icon = Add(root, new VisualElement { pickingMode = PickingMode.Ignore }, "fn-slot-icon");
            sv.Fallback = Add(root, new Label("") { pickingMode = PickingMode.Ignore }, "fn-slot-fallback");
            if (showKey) Add(root, new Label((index + 1).ToString()) { pickingMode = PickingMode.Ignore }, "fn-slot-key");
            sv.Count = Add(root, new Label("") { pickingMode = PickingMode.Ignore }, "fn-slot-count");
            sv.Durability = Add(root, new VisualElement { pickingMode = PickingMode.Ignore }, "fn-slot-durability");
            sv.DurabilityFill = Add(sv.Durability, new VisualElement { pickingMode = PickingMode.Ignore }, "fn-slot-durability-fill");
            root.RegisterCallback<PointerDownEvent>(e => OnSlotPointerDown(sv, e));
            root.RegisterCallback<PointerEnterEvent>(e => ShowTooltip(sv));
            root.RegisterCallback<PointerLeaveEvent>(e => HideTooltip());
            return sv;
        }

        public void BindLocalPlayer(PlayerController p)
        {
            _player = p;
            p.SelectedSlotChanged += _ => RefreshHotbarSelection();
            p.Net.GatherResult += OnGatherResult;
            p.Net.CraftResultReceived += OnCraftResult;
            p.Net.ActionResultReceived += OnActionResult;
            p.Net.InspectChanged += RefreshInspect;
            if (Context.Progression != null) Context.Progression.TechUnlocked += OnTechUnlocked;
            if (Session.Server != null) Session.Server.Notice += n => ShowToast(n);
            _lastInventoryVersion = -1;
            BuildRecipeList();
        }

        public void UnbindLocalPlayer(PlayerController p)
        {
            if (_player != p) return;
            if (p.Net != null) { p.Net.GatherResult -= OnGatherResult; p.Net.CraftResultReceived -= OnCraftResult; p.Net.ActionResultReceived -= OnActionResult; p.Net.InspectChanged -= RefreshInspect; }
            if (Context.Progression != null) Context.Progression.TechUnlocked -= OnTechUnlocked;
            _player = null;
        }

        private void Update()
        {
            if (Session == null) return;
            bool inSession = Session.Mode != SessionMode.None;
            if (!inSession) return;
            if (_player == null || !_player.Placed) { if (_loading.ClassListContains("fn-hidden")) ShowScreen(Screen.Loading); return; }
            if (_hud.ClassListContains("fn-hidden")) ShowScreen(Screen.Game);

            var inv = _player.Net != null ? _player.Net.Inventory : null;
            if (inv == null) return;
            if (inv.Version != _lastInventoryVersion)
            {
                _lastInventoryVersion = inv.Version;
                RefreshSlots(inv);
                RefreshRecipes();
                if (_inspected != null) RefreshRecipeRows(_inspectBody);
            }
            RefreshHotbarSelection();

            var it = _player.Interactor;
            bool hasPrompt = !string.IsNullOrEmpty(it.Prompt) && !UiState.BlockingMenuOpen;
            Toggle(_prompt, hasPrompt);
            if (hasPrompt)
            {
                _promptText.text = it.Prompt;
                Toggle(_promptKey, it.PromptKey != null);
                _promptKey.text = it.PromptKey ?? "";
                Toggle(_nodeHealth, it.TargetHealth01 >= 0f);
                _nodeHealthFill.style.width = Length.Percent(Mathf.Max(0f, it.TargetHealth01) * 100f);
            }
            _crosshair.EnableInClassList("fn-crosshair--active", it.Target != null);
            Toggle(_crosshair, !UiState.BlockingMenuOpen);

            _healthFill.style.width = Length.Percent(_player.Vitals.Health / _player.Vitals.MaxHealth * 100f);
            _staminaFill.style.width = Length.Percent(_player.Vitals.Stamina / _player.Vitals.MaxStamina * 100f);
            _hungerFill.style.width = Length.Percent(_player.Vitals.Hunger / _player.Vitals.MaxHunger * 100f);
            _thirstFill.style.width = Length.Percent(_player.Vitals.Thirst / _player.Vitals.MaxThirst * 100f);
            UpdateHudExtras();
            UpdatePanels();

            var held = _player.HeldItem;
            _heldName.text = held != null ? held.DisplayName : "";

            int players = Session.Net != null && Session.Net.IsServer ? Session.Net.ConnectedClientsIds.Count : -1;
            string mode = Session.Mode == SessionMode.Singleplayer ? "Singleplayer" : Session.Mode == SessionMode.Host ? $"Hosting · port {NetworkSession.DefaultPort} · {players} player(s)" : "Connected to host";
            _session.text = $"{mode}   ·   Tab: inventory & crafting   ·   Esc: menu";
        }

        private void RefreshSlots(InventoryContainer inv)
        {
            var db = Context.Database.Items;
            for (int i = 0; i < _hotbarSlots.Count; i++) FillSlot(_hotbarSlots[i], inv[i], db);
            for (int i = 0; i < _invSlots.Count; i++) FillSlot(_invSlots[i], inv[_invSlots[i].Index], db);

        }

        private static void FillSlot(SlotView sv, ItemStack s, ItemDatabase db)
        {
            var def = s.IsEmpty ? null : db.Get(s.ItemId);
            sv.Icon.style.backgroundImage = def != null && def.Icon != null ? new StyleBackground(def.Icon) : new StyleBackground(StyleKeyword.None);
            // Never show an "invisible" item: if an icon is missing, show its name instead.
            sv.Fallback.text = def != null && def.Icon == null ? def.DisplayName : "";
            sv.Count.text = s.IsEmpty || s.Count <= 1 ? "" : s.Count.ToString();
            bool showDur = def != null && def.Tool.MaxDurability > 0;
            Toggle(sv.Durability, showDur);
            if (showDur)
            {
                float k = Mathf.Clamp01(s.Durability / (float)def.Tool.MaxDurability);
                sv.DurabilityFill.style.width = Length.Percent(k * 100f);
                sv.DurabilityFill.style.backgroundColor = Color.Lerp(new Color(0.84f, 0.42f, 0.35f), new Color(0.6f, 0.72f, 0.42f), k);
            }
        }

        private void RefreshHotbarSelection()
        {
            if (_player == null) return;
            for (int i = 0; i < _hotbarSlots.Count; i++) _hotbarSlots[i].Root.EnableInClassList("fn-slot--selected", i == _player.SelectedSlot);
        }

        // ------------------------------------------------------------------ toasts

        public void ShowToast(string text, ToastKind kind = ToastKind.Info)
        {
            if (_toasts == null) return;
            var t = Add(_toasts, new Label(text), "fn-toast");
            if (kind == ToastKind.Warning) t.AddToClassList("fn-toast--warning");
            if (kind == ToastKind.Error) t.AddToClassList("fn-toast--error");
            while (_toasts.childCount > 5) _toasts.RemoveAt(0);
            t.schedule.Execute(() => t.AddToClassList("fn-toast--fade")).StartingIn(2600);
            t.schedule.Execute(() => t.RemoveFromHierarchy()).StartingIn(2900);
        }

        private void OnGatherResult(GatherStatus status, ulong node, (int item, int count)[] yields, bool toolBroke)
        {
            var db = Context.Database.Items;
            switch (status)
            {
                case GatherStatus.Damaged:
                case GatherStatus.Depleted:
                    foreach (var (item, count) in yields)
                    {
                        var def = db.Get(item);
                        if (def != null) ShowToast($"+{count}  {def.DisplayName}");
                    }
                    if (yields.Length > 0 && _player != null) Context.Audio?.PlayUi(SfxId.Pickup);
                    break;
                case GatherStatus.InventoryFull: ShowToast("Your pack is full.", ToastKind.Warning); Context.Audio?.PlayUi(SfxId.Denied); break;
                case GatherStatus.ToolRequired: ShowToast("You need the right tool for that.", ToastKind.Warning); break;
                case GatherStatus.OutOfReach: break;
                case GatherStatus.AlreadyDepleted: break;
            }
            if (toolBroke) { ShowToast("Your tool broke!", ToastKind.Error); Context.Audio?.PlayUi(SfxId.ToolBreak); }
        }

        private void OnCraftResult(CraftResult result, int recipeIndex)
        {
            var r = Context.Database.Items.GetRecipe(recipeIndex);
            switch (result)
            {
                case CraftResult.Success: ShowToast($"Crafted {r?.DisplayName}"); Context.Audio?.PlayUi(SfxId.Craft); break;
                case CraftResult.MissingInputs: ShowToast("Missing materials.", ToastKind.Warning); Context.Audio?.PlayUi(SfxId.Denied); break;
                case CraftResult.OutputFull: ShowToast("No room in your pack for that.", ToastKind.Warning); Context.Audio?.PlayUi(SfxId.Denied); break;
                case CraftResult.WrongStation: ShowToast("Stand next to the right station to craft that.", ToastKind.Warning); break;
                case CraftResult.NeedsFuel: ShowToast("This station needs fuel — carry sticks, logs or charcoal.", ToastKind.Warning); Context.Audio?.PlayUi(SfxId.Denied); break;
                default: ShowToast("Unknown recipe.", ToastKind.Error); break;
            }
        }

        // ------------------------------------------------------------------ inventory & crafting

        private void BuildInventory()
        {
            _inventory = Add(_root, new VisualElement(), "fn-overlay", "fn-hidden");
            var wrap = Add(_inventory, new VisualElement(), "fn-inventory");

            var invPanel = Add(wrap, new VisualElement(), "fn-panel", "fn-inv-panel");
            Add(invPanel, new Label("Pack"), "fn-h2");
            Add(invPanel, new Label("Hotbar"), "fn-muted");
            var hot = Add(invPanel, new VisualElement(), "fn-grid");
            for (int i = 0; i < SessionServer.HotbarSlots; i++) _invSlots.Add(MakeSlot(hot, i, true));
            Add(invPanel, new Label("Backpack"), "fn-muted").style.marginTop = 8;
            _grid = Add(invPanel, new VisualElement(), "fn-grid");
            for (int i = SessionServer.HotbarSlots; i < SessionServer.InventorySlots; i++) _invSlots.Add(MakeSlot(_grid, i, false));
            Add(invPanel, new Label("Drag to move · Right-click to split · Shift-click to quick-move"), "fn-hint");

            var craft = Add(wrap, new VisualElement(), "fn-panel", "fn-craft-panel");
            Add(craft, new Label("Crafting"), "fn-h2");
            _recipes = Add(craft, new ScrollView(ScrollViewMode.Vertical), "fn-grow");
            _recipes.style.maxHeight = 600;
        }

        private sealed class RecipeRow { public Button Craft; }

        /// <summary>
        /// Tab list: what you can build and place (stations, storage, production machines), what you craft by hand,
        /// and a read-only recipe book of everything made at a station or machine. Station recipes are crafted on
        /// the station itself (press E on it), machines work on their own once fed.
        /// </summary>
        private void BuildRecipeList()
        {
            _recipes.Clear();
            var db = Context.Database.Items;
            Add(_recipes, new Label("Furnace, workbench, kiln...: build it, walk up to it and press E to craft on it. Walls, belts, power: Build menu (B)."), "fn-recipe-hint");
            AddBuildRows(_recipes);

            var hand = UnlockedRecipes(null, true);
            if (hand.Count > 0)
            {
                Add(_recipes, new Label("Craft by hand"), "fn-recipe-section");
                foreach (int i in hand) AddRecipeRow(_recipes, i, true);
            }

            foreach (var (category, source) in RecipeSources())
            {
                var list = UnlockedRecipes(category, false);
                if (list.Count == 0) continue;
                bool station = source.Category == BuildCategory.Station;
                Add(_recipes, new Label(station ? $"Made at the {source.DisplayName}  ·  press E on it" : $"Made in the {source.DisplayName}  ·  machine, put materials in"), "fn-recipe-section");
                foreach (int i in list) AddRecipeRow(_recipes, i, false);
            }
            RefreshRecipeRows(_recipes);
        }

        /// <summary>One buildable per recipe category (the first unlocked one if any), in data order.</summary>
        private List<(string category, BuildableDefinition source)> RecipeSources()
        {
            var db = Context.Database.Items;
            var prog = Context.Progression;
            var result = new List<(string, BuildableDefinition)>();
            foreach (var b in db.Buildables)
            {
                if (b == null || string.IsNullOrEmpty(b.Machine.RecipeCategory)) continue;
                int at = result.FindIndex(x => x.Item1 == b.Machine.RecipeCategory);
                bool unlocked = prog == null || prog.IsUnlocked(b.RequiredTech);
                if (at < 0) result.Add((b.Machine.RecipeCategory, b));
                else if (unlocked && prog != null && !prog.IsUnlocked(result[at].Item2.RequiredTech)) result[at] = (b.Machine.RecipeCategory, b);
            }
            return result;
        }

        /// <summary>Unlocked recipes of a category (null = by hand). craftOnly drops fluid recipes, which need a machine.</summary>
        private List<int> UnlockedRecipes(string category, bool craftOnly)
        {
            var db = Context.Database.Items;
            var prog = Context.Progression;
            var list = new List<int>();
            for (int i = 0; i < db.Recipes.Count; i++)
            {
                var r = db.Recipes[i];
                if (r == null || (prog != null && !prog.IsUnlocked(r.RequiredTech))) continue;
                if (craftOnly && (!r.FluidInput.IsEmpty || !r.FluidOutput.IsEmpty)) continue;
                bool match = category == null ? r.Station == CraftingStation.Hand : r.Station != CraftingStation.Hand && r.MachineCategory == category;
                if (match) list.Add(i);
            }
            return list;
        }

        private void AddRecipeRow(VisualElement parent, int index, bool craftable)
        {
            var r = Context.Database.Items.Recipes[index];
            var row = Add(parent, new VisualElement(), "fn-recipe");
            var outDef = r.Outputs.Length > 0 ? r.Outputs[0].Item : null;
            var icon = Add(row, new VisualElement(), "fn-recipe-icon");
            if (outDef != null && outDef.Icon != null) icon.style.backgroundImage = new StyleBackground(outDef.Icon);
            var col = Add(row, new VisualElement(), "fn-grow");
            string outText = r.Outputs.Length > 0 && r.Outputs[0].Count > 1 ? $"{r.DisplayName} ×{r.Outputs[0].Count}" : r.DisplayName;
            Add(col, new Label(outText), "fn-recipe-name");
            var inputs = Add(col, new VisualElement(), "fn-recipe-inputs");
            foreach (var ing in r.Inputs)
            {
                var chip = Add(inputs, new VisualElement(), "fn-ingredient");
                chip.userData = ing;
                var ii = Add(chip, new VisualElement(), "fn-ingredient-icon");
                if (ing.Item != null && ing.Item.Icon != null) ii.style.backgroundImage = new StyleBackground(ing.Item.Icon);
                Add(chip, new Label(""), "fn-ingredient-text");
            }
            if (!r.FluidInput.IsEmpty) Add(col, new Label($"+ {r.FluidInput.Liters:0} L {r.FluidInput.Fluid} (piped in)"), "fn-recipe-where");
            var info = new RecipeRow();
            if (craftable) info.Craft = MakeButton(row, "Craft", () => _player?.Net.RequestCraft(index), "fn-button-small");
            row.userData = info;
            row.RegisterCallback<PointerEnterEvent>(_ => ShowRecipeTooltip(r));
            row.RegisterCallback<PointerLeaveEvent>(_ => HideTooltip());
        }

        /// <summary>
        /// Stations, storage and production machines, listed in the craft panel: "Build" closes the panel and starts
        /// placement, the cost is paid when the ghost is placed.
        /// </summary>
        private void AddBuildRows(VisualElement parent)
        {
            var db = Context.Database.Items;
            var prog = Context.Progression;
            bool header = false;
            foreach (var b in db.Buildables)
            {
                if (b == null) continue;
                bool makesThings = !string.IsNullOrEmpty(b.Machine.RecipeCategory);
                if (b.Category != BuildCategory.Station && b.Category != BuildCategory.Storage && !makesThings) continue;
                if (prog != null && !prog.IsUnlocked(b.RequiredTech)) continue;
                if (!header) { header = true; Add(parent, new Label("Build & place"), "fn-recipe-section"); }
                var row = Add(parent, new VisualElement(), "fn-recipe");
                var icon = Add(row, new VisualElement(), "fn-recipe-icon");
                if (b.Icon != null) icon.style.backgroundImage = new StyleBackground(b.Icon);
                var col = Add(row, new VisualElement(), "fn-grow");
                Add(col, new Label(b.DisplayName), "fn-recipe-name");
                var inputs = Add(col, new VisualElement(), "fn-recipe-inputs");
                foreach (var c in b.Cost)
                {
                    var chip = Add(inputs, new VisualElement(), "fn-ingredient");
                    chip.userData = c;
                    var ii = Add(chip, new VisualElement(), "fn-ingredient-icon");
                    if (c.Item != null && c.Item.Icon != null) ii.style.backgroundImage = new StyleBackground(c.Item.Icon);
                    Add(chip, new Label(""), "fn-ingredient-text");
                }
                var def = b;
                var info = new RecipeRow();
                info.Craft = MakeButton(row, "Build", () =>
                {
                    if (_player == null) return;
                    SetInventory(false);
                    _player.Builder.Select(def);
                    ShowToast($"Place the {def.DisplayName}: left click to build, R to rotate, right click to cancel.", ToastKind.Info);
                }, "fn-button-small");
                row.userData = info;
                row.RegisterCallback<PointerEnterEvent>(_ => SetTooltip(def.DisplayName, def.Description, row.worldBound));
                row.RegisterCallback<PointerLeaveEvent>(_ => HideTooltip());
            }
        }

        private void RefreshRecipes() => RefreshRecipeRows(_recipes);

        /// <summary>Updates have/need counts and enables Craft/Build buttons for every recipe row in a container.</summary>
        private void RefreshRecipeRows(VisualElement container)
        {
            if (_player == null || container == null) return;
            var inv = _player.Net.Inventory;
            var db = Context.Database.Items;
            foreach (var row in container.Query<VisualElement>(className: "fn-recipe").ToList())
            {
                if (!(row.userData is RecipeRow info)) continue;
                bool all = true;
                foreach (var chip in row.Query<VisualElement>(className: "fn-ingredient").ToList())
                {
                    var ing = (ItemAmount)chip.userData;
                    int have = inv.CountOf(db.GetId(ing.Item));
                    chip.Q<Label>().text = $"{Mathf.Min(have, 999)}/{ing.Count} {ing.Item.DisplayName}";
                    bool ok = have >= ing.Count;
                    chip.EnableInClassList("fn-ingredient--missing", !ok);
                    all &= ok;
                }
                if (info.Craft != null) info.Craft.SetEnabled(all);
            }
        }

        public void ToggleInventory()
        {
            if (_pauseOpen) return;
            SetInventory(!_inventoryOpen);
        }

        private void SetInventory(bool open)
        {
            if (open == _inventoryOpen) return;
            _inventoryOpen = open;
            Toggle(_inventory, open);
            if (open) { UiState.Push(); Context?.Audio?.PlayUi(SfxId.UiOpen); RefreshRecipes(); }
            else { UiState.Pop(); Context?.Audio?.PlayUi(SfxId.UiClose); CancelDrag(); HideTooltip(); }
        }

        private void OnSlotPointerDown(SlotView sv, PointerDownEvent e)
        {
            if (_player == null) return;
            var inv = _player.Net.Inventory;
            if (!_inventoryOpen)
            {
                if (sv.Index < SessionServer.HotbarSlots) _player.SelectSlot(sv.Index);
                return;
            }
            if (inv[sv.Index].IsEmpty) return;
            if (e.button == 1) { _player.Net.RequestSplit(sv.Index); Context.Audio?.PlayUi(SfxId.UiClick); return; }
            if (e.button == 0 && e.shiftKey) { QuickMove(sv.Index); return; }
            if (e.button != 0) return;
            _dragFrom = sv.Index;
            var def = Context.Database.Items.Get(inv[sv.Index].ItemId);
            _ghost.style.backgroundImage = def != null && def.Icon != null ? new StyleBackground(def.Icon) : new StyleBackground(StyleKeyword.None);
            Toggle(_ghost, true);
            MoveGhost(e.position);
            HideTooltip();
        }

        private void QuickMove(int from)
        {
            var inv = _player.Net.Inventory;
            var s = inv[from];
            bool toBackpack = from < SessionServer.HotbarSlots;
            int start = toBackpack ? SessionServer.HotbarSlots : 0, end = toBackpack ? SessionServer.InventorySlots : SessionServer.HotbarSlots;
            int target = -1;
            for (int i = start; i < end && target < 0; i++) if (!inv[i].IsEmpty && inv[i].ItemId == s.ItemId && inv[i].Durability == s.Durability && inv[i].Count < Context.Database.Items.GetMaxStack(s.ItemId)) target = i;
            for (int i = start; i < end && target < 0; i++) if (inv[i].IsEmpty) target = i;
            if (target >= 0) { _player.Net.RequestMove(from, target, s.Count); Context.Audio?.PlayUi(SfxId.UiClick); }
        }

        private void OnPointerMove(PointerMoveEvent e) { if (_dragFrom >= 0) MoveGhost(e.position); }

        private void MoveGhost(Vector2 p)
        {
            _ghost.style.left = p.x - 24;
            _ghost.style.top = p.y - 24;
        }

        private void OnPointerUpRoot(PointerUpEvent e)
        {
            if (_dragFrom < 0) return;
            int target = -1;
            foreach (var sv in _invSlots)
                if (sv.Root.worldBound.Contains(e.position)) { target = sv.Index; break; }
            if (target >= 0 && target != _dragFrom)
            {
                var inv = _player.Net.Inventory;
                _player.Net.RequestMove(_dragFrom, target, inv[_dragFrom].Count);
                Context.Audio?.PlayUi(SfxId.UiClick);
            }
            CancelDrag();
        }

        private void CancelDrag()
        {
            _dragFrom = -1;
            if (_ghost != null) Toggle(_ghost, false);
        }

        private void ShowTooltip(SlotView sv)
        {
            if (_player == null || !_inventoryOpen || _dragFrom >= 0) return;
            var s = _player.Net.Inventory[sv.Index];
            if (s.IsEmpty) return;
            var def = Context.Database.Items.Get(s.ItemId);
            if (def == null) return;
            string body = def.Description;
            if (def.Tool.MaxDurability > 0) body += $"\nDurability {s.Durability}/{def.Tool.MaxDurability}";
            SetTooltip(def.DisplayName, body, sv.Root.worldBound);
        }

        private void ShowRecipeTooltip(RecipeDefinition r)
        {
            var outDef = r.Outputs.Length > 0 ? r.Outputs[0].Item : null;
            if (outDef == null) return;
            SetTooltip(outDef.DisplayName, outDef.Description, new Rect(_recipes.worldBound.xMax + 8, _recipes.worldBound.y, 0, 0));
        }

        private void SetTooltip(string title, string body, Rect anchor)
        {
            _tooltip.Clear();
            Add(_tooltip, new Label(title), "fn-tooltip-title");
            Add(_tooltip, new Label(body), "fn-tooltip-body");
            _tooltip.style.left = anchor.xMax + 6;
            _tooltip.style.top = anchor.y;
            Toggle(_tooltip, true);
        }

        private void HideTooltip() { if (_tooltip != null) Toggle(_tooltip, false); }

        // ------------------------------------------------------------------ pause & settings

        private void BuildPause()
        {
            _pause = Add(_root, new VisualElement(), "fn-overlay", "fn-hidden");
            var card = Add(_pause, new VisualElement(), "fn-panel", "fn-pause-card");
            Add(card, new Label("Paused"), "fn-title");
            Add(card, new Label("The world keeps turning while you're here in multiplayer."), "fn-subtitle");
            var s = GameSettings.Current;
            AddSlider(card, "Mouse sensitivity", 0.02f, 0.4f, s.MouseSensitivity, v => s.MouseSensitivity = v);
            AddSlider(card, "Field of view", 60f, 100f, s.FieldOfView, v => s.FieldOfView = v);
            AddSlider(card, "Camera motion", 0f, 1f, s.CameraMotion, v => s.CameraMotion = v);
            AddSlider(card, "Camera shake", 0f, 1f, s.CameraShake, v => s.CameraShake = v);
            AddSlider(card, "Master volume", 0f, 1f, s.MasterVolume, v => s.MasterVolume = v);
            AddSlider(card, "Effects volume", 0f, 1f, s.EffectsVolume, v => s.EffectsVolume = v);
            var invert = Add(card, new Toggle("Invert mouse Y") { value = s.InvertY }, "fn-toggle");
            invert.RegisterValueChangedCallback(e => { s.InvertY = e.newValue; GameSettings.NotifyChanged(); });
            MakeButton(card, "Resume", () => SetPause(false)).style.marginTop = 10;
            MakeButton(card, "Save World", () => { if (Session.Server != null) Session.Server.Save(out _); else ShowToast("Only the host can save.", ToastKind.Warning); });
            MakeButton(card, "Leave World", () => { SetPause(false); Session.Leave(); }, "fn-button-secondary");
        }

        private void AddSlider(VisualElement parent, string label, float min, float max, float value, System.Action<float> set)
        {
            var sl = Add(parent, new Slider(label, min, max) { value = value }, "fn-slider");
            sl.RegisterValueChangedCallback(e => { set(e.newValue); GameSettings.NotifyChanged(); });
        }

        public void TogglePause()
        {
            if (_inventoryOpen) { SetInventory(false); return; }
            if (AnyPanelOpen) { CloseAllPanels(); return; }
            SetPause(!_pauseOpen);
        }

        private void SetPause(bool open)
        {
            if (open == _pauseOpen) return;
            _pauseOpen = open;
            Toggle(_pause, open);
            if (open) UiState.Push(); else UiState.Pop();
            Context?.Audio?.PlayUi(open ? SfxId.UiOpen : SfxId.UiClose);
        }
    }
}
