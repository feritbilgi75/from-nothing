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
            _current.transform.localPosition = Vector3.zero;
            _current.transform.localRotation = Quaternion.identity;
            // Normalise held size: longest dimension ~0.45 m so every item reads as hand-held.
            var rs = _current.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (longest > 0.001f) _current.transform.localScale *= 0.28f / longest;
                // Centre the item on the holder so every model sits in the hand the same way.
                b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                _current.transform.position += transform.position - b.center;
            }
        }

        public void PlaySwing(float duration) { _swingT = 0f; _swingDuration = duration; }

        public void Tick(float speed, Vector2 lookDelta, float motion, float dt)
        {
            _bobPhase += dt * Mathf.Lerp(0f, 9f, Mathf.Clamp01(speed / 6f));
            float bob = motion * Mathf.Clamp01(speed / 5f);
            Vector3 pos = RestPosition + new Vector3(Mathf.Cos(_bobPhase) * 0.012f, Mathf.Abs(Mathf.Sin(_bobPhase)) * 0.018f, 0f) * bob;
            _lookSway = Vector2.Lerp(_lookSway, lookDelta * 0.02f * motion, dt * 10f);
            Quaternion rot = Quaternion.Euler(RestEuler + new Vector3(_lookSway.y, -_lookSway.x, 0f) * 4f);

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
