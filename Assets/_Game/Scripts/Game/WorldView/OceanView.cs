using UnityEngine;
using UnityEngine.Rendering;

namespace FromNothing.Game
{
    /// <summary>
    /// Sea-level water surface that follows the camera. Vertex density is high near the viewer (for waves and foam)
    /// and stretches out to the horizon. Lakes are inland basins below sea level and use the same surface.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class OceanView : MonoBehaviour
    {
        [SerializeField] private int _resolution = 160;
        [SerializeField] private float _innerHalfSize = 220f;
        [SerializeField] private float _outerHalfSize = 9000f;
        [SerializeField] private float _snap = 16f;
        public Transform Follow;

        private void Awake()
        {
            GetComponent<MeshFilter>().sharedMesh = BuildMesh();
            var mr = GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        public void SetMaterial(Material m) => GetComponent<MeshRenderer>().sharedMaterial = m;

        private Mesh BuildMesh()
        {
            int n = _resolution;
            var verts = new Vector3[(n + 1) * (n + 1)];
            for (int z = 0; z <= n; z++)
            for (int x = 0; x <= n; x++)
                verts[z * (n + 1) + x] = new Vector3(Map(x / (float)n), 0f, Map(z / (float)n));
            var idx = new int[n * n * 6];
            int i = 0;
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                int a = z * (n + 1) + x, b = a + 1, c = a + n + 1, d = c + 1;
                idx[i++] = a; idx[i++] = c; idx[i++] = d;
                idx[i++] = a; idx[i++] = d; idx[i++] = b;
            }
            var mesh = new Mesh { name = "Ocean", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.triangles = idx;
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(_outerHalfSize * 2, 10f, _outerHalfSize * 2));
            return mesh;
        }

        // Maps [0,1] to [-outer, outer] with dense, nearly uniform spacing in the inner region.
        private float Map(float t)
        {
            float u = t * 2f - 1f;
            float a = Mathf.Abs(u);
            float inner = 0.8f;
            float v = a <= inner ? a / inner * _innerHalfSize
                                 : _innerHalfSize + Mathf.Pow((a - inner) / (1f - inner), 3f) * (_outerHalfSize - _innerHalfSize);
            return Mathf.Sign(u) * v;
        }

        private void LateUpdate()
        {
            if (Follow == null) return;
            Vector3 p = Follow.position;
            transform.position = new Vector3(Mathf.Round(p.x / _snap) * _snap, 0f, Mathf.Round(p.z / _snap) * _snap);
        }
    }
}
