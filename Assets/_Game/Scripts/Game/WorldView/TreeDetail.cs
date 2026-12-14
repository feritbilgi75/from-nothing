using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>Realism trees: the nearest LOD's branch mesh is the authored full-detail bark (100 k+ triangles) only on
    /// Ultra+; other presets use the authored LOD1 bark under the full leaf canopy (≈20 k triangles in total). Visual only.</summary>
    public sealed class TreeDetail : MonoBehaviour
    {
        public MeshFilter Bark;
        public Mesh Full, Lite;
        public static bool UseFull;

        private void OnEnable() => Refresh();

        public void Refresh()
        {
            if (Bark == null) return;
            var m = UseFull && Full != null ? Full : Lite;
            if (m != null && Bark.sharedMesh != m) Bark.sharedMesh = m;
        }
    }
}
