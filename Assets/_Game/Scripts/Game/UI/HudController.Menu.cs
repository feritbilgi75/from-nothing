using System;
using FromNothing.Persistence;
using UnityEngine;
using UnityEngine.UIElements;

namespace FromNothing.Game
{
    public sealed partial class HudController
    {
        private VisualElement _menuHome, _menuNew, _menuLoad, _menuJoin, _menuCredits, _worldList;
        private DropdownField _difficulty, _abundance, _size;
        private Toggle _newMultiplayer;
        private TextField _worldName;

        private void BuildMainMenu()
        {
            _menu = Add(_root, new VisualElement(), "fn-menu-backdrop");
            var card = Add(_menu, new VisualElement(), "fn-panel", "fn-menu-card");
            Add(card, new Label("FROM NOTHING"), "fn-title");
            Add(card, new Label("A coastal survival & engineering sandbox"), "fn-subtitle");
            _nameField = Add(card, new TextField("Your name") { value = PlayerIdentity.DisplayName, maxLength = 24 }, "fn-field");

            // ---------------- home
            _menuHome = Add(card, new VisualElement());
            MakeButton(_menuHome, "Continue", ContinueLatest);
            MakeButton(_menuHome, "New World", () => ShowMenuPage(_menuNew));
            MakeButton(_menuHome, "Load World", () => { RefreshWorldList(); ShowMenuPage(_menuLoad); });
            MakeButton(_menuHome, "Join Game", () => ShowMenuPage(_menuJoin));
            MakeButton(_menuHome, "Credits", () => ShowMenuPage(_menuCredits), "fn-button-secondary");
            MakeButton(_menuHome, "Quit", Quit, "fn-button-secondary");

            // ---------------- new world
            _menuNew = Add(card, new VisualElement(), "fn-hidden");
            Add(_menuNew, new Label("New World"), "fn-h2");
            _worldName = Add(_menuNew, new TextField("World name") { value = "Coastal Haven", maxLength = 32 }, "fn-field");
            var seedRow = Add(_menuNew, new VisualElement(), "fn-row");
            _seedField = Add(seedRow, new TextField("Seed") { value = RandomSeed().ToString() }, "fn-field", "fn-grow");
            MakeButton(seedRow, "New", () => _seedField.value = RandomSeed().ToString(), "fn-button-secondary", "fn-button-small").style.marginLeft = 8;
            _difficulty = Add(_menuNew, new DropdownField("Difficulty", new System.Collections.Generic.List<string> { "Relaxed", "Normal", "Hard" }, 1), "fn-field");
            _abundance = Add(_menuNew, new DropdownField("Resources", new System.Collections.Generic.List<string> { "Scarce", "Normal", "Abundant" }, 1), "fn-field");
            _size = Add(_menuNew, new DropdownField("World size", new System.Collections.Generic.List<string> { "2048 m", "4096 m" }, 1), "fn-field");
            _newMultiplayer = Add(_menuNew, new Toggle("Open to co-op (port 7777)") { value = false }, "fn-toggle");
            MakeButton(_menuNew, "Create World", CreateWorld);
            MakeButton(_menuNew, "Back", () => ShowMenuPage(_menuHome), "fn-button-secondary");

            // ---------------- load
            _menuLoad = Add(card, new VisualElement(), "fn-hidden");
            Add(_menuLoad, new Label("Your Worlds"), "fn-h2");
            _worldList = Add(_menuLoad, new ScrollView(), "fn-world-list");
            MakeButton(_menuLoad, "Back", () => ShowMenuPage(_menuHome), "fn-button-secondary");

            // ---------------- join
            _menuJoin = Add(card, new VisualElement(), "fn-hidden");
            Add(_menuJoin, new Label("Join a friend"), "fn-h2");
            _addressField = Add(_menuJoin, new TextField("Host address") { value = PlayerPrefs.GetString("fn.join.address", "127.0.0.1") }, "fn-field");
            Add(_menuJoin, new Label("Direct connection on port 7777 (LAN or port-forwarded). Join codes are planned."), "fn-hint");
            MakeButton(_menuJoin, "Join", () => StartSession(SessionMode.Client));
            MakeButton(_menuJoin, "Back", () => ShowMenuPage(_menuHome), "fn-button-secondary");

            // ---------------- credits
            _menuCredits = Add(card, new VisualElement(), "fn-hidden");
            Add(_menuCredits, new Label("Credits"), "fn-h2");
            var credits = Add(_menuCredits, new ScrollView(), "fn-world-list");
            Add(credits, new Label(
                "Design & code: the From Nothing team, built with Claude Code.\n\n" +
                "3D models: Quaternius (quaternius.com) — Ultimate Nature, Survival, Farm Buildings, Farm Animals, Cute Fish, Animated Characters (CC0).\n" +
                "Kenney (kenney.nl) — Nature, Survival, Factory, City Industrial and Food kits (CC0).\n" +
                "UI art & sounds: Kenney — UI Pack Adventure, Impact Sounds, Interface Sounds, Music Jingles (CC0).\n\n" +
                "Engine: Unity 6 · Netcode for GameObjects · Universal Render Pipeline."), "fn-credits");
            MakeButton(_menuCredits, "Back", () => ShowMenuPage(_menuHome), "fn-button-secondary");

            _status = Add(card, new Label(""), "fn-status");
            Add(card, new Label("BUILD · DISCOVER · AUTOMATE · CIVILIZE"), "fn-tagline");
        }

