using System.Collections.Generic;
using System.Linq;
using FromNothing.Gameplay;
using FromNothing.Items;
using FromNothing.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace FromNothing.Game
{
    /// <summary>
    /// The Civilization Handbook: generated entirely from the same definitions the simulation uses (technologies,
    /// recipes, buildables, constants), so documentation can never drift from behaviour. Always available, even after
    /// losing items.
    /// </summary>
    public sealed partial class HudController
    {
        private VisualElement _hbNav, _hbPage;
        private TextField _hbSearch;
        private string _hbSection = "Progress";

        private void BuildHandbook()
        {
            _handbookPanel = Add(_root, new VisualElement(), "fn-overlay", "fn-hidden");
            var book = Add(_handbookPanel, new VisualElement(), "fn-panel", "fn-handbook");
            var head = Add(book, new VisualElement(), "fn-row");
            Add(head, new Label("Civilization Handbook"), "fn-title", "fn-grow");
            MakeButton(head, "Close", CloseAllPanels, "fn-button-secondary", "fn-button-small");
            var body = Add(book, new VisualElement(), "fn-row", "fn-handbook-body");
            _hbNav = Add(body, new VisualElement(), "fn-handbook-nav");
            _hbSearch = Add(_hbNav, new TextField { value = "" }, "fn-field");
            _hbSearch.textEdition.placeholder = "Search…";
            _hbSearch.RegisterValueChangedCallback(_ => { _hbSection = string.IsNullOrWhiteSpace(_hbSearch.value) ? "Progress" : "Search"; RefreshHandbook(); });
            foreach (var s in new[] { "Progress", "Nature", "Night", "Items", "Machines", "Engineering" })
            {
                string sec = s;
                MakeButton(_hbNav, s, () => { _hbSection = sec; _hbSearch.SetValueWithoutNotify(""); RefreshHandbook(); }, "fn-button-small");
            }
            _hbPage = Add(body, new ScrollView(), "fn-handbook-page");
        }

        public void ToggleHandbook()
        {
            bool open = !IsOpen(_handbookPanel);
            CloseAllPanels();
            if (open) { RefreshHandbook(); SetPanel(_handbookPanel, true); }
        }

        private void RefreshHandbook()
        {
            _hbPage.Clear();
            switch (_hbSection)
            {
                case "Nature": NaturePage(); break;
                case "Night": NightPage(); break;
                case "Items": ItemsPage(null); break;
                case "Machines": MachinesPage(null); break;
                case "Engineering": EngineeringPage(); break;
                case "Search": SearchPage(_hbSearch.value.Trim().ToLowerInvariant()); break;
                default: ProgressPage(); break;
            }
        }

        private static readonly string[] AgeNames = { "", "Stone Age", "Agricultural Age", "Metal Age", "Mechanical Age", "Steam Age", "Electrical Age", "Automation Age", "Information Age" };

        private void ProgressPage()
        {
            var db = Context.Database.Items;
            var prog = Context.Progression;
            Add(_hbPage, new Label("Rebuild civilization by demonstrating each technology. Every discovery is shared with everyone in this world."), "fn-muted");
            if (Context.GoalAchieved) Add(_hbPage, new Label("✦ Communication established. The story is complete — keep building as long as you like."), "fn-goal-inline");
            for (int age = 1; age <= 8; age++)
            {
                var techs = db.Technologies.Where(t => t != null && t.Age == age).ToList();
                if (techs.Count == 0) continue;
                Add(_hbPage, new Label($"{age}. {AgeNames[age]}"), "fn-h2");
                foreach (var t in techs)
                {
                    bool unlocked = prog != null && prog.IsUnlocked(t.Id);
                    bool available = prog != null && prog.PrerequisitesMet(t);
                    var card = Add(_hbPage, new VisualElement(), "fn-tech", unlocked ? "fn-tech--done" : available ? "fn-tech--next" : "fn-tech--locked");
                    Add(card, new Label((unlocked ? "✓ " : available ? "→ " : "🔒 ") + t.DisplayName), "fn-recipe-name");
                    Add(card, new Label(t.Description), "fn-tech-desc");
                    if (!unlocked)
                    {
                        if (t.Prerequisites.Length > 0) Add(card, new Label("Requires: " + string.Join(", ", t.Prerequisites.Select(p => db.GetTech(p)?.DisplayName ?? p))), "fn-muted");
                        foreach (var m in t.Milestones)
                        {
                            float p = prog?.Progress(m) ?? 0f;
                            var row = Add(card, new VisualElement(), "fn-row");
                            Add(row, new Label(m.Description), "fn-label", "fn-grow");
                            var bar = Add(row, new VisualElement(), "fn-bar", "fn-bar--small");
                            Add(bar, new VisualElement(), "fn-bar-fill", "fn-bar-fill--progress").style.width = Length.Percent(p * 100f);
                        }
                    }
                    var unlocks = new List<string>();
                    unlocks.AddRange(db.Buildables.Where(b => b != null && b.RequiredTech == t.Id).Select(b => b.DisplayName));
                    unlocks.AddRange(db.Recipes.Where(r => r != null && r.RequiredTech == t.Id).Select(r => r.DisplayName));
                    if (unlocks.Count > 0) Add(card, new Label("Unlocks: " + string.Join(", ", unlocks.Distinct())), "fn-muted");
                    if (unlocked && !string.IsNullOrEmpty(t.EngineeringNotes)) Add(card, new Label(t.EngineeringNotes), "fn-notes");
                }
            }
        }

        private bool Known(string tech) => Context.Progression == null || Context.Progression.IsUnlocked(tech);

        private void ItemsPage(string filter)
        {
            var db = Context.Database.Items;
            foreach (var item in db.Items)
            {
                if (item == null) continue;
                if (filter != null && !item.DisplayName.ToLowerInvariant().Contains(filter) && !(item.Description ?? "").ToLowerInvariant().Contains(filter)) continue;
                var card = Add(_hbPage, new VisualElement(), "fn-tech");
                var row = Add(card, new VisualElement(), "fn-row");
                var icon = Add(row, new VisualElement(), "fn-recipe-icon");
                if (item.Icon != null) icon.style.backgroundImage = new StyleBackground(item.Icon);
                var col = Add(row, new VisualElement(), "fn-grow");
                Add(col, new Label(item.DisplayName), "fn-recipe-name");
                Add(col, new Label(item.Description), "fn-tech-desc");
                var facts = new List<string>();
                if (item.Tool.MaxDurability > 0) facts.Add($"Tool ({string.Join("/", item.Tool.Tags ?? new string[0])}), power {item.Tool.Power}, {item.Tool.MaxDurability} uses");
                if (item.Nutrition > 0 || item.Hydration > 0) facts.Add($"Food +{item.Nutrition} / Water +{item.Hydration}");
                if (item.FuelSeconds > 0) facts.Add($"Fuel: burns {item.FuelSeconds:0} s");
                if (facts.Count > 0) Add(col, new Label(string.Join(" · ", facts)), "fn-muted");
                var made = db.Recipes.Where(r => r != null && r.Outputs.Any(o => o.Item == item)).ToList();
                foreach (var r in made)
                    Add(col, new Label((Known(r.RequiredTech) ? "Made by " : "🔒 Made by ") + StationName(r) + ": " + RecipeLabel(r)), "fn-label");
                var used = db.Recipes.Where(r => r != null && r.Inputs.Any(i => i.Item == item)).Select(r => r.DisplayName).Distinct().ToList();
                if (used.Count > 0) Add(col, new Label("Used in: " + string.Join(", ", used)), "fn-muted");
                var gathered = Context.Database.Resources.Nodes.Where(n => n != null && n.DepletionYield.Concat(n.PerHitYield).Any(y => y.Item == item)).Select(n => $"{n.Verb} {n.DisplayName}" + (string.IsNullOrEmpty(n.RequiredToolTag) ? "" : $" (needs {n.RequiredToolTag})")).ToList();
                gathered.AddRange(Context.Database.Resources.Nodes.Where(n => n != null && n.CanHunt && n.HuntYield.Any(y => y.Item == item)).Select(n => $"Hunt {n.DisplayName} (needs {n.HuntToolTag})"));
                if (gathered.Count > 0) Add(col, new Label("Found by: " + string.Join(", ", gathered)), "fn-muted");
            }
        }

        private string StationName(RecipeDefinition r)
        {
            if (r.Station == CraftingStation.Hand) return "hand";
            var b = Context.Database.Items.Buildables.FirstOrDefault(x => x != null && x.Machine.RecipeCategory == r.MachineCategory);
            return b != null ? b.DisplayName : r.MachineCategory;
        }

        private void MachinesPage(string filter)
        {
            var db = Context.Database.Items;
            foreach (var b in db.Buildables)
            {
                if (b == null) continue;
                if (filter != null && !b.DisplayName.ToLowerInvariant().Contains(filter) && !(b.Description ?? "").ToLowerInvariant().Contains(filter)) continue;
                var card = Add(_hbPage, new VisualElement(), "fn-tech", Known(b.RequiredTech) ? "fn-tech--done" : "fn-tech--locked");
                var row = Add(card, new VisualElement(), "fn-row");
                var icon = Add(row, new VisualElement(), "fn-recipe-icon");
                if (b.Icon != null) icon.style.backgroundImage = new StyleBackground(b.Icon);
                var col = Add(row, new VisualElement(), "fn-grow");
                Add(col, new Label((Known(b.RequiredTech) ? "" : "🔒 ") + b.DisplayName + $"  ·  {Pretty(b.Category.ToString())}  ·  {b.Size.x}×{b.Size.z} m"), "fn-recipe-name");
                Add(col, new Label(b.Description), "fn-tech-desc");
                Add(col, new Label("Cost: " + string.Join(", ", b.Cost.Select(c => $"{c.Count} {c.Item.DisplayName}"))), "fn-muted");
                foreach (var line in PortDiagram(b)) Add(col, new Label(line), "fn-label");
            }
        }

        /// <summary>Text "port diagram" derived from the roles (no hand-written docs that could drift).</summary>
        private IEnumerable<string> PortDiagram(BuildableDefinition b)
        {
            var db = Context.Database.Items;
            if (!string.IsNullOrEmpty(b.Machine.RecipeCategory))
            {
                yield return $"⇢ Items in: any side (conveyors, inserters or by hand) · ⇠ Items out: front face onto a conveyor, or take by hand/inserter";
                var rs = db.Recipes.Where(r => r != null && r.MachineCategory == b.Machine.RecipeCategory).ToList();
                foreach (var r in rs) yield return "  ◦ " + RecipeLabel(r);
                if (b.Machine.BurnsFuel) yield return "  🔥 Burns fuel items (heat tier " + b.Machine.HeatTier + ")";
            }
            if (b.Transport == TransportRole.Conveyor) yield return $"Conveyor: {b.TransportRate:0.#} items/s, {Factory.BeltCapacity} items per tile, feeds the tile it faces";
            if (b.Transport == TransportRole.Splitter) yield return "Splitter: distributes items front / left / right in turn";
            if (b.Transport == TransportRole.Filter) yield return "Sorter: the chosen item goes left, everything else continues forward";
            if (b.Transport == TransportRole.Inserter) yield return $"Inserter: takes from behind, delivers in front, {b.TransportRate:0.#} items/s";
            if (b.Mechanical == MechanicalRole.Generator) yield return $"⚙ Mechanical generator: {b.MechanicalPower} kW at {b.Rpm} rpm ({Pretty(b.Source.ToString())})";
            if (b.Mechanical == MechanicalRole.Consumer) yield return $"⚙ Needs {b.MechanicalPower} kW shaft power (touching a shaft network)";
            if (b.Mechanical == MechanicalRole.Shaft) yield return $"⚙ Shaft: connects all touching mechanical parts (−{Factory.TransmissionLossPerPart:P1} per part)";
            if (b.Mechanical == MechanicalRole.Gearbox) yield return $"⚙ Gearbox: front side turns at {b.Rpm:0.##}× the back side";
            if (b.Electrical == ElectricalRole.Generator) yield return $"⚡ Generates {b.ElectricalPower} kW ({Pretty(b.Source.ToString())})";
            if (b.Electrical == ElectricalRole.Consumer) yield return $"⚡ Draws {b.ElectricalPower} kW while working";
            if (b.Electrical == ElectricalRole.Battery) yield return $"⚡ Stores {b.BatteryCapacity} kJ, charges/discharges up to {b.ElectricalPower} kW";
            if (b.Electrical == ElectricalRole.Pole) yield return $"⚡ Connects everything electrical within {b.PoleRange} m";
            if (b.Fluid == FluidRole.Pump) yield return $"💧 Pumps {b.PumpRate} L/s of {b.PumpFluid}" + (b.NeedsWater ? " (place at the water's edge)" : "");
            if (b.Fluid == FluidRole.Pipe || b.Fluid == FluidRole.Tank) yield return $"💧 Holds {b.FluidCapacity} L; connects to touching pipes, tanks and machine fluid ports";
            if (b.Fluid == FluidRole.Valve) yield return "💧 Valve: a pipe that only connects while enabled (logic-controllable)";
            if (b.Fluid == FluidRole.None && b.FluidCapacity > 0) yield return "💧 Fluid in: back face · fluid out: front face";
            if (b.Extractor == ExtractorKind.OreDrill) yield return $"⛏ Mines one ore every {b.ExtractInterval} s from the deposit beneath (finite, regrows over time)";
            if (b.Extractor == ExtractorKind.Harvester) yield return $"🧺 Every {b.ExtractInterval} s collects produce within {b.WorkRadius} m and replants with held seeds";
            if (b.Extractor == ExtractorKind.FishTrap) yield return $"🐟 Catches a fish every {b.ExtractInterval} s (place in water)";
            if (b.IsController) yield return "🔀 Logic controller: IF sensor condition(s) THEN enable/disable chosen machines";
            if (b.IsCommunicationStation) yield return "📡 The goal: power it and transmit to contact the outside world";
        }

        private void EngineeringPage()
        {
            string[] principles =
            {
                "Mechanical power: generators (water wheels, windmills, steam engines) drive every touching shaft, gearbox and machine as one network. " +
                $"Each shaft or gearbox loses {Factory.TransmissionLossPerPart:P1} of the power it carries. When demand exceeds supply, every machine on the network slows proportionally.",
                "Gear ratios: a gearbox multiplies speed toward its front face. Generators insist on their own speed — if two generators would be forced to different speeds the network jams and stops safely. Separate them or match the ratio.",
                "Water wheels need flowing water around them (more water contact = more power). Windmills produce more when built higher and when the wind picks up.",
                $"Steam: boilers burn fuel to turn water into steam (1 L water → 1 L steam). Engines and turbines consume {Factory.SteamPerKJ} L of steam per kJ of work. Pipes carry one fluid at a time; mixing fluids blocks the network.",
                "Electricity: everything within a pole's range joins the grid. Batteries absorb surplus and cover shortages up to their rated power. Solar follows the sun; wind follows the weather.",
                $"Logistics: conveyors hold {Factory.BeltCapacity} items per tile and back up when blocked — nothing is ever deleted. Machines place finished goods onto a conveyor in front of them. Inserters move one item at a time between neighbours.",
                "Farming: crop plots grow seeds into harvests; irrigation (nearby water or piped water) makes them grow at full speed. Harvesters collect from farms, pens and fish traps and replant automatically.",
                "Logic: controllers read sensors (storage fill, battery charge, fluid level, item count, power, time of day) and switch machines on or off. Rules are data only — safe and predictable.",
            };
            foreach (var p in principles) Add(_hbPage, new Label(p), "fn-notes");
        }

        private void SearchPage(string q)
        {
            Add(_hbPage, new Label("Items"), "fn-h2");
            ItemsPage(q);
            Add(_hbPage, new Label("Machines & structures"), "fn-h2");
            MachinesPage(q);
        }
    
        /// <summary>What the land offers: every gatherable node with its in-game look (rendered from the world model),
        /// how to recognise it and what it yields. Recipes and progression stay for the player to discover.</summary>
        private void NaturePage()
        {
            Add(_hbPage, new Label("Nature"), "fn-section-label");
            Add(_hbPage, new Label("Things you can gather by hand or with tools. Look for the shape: plants and rocks that do not match these are scenery."), "fn-muted");
            foreach (var n in Context.Database.Resources.Nodes)
            {
                if (n == null || n.Kind == FromNothing.World.FeatureKind.WildAnimal) continue;
                var row = Add(_hbPage, new VisualElement(), "fn-recipe");
                var icon = Add(row, new VisualElement(), "fn-nature-icon");
                if (n.Illustration != null) icon.style.backgroundImage = new StyleBackground(n.Illustration);
                var col = Add(row, new VisualElement(), "fn-nature-text");
                Add(col, new Label(n.DisplayName), "fn-binding-keys");
                if (!string.IsNullOrEmpty(n.Recognise)) Add(col, new Label(n.Recognise), "fn-muted");
                var yields = n.DepletionYield.Concat(n.PerHitYield).Where(y => y.Item != null).Select(y => y.Item.DisplayName).Distinct();
                string how = n.Interaction == NodeInteraction.Pickup ? $"{GameInput.InteractKey}: {n.Verb.ToLowerInvariant()} by hand" : $"{GameInput.PrimaryKey}: {n.Verb.ToLowerInvariant()}" + (string.IsNullOrEmpty(n.RequiredToolTag) ? "" : $" (needs a {n.RequiredToolTag})");
                Add(col, new Label($"{how} · gives {string.Join(", ", yields)}"), "fn-muted");
            }
        }
    
        private string CostOf(string recipeOrBuild)
        {
            var db = Context.Database.Items;
            foreach (var r in db.Recipes) if (r != null && r.Id == recipeOrBuild) return string.Join(", ", r.Inputs.Where(a => a.Item != null).Select(a => $"{a.Count} {a.Item.DisplayName}"));
            var b = db.GetBuildable(recipeOrBuild);
            return b != null ? string.Join(", ", b.Cost.Where(a => a.Item != null).Select(a => $"{a.Count} {a.Item.DisplayName}")) : "?";
        }

        /// <summary>Night survival, written from the live item database (recipes and costs are never hard-coded here).</summary>
        private void NightPage()
        {
            void P(string head, string body) { Add(_hbPage, new Label(head), "fn-section-label"); Add(_hbPage, new Label(body), "fn-muted"); }
            string e = GameInput.InteractKey, sec = KeyOf(GameInput.Current?.Secondary);
            P("Nights", "Nights are dark but moonlit. Open ground stays readable; under trees you will want a flame. (Settings → Accessibility → Night visibility.)");
            P("Torch", $"Craft by hand: {CostOf("torch")}. Hold it next to a burning campfire or standing torch and press {sec} to light it; {sec} again puts it out, and putting it away puts it out too. A torch burns about six in-game hours in total and is used up when the fibre is gone.");
            P("Standing torch", $"Build: {CostOf("standing_torch")}. Put sticks or logs in its slots — it burns them slowly (a log keeps it alight for about four in-game hours). Switch it off in its panel ({e}) to put it out; switch it on to relight while fuel remains.");
            P("Campfire", $"Build: {CostOf("campfire")}. With fuel inside it burns, lights the camp and cooks raw food. No fuel, no flame.");
            P("Sleeping", $"Build a Primitive Bedroll ({CostOf("bedroll")}). Between 19:00 and 05:00 look at it and press {e} to sleep until 06:00. Sleep restores stamina but not health, and you wake a little hungrier and thirstier — you cannot fall asleep when starving or parched.");
            P("Sleeping together", $"In multiplayer everyone in the world must be in a bed before the night passes; the screen shows how many are asleep. Press {e} to get up again while you wait.");
            P("While you sleep", "The night still happens: fires and torches burn their fuel, crops grow if watered, pens and machines work as long as they have inputs, fuel, water, power and room for their output.");
            P("Later light", "Candles, oil lamps and metal lanterns, gas light and finally electric lamps, street lights and automatic daylight switches belong to later ages and are not in the game yet.");
        }

        private static string KeyOf(UnityEngine.InputSystem.InputAction a) => GameInput.KeyFor(a);
    }
}
