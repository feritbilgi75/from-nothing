using System.Collections.Generic;
using UnityEngine;

namespace FromNothing.EditorTools
{
    /// <summary>
    /// Tiny procedural low-poly mesh builder (flat-shaded boxes, prisms and cylinders with one sub-mesh per
    /// material). Used for parts the asset packs do not provide: shafts, water wheels, rotors, pipes, poles,
    /// foundations, walls and the communication mast.
    /// </summary>
    public sealed class MeshKit
    {
        private readonly List<Vector3> _v = new List<Vector3>();
        private readonly List<Vector3> _n = new List<Vector3>();
        private readonly List<Vector2> _uv = new List<Vector2>();
        private readonly Dictionary<Material, List<int>> _sub = new Dictionary<Material, List<int>>();
        private readonly List<Material> _order = new List<Material>();

        private List<int> Tris(Material m)
        {
            if (!_sub.TryGetValue(m, out var l)) { l = new List<int>(); _sub[m] = l; _order.Add(m); }
            return l;
        }

        /// <summary>Box-projected UVs, 1 unit = 1 m, so library materials tile at real-world scale on every face.
        /// Vertical faces keep V = height so planks and bricks run the right way.</summary>
        private static Vector2 Uv(Vector3 p, Vector3 n)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (ay >= ax && ay >= az) return new Vector2(p.x, p.z);
            if (ax >= az) return new Vector2(p.z, p.y);
            return new Vector2(p.x, p.y);
        }

