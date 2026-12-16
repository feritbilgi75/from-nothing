using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FromNothing.World;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Canopy sky-visibility field for procedural worlds (Fundamental Realism, approved configuration B): a 256 m
    /// player-centred window (0.5 m texels) of woodland crown cover built from the streamed tree features, plus the
    /// ground height so points above the crowns keep full sky light. FN terrain / grass / foliage shaders reduce only
    /// indirect (sky) light with it (FN_Canopy.hlsl); direct sun keeps its shadow-mapped gaps. Re-centred on a worker
    /// thread; a felled tree re-stamps only the cells under its crown. Visual only, never networked.
    /// </summary>
    internal sealed class CanopyField
    {
        private const int Res = 512;
        private const float Texel = 0.5f, Size = Res * Texel, Recenter = 48f, HeightStep = 2f;
        private static readonly int MapId = Shader.PropertyToID("_FN_CanopyMap");
        private static readonly int ParamsId = Shader.PropertyToID("_FN_CanopyParams");
        private static readonly int HeightId = Shader.PropertyToID("_FN_CanopyHeight");

        public struct Tree { public Vector2 Pos; public float Radius; }

        private readonly IWorldGenerator _gen;
        private readonly float[] _cover = new float[Res * Res];
        private readonly float[] _height = new float[Res * Res];
        private readonly ushort[] _pixels = new ushort[Res * Res * 2];
        private Texture2D _tex;
        private Vector2 _origin;
        private bool _valid;
        private Task<(Vector2 origin, float[] cover, float[] height)> _job;
        private Task<float[]> _stampJob;
        private RectInt? _dirty;
        private bool _dirtyAll;
        public float Strength = 0.65f;
        /// <summary>Set by EnvironmentController: at night the open sky is no brighter than the canopy, so the
        /// sky-visibility darkening is reduced (forests stayed nearly black under moonlight).</summary>
        public static float TimeScale = 1f;

        public CanopyField(IWorldGenerator gen) { _gen = gen; }

        public void MarkAllDirty() => _dirtyAll = true;

        public void MarkDirty(Vector3 pos, float radius)
        {
            if (!_valid) return;
            int x0 = Mathf.FloorToInt((pos.x - radius - _origin.x) / Texel), z0 = Mathf.FloorToInt((pos.z - radius - _origin.y) / Texel);
            int x1 = Mathf.CeilToInt((pos.x + radius - _origin.x) / Texel), z1 = Mathf.CeilToInt((pos.z + radius - _origin.y) / Texel);
            var r = new RectInt(Mathf.Clamp(x0, 0, Res), Mathf.Clamp(z0, 0, Res), 0, 0);
            r.xMax = Mathf.Clamp(x1, 0, Res); r.yMax = Mathf.Clamp(z1, 0, Res);
            if (r.width <= 0 || r.height <= 0) return;
            if (_dirty.HasValue) { var d = _dirty.Value; r = new RectInt(Math.Min(d.xMin, r.xMin), Math.Min(d.yMin, r.yMin), 0, 0) { xMax = Math.Max(d.xMax, r.xMax), yMax = Math.Max(d.yMax, r.yMax) }; }
            _dirty = r;
        }

        /// <summary>Main thread, once per frame. trees(min, max) returns the standing trees inside the window.</summary>
        public void Tick(Vector3 observer, Func<Vector2, Vector2, List<Tree>> trees)
        {
            if (Strength <= 0f) { Shader.SetGlobalVector(ParamsId, Vector4.zero); return; }
            // strength follows the time of day (TimeScale) every frame, not only when the map is re-uploaded
            if (_valid) Shader.SetGlobalVector(ParamsId, new Vector4(_origin.x, _origin.y, 1f / Size, Strength * TimeScale));
            if (_job != null && _job.IsCompleted)
            {
                if (!_job.IsFaulted)
                {
                    var (o, c, h) = _job.Result;
                    _origin = o; Array.Copy(c, _cover, c.Length); Array.Copy(h, _height, h.Length);
                    _valid = true; Upload(new RectInt(0, 0, Res, Res));
                }
                _job = null;
            }
            if (_stampJob != null && _stampJob.IsCompleted)
            {
                if (!_stampJob.IsFaulted) { Array.Copy(_stampJob.Result, _cover, _cover.Length); Upload(new RectInt(0, 0, Res, Res)); }
                _stampJob = null;
            }
            var centre = new Vector2(observer.x, observer.z);
            var wantOrigin = new Vector2(Mathf.Round((centre.x - Size * 0.5f) / 16f) * 16f, Mathf.Round((centre.y - Size * 0.5f) / 16f) * 16f);
            if (_job == null && (!_valid || (centre - (_origin + Vector2.one * Size * 0.5f)).magnitude > Recenter))
            {
                var list = trees(wantOrigin, wantOrigin + Vector2.one * Size);
                var gen = _gen;
                _job = Task.Run(() =>
                {
                    var cover = new float[Res * Res]; Stamp(cover, wantOrigin, list, new RectInt(0, 0, Res, Res));
                    return (wantOrigin, cover, Heights(gen, wantOrigin));
                });
                _dirty = null; _dirtyAll = false;
                return;
            }
            if (_valid && _job == null && _stampJob == null && (_dirtyAll || _dirty.HasValue))
            {
                var list = trees(_origin, _origin + Vector2.one * Size);
                var rect = _dirtyAll ? new RectInt(0, 0, Res, Res) : _dirty.Value;
                var origin = _origin;
                var copy = (float[])_cover.Clone();
                _stampJob = Task.Run(() => { Stamp(copy, origin, list, rect); return copy; });
                _dirty = null; _dirtyAll = false;
            }
        }

        private static void Stamp(float[] cover, Vector2 origin, List<Tree> trees, RectInt rect)
        {
            for (int z = rect.yMin; z < rect.yMax; z++) Array.Clear(cover, z * Res + rect.xMin, rect.width);
            foreach (var t in trees)
            {
                float r = t.Radius;
                int cx = Mathf.FloorToInt((t.Pos.x - origin.x) / Texel), cz = Mathf.FloorToInt((t.Pos.y - origin.y) / Texel), ri = Mathf.CeilToInt(r / Texel) + 1;
                int x0 = Math.Max(rect.xMin, cx - ri), x1 = Math.Min(rect.xMax - 1, cx + ri), z0 = Math.Max(rect.yMin, cz - ri), z1 = Math.Min(rect.yMax - 1, cz + ri);
                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = (x - cx) * Texel, dz = (z - cz) * Texel;
                    float d2 = (dx * dx + dz * dz) / (r * r);
                    if (d2 >= 1f) continue;
                    float a = 0.8f * (1f - d2);
                    int i = z * Res + x;
                    cover[i] = 1f - (1f - cover[i]) * (1f - a);
                }
            }
        }

        private static float[] Heights(IWorldGenerator gen, Vector2 origin)
        {
            int n = Mathf.CeilToInt(Size / HeightStep) + 2;
            var coarse = new float[n * n];
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
                coarse[j * n + i] = gen.SurfaceHeight(origin.x + i * HeightStep, origin.y + j * HeightStep);
            var h = new float[Res * Res];
            for (int z = 0; z < Res; z++)
            for (int x = 0; x < Res; x++)
            {
                float fx = (x + 0.5f) * Texel / HeightStep, fz = (z + 0.5f) * Texel / HeightStep;
                int ix = Math.Min(n - 2, (int)fx), iz = Math.Min(n - 2, (int)fz);
                float ax = fx - ix, az = fz - iz;
                float a = Mathf.Lerp(coarse[iz * n + ix], coarse[iz * n + ix + 1], ax), b = Mathf.Lerp(coarse[(iz + 1) * n + ix], coarse[(iz + 1) * n + ix + 1], ax);
                h[z * Res + x] = Mathf.Lerp(a, b, az);
            }
            return h;
        }

        private void Upload(RectInt _)
        {
            if (_tex == null)
                _tex = new Texture2D(Res, Res, TextureFormat.RGHalf, false, true) { name = "CanopyField", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int i = 0; i < _cover.Length; i++)
            {
                _pixels[i * 2] = Mathf.FloatToHalf(_cover[i]);
                _pixels[i * 2 + 1] = Mathf.FloatToHalf(_height[i]);
            }
            _tex.SetPixelData(_pixels, 0);
            _tex.Apply(false, false);
            Shader.SetGlobalTexture(MapId, _tex);
            Shader.SetGlobalVector(ParamsId, new Vector4(_origin.x, _origin.y, 1f / Size, Strength * TimeScale));
            Shader.SetGlobalVector(HeightId, new Vector4(2.5f, 7f, 0f, 0f));
        }

        /// <summary>Canopy cover (0..1) at a world position, -1 outside the window (tests / diagnostics).</summary>
        public float CoverAt(Vector3 p)
        {
            if (!_valid) return -1f;
            int x = Mathf.FloorToInt((p.x - _origin.x) / Texel), z = Mathf.FloorToInt((p.z - _origin.y) / Texel);
            return x < 0 || z < 0 || x >= Res || z >= Res ? -1f : _cover[z * Res + x];
        }

        public void Dispose()
        {
            Shader.SetGlobalVector(ParamsId, Vector4.zero);
            if (_tex != null) UnityEngine.Object.Destroy(_tex);
        }
    }
}
