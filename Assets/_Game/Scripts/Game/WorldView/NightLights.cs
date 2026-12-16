using System.Collections.Generic;
using FromNothing.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace FromNothing.Game
{
    /// <summary>
    /// Client-side, cosmetic fire and light for every burning source: lit light entities (campfire, standing torch) and
    /// lit hand torches (local viewmodel or remote players). One manager, no per-flame Update:
    /// * the nearest <see cref="MaxLights"/> sources get a pooled, non-shadowed point light with subtle flicker;
    /// * the nearest <see cref="MaxFlames"/> get pooled flame + smoke particle systems (shared materials);
    /// * the nearest <see cref="MaxVoices"/> within earshot get a pooled crackle loop (procedural clip).
    /// Burning state is authoritative (host Factory / PlayerNetwork.TorchLit); nothing here is replicated.
    /// </summary>
    public sealed class NightLights : MonoBehaviour
    {
        public static int MaxLights = 8;
        public const int MaxFlames = 24;
        public const int MaxVoices = 3;
        public const float FlameDistance = 70f, VoiceDistance = 14f;
        public static readonly Color TorchColor = new Color(1f, 0.6f, 0.3f);
        public const float TorchRange = 10f, TorchIntensity = 2.4f;

        private struct Source { public Vector3 Pos; public float Range, Intensity, FlameScale; public Color Color; public int Key; public float Dist; public bool Hand; }

        private static NightLights _instance;
        private readonly List<Source> _sources = new List<Source>(64);
        private readonly List<Light> _lights = new List<Light>();
        private readonly List<FireFx> _flames = new List<FireFx>();
        private readonly List<AudioSource> _voices = new List<AudioSource>();
        private static AudioClip _crackle;
        public int ActiveLights { get; private set; }
        public int ActiveFlames { get; private set; }
        public static NightLights Instance => _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (_instance != null) return;
            var go = new GameObject("NightLights");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<NightLights>();
        }

        private void Awake()
        {
            for (int i = 0; i < 12; i++)
            {
                var l = new GameObject("FireLight" + i).AddComponent<Light>();
                l.transform.SetParent(transform, false);
                l.type = LightType.Point; l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel;
                l.enabled = false;
                _lights.Add(l);
            }
            for (int i = 0; i < MaxVoices; i++)
            {
                var a = new GameObject("FireVoice" + i).AddComponent<AudioSource>();
                a.transform.SetParent(transform, false);
                a.loop = true; a.spatialBlend = 1f; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 1.5f; a.maxDistance = VoiceDistance;
                a.dopplerLevel = 0f; a.playOnAwake = false; a.volume = 0.55f;
                _voices.Add(a);
            }
        }

        private void LateUpdate()
        {
            var ctx = GameContext.Current;
            var cam = Camera.main;
            _sources.Clear();
            if (ctx != null && cam != null && ctx.Factory != null) Gather(ctx, cam.transform.position);
            _sources.Sort((a, b) => a.Dist.CompareTo(b.Dist));
            float t = Time.time;
            int maxL = Mathf.Min(MaxLights, _lights.Count);
            ActiveLights = 0;
            for (int i = 0; i < _lights.Count; i++)
            {
                var l = _lights[i];
                if (i < maxL && i < _sources.Count && _sources[i].Dist < _sources[i].Range * 4f + 20f)
                {
                    var s = _sources[i];
                    // two-octave flicker, about +-7 %, no strobing
                    float n = Mathf.PerlinNoise(s.Key * 0.37f, t * 2.3f) * 0.7f + Mathf.PerlinNoise(s.Key * 0.91f + 5f, t * 7.1f) * 0.3f;
                    l.intensity = s.Intensity * (0.93f + 0.14f * n);
                    l.range = s.Range * (0.97f + 0.05f * n);
                    l.color = s.Color;
                    l.transform.position = s.Pos + new Vector3(0f, 0.04f * n, 0f);
                    l.enabled = true;
                    ActiveLights++;
                }
                else l.enabled = false;
            }
            // flames
            int f = 0;
            for (int i = 0; i < _sources.Count && f < MaxFlames; i++)
            {
                if (_sources[i].Dist > FlameDistance) break;
                if (f >= _flames.Count) _flames.Add(FireFx.Create(transform));
                _flames[f].Show(_sources[i].Pos, _sources[i].FlameScale, _sources[i].Hand);
                f++;
            }
            ActiveFlames = f;
            for (int i = f; i < _flames.Count; i++) _flames[i].Hide();
            // crackle
            if (_crackle == null) _crackle = MakeCrackle();
            for (int i = 0; i < _voices.Count; i++)
            {
                var v = _voices[i];
                if (i < _sources.Count && _sources[i].Dist < VoiceDistance)
                {
                    v.transform.position = _sources[i].Pos;
                    var g = GameSettings.Current;
                    v.volume = (g != null ? g.MasterVolume * g.EffectsVolume : 1f) * (_sources[i].Hand ? 0.35f : 0.6f) * Mathf.Clamp(_sources[i].FlameScale, 0.5f, 1.2f);
                    if (!v.isPlaying) { v.clip = _crackle; v.time = Random.Range(0f, _crackle.length * 0.9f); v.Play(); }
                }
                else if (v.isPlaying) v.Stop();
            }
        }

        private void Gather(GameContext ctx, Vector3 cam)
        {
            foreach (var e in ctx.Factory.Entities.Values)
            {
                var L = e.Def.Light;
                if (L.Range <= 0f || !e.Lit) continue;
                var pos = e.VisualPosition + Vector3.up * L.FlameHeight;
                float fuel = e.FuelRemaining;
                // dying fire: smaller flame and less light during its last fuel seconds
                float k = fuel > 0f ? Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(fuel / 2f)) : 1f;
                _sources.Add(new Source { Pos = pos, Range = L.Range * Mathf.Lerp(0.75f, 1f, k), Intensity = L.Intensity * k, Color = L.Color, FlameScale = Mathf.Max(0.2f, L.FlameScale) * k, Key = (int)(e.Id & 0x7fff), Dist = Vector3.Distance(cam, pos) });
            }
            foreach (var pn in PlayerNetwork.All)
            {
                if (pn == null || !pn.TorchLit.Value) continue;
                Vector3 pos;
                bool hand = pn.IsOwner;
                if (hand)
                {
                    var vm = pn.Controller != null ? pn.Controller.ViewModel : null;
                    if (vm == null || !vm.isActiveAndEnabled || !vm.FlameWorld(out pos)) continue; // stowed / building
                }
                else pos = pn.transform.position + Vector3.up * 1.75f + pn.transform.right * 0.35f + pn.transform.forward * 0.25f;
                _sources.Add(new Source { Pos = pos, Range = TorchRange, Intensity = TorchIntensity, Color = TorchColor, FlameScale = hand ? 0.32f : 0.45f, Key = (int)(pn.OwnerClientId * 131 + 7), Dist = Vector3.Distance(cam, pos), Hand = hand });
            }
        }

        /// <summary>Procedural 4 s fire-crackle loop: brown noise bed plus random pops (no audio asset needed).</summary>
        private static AudioClip MakeCrackle()
        {
            const int rate = 22050; int n = rate * 4;
            var data = new float[n];
            var rng = new System.Random(77);
            float brown = 0f, pop = 0f, popDecay = 0f;
            for (int i = 0; i < n; i++)
            {
                brown = Mathf.Clamp(brown + ((float)rng.NextDouble() * 2f - 1f) * 0.02f, -1f, 1f) * 0.995f;
                if (rng.NextDouble() < 0.0009) { pop = (float)rng.NextDouble() * 0.9f + 0.3f; popDecay = 0.93f + (float)rng.NextDouble() * 0.05f; }
                pop *= popDecay;
                float hiss = ((float)rng.NextDouble() * 2f - 1f) * 0.025f;
                data[i] = brown * 0.35f + pop * ((float)rng.NextDouble() * 2f - 1f) + hiss;
            }
            // crossfade the loop seam
            int fade = rate / 10;
            for (int i = 0; i < fade; i++) { float w = i / (float)fade; data[i] = data[i] * w + data[n - fade + i] * (1f - w); }
            var clip = AudioClip.Create("FireCrackle", n - fade, 1, rate, false);
            var trimmed = new float[n - fade]; System.Array.Copy(data, trimmed, n - fade);
            clip.SetData(trimmed, 0);
            return clip;
        }
    }

    /// <summary>Pooled flame + smoke particle pair with shared, runtime-made soft materials.</summary>
    public sealed class FireFx : MonoBehaviour
    {
        private static Material _flameMat, _smokeMat;
        private ParticleSystem _flame, _smoke;
        private float _scale = -1f;

        public static FireFx Create(Transform parent)
        {
            var go = new GameObject("FireFx");
            go.transform.SetParent(parent, false);
            var fx = go.AddComponent<FireFx>();
            EnsureMaterials();
            fx._flame = MakeSystem(go.transform, "Flame", _flameMat, true);
            fx._smoke = MakeSystem(go.transform, "Smoke", _smokeMat, false);
            go.SetActive(false);
            return fx;
        }

        private bool _hand;

        public void Show(Vector3 pos, float scale, bool hand)
        {
            // jumped (teleport, new source in this pool slot): drop the old particles instead of leaving a trail
            bool jumped = gameObject.activeSelf && (transform.position - pos).sqrMagnitude > 4f;
            transform.position = pos;
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (jumped) { _flame.Clear(); _smoke.Clear(); }
            if (Mathf.Abs(scale - _scale) > 0.05f || hand != _hand) { _scale = scale; _hand = hand; Configure(scale, hand); }
        }

        public void Hide() { if (gameObject.activeSelf) gameObject.SetActive(false); _scale = -1f; }

        private void Configure(float s, bool hand)
        {
            var m = _flame.main;
            // a hand torch moves with the camera: simulate it in local space (a short lean comes from inheritVelocity)
            m.simulationSpace = hand ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
            var smain = _smoke.main; smain.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startSize = new ParticleSystem.MinMaxCurve(0.08f * s, 0.2f * s);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.35f * Mathf.Sqrt(s), 0.8f * Mathf.Sqrt(s));
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
            // dense, small, overlapping sprites merge into one tongue of flame instead of separate glowing balls
            var em = _flame.emission; em.rateOverTime = 95f * Mathf.Clamp(s, 0.45f, 1.6f);
            var sh = _flame.shape; sh.radius = 0.09f * s;
            var sm = _smoke.main;
            sm.startSize = new ParticleSystem.MinMaxCurve(0.25f * s, 0.5f * s);
            var sem = _smoke.emission; sem.rateOverTime = hand ? 2.5f : 5f * Mathf.Clamp(s, 0.5f, 1.5f);
        }

        private static ParticleSystem MakeSystem(Transform parent, string name, Material mat, bool flame)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.sortingFudge = flame ? 2f : 0f;
            var m = ps.main;
            m.simulationSpace = ParticleSystemSimulationSpace.World; // flames trail naturally when the torch moves
            m.maxParticles = flame ? 120 : 30;
            m.playOnAwake = true; m.loop = true;
            m.gravityModifier = flame ? -0.05f : -0.03f;
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = flame ? 8f : 12f; sh.radius = 0.08f;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            if (flame)
                g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.85f, 0.45f), 0f), new GradientColorKey(new Color(1f, 0.5f, 0.15f), 0.45f), new GradientColorKey(new Color(0.6f, 0.15f, 0.04f), 1f) },
                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.12f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
            else
                g.SetKeys(new[] { new GradientColorKey(new Color(0.35f, 0.33f, 0.31f), 0f), new GradientColorKey(new Color(0.55f, 0.55f, 0.55f), 1f) },
                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.16f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = flame ? new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.25f)) : new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.6f));
            var noise = ps.noise; noise.enabled = true; noise.strength = flame ? 0.25f : 0.35f; noise.frequency = flame ? 2.2f : 0.6f; noise.scrollSpeed = 1.2f;
            if (!flame) { m.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 3.8f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.6f); }
            ps.Play();
            return ps;
        }

        private static void EnsureMaterials()
        {
            if (_flameMat != null) return;
            // Built by the content build (shader kept in player builds); runtime fallback for the editor only.
            _flameMat = Resources.Load<Material>("FN/FireFlame");
            _smokeMat = Resources.Load<Material>("FN/FireSmoke");
            if (_flameMat != null && _smokeMat != null) return;
            _flameMat = MakeFlameMaterial(); _smokeMat = MakeSmokeMaterial();
        }

        public static Texture2D MakeSoftTexture()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "FireSoft" };
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f)) / 32f;
                float a = Mathf.Clamp01(1f - d); a = a * a * (3f - 2f * a);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return tex;
        }

        public static Material MakeFlameMaterial(Texture2D tex = null)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "FireFlame", mainTexture = tex != null ? tex : MakeSoftTexture() };
            SetBlend(m, additive: true);
            m.SetColor("_BaseColor", new Color(1.6f, 1.1f, 0.7f, 1f));
            return m;
        }

        public static Material MakeSmokeMaterial(Texture2D tex = null)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "FireSmoke", mainTexture = tex != null ? tex : MakeSoftTexture() };
            SetBlend(m, additive: false);
            return m;
        }

        private static void SetBlend(Material m, bool additive)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)(additive ? BlendMode.SrcAlpha : BlendMode.SrcAlpha));
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetTexture("_BaseMap", m.mainTexture);
        }
    }
}
