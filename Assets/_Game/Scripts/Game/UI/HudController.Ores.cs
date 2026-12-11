using System.Collections.Generic;
using System.Linq;
using FromNothing.Core;
using FromNothing.Gameplay;
using FromNothing.Items;
using FromNothing.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace FromNothing.Game
{
    /// <summary>
    /// Ore finder for the objective tracker: ore deposits sit on the surface (mostly in highlands and mountains), and
    /// players could not tell where to look. Scans the deterministic world generator around the player a few chunks
    /// per frame and shows distance and compass direction to the nearest intact deposit of every ore that is
    /// relevant now (needed by the next discoveries or used by an unlocked recipe).
    /// </summary>
    public sealed partial class HudController
    {
        private const float OreScanRadius = 1000f;
        private const int OreChunksPerFrame = 6;

        private readonly Dictionary<ChunkCoord, FeatureInstance[]> _oreChunks = new Dictionary<ChunkCoord, FeatureInstance[]>();
        private readonly List<ChunkCoord> _oreQueue = new List<ChunkCoord>();
        private readonly Dictionary<int, Vector3> _oreScanBest = new Dictionary<int, Vector3>();
        private readonly Dictionary<int, Vector3> _nearestOre = new Dictionary<int, Vector3>();
        private Vector3 _oreScanOrigin = new Vector3(1e9f, 0f, 0f);
        private float _oreRescanTimer;
        private bool _oreScanComplete;
        private IWorldGenerator _oreGen;

        private void TickOreScan()
        {
            var gen = Context.Generator;
            if (gen == null || _player == null) return;
            if (!ReferenceEquals(gen, _oreGen)) { _oreGen = gen; _oreChunks.Clear(); _nearestOre.Clear(); _oreQueue.Clear(); _oreScanOrigin = new Vector3(1e9f, 0f, 0f); }

            var p = _player.transform.position;
            if (_oreQueue.Count == 0)
            {
                _oreRescanTimer -= Time.deltaTime;
                bool moved = (new Vector2(p.x - _oreScanOrigin.x, p.z - _oreScanOrigin.z)).sqrMagnitude > 40f * 40f;
                if (!moved && _oreRescanTimer > 0f) return;
                StartOreScan(gen, p);
            }

            int generated = 0;
            while (_oreQueue.Count > 0 && generated < OreChunksPerFrame)
            {
                var cc = _oreQueue[_oreQueue.Count - 1];
                _oreQueue.RemoveAt(_oreQueue.Count - 1);
                if (!_oreChunks.TryGetValue(cc, out var feats)) { feats = gen.GenerateFeatures(cc, FeatureKind.OreDeposit); _oreChunks[cc] = feats; generated++; }
                foreach (var f in feats)
                {
                    if (Context.WorldState != null && Context.WorldState.TryGet(f.Id, out var st) && st.Depleted) continue;
                    float d = (new Vector2(f.Position.x - _oreScanOrigin.x, f.Position.z - _oreScanOrigin.z)).sqrMagnitude;
                    if (d > OreScanRadius * OreScanRadius) continue;
                    if (!_oreScanBest.TryGetValue(f.Species, out var best) || d < (new Vector2(best.x - _oreScanOrigin.x, best.z - _oreScanOrigin.z)).sqrMagnitude)
                        _oreScanBest[f.Species] = f.Position;
                }
            }
            if (_oreQueue.Count == 0)
            {
                _nearestOre.Clear();
                foreach (var kv in _oreScanBest) _nearestOre[kv.Key] = kv.Value;
                _oreScanComplete = true;
                _oreRescanTimer = 6f;
            }
        }

        private void StartOreScan(IWorldGenerator gen, Vector3 p)
        {
            _oreScanOrigin = p;
            _oreScanBest.Clear();
            float cs = gen.Settings.ChunkSize;
            int minX = Mathf.FloorToInt((p.x - OreScanRadius) / cs), maxX = Mathf.FloorToInt((p.x + OreScanRadius) / cs);
            int minZ = Mathf.FloorToInt((p.z - OreScanRadius) / cs), maxZ = Mathf.FloorToInt((p.z + OreScanRadius) / cs);
            var all = new List<ChunkCoord>();
            for (int z = minZ; z <= maxZ; z++)
            for (int x = minX; x <= maxX; x++)
            {
                var cc = new ChunkCoord(x, z);
                if (gen.IsChunkInWorld(cc)) all.Add(cc);
            }
            // Farthest first, so popping from the end processes the nearest chunks first.
            Vector2 c = new Vector2(p.x / cs - 0.5f, p.z / cs - 0.5f);
            all.Sort((a, b) => (new Vector2(b.X, b.Z) - c).sqrMagnitude.CompareTo((new Vector2(a.X, a.Z) - c).sqrMagnitude));
            _oreQueue.AddRange(all);
        }

        /// <summary>Ore species relevant now: needed (through recipes) by the next discoveries, or an input of an unlocked recipe.</summary>
        private List<(int species, string name)> RelevantOres(List<TechnologyDefinition> next)
        {
            var db = Context.Database.Items;
            var prog = Context.Progression;
            var oreBySpecies = new Dictionary<int, ResourceNodeDefinition>();
            foreach (var n in Context.Database.Resources.Nodes)
                if (n != null && n.Kind == FeatureKind.OreDeposit && n.PerHitYield.Length > 0 && n.PerHitYield[0].Item != null && !oreBySpecies.ContainsKey(n.Species))
                    oreBySpecies[n.Species] = n;

            var wanted = new HashSet<ItemDefinition>();
            var frontier = new List<ItemDefinition>();
            void Want(ItemDefinition it) { if (it != null && wanted.Add(it)) frontier.Add(it); }
            foreach (var t in next)
                foreach (var m in t.Milestones)
                {
                    if (string.IsNullOrEmpty(m.TargetId)) continue;
                    Want(db.Get(db.GetId(m.TargetId)));
                    var b = db.GetBuildable(m.TargetId);
                    if (b != null) foreach (var c in b.Cost) Want(c.Item);
                }
            foreach (var r in db.Recipes)
                if (r != null && (prog == null || prog.IsUnlocked(r.RequiredTech))) foreach (var i in r.Inputs) Want(i.Item);
            // Follow recipes backwards a few steps (bronze tool -> bronze ingot -> copper and tin ore).
            for (int depth = 0; depth < 4 && frontier.Count > 0; depth++)
            {
                var items = frontier.ToList();
                frontier.Clear();
                foreach (var r in db.Recipes)
                    if (r != null && r.Outputs.Any(o => items.Contains(o.Item))) foreach (var i in r.Inputs) Want(i.Item);
            }
            return oreBySpecies.Where(kv => wanted.Contains(kv.Value.PerHitYield[0].Item))
                .OrderBy(kv => kv.Key).Select(kv => (kv.Key, kv.Value.PerHitYield[0].Item.DisplayName)).ToList();
        }

        private void AddOreFinder(VisualElement parent, List<TechnologyDefinition> next)
        {
            var ores = RelevantOres(next);
            if (ores.Count == 0 || _player == null) return;
            var card = Add(parent, new VisualElement(), "fn-objective-card");
            Add(card, new Label("ORE DEPOSITS  ·  surface rocks, mine with a pickaxe"), "fn-objective-title");
            var p = _player.transform.position;
            foreach (var (species, name) in ores)
            {
                string where;
                if (_nearestOre.TryGetValue(species, out var at))
                {
                    var d = new Vector2(at.x - p.x, at.z - p.z);
                    where = $"{d.magnitude:0} m {Compass(d)}";
                }
                else where = _oreScanComplete ? $"none within {OreScanRadius:0} m, try highlands" : "searching...";
                var line = Add(card, new VisualElement(), "fn-objective-row");
                Add(line, new Label(name), "fn-objective-text", "fn-objective-text--todo");
                Add(line, new Label(where), "fn-objective-count");
            }
        }

        /// <summary>Key for the tracker rebuild check: rounded distances so the panel updates as the player walks.</summary>
        private string OreFinderKey()
        {
            if (_player == null) return "";
            var p = _player.transform.position;
            return string.Join(",", _nearestOre.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}:{Mathf.RoundToInt(new Vector2(kv.Value.x - p.x, kv.Value.z - p.z).magnitude / 5f)}:{Compass(new Vector2(kv.Value.x - p.x, kv.Value.z - p.z))}")) + (_oreScanComplete ? "c" : "");
        }

        /// <summary>Direction relative to where the player is facing (ahead, right, behind-left ...).</summary>
        private string Compass(Vector2 d)
        {
            if (d.sqrMagnitude < 9f) return "here";
            var f = _player != null ? _player.transform.forward : Vector3.forward;
            float a = Mathf.DeltaAngle(Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg);
            if (a < 0f) a += 360f;
            string[] names = { "ahead", "ahead-right", "right", "behind-right", "behind", "behind-left", "left", "ahead-left" };
            return names[Mathf.RoundToInt(a / 45f) % 8];
        }
    }
}
