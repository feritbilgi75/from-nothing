// FROM NOTHING - Fundamental Realism: canopy sky-visibility map for the reference area (see FN_Canopy.hlsl).
// Built from the same tree placements the scene uses; a procedural world would build it per streamed area from its
// tree features in the same way (like the moisture map).
using UnityEngine;

namespace FromNothing.Realism
{
    public sealed class RefCanopy : MonoBehaviour
    {
        [Range(0f, 1f)] public float Strength = 0.72f;
        public float CrownBase = 2.5f, Fade = 7f;
        private Texture2D _map;

        private void OnEnable()
        {
            const float size = 128f; const int res = 256;
            var cover = new float[res * res];
            float px = size / res, origin = -size * 0.5f;
            foreach (var t in RefWorld.Trees())
            {
                float r = (t.Kind == (int)RefWorld.Species.Oak ? 4.6f : t.Kind == (int)RefWorld.Species.Birch ? 3.2f : 3.4f) * t.Scale;
                int cx = Mathf.FloorToInt((t.Position.x - origin) / px), cz = Mathf.FloorToInt((t.Position.z - origin) / px), ri = Mathf.CeilToInt(r / px) + 1;
                for (int z = cz - ri; z <= cz + ri; z++)
                for (int x = cx - ri; x <= cx + ri; x++)
                {
                    if (x < 0 || z < 0 || x >= res || z >= res) continue;
                    float d = Vector2.Distance(new Vector2(x, z), new Vector2(cx, cz)) * px / r;
                    if (d >= 1f) continue;
                    float a = 0.8f * (1f - d * d);
                    int i = z * res + x;
                    cover[i] = 1f - (1f - cover[i]) * (1f - a);
                }
            }
            _map = new Texture2D(res, res, TextureFormat.RGBAFloat, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "CanopyMap" };
            var px4 = new Color[res * res];
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                float wx = origin + (x + 0.5f) * px, wz = origin + (z + 0.5f) * px;
                px4[z * res + x] = new Color(cover[z * res + x], (RefWorld.Height(wx, wz) + 64f) / 256f, 0f, 1f);
            }
            _map.SetPixels(px4); _map.Apply();
            Shader.SetGlobalTexture("_FN_CanopyMap", _map);
            Shader.SetGlobalVector("_FN_CanopyParams", new Vector4(origin, origin, 1f / size, Strength));
            Shader.SetGlobalVector("_FN_CanopyHeight", new Vector4(CrownBase, Fade, 0f, 0f));
        }

        private void OnDisable()
        {
            Shader.SetGlobalVector("_FN_CanopyParams", Vector4.zero);
            if (_map) Destroy(_map);
        }
    }
}
