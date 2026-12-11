using System.Collections.Generic;
using FromNothing.Items;
using FromNothing.Simulation;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>Keeps entity visuals in sync with the (mirrored) factory and renders belt items with pooled meshes.</summary>
    public sealed class FactoryView : MonoBehaviour
    {
        private GameContext _ctx;
        private Factory _bound;
        private Transform _root;
        private readonly Dictionary<ulong, EntityView> _views = new Dictionary<ulong, EntityView>();
        private readonly Dictionary<int, Stack<GameObject>> _itemPool = new Dictionary<int, Stack<GameObject>>();
        private Transform _poolRoot;
        private Transform _cableRoot;
        private bool _cablesDirty;
        private Material _cableMaterial;

        public bool TryGetView(ulong id, out EntityView v) => _views.TryGetValue(id, out v);

        private void Awake()
        {
            _root = new GameObject("FactoryEntities").transform;
            _poolRoot = new GameObject("BeltItemPool").transform;
            _poolRoot.gameObject.SetActive(false);
            _cableRoot = new GameObject("PowerCables").transform;
        }

        private void Update()
        {
            _ctx ??= GameContext.Current;
            if (_ctx == null) return;
            if (_bound != _ctx.Factory) Rebind(_ctx.Factory);
            if (_bound == null) return;
            float dt = Time.deltaTime;
            if (_cablesDirty) RebuildCables();
            bool isHost = NetworkSession.Instance != null && NetworkSession.Instance.Server != null;
            foreach (var v in _views.Values)
            {
                v.Tick(dt);
                if (v.Entity.Belt.Count > 0 || v.BeltVisuals.Count > 0) RenderBelt(v, isHost ? 0f : dt);
            }
        }

        private void Rebind(Factory f)
        {
            if (_bound != null) { _bound.EntityAdded -= Add; _bound.EntityRemoved -= Remove; }
            foreach (var v in _views.Values) if (v != null) { ReleaseBelt(v); Destroy(v.gameObject); }
            _views.Clear();
            _bound = f;
            if (f == null) return;
            f.EntityAdded += Add;
            f.EntityRemoved += Remove;
            foreach (var e in f.Entities.Values) Add(e);
        }

        private void Add(Entity e)
        {
            if (_views.ContainsKey(e.Id) || e.Def.Prefab == null) return;
            var go = Instantiate(e.Def.Prefab, e.VisualPosition, Quaternion.Euler(0f, e.Rotation * 90f, 0f), _root);
            go.name = $"{e.Def.Id}#{e.Id}";
            var v = go.GetComponent<EntityView>() ?? go.AddComponent<EntityView>();
            v.Init(e);
            _views[e.Id] = v;
            _ctx.Audio?.Play(SfxId.Place, e.VisualPosition);
            if (e.Def.Electrical == ElectricalRole.Pole) _cablesDirty = true;
        }

        private void Remove(Entity e)
        {
            if (e.Def.Electrical == ElectricalRole.Pole) _cablesDirty = true;
            if (!_views.TryGetValue(e.Id, out var v)) return;
            ReleaseBelt(v);
            _views.Remove(e.Id);
            if (v != null) Destroy(v.gameObject);
        }

        // ------------------------------------------------------------------ power cables (visual only)

        private void RebuildCables()
        {
            _cablesDirty = false;
            for (int i = _cableRoot.childCount - 1; i >= 0; i--) Destroy(_cableRoot.GetChild(i).gameObject);
            if (_bound == null) return;
            if (_cableMaterial == null)
            {
                _cableMaterial = new Material(Shader.Find("FromNothing/StylizedLit"));
                _cableMaterial.SetColor("_BaseColor", new Color(0.22f, 0.2f, 0.19f));
            }
            var poles = new List<Entity>();
            foreach (var e in _bound.Entities.Values) if (e.Def.Electrical == ElectricalRole.Pole) poles.Add(e);
            for (int i = 0; i < poles.Count; i++)
            for (int j = i + 1; j < poles.Count; j++)
            {
                float range = Mathf.Max(poles[i].Def.PoleRange, poles[j].Def.PoleRange);
                if ((poles[i].VisualPosition - poles[j].VisualPosition).sqrMagnitude > range * range) continue;
                foreach (float side in new[] { -0.6f, 0.6f })
                {
                    var go = new GameObject("Cable");
                    go.transform.SetParent(_cableRoot, false);
                    var lr = go.AddComponent<LineRenderer>();
                    lr.sharedMaterial = _cableMaterial;
                    lr.widthMultiplier = 0.035f;
                    lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    Vector3 a = PoleTop(poles[i], side), b = PoleTop(poles[j], side);
                    const int n = 9;
                    lr.positionCount = n;
                    float sag = Vector3.Distance(a, b) * 0.04f;
                    for (int k = 0; k < n; k++)
                    {
                        float t = k / (n - 1f);
                        lr.SetPosition(k, Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t)));
                    }
                }
            }
        }

        private static Vector3 PoleTop(Entity e, float side)
            => e.VisualPosition + Quaternion.Euler(0f, e.Rotation * 90f, 0f) * new Vector3(side, 5.72f, 0f);

        // ------------------------------------------------------------------ belt items

        private GameObject RentItem(int itemId)
        {
            if (_itemPool.TryGetValue(itemId, out var s) && s.Count > 0) { var g = s.Pop(); g.transform.SetParent(_root, false); g.SetActive(true); return g; }
            var def = _ctx.Database.Items.Get(itemId);
            GameObject go;
            if (def != null && def.WorldModel != null)
            {
                go = Instantiate(def.WorldModel, _root);
                foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                    if (longest > 0.001f) go.transform.localScale *= 0.32f / longest;
                    foreach (var r in rs) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(go.GetComponent<Collider>());
                go.transform.localScale = Vector3.one * 0.22f;
            }
            go.name = "BeltItem_" + itemId;
            return go;
        }

        private void ReturnItem(int itemId, GameObject go)
        {
            if (go == null) return;
            go.SetActive(false);
            go.transform.SetParent(_poolRoot, false);
            if (!_itemPool.TryGetValue(itemId, out var s)) _itemPool[itemId] = s = new Stack<GameObject>();
            s.Push(go);
        }

        private void ReleaseBelt(EntityView v)
        {
            for (int i = 0; i < v.BeltVisuals.Count; i++) ReturnItem(v.BeltVisualIds[i], v.BeltVisuals[i]);
            v.BeltVisuals.Clear();
            v.BeltVisualIds.Clear();
        }

        private void RenderBelt(EntityView v, float clientAdvance)
        {
            var e = v.Entity;
            // Client-side cosmetic motion between authoritative snapshots.
            if (clientAdvance > 0f && e.Belt.Count > 0)
            {
                float speed = Mathf.Max(0.1f, e.Def.TransportRate) * Factory.BeltSpacing;
                float limit = 1f;
                for (int i = 0; i < e.Belt.Count; i++)
                {
                    var b = e.Belt[i];
                    b.Position = Mathf.Min(b.Position + speed * clientAdvance, limit);
                    e.Belt[i] = b;
                    limit = b.Position - Factory.BeltSpacing;
                }
            }
            bool same = v.BeltVisualIds.Count == e.Belt.Count;
            for (int i = 0; same && i < e.Belt.Count; i++) same = v.BeltVisualIds[i] == e.Belt[i].ItemId;
            if (!same)
            {
                ReleaseBelt(v);
                foreach (var b in e.Belt) { v.BeltVisuals.Add(RentItem(b.ItemId)); v.BeltVisualIds.Add(b.ItemId); }
            }
            Vector3 fwd = Quaternion.Euler(0f, e.Rotation * 90f, 0f) * Vector3.forward;
            Vector3 start = e.VisualPosition - fwd * 0.5f + Vector3.up * 0.32f;
            for (int i = 0; i < e.Belt.Count; i++)
            {
                var t = v.BeltVisuals[i].transform;
                t.position = start + fwd * e.Belt[i].Position;
                t.rotation = Quaternion.LookRotation(fwd);
            }
        }
    }
}
