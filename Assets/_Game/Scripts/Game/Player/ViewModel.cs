using System.Collections.Generic;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>First-person held item with procedural idle sway, movement bob and swing animation.</summary>
    public sealed class ViewModel : MonoBehaviour
    {
        public Vector3 RestPosition = new Vector3(0.32f, -0.33f, 0.55f);
        public Vector3 RestEuler = new Vector3(-8f, -12f, 6f);

        private GameObject _current;
        private Object _shown;
        private float _swingT = -1f, _swingDuration = 0.6f;
        private float _bobPhase;
        private Vector2 _lookSway;
        private Vector3 _tipLocal;
        private Vector3 _restPos, _restEuler;

        /// <summary>
        /// Per-item grip: rotation of the model inside the hand plus an optional pose override. Tools hold the head
        /// up with the cutting edge facing away from the player; the rod points forward and up out of the hand.
        /// </summary>
        private struct Grip { public Vector3 Euler; public Vector3? Pos; public Vector3? PoseEuler; public float Size; }
        private static readonly Dictionary<string, Grip> Grips = new Dictionary<string, Grip>
        {
            { "stone_axe", new Grip { Euler = new Vector3(0f, 180f, 0f), Size = 0.34f } },
            { "stone_pickaxe", new Grip { Euler = new Vector3(0f, 180f, 0f), Size = 0.34f } },
            { "fishing_rod", new Grip { Euler = new Vector3(52f, 0f, 14f), Pos = new Vector3(0.26f, -0.36f, 0.32f), PoseEuler = new Vector3(-4f, -10f, 0f), Size = 1.15f } },
        };

        public bool HasTip => _current != null;
        /// <summary>The end of the held item farthest out from the hand (rod tip) in world space.</summary>
        public Vector3 TipWorld => _current != null ? transform.TransformPoint(_tipLocal) : transform.position;

        public void Show(FromNothing.Items.ItemDefinition def)
        {
            if (_shown == (Object)def) return;
            _shown = def;
            if (_current != null) Destroy(_current);
            _current = null;
            if (def == null || def.WorldModel == null) return;
            _current = Instantiate(def.WorldModel, transform);
            foreach (var c in _current.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var r in _current.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.gameObject.layer = gameObject.layer;
            }
            Grips.TryGetValue(def.Id ?? "", out var grip);
            _restPos = grip.Pos ?? RestPosition;
            _restEuler = grip.PoseEuler ?? RestEuler;
            _current.transform.localPosition = Vector3.zero;
            _current.transform.localRotation = Quaternion.Euler(grip.Euler);
            // Normalise held size: longest dimension ~0.45 m so every item reads as hand-held.
            var rs = _current.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                float size = grip.Size > 0f ? grip.Size : 0.28f;
                if (longest > 0.001f) _current.transform.localScale *= size / longest;
                b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                if (grip.Pos.HasValue)
                {
                    // Long items (rod, modelled along +Y): the butt sits in the hand and the length extends along the grip axis.
                    var axis = Quaternion.Euler(grip.Euler) * Vector3.up;
                    _current.transform.position += transform.position - b.center + transform.TransformVector(axis * (size * 0.47f));
                }
                else _current.transform.position += transform.position - b.center; // centre in the hand
                // Tip = bounds corner farthest along the item's outward direction (forward and up from the hand).
                b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                float best = float.MinValue;
                for (int i = 0; i < 8; i++)
                {
                    var c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                    var l = transform.InverseTransformPoint(c);
                    float score = l.z + l.y * 0.6f;
                    if (score > best) { best = score; _tipLocal = l; }
                }
            }
        }

        public void PlaySwing(float duration) { _swingT = 0f; _swingDuration = duration; }

        public void Tick(float speed, Vector2 lookDelta, float motion, float dt)
        {
            _bobPhase += dt * Mathf.Lerp(0f, 9f, Mathf.Clamp01(speed / 6f));
            float bob = motion * Mathf.Clamp01(speed / 5f);
            if (_current == null) { _restPos = RestPosition; _restEuler = RestEuler; }
            Vector3 pos = _restPos + new Vector3(Mathf.Cos(_bobPhase) * 0.012f, Mathf.Abs(Mathf.Sin(_bobPhase)) * 0.018f, 0f) * bob;
            _lookSway = Vector2.Lerp(_lookSway, lookDelta * 0.02f * motion, dt * 10f);
            Quaternion rot = Quaternion.Euler(_restEuler + new Vector3(_lookSway.y, -_lookSway.x, 0f) * 4f);

            if (_swingT >= 0f)
            {
                _swingT += dt;
                float k = Mathf.Clamp01(_swingT / _swingDuration);
                // Wind up (0..0.3) then fast strike (0.3..0.45) then recover.
                float angle = k < 0.3f ? Mathf.SmoothStep(0f, -35f, k / 0.3f)
                            : k < 0.45f ? Mathf.Lerp(-35f, 70f, (k - 0.3f) / 0.15f)
                            : Mathf.SmoothStep(70f, 0f, (k - 0.45f) / 0.55f);
                rot = rot * Quaternion.Euler(angle, 0f, angle * 0.25f);
                pos += new Vector3(-0.05f, 0.05f, 0.08f) * Mathf.Sin(k * Mathf.PI);
                if (k >= 1f) _swingT = -1f;
            }
            transform.localPosition = pos;
            transform.localRotation = rot;
        }
    }
}
