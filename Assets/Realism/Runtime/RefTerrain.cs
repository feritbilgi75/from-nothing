// FROM NOTHING - Fundamental Realism: terrain / stream meshes of the reference environment, generated from RefWorld
// when enabled (also in edit mode) so no large mesh assets are stored. Vertex data carries both encodings:
//   uv0/uv1 = the game's 8 terrain weights (FN_TerrainPBR: grass, forest, sand, wet | rock, mud, snow, sea floor)
//   color   = HDRP LayeredLit masks (r layer1, g layer2, b layer3; layer0 = grass base)
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FromNothing.Realism
{
    [ExecuteAlways, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class RefTerrain : MonoBehaviour
    {
        public enum Part { Near, Far, Stream }
        public Part Kind;
        [Tooltip("Vertex colour = HDRP LayeredLit masks instead of the game terrain's tint/moisture.")]
        public bool LayerMasks;

        private void OnEnable()
        {
            var mf = GetComponent<MeshFilter>();
            if (mf.sharedMesh == null || mf.sharedMesh.name != "Ref_" + Kind) mf.sharedMesh = Build(Kind, LayerMasks);
        }

        public static Mesh Build(Part kind, bool layerMasks)
        {
            var m = kind == Part.Stream ? Stream() : Grid(kind == Part.Near, layerMasks);
            m.hideFlags = HideFlags.DontSave; // regenerated on load; never serialised into the scene
            return m;
        }

        private static Mesh Grid(bool near, bool layerMasks)
        {
            float half = near ? RefWorld.Half : RefWorld.FarHalf;
            float step = near ? 0.5f : 10f;
            int n = Mathf.RoundToInt(half * 2f / step);
            var v = new List<Vector3>((n + 1) * (n + 1));
            var nr = new List<Vector3>(v.Capacity);
            var w0 = new List<Vector4>(v.Capacity); var w1 = new List<Vector4>(v.Capacity); var col = new List<Color>(v.Capacity);
            for (int j = 0; j <= n; j++)
            for (int i = 0; i <= n; i++)
            {
                float x = -half + i * step, z = -half + j * step;
                float h = RefWorld.Height(x, z);
                // far mesh: sink under the detailed area so the near mesh always wins at the seam
                if (!near && Mathf.Abs(x) < RefWorld.Half + 25f && Mathf.Abs(z) < RefWorld.Half + 25f) h -= 0.6f;
                v.Add(new Vector3(x, h, z));
                nr.Add(RefWorld.Normal(x, z, near ? 0.35f : step * 0.5f));
                var L = RefWorld.Layers(x, z);
                float sand = RefWorld.Sand(x, z);
                float sea = Mathf.Clamp01(-h / 2f);
                float grass = L.x * (1f - sand), forest = L.y * (1f - sand), rock = L.z * (1f - sand * 0.7f), mud = L.w * (1f - sand);
                float wetSand = sand * Mathf.Clamp01(1f - h / 1.2f);
                w0.Add(new Vector4(grass * (1f - sea), forest * (1f - sea), (sand - wetSand) * (1f - sea), wetSand * (1f - sea)));
                w1.Add(new Vector4(rock * (1f - sea), mud * (1f - sea), 0f, sea));
                if (layerMasks) col.Add(near ? new Color(forest, rock, mud, 1f) : new Color(forest, rock, Mathf.Max(sand, sea), 1f));
                else
                {
                    // game terrain: rgb = far-terrain canopy tint (1 on detailed chunks), a = moisture
                    float moist = Mathf.Clamp01(0.35f + 0.45f * forest + 0.8f * mud);
                    var tint = near ? Color.white : Color.Lerp(Color.white, new Color(0.62f, 0.72f, 0.52f), forest * 0.7f);
                    col.Add(new Color(tint.r, tint.g, tint.b, moist));
                }
            }
            var t = new List<int>(n * n * 6);
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                if (!near)
                {
                    float x0 = -half + i * step, z0 = -half + j * step;
                    if (x0 > -RefWorld.Half + 1f && x0 + step < RefWorld.Half - 1f && z0 > -RefWorld.Half + 1f && z0 + step < RefWorld.Half - 1f) continue;
                }
                int a = j * (n + 1) + i, b = a + 1, c = a + n + 1, d = c + 1;
                t.Add(a); t.Add(c); t.Add(d); t.Add(a); t.Add(d); t.Add(b);
            }
            var m = new Mesh { name = "Ref_" + (near ? Part.Near : Part.Far), indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v); m.SetNormals(nr); m.SetUVs(0, w0); m.SetUVs(1, w1); m.SetColors(col);
            m.SetTriangles(t, 0);
            // planar tangents (+x) for normal-mapped world-projected materials
            var tan = new Vector4[v.Count];
            for (int i = 0; i < tan.Length; i++) { var nn = nr[i]; var tg = Vector3.Cross(Vector3.forward, nn).normalized; tan[i] = new Vector4(-tg.x, -tg.y, -tg.z, -1f); }
            m.tangents = tan;
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Stream surface: strip along the centre-line from the northern hill to the sea, with the game's flow
        /// encoding in vertex colour (rg = downstream direction * 0.5 + 0.5, b = slope * 25).</summary>
        private static Mesh Stream()
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var uv = new List<Vector2>(); var t = new List<int>();
            const float zTop = 58f, zEnd = -158f, step = 0.5f, halfW = 2.0f;
            int rows = Mathf.RoundToInt((zTop - zEnd) / step);
            for (int r = 0; r <= rows; r++)
            {
                float z = zTop - r * step;
                float x = RefWorld.StreamX(z);
                float y = Mathf.Max(RefWorld.StreamWater(z), -0.05f);
                var dir = new Vector2(RefWorld.StreamX(z - 0.5f) - x, -0.5f).normalized;
                float slope = Mathf.Max(0f, RefWorld.StreamWater(z) - RefWorld.StreamWater(z - 1f));
                var col = new Color(dir.x * 0.5f + 0.5f, dir.y * 0.5f + 0.5f, Mathf.Clamp01(slope * 25f), 1f);
                for (int k = -2; k <= 2; k++)
                {
                    v.Add(new Vector3(x + k * halfW * 0.5f, y, z));
                    c.Add(col);
                    uv.Add(new Vector2(k * 0.25f + 0.5f, r * step));
                }
                if (r > 0)
                    for (int k = 0; k < 4; k++)
                    {
                        int a = (r - 1) * 5 + k, b = a + 1, cc = r * 5 + k, d = cc + 1;
                        t.Add(a); t.Add(b); t.Add(d); t.Add(a); t.Add(d); t.Add(cc);
                    }
            }
            var m = new Mesh { name = "Ref_" + Part.Stream };
            m.SetVertices(v); m.SetColors(c); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }
    }
}
