using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// First-person held item: placement from the data-driven ViewModelCatalog (grip point, rotation, size), idle sway,
    /// walk bob, equip transition, per-use animation (chop, mine, cast, eat) and a near-wall retract so the item does not
    /// clip into trees, rocks and walls. Visual only; authoritative item state, reach and damage live elsewhere.
    /// The grip point is the attachment for future first-person hands.
    /// </summary>
    public sealed class ViewModel : MonoBehaviour
    {
        public Vector3 RestPosition = new Vector3(0.32f, -0.33f, 0.55f);
        public Vector3 RestEuler = new Vector3(-8f, -12f, 6f);
        public LayerMask ClipMask = ~0;
        [Range(0f, 1f)] public float MotionScale = 1f;
        [Tooltip("Gameplay FOV at which catalog positions are authored; other FOVs are compensated.")]
        public float ReferenceFov = 75f;

        private static ViewModelCatalog _catalog;
        private GameObject _current;
        private Object _shown;
        private ViewModelCatalog.Profile _profile;
        private float _swingT = -1f, _swingDuration = 0.6f, _equipT = 1f;
        private float _bobPhase, _retract;
        private Vector2 _lookSway;
        private Vector3 _tipLocal;

        public bool HasTip => _current != null;
        private Transform _flame;
        /// <summary>World position of the held item's "Flame" anchor (torch head), if it has one.</summary>
        public bool FlameWorld(out Vector3 pos)
        {
            pos = default;
            if (_current == null || _flame == null || _equipT < 0.6f) return false;
            pos = _flame.position;
            return true;
        }
        /// <summary>The end of the held item farthest out from the hand (rod tip) in world space.</summary>
        public Vector3 TipWorld => _current != null ? transform.TransformPoint(_tipLocal) : transform.position;
        /// <summary>Grip point (hand attachment) in world space.</summary>
        public Vector3 GripWorld => transform.position;
        public ViewModelCatalog.Profile Profile => _profile;

        public static ViewModelCatalog Catalog
        {
            get
            {
                if (_catalog == null) _catalog = Resources.Load<ViewModelCatalog>("FN/ViewModelCatalog");
                if (_catalog == null) _catalog = ScriptableObject.CreateInstance<ViewModelCatalog>();
                return _catalog;
            }
        }

        public void Show(FromNothing.Items.ItemDefinition def)
        {
            if (_shown == (Object)def) return;
            _shown = def;
            if (_current != null) Destroy(_current);
            _current = null;
            _profile = null;
            _flame = null;
            if (def == null || def.WorldModel == null) return;
            _profile = Catalog.For(def.Id);
            _current = Instantiate(def.WorldModel, transform);
            foreach (var c in _current.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var lg in _current.GetComponentsInChildren<LODGroup>()) { lg.ForceLOD(0); }
            foreach (var r in _current.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.gameObject.layer = gameObject.layer;
            }
            Place(_current.transform, _profile);
            _flame = null;
            foreach (var t in _current.GetComponentsInChildren<Transform>(true)) if (t.name == "Flame") { _flame = t; break; }
            _equipT = 0f;
        }

        /// <summary>Places an item instance (child of the hand anchor) so its grip point sits on the anchor.</summary>
        public static void Place(Transform item, ViewModelCatalog.Profile p)
        {
            item.localRotation = Quaternion.identity;
            item.localPosition = Vector3.zero;
            item.localScale = Vector3.one;
            // bounds in the item's own (prefab root) frame
            var rs = item.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var toItem = item.worldToLocalMatrix;
            Bounds b = default; bool first = true;
            foreach (var r in rs)
            {
                var rb = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = rb.center + Vector3.Scale(rb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var l = toItem.MultiplyPoint3x4(c);
                    if (first) { b = new Bounds(l, Vector3.zero); first = false; } else b.Encapsulate(l);
                }
            }
            float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            float scale = p.Length > 0f && longest > 0.001f ? p.Length / longest : 1f;
            var grip = new Vector3(b.center.x, Mathf.Lerp(b.min.y, b.max.y, p.Grip), b.center.z) * scale;
            var rot = SpinLean(p.Euler);
            item.localScale = Vector3.one * scale;
            item.localRotation = rot;
            item.localPosition = -(rot * grip);
        }

        /// <summary>Euler.y spins the item about its own handle axis (edge direction); Euler.x / Euler.z then lean the
        /// handle forward / sideways in camera space, so the lean does not change with the spin.</summary>
        public static Quaternion SpinLean(Vector3 e) => Quaternion.Euler(e.x, 0f, e.z) * Quaternion.Euler(0f, e.y, 0f);

        private void UpdateTip()
        {
            if (_current == null) return;
            var rs = _current.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float best = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                var l = transform.InverseTransformPoint(c);
                float score = l.z + l.y * 0.6f;
                if (score > best) { best = score; _tipLocal = l; }
            }
        }

        public void PlaySwing(float duration) { _swingT = 0f; _swingDuration = Mathf.Max(0.2f, duration); }

        public void Tick(float speed, Vector2 lookDelta, float motion, float dt)
        {
            motion *= MotionScale;
            var p = _profile;
            Vector3 rest = p != null ? p.Position : RestPosition;
            _bobPhase += dt * Mathf.Lerp(0f, 9f, Mathf.Clamp01(speed / 6f));
            float bob = motion * Mathf.Clamp01(speed / 5f);
            Vector3 pos = rest + new Vector3(Mathf.Cos(_bobPhase) * 0.012f, Mathf.Abs(Mathf.Sin(_bobPhase)) * 0.018f, 0f) * bob;
            _lookSway = Vector2.Lerp(_lookSway, lookDelta * 0.02f * motion, dt * 10f);
            Quaternion rot = Quaternion.Euler(new Vector3(_lookSway.y, -_lookSway.x, 0f) * 4f);

            // equip: rise from below the screen
            if (_equipT < 1f)
            {
                _equipT = Mathf.Min(1f, _equipT + dt / Mathf.Max(0.05f, p != null ? p.EquipSeconds : 0.25f));
                float e = 1f - Mathf.SmoothStep(0f, 1f, _equipT);
                pos += new Vector3(0.04f, -0.32f, -0.05f) * e;
                rot = rot * Quaternion.Euler(35f * e, 0f, -10f * e);
            }

            if (_swingT >= 0f)
            {
                _swingT += dt;
                float k = Mathf.Clamp01(_swingT / _swingDuration);
                var use = p != null ? p.Use : ViewModelCatalog.Use.Chop;
                switch (use)
                {
                    case ViewModelCatalog.Use.Chop:
                    {
                        // diagonal chop: wind up back and to the right, fast strike down-left through the target, recover
                        float a = k < 0.32f ? Mathf.SmoothStep(0f, 1f, k / 0.32f) : k < 0.46f ? Mathf.Lerp(1f, -1f, (k - 0.32f) / 0.14f) : Mathf.Lerp(-1f, 0f, Mathf.SmoothStep(0f, 1f, (k - 0.46f) / 0.54f));
                        rot = Quaternion.AngleAxis(a > 0f ? -28f * a : -55f * a, new Vector3(1f, 0f, -0.35f).normalized) * rot; // wind-up back 28°, strike forward 55°
                        pos += new Vector3(-0.06f * Mathf.Max(0f, -a), 0.06f * Mathf.Max(0f, a) - 0.05f * Mathf.Max(0f, -a), 0.06f * Mathf.Abs(a));
                        break;
                    }
                    case ViewModelCatalog.Use.Mine:
                    {
                        // overhead swing: lift high, drive the point down, recover
                        float a = k < 0.35f ? Mathf.SmoothStep(0f, 1f, k / 0.35f) : k < 0.5f ? Mathf.Lerp(1f, -0.9f, (k - 0.35f) / 0.15f) : Mathf.Lerp(-0.9f, 0f, Mathf.SmoothStep(0f, 1f, (k - 0.5f) / 0.5f));
                        rot = Quaternion.AngleAxis(a > 0f ? -35f * a : -60f * a, Vector3.right) * rot;
                        pos += new Vector3(-0.02f, 0.09f * Mathf.Max(0f, a) - 0.06f * Mathf.Max(0f, -a), 0.07f * Mathf.Abs(a));
                        break;
                    }
                    case ViewModelCatalog.Use.Eat:
                    {
                        float a = Mathf.Sin(k * Mathf.PI);
                        pos = Vector3.Lerp(pos, new Vector3(0.02f, -0.12f, 0.2f), a);
                        rot = rot * Quaternion.Euler(-20f * a, 25f * a, 0f);
                        break;
                    }
                    default:
                    {
                        float a = Mathf.Sin(k * Mathf.PI);
                        rot = Quaternion.AngleAxis(-25f * a, Vector3.right) * rot;
                        pos += new Vector3(0f, 0.03f, 0.08f) * a;
                        break;
                    }
                }
                if (k >= 1f) _swingT = -1f;
            }

            // near-wall retract: pull the item back and down instead of clipping into geometry
            float want = 0f;
            var cam = transform.parent;
            if (cam != null && _current != null && Physics.SphereCast(cam.position, 0.08f, cam.forward, out var hit, 0.8f, ClipMask, QueryTriggerInteraction.Ignore))
                want = Mathf.Clamp01((0.8f - hit.distance) / 0.6f);
            _retract = Mathf.MoveTowards(_retract, want, dt * 4f);
            pos += new Vector3(0.02f, -0.1f, -0.22f) * _retract;
            rot = rot * Quaternion.Euler(25f * _retract, 0f, 0f);

            // FOV-independent presentation: scale position and size together by the frustum ratio so the item covers the
            // same part of the screen at any gameplay FOV (equivalent to a fixed viewmodel FOV, without a second camera).
            float fovK = 1f;
            var c = cam != null ? cam.GetComponent<Camera>() : null;
            if (c != null) fovK = Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(ReferenceFov * 0.5f * Mathf.Deg2Rad);
            transform.localPosition = pos * fovK;
            transform.localRotation = rot;
            transform.localScale = Vector3.one * fovK;
            UpdateTip();
        }
    }
}
