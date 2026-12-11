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
        private readonly Dictionary<Material, List<int>> _sub = new Dictionary<Material, List<int>>();
        private readonly List<Material> _order = new List<Material>();

        private List<int> Tris(Material m)
        {
            if (!_sub.TryGetValue(m, out var l)) { l = new List<int>(); _sub[m] = l; _order.Add(m); }
            return l;
        }

        public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            int s = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
            for (int i = 0; i < 4; i++) _n.Add(n);
            var t = Tris(m);
            t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
        }

        public void Tri(Material m, Vector3 a, Vector3 b, Vector3 c)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            int s = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c);
            for (int i = 0; i < 3; i++) _n.Add(n);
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

        public (Mesh mesh, Material[] mats) Build(string name)
        {
            // Flat shading: duplicate is already per-face; normals assigned per quad/tri.
            var mesh = new Mesh { name = name };
            if (_v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(_v);
            mesh.SetNormals(_n);
            mesh.subMeshCount = _order.Count;
            for (int i = 0; i < _order.Count; i++) mesh.SetTriangles(_sub[_order[i]], i);
            mesh.RecalculateBounds();
            return (mesh, _order.ToArray());
        }
    }
}
