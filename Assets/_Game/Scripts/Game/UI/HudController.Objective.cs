using System.Collections.Generic;
using System.Linq;
using FromNothing.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace FromNothing.Game
{
    /// <summary>
    /// Always-visible objective tracker (top right): the technologies that can be researched right now, each
    /// milestone with live progress, and what completing it unlocks. Replaces having to dig through the handbook.
    /// </summary>
    public sealed partial class HudController
    {
        private VisualElement _objective;
        private float _objectiveTimer = 1f;
        private string _objectiveKey;

        private void BuildObjective()
        {
            _objective = Add(_hud, new VisualElement { pickingMode = PickingMode.Ignore }, "fn-objective");
        }

        private void UpdateObjective()
        {
            if (_objective == null || Context.Progression == null) return;
            // AF6: the persistent tracker is optional (pause menu); the same information stays in the handbook.
            if (!GameSettings.Current.ShowDiscoveryPanel) { if (_objectiveKey != "hidden") { _objective.Clear(); Toggle(_objective, false); _objectiveKey = "hidden"; } return; }
            TickOreScan();
            _objectiveTimer += Time.deltaTime;
            if (_objectiveTimer < 0.5f) return;
            _objectiveTimer = 0f;

            var db = Context.Database.Items;
            var prog = Context.Progression;
            var next = db.Technologies.Where(t => t != null && !prog.IsUnlocked(t.Id) && prog.PrerequisitesMet(t))
                .OrderBy(t => t.Age).ThenBy(t => t.Milestones.Length).Take(2).ToList();

            // Rebuild only when something visible changed (cheap string key of the progress values).
            var rows = new List<(TechnologyDefinition t, int i, float have, float need)>();
            foreach (var t in next)
                for (int i = 0; i < t.Milestones.Length; i++)
                {
                    float p = FactorySync.MilestoneProgress(Context, t, i);
                    rows.Add((t, i, Mathf.Floor(p * t.Milestones[i].Amount), t.Milestones[i].Amount));
                }
            string key = string.Join("|", next.Select(t => t.Id)) + ":" + string.Join(",", rows.Select(r => r.have)) + ":" + OreFinderKey();
            if (key == _objectiveKey) return;
            _objectiveKey = key;

            _objective.Clear();
            Toggle(_objective, true);
            if (next.Count > 0) Add(_objective, new Label("NEXT DISCOVERY"), "fn-objective-header");
            foreach (var t in next)
            {
                var card = Add(_objective, new VisualElement(), "fn-objective-card");
                Add(card, new Label($"{t.DisplayName}  ·  Age {t.Age}"), "fn-objective-title");
                foreach (var r in rows.Where(r => r.t == t))
                {
                    var m = t.Milestones[r.i];
                    bool done = r.have >= r.need;
                    var line = Add(card, new VisualElement(), "fn-objective-row");
                    Add(line, new Label((done ? "✓ " : "") + m.Description), "fn-objective-text", done ? "fn-objective-text--done" : "fn-objective-text--todo");
                    if (m.Kind != MilestoneKind.None)
                        Add(line, new Label(FormatAmount(r.have, r.need, m.Kind)), "fn-objective-count");
                    var bar = Add(card, new VisualElement(), "fn-objective-bar");
                    Add(bar, new VisualElement(), "fn-objective-fill").style.width = Length.Percent(Mathf.Clamp01(r.have / Mathf.Max(1f, r.need)) * 100f);
                }
                var unlocks = UnlockNames(t);
                if (unlocks.Count > 0)
                    Add(card, new Label("Unlocks: " + string.Join(", ", unlocks.Take(6)) + (unlocks.Count > 6 ? $" +{unlocks.Count - 6} more" : "")), "fn-objective-unlocks");
            }
            AddOreFinder(_objective, next);
            if (_objective.childCount == 0) { Toggle(_objective, false); return; }
            Add(_objective, new Label("Tab · craft & build    E · use a station"), "fn-objective-footer");
            Add(_objective, new Label("B · walls, belts, power    H · full tree"), "fn-objective-footer");
        }

        /// <summary>What a technology unlocks, most useful first: stations and storage, machines, then structure pieces, then recipes.</summary>
        private List<string> UnlockNames(TechnologyDefinition t)
        {
            var db = Context.Database.Items;
            int Rank(BuildableDefinition b) => b.Category == BuildCategory.Station ? 0 : b.Category == BuildCategory.Storage ? 1 : b.Category == BuildCategory.Structure ? 3 : 2;
            return db.Buildables.Where(b => b != null && b.RequiredTech == t.Id).OrderBy(Rank).Select(b => b.DisplayName)
                .Concat(db.Recipes.Where(rc => rc != null && rc.RequiredTech == t.Id).Select(rc => rc.DisplayName)).Distinct().ToList();
        }

        private static string FormatAmount(float have, float need, MilestoneKind kind)
        {
            string unit = kind == MilestoneKind.MechanicalPower || kind == MilestoneKind.ElectricalPower ? " kW" : "";
            return $"{Mathf.Min(have, need):0}/{need:0}{unit}";
        }
    }
}