        public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            int s = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
            for (int i = 0; i < 4; i++) _n.Add(n);
            _uv.Add(Uv(a, n)); _uv.Add(Uv(b, n)); _uv.Add(Uv(c, n)); _uv.Add(Uv(d, n));
            var t = Tris(m);
            t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
        }

        public void Tri(Material m, Vector3 a, Vector3 b, Vector3 c)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            int s = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c);
            for (int i = 0; i < 3; i++) _n.Add(n);
            _uv.Add(Uv(a, n)); _uv.Add(Uv(b, n)); _uv.Add(Uv(c, n));
            var t = Tris(m);
            t.Add(s); t.Add(s + 1); t.Add(s + 2);
        }

        /// <summary>Axis-aligned box (optionally rotated about Y and offset).</summary>
        public void Box(Material m, Vector3 center, Vector3 size, float yawDeg = 0f, Material top = null)
        {
            var q = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => center + q * new Vector3(x * h.x, y * h.y, z * h.z);
            var tm = top ?? m;
            Quad(tm, P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1));   // top
            Quad(m, P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1)); // bottom
            Quad(m, P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1));     // +z
            Quad(m, P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1)); // -z
            Quad(m, P(1, -1, 1), P(1, -1, -1), P(1, 1, -1), P(1, 1, 1));     // +x
            Quad(m, P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1)); // -x
        }

        /// <summary>Box with an arbitrary orientation (for spokes, paddles, sails and struts).</summary>
        public void OrientedBox(Material m, Vector3 center, Vector3 size, Quaternion rot)
        {
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => center + rot * new Vector3(x * h.x, y * h.y, z * h.z);
            QuadOut(m, P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), center);
            QuadOut(m, P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), center);
            QuadOut(m, P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), center);
            QuadOut(m, P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), center);
            QuadOut(m, P(1, -1, 1), P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), center);
            QuadOut(m, P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), center);
        }

        /// <summary>Box spanning from <paramref name="a"/> to <paramref name="b"/> (a beam) with the given cross-section.</summary>
        public void Beam(Material m, Vector3 a, Vector3 b, float width, float depth, Vector3 upHint)
        {
            var dir = b - a;
            var rot = Quaternion.LookRotation(dir.normalized, upHint);
            OrientedBox(m, (a + b) * 0.5f, new Vector3(width, depth, dir.magnitude), rot);
        }

        /// <summary>Tapered n-sided vertical prism (tower, cap) from y0 (radius r0) to y1 (radius r1).</summary>
        public void Frustum(Material m, Vector3 baseCenter, float r0, float height, float r1, int sides = 8, float angleOffsetDeg = 22.5f)
        {
            Vector3 top = baseCenter + Vector3.up * height, mid = baseCenter + Vector3.up * (height * 0.5f);
            for (int i = 0; i < sides; i++)
            {
                float a0 = (angleOffsetDeg + i * 360f / sides) * Mathf.Deg2Rad, a1 = (angleOffsetDeg + (i + 1) * 360f / sides) * Mathf.Deg2Rad;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                QuadOut(m, baseCenter + d0 * r0, baseCenter + d1 * r0, top + d1 * r1, top + d0 * r1, mid);
                if (r1 > 0.001f) TriOut(m, top, top + d0 * r1, top + d1 * r1, mid);
                TriOut(m, baseCenter, baseCenter + d1 * r0, baseCenter + d0 * r0, mid);
            }
        }

        /// <summary>Prism along +Z from z0 to z1 with n sides (cylinder approximation).</summary>
        public void Cylinder(Material m, Vector3 axisStart, Vector3 axisEnd, float radius, int sides = 8, bool caps = true)
        {
            Vector3 dir = (axisEnd - axisStart).normalized;
            Vector3 side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 up = Vector3.Cross(side, dir);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 o0 = (side * Mathf.Cos(a0) + up * Mathf.Sin(a0)) * radius, o1 = (side * Mathf.Cos(a1) + up * Mathf.Sin(a1)) * radius;
                Vector3 mid = (axisStart + axisEnd) * 0.5f;
                QuadOut(m, axisStart + o0, axisStart + o1, axisEnd + o1, axisEnd + o0, mid);
                if (caps)
                {
                    TriOut(m, axisEnd, axisEnd + o0, axisEnd + o1, mid);
                    TriOut(m, axisStart, axisStart + o1, axisStart + o0, mid);
                }
            }
        }

        /// <summary>Adds a quad whose winding faces away from <paramref name="inside"/>.</summary>
        public void QuadOut(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
        {
            var n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, (a + c) * 0.5f - inside) < 0f) Quad(m, d, c, b, a); else Quad(m, a, b, c, d);
        }

        public void TriOut(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
        {
            var n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, (a + b + c) / 3f - inside) < 0f) Tri(m, c, b, a); else Tri(m, a, b, c);
        }

        /// <summary>Sloped roof wedge over a footprint (ridge along X).</summary>
        public void Wedge(Material m, Vector3 center, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3 a = center + new Vector3(-h.x, -h.y, -h.z), b = center + new Vector3(h.x, -h.y, -h.z);
            Vector3 c = center + new Vector3(h.x, -h.y, h.z), d = center + new Vector3(-h.x, -h.y, h.z);
            Vector3 r0 = center + new Vector3(-h.x, h.y, 0f), r1 = center + new Vector3(h.x, h.y, 0f);
            Quad(m, a, r0, r1, b);
            Quad(m, c, r1, r0, d);
            Tri(m, d, r0, a);
            Tri(m, b, r1, c);
            Quad(m, a, b, c, d);
        }

        /// <summary>Lean-to roof prism: bottom face at center.y - size.y/2, rising from the -z edge to the +z edge.</summary>
        public void Slope(Material m, Vector3 center, Vector3 size, Material under = null)
        {
            Vector3 h = size * 0.5f;
            Vector3 a = center + new Vector3(-h.x, -h.y, -h.z), b = center + new Vector3(h.x, -h.y, -h.z);
            Vector3 c = center + new Vector3(h.x, -h.y, h.z), d = center + new Vector3(-h.x, -h.y, h.z);
            Vector3 e = center + new Vector3(h.x, h.y, h.z), f = center + new Vector3(-h.x, h.y, h.z);
            Vector3 inside = center + new Vector3(0f, -h.y * 0.4f, h.z * 0.4f);
            QuadOut(m, a, b, e, f, inside);            // sloped top
            QuadOut(under ?? m, d, c, e, f, inside);   // high back face
            TriOut(under ?? m, a, d, f, inside);       // gable sides
            TriOut(under ?? m, b, c, e, inside);
            QuadOut(under ?? m, a, b, c, d, inside);   // underside
        }

        public (Mesh mesh, Material[] mats) Build(string name)
        {
            // Flat shading: duplicate is already per-face; normals assigned per quad/tri.
            var mesh = new Mesh { name = name };
            if (_v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(_v);
            mesh.SetNormals(_n);
            mesh.SetUVs(0, _uv);
            mesh.subMeshCount = _order.Count;
            for (int i = 0; i < _order.Count; i++) mesh.SetTriangles(_sub[_order[i]], i);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            var mats = new Material[_order.Count];
            for (int i = 0; i < mats.Length; i++) mats[i] = MaterialLibrary.ForMeshKit(_order[i]);
            return (mesh, mats);
        }
    }
}
