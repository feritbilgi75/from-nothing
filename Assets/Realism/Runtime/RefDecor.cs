// FROM NOTHING - Fundamental Realism: instanced dense layers (grass, distant forest) of the reference environment.
// Placements come from RefWorld at startup (deterministic), so scenes stay small and every pipeline draws the same set.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FromNothing.Realism
{
    public sealed class RefDecor : MonoBehaviour
    {
        public enum Source { Grass, FarTrees }

        [Serializable]
        public sealed class Kind
        {
            public Mesh Mesh;
            public Material[] Materials;
            public float Scale = 1f;
            public Vector3 Offset;
        }

        public Source Layer;
        [Tooltip("Index = placement Variant (grass) or Kind (far trees).")]
        public Kind[] Kinds = Array.Empty<Kind>();
        public ShadowCastingMode Shadows = ShadowCastingMode.Off;
        public float MaxDistance = 60f;
        public float MinDistance = 0f;
        public float CellSize = 16f;

        private sealed class Cell { public Bounds Bounds; public Vector3 Centre; public List<Matrix4x4>[] PerKind; public Matrix4x4[][] Arrays; }
        private readonly List<Cell> _cells = new List<Cell>();
        private readonly Plane[] _planes = new Plane[6];
        public int InstanceCount { get; private set; }

        private void Awake() => Build();

        public void Build()
        {
            _cells.Clear();
            foreach (var k in Kinds) if (k?.Materials != null) foreach (var m in k.Materials) if (m != null && !m.enableInstancing) m.enableInstancing = true;
            var list = Layer == Source.Grass ? RefWorld.Grass() : RefWorld.FarTrees();
            var map = new Dictionary<long, Cell>();
            InstanceCount = 0;
            foreach (var p in list)
            {
                int k = Layer == Source.Grass ? p.Variant % Math.Max(1, Kinds.Length) : p.Kind;
                if (k >= Kinds.Length || Kinds[k].Mesh == null) continue;
                int cx = Mathf.FloorToInt(p.Position.x / CellSize), cz = Mathf.FloorToInt(p.Position.z / CellSize);
                long key = ((long)cx << 32) ^ (uint)cz;
                if (!map.TryGetValue(key, out var c))
                {
                    c = new Cell { PerKind = new List<Matrix4x4>[Kinds.Length], Centre = new Vector3((cx + 0.5f) * CellSize, p.Position.y, (cz + 0.5f) * CellSize) };
                    for (int i = 0; i < Kinds.Length; i++) c.PerKind[i] = new List<Matrix4x4>();
                    c.Bounds = new Bounds(p.Position, Vector3.one);
                    map[key] = c;
                }
                var kd = Kinds[k];
                var m = Matrix4x4.TRS(p.Position + kd.Offset, Quaternion.Euler(0f, p.Yaw, 0f), Vector3.one * (p.Scale * kd.Scale));
                c.PerKind[k].Add(m);
                var mb = kd.Mesh.bounds;
                c.Bounds.Encapsulate(new Bounds(m.MultiplyPoint3x4(mb.center), mb.size * p.Scale * kd.Scale * 1.5f));
                InstanceCount++;
            }
            foreach (var c in map.Values)
            {
                c.Arrays = new Matrix4x4[Kinds.Length][];
                for (int i = 0; i < Kinds.Length; i++) c.Arrays[i] = c.PerKind[i].ToArray();
                c.PerKind = null;
                _cells.Add(c);
            }
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam != null) Draw(cam);
        }

        public void Draw(Camera cam)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, _planes);
            Vector3 eye = cam.transform.position;
            float max2 = MaxDistance * MaxDistance, min2 = MinDistance * MinDistance;
            foreach (var c in _cells)
            {
                float d2 = c.Bounds.SqrDistance(eye);
                if (d2 > max2) continue;
                if (MinDistance > 0f && (c.Centre - eye).sqrMagnitude < min2) continue;
                if (!GeometryUtility.TestPlanesAABB(_planes, c.Bounds)) continue;
                for (int k = 0; k < Kinds.Length; k++)
                {
                    var arr = c.Arrays[k];
                    if (arr == null || arr.Length == 0) continue;
                    var kd = Kinds[k];
                    for (int sub = 0; sub < kd.Mesh.subMeshCount; sub++)
                    {
                        var mat = kd.Materials[Mathf.Min(sub, kd.Materials.Length - 1)];
                        if (mat == null) continue;
                        var rp = new RenderParams(mat) { shadowCastingMode = Shadows, receiveShadows = true, worldBounds = c.Bounds, camera = null };
                        for (int s = 0; s < arr.Length; s += 1023)
                            Graphics.RenderMeshInstanced(rp, kd.Mesh, sub, arr, Mathf.Min(1023, arr.Length - s), s);
                    }
                }
            }
        }
    }
}