        private void ShowMenuPage(VisualElement page)
        {
            foreach (var p in new[] { _menuHome, _menuNew, _menuLoad, _menuJoin, _menuCredits }) Toggle(p, p == page);
        }

        private void ContinueLatest()
        {
            PlayerIdentity.DisplayName = _nameField.value;
            var worlds = Session.Repository.ListWorlds();
            if (worlds.Count == 0) { _status.text = "No saved worlds yet — create a new one."; ShowMenuPage(_menuNew); return; }
            if (Session.LoadWorld(worlds[0].WorldId, false)) EnterLoading("Returning to " + worlds[0].Name + "…");
        }

        private void CreateWorld()
        {
            PlayerIdentity.DisplayName = _nameField.value;
            var settings = new WorldSettingsSave
            {
                Difficulty = _difficulty.value,
                ResourceAbundance = _abundance.index == 0 ? 0.6f : _abundance.index == 2 ? 1.6f : 1f,
                WorldSize = _size.index == 0 ? 2048 : 4096,
            };
            if (Session.StartNewWorld(_worldName.value, ParseSeed(_seedField.value), settings, _newMultiplayer.value))
                EnterLoading("Shaping the coastline…");
        }

        private void RefreshWorldList()
        {
            _worldList.Clear();
            var worlds = Session.Repository.ListWorlds();
            if (worlds.Count == 0) { Add(_worldList, new Label("No saved worlds yet."), "fn-muted"); return; }
            foreach (var w in worlds)
            {
                var row = Add(_worldList, new VisualElement(), "fn-recipe");
                var col = Add(row, new VisualElement(), "fn-grow");
                Add(col, new Label(w.Name), "fn-recipe-name");
                DateTime.TryParse(w.SavedAtUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var saved);
                Add(col, new Label($"Age {w.Age} · {w.Entities} structures · {TimeSpan.FromSeconds(w.PlaySeconds):hh\\:mm} played · {saved.ToLocalTime():g}"), "fn-muted");
                string id = w.WorldId;
                MakeButton(row, "Play", () => { PlayerIdentity.DisplayName = _nameField.value; if (Session.LoadWorld(id, false)) EnterLoading("Loading " + w.Name + "…"); }, "fn-button-small");
                MakeButton(row, "Host", () => { PlayerIdentity.DisplayName = _nameField.value; if (Session.LoadWorld(id, true)) EnterLoading("Hosting " + w.Name + "…"); }, "fn-button-small").style.marginLeft = 4;
                var del = MakeButton(row, "Delete", () => { }, "fn-button-secondary", "fn-button-small");
                del.style.marginLeft = 4;
                del.clicked += () =>
                {
                    if (del.text != "Sure?") { del.text = "Sure?"; return; }
                    Session.Repository.Delete(id);
                    RefreshWorldList();
                };
            }
        }

        private void EnterLoading(string text)
        {
            ShowScreen(Screen.Loading);
            _loadingText.text = text;
        }
    }
}
