using System.Collections.Generic;
using System.Linq;
using FromNothing.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace FromNothing.Game
{
    /// <summary>
    /// Crafting book (Tab): one chapter per age, a few entries per page, flipped with arrows, chapter tabs or the
    /// mouse wheel. Every entry shows what it needs and where it is made; things of later ages are visible but locked
    /// with the discovery that opens them. Inside a chapter, what is available now comes first.
    /// </summary>
    public sealed partial class HudController
    {
        private const int BookRowsPerPage = 5;

        private enum BookKind { Hand, Build, Station }

        private sealed class BookEntry
        {
            public BookKind Kind;
            public int Index;            // recipe index or buildable index
            public int Age;
            public bool Locked;
            public string LockedBy;
            public string Where;
        }

        private sealed class BookPage { public int Age; public List<BookEntry> Entries = new List<BookEntry>(); public int PartOfAge, PartsInAge; }

        private readonly List<BookPage> _bookPages = new List<BookPage>();
        private int _bookPage;
        private bool _bookOpenedOnce;
        private Label _bookChapter, _bookPageLabel;
        private VisualElement _bookTabs;
        private Button _bookPrev, _bookNext;

        private void BuildCraftBook(VisualElement wrap)
        {
            var craft = Add(wrap, new VisualElement(), "fn-panel", "fn-craft-panel", "fn-book");
            var head = Add(craft, new VisualElement(), "fn-row");
            Add(head, new Label("Crafting Book"), "fn-h2", "fn-grow");
            _bookTabs = Add(craft, new VisualElement(), "fn-book-tabs");
            for (int age = 1; age < AgeNames.Length; age++)
            {
                int a = age;
                var t = MakeButton(_bookTabs, age.ToString(), () => GoToAge(a), "fn-book-tab");
                t.tooltip = AgeNames[age];
            }
            _bookChapter = Add(craft, new Label(""), "fn-book-chapter");
            _recipes = Add(craft, new VisualElement(), "fn-book-page");
            _recipes.RegisterCallback<WheelEvent>(e => { FlipPage(e.delta.y > 0 ? 1 : -1); e.StopPropagation(); });
            var foot = Add(craft, new VisualElement(), "fn-book-foot");
            _bookPrev = MakeButton(foot, "◀ Prev", () => FlipPage(-1), "fn-button-small", "fn-button-secondary");
            _bookPageLabel = Add(foot, new Label(""), "fn-book-pagenum", "fn-grow");
            _bookNext = MakeButton(foot, "Next ▶", () => FlipPage(1), "fn-button-small", "fn-button-secondary");
            Add(craft, new Label("Stations: press E on them to craft.  Walls, belts, power: B."), "fn-recipe-hint");
        }

        /// <summary>Rebuilds the page list (on join and whenever a technology is discovered).</summary>
        private void BuildRecipeList()
        {
            if (_recipes == null) return;
            var db = Context.Database.Items;
            var prog = Context.Progression;
            var stationName = RecipeSources().ToDictionary(x => x.category, x => x.source);

            int AgeOf(string tech) { var t = string.IsNullOrEmpty(tech) ? null : db.GetTech(tech); return t != null ? Mathf.Clamp(t.Age, 1, AgeNames.Length - 1) : 1; }
            bool Unlocked(string tech) => prog == null || prog.IsUnlocked(tech);
            string TechName(string tech) { var t = db.GetTech(tech); return t != null ? t.DisplayName : tech; }

            var all = new List<BookEntry>();
            for (int i = 0; i < db.Recipes.Count; i++)
            {
                var r = db.Recipes[i];
                if (r == null) continue;
                var e = new BookEntry { Index = i, Age = AgeOf(r.RequiredTech), Locked = !Unlocked(r.RequiredTech), LockedBy = TechName(r.RequiredTech) };
                if (r.Station == CraftingStation.Hand) { e.Kind = BookKind.Hand; e.Where = "By hand"; }
                else
                {
                    e.Kind = BookKind.Station;
                    stationName.TryGetValue(r.MachineCategory ?? "", out var src);
                    e.Where = src == null ? "At a station"
                        : src.Category == BuildCategory.Station ? $"At the {src.DisplayName} · press E on it"
                        : $"In the {src.DisplayName} · machine, put materials in";
                }
                all.Add(e);
            }
            for (int i = 0; i < db.Buildables.Count; i++)
            {
                var b = db.Buildables[i];
                if (b == null) continue;
                bool makesThings = !string.IsNullOrEmpty(b.Machine.RecipeCategory);
                all.Add(new BookEntry
                {
                    Kind = BookKind.Build, Index = i, Age = AgeOf(b.RequiredTech), Locked = !Unlocked(b.RequiredTech), LockedBy = TechName(b.RequiredTech),
                    Where = BuildWhere(b, makesThings),
                });
            }

            string BuildWhere(BuildableDefinition b, bool makesThings)
            {
                if (b.Category == BuildCategory.Station) return "Build, place it, then craft on it";
                string power = b.Mechanical == MechanicalRole.Generator ? $" · makes {b.MechanicalPower:0} kW shaft power"
                    : b.Mechanical == MechanicalRole.Consumer ? $" · needs {b.MechanicalPower:0} kW shaft power"
                    : b.Mechanical == MechanicalRole.Shaft || b.Mechanical == MechanicalRole.Gearbox ? " · carries shaft power"
                    : b.Electrical == ElectricalRole.Generator ? $" · makes {b.ElectricalPower:0} kW electricity"
                    : b.Electrical == ElectricalRole.Consumer ? $" · needs {b.ElectricalPower:0} kW electricity" : "";
                string kind = makesThings ? "machine" : b.Category == BuildCategory.Storage ? "storage" : b.Category.ToString().ToLowerInvariant();
                return $"Build & place · {kind}{power}";
            }

            // Inside an age: available first; then hand crafts, things to build, station/machine products.
            int KindOrder(BookKind k) => k == BookKind.Hand ? 0 : k == BookKind.Build ? 1 : 2;
            _bookPages.Clear();
            foreach (var group in all.GroupBy(e => e.Age).OrderBy(g => g.Key))
            {
                var ordered = group.OrderBy(e => e.Locked).ThenBy(e => KindOrder(e.Kind)).ToList();
                int parts = (ordered.Count + BookRowsPerPage - 1) / BookRowsPerPage;
                for (int p = 0; p < parts; p++)
                    _bookPages.Add(new BookPage { Age = group.Key, Entries = ordered.Skip(p * BookRowsPerPage).Take(BookRowsPerPage).ToList(), PartOfAge = p + 1, PartsInAge = parts });
            }
            if (!_bookOpenedOnce) { _bookOpenedOnce = true; _bookPage = 0; }
            _bookPage = Mathf.Clamp(_bookPage, 0, Mathf.Max(0, _bookPages.Count - 1));
            ShowBookPage();
        }

        private void FlipPage(int dir)
        {
            if (_bookPages.Count == 0) return;
            int next = Mathf.Clamp(_bookPage + dir, 0, _bookPages.Count - 1);
            if (next == _bookPage) return;
            _bookPage = next;
            Context?.Audio?.PlayUi(SfxId.UiClick);
            ShowBookPage();
        }

        private void GoToAge(int age)
        {
            int i = _bookPages.FindIndex(p => p.Age == age);
            if (i < 0) return;
            _bookPage = i;
            ShowBookPage();
        }

        private void ShowBookPage()
        {
            _recipes.Clear();
            HideTooltip();
            if (_bookPages.Count == 0) return;
            var page = _bookPages[_bookPage];
            _bookChapter.text = $"Age {page.Age} · {AgeNames[page.Age]}" + (page.PartsInAge > 1 ? $"   ({page.PartOfAge}/{page.PartsInAge})" : "");
            _bookPageLabel.text = $"Page {_bookPage + 1} / {_bookPages.Count}";
            _bookPrev.SetEnabled(_bookPage > 0);
            _bookNext.SetEnabled(_bookPage < _bookPages.Count - 1);
            int tabAge = 1;
            foreach (var t in _bookTabs.Children())
            {
                int a = tabAge++;
                t.EnableInClassList("fn-book-tab--active", a == page.Age);
                bool anyOpen = _bookPages.Any(p => p.Age == a && p.Entries.Any(e => !e.Locked));
                t.EnableInClassList("fn-book-tab--locked", !anyOpen);
            }
            foreach (var e in page.Entries) AddBookRow(e);
            RefreshRecipeRows(_recipes);
        }

        private void AddBookRow(BookEntry e)
        {
            var db = Context.Database.Items;
            string name, description;
            Sprite iconTex = null;
            ItemAmount[] needs;
            RecipeDefinition recipe = null;
            BuildableDefinition build = null;
            if (e.Kind == BookKind.Build)
            {
                build = db.Buildables[e.Index];
                name = build.DisplayName; description = build.Description; needs = build.Cost;
                iconTex = build.Icon;
            }
            else
            {
                recipe = db.Recipes[e.Index];
                var outDef = recipe.Outputs.Length > 0 ? recipe.Outputs[0].Item : null;
                name = recipe.Outputs.Length > 0 && recipe.Outputs[0].Count > 1 ? $"{recipe.DisplayName} ×{recipe.Outputs[0].Count}" : recipe.DisplayName;
                description = outDef != null ? outDef.Description : "";
                needs = recipe.Inputs;
                iconTex = outDef != null ? outDef.Icon : null;
            }

            var row = Add(_recipes, new VisualElement(), "fn-recipe");
            if (e.Locked) row.AddToClassList("fn-recipe--away");
            var icon = Add(row, new VisualElement(), "fn-recipe-icon");
            if (iconTex != null) icon.style.backgroundImage = new StyleBackground(iconTex);
            var col = Add(row, new VisualElement(), "fn-grow");
            Add(col, new Label(name), "fn-recipe-name");
            Add(col, new Label(e.Locked ? $"Locked · discover {e.LockedBy}" : e.Where), "fn-recipe-where", e.Locked ? "fn-recipe-where--locked" : "fn-recipe-where--open");
            var inputs = Add(col, new VisualElement(), "fn-recipe-inputs");
            foreach (var ing in needs)
            {
                var chip = Add(inputs, new VisualElement(), "fn-ingredient");
                chip.userData = ing;
                var ii = Add(chip, new VisualElement(), "fn-ingredient-icon");
                if (ing.Item != null && ing.Item.Icon != null) ii.style.backgroundImage = new StyleBackground(ing.Item.Icon);
                Add(chip, new Label(""), "fn-ingredient-text");
            }
            if (recipe != null && !recipe.FluidInput.IsEmpty) Add(col, new Label($"+ {recipe.FluidInput.Liters:0} L {recipe.FluidInput.Fluid} (piped in)"), "fn-recipe-where");

            var info = new RecipeRow();
            if (!e.Locked && e.Kind == BookKind.Hand)
            {
                int index = e.Index;
                info.Craft = MakeButton(row, "Craft", () => _player?.Net.RequestCraft(index), "fn-button-small");
            }
            else if (!e.Locked && e.Kind == BookKind.Build)
            {
                var def = build;
                info.Craft = MakeButton(row, "Build", () =>
                {
                    if (_player == null) return;
                    SetInventory(false);
                    _player.Builder.Select(def);
                    ShowToast($"Place the {def.DisplayName}: left click to build, R to rotate, right click to cancel.", ToastKind.Info);
                }, "fn-button-small");
            }
            row.userData = info;
            if (recipe != null)
            {
                var r = recipe;
                row.RegisterCallback<PointerEnterEvent>(_ => ShowRecipeTooltip(r));
            }
            else row.RegisterCallback<PointerEnterEvent>(_ => SetTooltip(name, description, row.worldBound));
            row.RegisterCallback<PointerLeaveEvent>(_ => HideTooltip());
        }
    }
}
