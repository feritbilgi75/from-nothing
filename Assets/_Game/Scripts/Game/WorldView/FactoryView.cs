using System.Collections.Generic;
using FromNothing.Items;
using FromNothing.Simulation;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>Visual + collider for one placed entity. Holds no gameplay state.</summary>
    public sealed class EntityView : MonoBehaviour
    {
        public Entity Entity;
        public Transform Rotor;
        public Transform Crop;
        public Renderer StatusLight;
        public Vector3 RotorAxis = Vector3.forward;
        public readonly List<GameObject> BeltVisuals = new List<GameObject>();
        public readonly List<int> BeltVisualIds = new List<int>();
        private float _bob;
        private Vector3 _basePos;
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock _mpb;

        public void Init(Entity e)
        {
            Entity = e;
            _basePos = transform.position;
            Rotor = transform.Find("Model/Rotor") ?? transform.Find("Rotor");
            Crop = transform.Find("Crop");
            var light = transform.Find("StatusLight");
            if (light != null) StatusLight = light.GetComponent<Renderer>();
            _mpb = new MaterialPropertyBlock();
        }

        public static Color StatusColor(MachineStatus s)
        {
            switch (s)
            {
                case MachineStatus.Working: return new Color(0.45f, 0.85f, 0.45f);
                case MachineStatus.LowPower: return new Color(0.98f, 0.8f, 0.3f);
                case MachineStatus.Idle: case MachineStatus.MissingInputs: case MachineStatus.NoRecipe: return new Color(0.95f, 0.92f, 0.85f);
                case MachineStatus.Disabled: return new Color(0.45f, 0.5f, 0.6f);
                default: return new Color(0.92f, 0.38f, 0.33f);
            }
        }

        public void Tick(float dt)
        {
            var e = Entity;
            if (Rotor != null && e.Rpm > 0.01f && e.Status != MachineStatus.Jammed && (e.PowerFactor > 0.01f || e.Def.Mechanical == MechanicalRole.Generator || e.Def.Mechanical == MechanicalRole.Shaft || e.Def.Mechanical == MechanicalRole.Gearbox || e.Def.Electrical == ElectricalRole.Generator))
                Rotor.Rotate(RotorAxis, e.Rpm * 6f * dt, Space.Self);
            else if (Rotor != null && (e.Def.Source == GeneratorSource.Wind || e.Def.Source == GeneratorSource.WaterFlow) && e.Enabled)
                Rotor.Rotate(RotorAxis, 40f * dt * (e.EnvironmentFactor + 0.2f), Space.Self);

            if (Crop != null)
            {
                bool growing = e.Status == MachineStatus.Working || e.Status == MachineStatus.LowPower;
                float k = growing ? 0.12f + 0.88f * Mathf.Clamp01(e.Progress) : (e.Output != null && e.Output.FilledSlots() > 0 ? 1f : 0.05f);
                Crop.localScale = Vector3.Lerp(Crop.localScale, new Vector3(1f, Mathf.Max(0.02f, k), 1f), dt * 3f);
            }

            if (StatusLight != null)
            {
                _mpb.SetColor(ColorId, StatusColor(e.Status));
                StatusLight.SetPropertyBlock(_mpb);
            }

            // Subtle "working" motion for processing machines without rotating parts.
            if (e.IsMachine && Rotor == null && Crop == null && e.Def.Category != BuildCategory.Farming && e.Def.Category != BuildCategory.Animals)
            {
                _bob = e.Status == MachineStatus.Working ? _bob + dt * 9f : 0f;
                float s = e.Status == MachineStatus.Working ? 1f + Mathf.Sin(_bob) * 0.012f : 1f;
                transform.localScale = new Vector3(1f, s, 1f);
            }
        }
    }

    /// <summary>Keeps entity visuals in sync with the (mirrored) factory and renders belt items with pooled meshes.</summary>
    public sealed class FactoryView : MonoBehaviour
    {
        private GameContext _ctx;
        private Factory _bound;
        private Transform _root;
        private readonly Dictionary<ulong, EntityView> _views = new Dictionary<ulong, EntityView>();
        private readonly Dictionary<int, Stack<GameObject>> _itemPool = new Dictionary<int, Stack<GameObject>>();
        private Transform _poolRoot;

        public bool TryGetView(ulong id, out EntityView v) => _views.TryGetValue(id, out v);

        private void Awake()
        {
            _root = new GameObject("FactoryEntities").transform;
            _poolRoot = new GameObject("BeltItemPool").transform;
            _poolRoot.gameObject.SetActive(false);
        }

        private void Update()
        {
            _ctx ??= GameContext.Current;
            if (_ctx == null) return;
            if (_bound != _ctx.Factory) Rebind(_ctx.Factory);
            if (_bound == null) return;
            float dt = Time.deltaTime;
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
        }

        private void Remove(Entity e)
        {
            if (!_views.TryGetValue(e.Id, out var v)) return;
            ReleaseBelt(v);
            _views.Remove(e.Id);
            if (v != null) Destroy(v.gameObject);
        }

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
