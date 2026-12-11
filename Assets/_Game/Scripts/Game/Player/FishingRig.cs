using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Cosmetic fishing line for the local player: a sagging line from the rod tip to a bobber that flies out on
    /// the cast, floats and drifts while waiting, dips under on a bite and is reeled back in. Gameplay (bite timing,
    /// catch) stays in <see cref="PlayerInteractor"/> and on the host.
    /// </summary>
    public sealed class FishingRig : MonoBehaviour
    {
        public enum State { Hidden, Dangling, Flying, Floating, Bite, Reeling }

        public Material LineMaterial;
        public Material BobberMaterial;

        private const int Segments = 24;
        private LineRenderer _line;
        private Transform _bobber;
        private State _state = State.Hidden;
        private Vector3 _bobberPos, _flyFrom, _target, _hangVel;
        private float _t, _flyDuration;

        public State Current => _state;

        private void EnsureCreated()
        {
            if (_line != null) return;
            var go = new GameObject("FishingLine");
            _line = go.AddComponent<LineRenderer>();
            _line.positionCount = Segments;
            _line.useWorldSpace = true;
            _line.numCapVertices = 0;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _line.receiveShadows = false;
            // Thin near the rod, slightly wider far away so the line stays readable at casting distance.
            _line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.0025f), new Keyframe(1f, 0.018f));
            _line.startColor = _line.endColor = new Color(0.96f, 0.96f, 0.94f, 1f);
            if (LineMaterial != null) _line.sharedMaterial = LineMaterial;

            var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            b.name = "Bobber";
            Destroy(b.GetComponent<Collider>());
            b.transform.localScale = new Vector3(0.07f, 0.09f, 0.07f);
            if (BobberMaterial != null) b.GetComponent<Renderer>().sharedMaterial = BobberMaterial;
            b.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(cap.GetComponent<Collider>());
            cap.transform.SetParent(b.transform, false);
            cap.transform.localPosition = new Vector3(0, 0.38f, 0);
            cap.transform.localScale = new Vector3(0.75f, 0.55f, 0.75f);
            if (LineMaterial != null) cap.GetComponent<Renderer>().sharedMaterial = LineMaterial;
            _bobber = b.transform;
            SetVisible(false);
        }

        private void SetVisible(bool on)
        {
            if (_line == null) return;
            _line.enabled = on;
            _bobber.gameObject.SetActive(on);
        }

        private void OnDestroy()
        {
            if (_line != null) Destroy(_line.gameObject);
            if (_bobber != null) Destroy(_bobber.gameObject);
        }

        private float len0(Vector3 tip) => Vector3.Distance(tip, _bobberPos) + 1f;

        public void Hide() { _state = State.Hidden; SetVisible(false); }

        public void Cast(Vector3 tip, Vector3 target)
        {
            EnsureCreated();
            _state = State.Flying; _t = 0f; _flyFrom = tip; _target = target;
            _flyDuration = Mathf.Lerp(0.45f, 0.9f, Mathf.Clamp01(Vector3.Distance(tip, target) / 16f));
        }

        public void Bite() { if (_state == State.Floating) { _state = State.Bite; _t = 0f; } }
        public void ReelIn() { if (_state != State.Hidden && _state != State.Dangling) { _state = State.Reeling; _t = 0f; _flyFrom = _bobberPos; } }

        /// <summary>Call every frame while a rod is held. <paramref name="tip"/> is the rod tip in world space.</summary>
        public void Tick(Vector3 tip, float dt)
        {
            EnsureCreated();
            if (_state == State.Hidden) { _state = State.Dangling; _bobberPos = tip + Vector3.down * 0.4f; _hangVel = Vector3.zero; }
            SetVisible(true);
            float sag = 0f;
            _t += dt;
            switch (_state)
            {
                case State.Dangling:
                {
                    // Pendulum hanging ~40 cm under the tip, following the rod with a little lag.
                    var rest = tip + Vector3.down * 0.3f;
                    _hangVel += (rest - _bobberPos) * 60f * dt;
                    _hangVel *= Mathf.Exp(-6f * dt);
                    _bobberPos += _hangVel * dt;
                    var d = _bobberPos - tip;
                    if (d.magnitude > 0.32f) _bobberPos = tip + d.normalized * 0.32f;
                    sag = 0.02f;
                    break;
                }
                case State.Flying:
                {
                    float k = Mathf.Clamp01(_t / _flyDuration);
                    float arc = Mathf.Sin(k * Mathf.PI) * Mathf.Lerp(1.2f, 3f, Mathf.Clamp01(Vector3.Distance(_flyFrom, _target) / 16f));
                    _bobberPos = Vector3.Lerp(_flyFrom, _target, 1f - (1f - k) * (1f - k)) + Vector3.up * arc;
                    sag = 0.05f;
                    if (k >= 1f) { _state = State.Floating; _t = 0f; }
                    break;
                }
                case State.Floating:
                    // Gentle bobbing and drift on the swell.
                    _bobberPos = _target + new Vector3(Mathf.Sin(_t * 0.7f) * 0.05f, Mathf.Sin(_t * 2.1f) * 0.025f - 0.02f, Mathf.Cos(_t * 0.5f) * 0.05f);
                    sag = 0.22f;
                    break;
                case State.Bite:
                    // Sharp tugs pulling the bobber under.
                    float tug = Mathf.Abs(Mathf.Sin(_t * 13f));
                    _bobberPos = _target + new Vector3(Mathf.Sin(_t * 9f) * 0.06f, -0.12f - tug * 0.1f, 0f);
                    sag = 0.03f;
                    break;
                case State.Reeling:
                {
                    float k = Mathf.Clamp01(_t / 0.4f);
                    _bobberPos = Vector3.Lerp(_flyFrom, tip + Vector3.down * 0.4f, k * k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.8f;
                    sag = 0.02f;
                    if (k >= 1f) { _state = State.Dangling; _hangVel = Vector3.zero; }
                    break;
                }
            }
            _bobber.position = _bobberPos;
            // Keep the bobber readable: small when dangling near the camera, larger out on the water.
            float dist = Camera.main != null ? Vector3.Distance(Camera.main.transform.position, _bobberPos) : len0(tip);
            float sc = Mathf.Lerp(0.045f, 0.24f, Mathf.Clamp01((dist - 0.5f) / 10f));
            _bobber.localScale = new Vector3(sc, sc * 1.25f, sc);

            // Line: quadratic curve from tip to bobber with sag proportional to its length.
            float len = Vector3.Distance(tip, _bobberPos);
            var mid = (tip + _bobberPos) * 0.5f + Vector3.down * (len * sag);
            for (int i = 0; i < Segments; i++)
            {
                float u = i / (float)(Segments - 1);
                var a = Vector3.Lerp(tip, mid, u);
                var b = Vector3.Lerp(mid, _bobberPos + Vector3.up * 0.04f, u);
                _line.SetPosition(i, Vector3.Lerp(a, b, u));
            }
        }
    }
}
