using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace FromNothing.Game
{
    /// <summary>
    /// Pause menu (primary actions) + separate Settings panel (category tabs, scrolling body, fixed footer) +
    /// confirmation dialog. Every card is limited to the visible panel (max-width / max-height in %) and only the body
    /// scrolls, so Resume / Back / Quit Game stay on screen at any window size. Settings apply and save immediately.
    /// Opening the menu never pauses the simulation (it did not before either; in multiplayer the host keeps running).
    /// </summary>
    public sealed partial class HudController
    {
        private VisualElement _pauseCard, _settingsCard, _settingsBody, _confirmCard;
        private Label _confirmText;
        private Button _confirmOk;
        private System.Action _confirmAction;
        private readonly Dictionary<string, Button> _settingsTabs = new Dictionary<string, Button>();
        private string _settingsTab = "Graphics";
        private enum PauseView { Main, Settings, Confirm }
        private PauseView _pauseView;

        public static readonly string[] SettingsCategories = { "Graphics", "Audio", "Gameplay", "Controls", "Accessibility" };

        // exposed for the UI layout check (standalone -fnUi) and tests
        public bool PauseOpen => _pauseOpen;
        public VisualElement PauseRoot => _pause;
        public VisualElement PauseCard => _pauseCard;
        public VisualElement SettingsCard => _settingsCard;
        public VisualElement SettingsBody => _settingsBody;

        private void BuildPause()
        {
            _pause = Add(_root, new VisualElement(), "fn-overlay", "fn-hidden");

            // ---- primary actions
            _pauseCard = Add(_pause, new VisualElement(), "fn-panel", "fn-pause-card");
            _pauseCard.name = "pause-card";
            var scroll = Add(_pauseCard, new ScrollView(ScrollViewMode.Vertical), "fn-card-scroll");
            Add(scroll, new Label("Paused"), "fn-title");
            Add(scroll, new Label("The world keeps running while this menu is open."), "fn-subtitle");
            MakeButton(scroll, "Resume Game", () => SetPause(false), "fn-menu-button").name = "pause-resume";
            MakeButton(scroll, "Save Game", () =>
            {
                if (Session.Server != null) { Session.Server.Save(out _); ShowToast("World saved."); }
                else ShowToast("Only the host can save.", ToastKind.Warning);
            }, "fn-menu-button").name = "pause-save";
            MakeButton(scroll, "Settings", () => OpenSettings(_settingsTab == "Controls" ? "Graphics" : _settingsTab), "fn-menu-button").name = "pause-settings";
            MakeButton(scroll, "Controls", () => OpenSettings("Controls"), "fn-menu-button").name = "pause-controls";
            MakeButton(scroll, "Return to Main Menu", () => Confirm(LeaveWarning("Return to the main menu?"), "Return to Menu",
                () => { SetPause(false); Session.Leave(); }), "fn-menu-button", "fn-button-secondary").name = "pause-leave";
            MakeButton(scroll, "Quit Game", RequestQuitConfirm, "fn-menu-button", "fn-button-secondary").name = "pause-quit";

            // ---- settings
            _settingsCard = Add(_pause, new VisualElement(), "fn-panel", "fn-settings-card", "fn-hidden");
            _settingsCard.name = "settings-card";
            var head = Add(_settingsCard, new VisualElement(), "fn-settings-head");
            Add(head, new Label("Settings"), "fn-title");
            var tabs = Add(head, new VisualElement(), "fn-settings-tabs");
            foreach (var cat in SettingsCategories)
            {
                string c = cat;
                _settingsTabs[c] = MakeButton(tabs, c, () => ShowSettingsTab(c), "fn-tab", "fn-button-small");
            }
            _settingsBody = Add(_settingsCard, new ScrollView(ScrollViewMode.Vertical), "fn-settings-body");
            _settingsBody.name = "settings-body";
            var foot = Add(_settingsCard, new VisualElement(), "fn-settings-foot");
            Add(foot, new Label("Changes apply immediately and are saved."), "fn-muted", "fn-settings-note");
            MakeButton(foot, "Back", () => ShowPauseView(PauseView.Main), "fn-button-small").name = "settings-back";

            // ---- confirmation
            _confirmCard = Add(_pause, new VisualElement(), "fn-panel", "fn-confirm-card", "fn-hidden");
            _confirmCard.name = "confirm-card";
            _confirmText = Add(_confirmCard, new Label(), "fn-confirm-text");
            var row = Add(_confirmCard, new VisualElement(), "fn-confirm-row");
            MakeButton(row, "Cancel", () => ShowPauseView(PauseView.Main), "fn-button-secondary").name = "confirm-cancel";
            _confirmOk = MakeButton(row, "OK", () => { var a = _confirmAction; _confirmAction = null; a?.Invoke(); });
            _confirmOk.name = "confirm-ok";
        }

        public void RequestQuitConfirm() => Confirm(LeaveWarning("Quit the game?"), "Quit Game", () => { SetPause(false); Session.Leave(); Quit(); });

        private string LeaveWarning(string q)
        {
            if (Session != null && Session.Server != null) return q + "\nThe world will be saved first.";
            if (Session != null && Session.Mode == SessionMode.Client) return q + "\nYou will disconnect; the host keeps the world and your progress.";
            return q;
        }

        private void Confirm(string text, string ok, System.Action action)
        {
            _confirmText.text = text;
            _confirmOk.text = ok;
            _confirmAction = action;
            ShowPauseView(PauseView.Confirm);
        }

        public void OpenSettings(string tab)
        {
            ShowSettingsTab(tab);
            ShowPauseView(PauseView.Settings);
        }

        private void ShowPauseView(PauseView v)
        {
            _pauseView = v;
            Toggle(_pauseCard, v == PauseView.Main);
            Toggle(_settingsCard, v == PauseView.Settings);
            Toggle(_confirmCard, v == PauseView.Confirm);
        }

        public void ShowSettingsTab(string tab)
        {
            _settingsTab = tab;
            foreach (var kv in _settingsTabs) kv.Value.EnableInClassList("fn-tab--active", kv.Key == tab);
            _settingsBody.Clear();
            var s = GameSettings.Current;
            var b = _settingsBody;
            switch (tab)
            {
                case "Graphics":
                {
                    var presets = new List<string> { "Low", "Medium", "High", "Ultra", "Ultra+ (experimental)" };
                    var gfx = Add(b, new DropdownField("Graphics quality", presets, Mathf.Clamp(s.GraphicsPreset, 0, 4)), "fn-slider");
                    gfx.RegisterValueChangedCallback(e => { s.GraphicsPreset = presets.IndexOf(e.newValue); GameSettings.NotifyChanged(); GraphicsQuality.ApplyFromSettings(); });
                    var aaModes = new List<string> { "Off", "FXAA", "SMAA", "TAA" };
                    var aa = Add(b, new DropdownField("Anti-aliasing", aaModes, Mathf.Clamp(s.AntiAliasing, 0, 3)), "fn-slider");
                    aa.RegisterValueChangedCallback(e => { s.AntiAliasing = aaModes.IndexOf(e.newValue); GameSettings.NotifyChanged(); GraphicsQuality.ApplyFromSettings(); });
                    var ao = Add(b, new Toggle("Ambient occlusion") { value = s.AmbientOcclusion }, "fn-toggle");
                    ao.RegisterValueChangedCallback(e => { s.AmbientOcclusion = e.newValue; GameSettings.NotifyChanged(); GraphicsQuality.ApplyFromSettings(); });
                    AddGfxSlider(b, "Grass density", 0f, 1.5f, s.GroundCoverDensity, v => s.GroundCoverDensity = v);
                    AddGfxSlider(b, "Grass distance", 0.5f, 1.5f, s.GrassDistance, v => s.GrassDistance = v);
                    AddGfxSlider(b, "Tree detail distance", 0.5f, 2f, s.TreeDetailDistance, v => s.TreeDetailDistance = v);
                    AddGfxSlider(b, "Render scale", 0.5f, 1f, s.RenderScale, v => s.RenderScale = v);
                    AddTri(b, "Volumetric light", s.VolumetricLight, v => s.VolumetricLight = v);
                    AddTri(b, "Water reflections (SSR)", s.WaterReflections, v => s.WaterReflections = v);
                    AddTri(b, "Volumetric clouds (experimental)", s.VolumetricClouds, v => s.VolumetricClouds = v);
                    AddTri(b, "Screen-space GI (experimental)", s.Ssgi, v => s.Ssgi = v);
                    AddTri(b, "Ground parallax (experimental)", s.Parallax, v => s.Parallax = v);
                    break;
                }
                case "Audio":
                    AddSlider(b, "Master volume", 0f, 1f, s.MasterVolume, v => s.MasterVolume = v);
                    AddSlider(b, "Effects volume", 0f, 1f, s.EffectsVolume, v => s.EffectsVolume = v);
                    break;
                case "Gameplay":
                {
                    AddSlider(b, "Field of view", 60f, 100f, s.FieldOfView, v => s.FieldOfView = v);
                    var disc = Add(b, new Toggle("Show Next Discovery panel") { value = s.ShowDiscoveryPanel }, "fn-toggle");
                    disc.RegisterValueChangedCallback(e => { s.ShowDiscoveryPanel = e.newValue; GameSettings.NotifyChanged(); });
                    break;
                }
                case "Controls":
                {
                    AddSlider(b, "Mouse sensitivity", 0.02f, 0.4f, s.MouseSensitivity, v => s.MouseSensitivity = v);
                    var invert = Add(b, new Toggle("Invert mouse Y") { value = s.InvertY }, "fn-toggle");
                    invert.RegisterValueChangedCallback(e => { s.InvertY = e.newValue; GameSettings.NotifyChanged(); });
                    Add(b, new Label("Key bindings"), "fn-section-label");
                    foreach (var (action, keys) in GameInput.BindingTable())
                    {
                        var r = Add(b, new VisualElement(), "fn-binding-row");
                        Add(r, new Label(action), "fn-binding-action");
                        Add(r, new Label(keys), "fn-binding-keys");
                    }
                    break;
                }
                case "Accessibility":
                    AddSlider(b, "Camera and held-item motion", 0f, 1f, s.CameraMotion, v => s.CameraMotion = v);
                    AddSlider(b, "Camera shake", 0f, 1f, s.CameraShake, v => s.CameraShake = v);
                    AddSlider(b, "Night visibility", 0.5f, 2f, s.NightBrightness, v => s.NightBrightness = v);
                    Add(b, new Label("Motion 0 removes head bob, item sway and swing camera movement."), "fn-muted");
                    break;
            }
        }

        private void AddTri(VisualElement parent, string label, int value, System.Action<int> set)
        {
            var opts = new List<string> { "Preset", "Off", "On" };
            var dd = Add(parent, new DropdownField(label, opts, value < 0 ? 0 : value == 0 ? 1 : 2), "fn-slider");
            dd.RegisterValueChangedCallback(e => { int i = opts.IndexOf(e.newValue); set(i == 0 ? -1 : i == 1 ? 0 : 1); GameSettings.NotifyChanged(); GraphicsQuality.ApplyFromSettings(); });
        }

        private void AddGfxSlider(VisualElement parent, string label, float min, float max, float value, System.Action<float> set)
        {
            var sl = Add(parent, new Slider(label, min, max) { value = value }, "fn-slider");
            sl.RegisterValueChangedCallback(e => { set(e.newValue); GameSettings.NotifyChanged(); GraphicsQuality.ApplyFromSettings(); });
        }

        private void AddSlider(VisualElement parent, string label, float min, float max, float value, System.Action<float> set)
        {
            var sl = Add(parent, new Slider(label, min, max) { value = value }, "fn-slider");
            sl.RegisterValueChangedCallback(e => { set(e.newValue); GameSettings.NotifyChanged(); });
        }

        /// <summary>Escape: confirm -> pause main, settings -> pause main, otherwise toggles the pause menu.</summary>
        public void TogglePause()
        {
            if (_inventoryOpen) { SetInventory(false); return; }
            if (AnyPanelOpen) { CloseAllPanels(); return; }
            if (_pauseOpen && _pauseView != PauseView.Main) { ShowPauseView(PauseView.Main); return; }
            SetPause(!_pauseOpen);
        }

        public void SetPause(bool open)
        {
            if (open == _pauseOpen) return;
            _pauseOpen = open;
            if (open) ShowPauseView(PauseView.Main);
            Toggle(_pause, open);
            if (open) UiState.Push(); else UiState.Pop();
            Context?.Audio?.PlayUi(open ? SfxId.UiOpen : SfxId.UiClose);
        }
    }
}
