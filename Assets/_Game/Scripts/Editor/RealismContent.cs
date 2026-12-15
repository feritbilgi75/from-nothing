// FROM NOTHING - Realism production integration (approved configuration B): one batch step that creates the
// production grass-card material, enables LOD cross-fading in the URP assets, applies B's neutral colour grade to the
// production post-process profile and rebuilds the tree prefabs with the authored trees and impostors.
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FromNothing.EditorTools
{
    public static class RealismContent
    {
        public const string GrassAtlas = "Assets/_Game/Art/Realism/Grass/grass_medium_01_BaseA.png";
        public const string GrassMat = "Assets/_Game/Prefabs/Resources/FN/M_GrassCards.mat";

        [MenuItem("From Nothing/Realism/Apply Production Realism (B)")]
        public static string Apply()
        {
            var log = new System.Text.StringBuilder();
            // grass cards
            if (AssetImporter.GetAtPath(GrassAtlas) is TextureImporter ti && (!ti.mipMapsPreserveCoverage || !ti.alphaIsTransparency))
            { ti.alphaIsTransparency = true; ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.42f; ti.SaveAndReimport(); }
            var sh = Shader.Find("FromNothing/Foliage");
            var m = AssetDatabase.LoadAssetAtPath<Material>(GrassMat);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, GrassMat); }
            m.shader = sh;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(GrassAtlas));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Cutoff", 0.42f); m.SetFloat("_Smoothness", 0.18f);
            m.SetFloat("_Translucency", 0.45f); m.SetColor("_TranslucencyColor", new Color(0.7f, 0.85f, 0.35f));
            m.SetFloat("_WindStrength", 0.6f); m.SetFloat("_Flutter", 0.01f); m.SetFloat("_NormalUp", 0.55f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            log.AppendLine("grass card material: " + GrassMat);

            // LOD cross-fade (dithered) in every URP asset (tree LODs and impostors fade instead of popping)
            foreach (var g in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
            {
                var a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(g));
                if (a == null) continue;
                var so = new SerializedObject(a);
                var p = so.FindProperty("m_EnableLODCrossFade");
                if (p != null && !p.boolValue) { p.boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); log.AppendLine("LOD cross-fade on: " + a.name); }
            }

            // configuration B grade on the production profile
            var pp = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/_Game/Art/VFX/PP_Stylized.asset");
            if (pp != null)
            {
                if (pp.TryGet<ColorAdjustments>(out var ca)) { ca.saturation.Override(-4f); ca.contrast.Override(4f); ca.postExposure.Override(0f); }
                if (pp.TryGet<Vignette>(out var vg)) vg.active = false;
                if (pp.TryGet<Bloom>(out var bl)) { bl.intensity.Override(0.06f); bl.threshold.Override(1.4f); }
                EditorUtility.SetDirty(pp);
                log.AppendLine("post grade: saturation -4, contrast +4, no vignette, bloom 0.06");
            }

            // tree prefabs (authored trees + impostors), then the rest of the content database as usual
            RealismTrees.ClearCache();
            ContentBuilder.BuildMaterials(); ContentBuilder.BuildAgeMaterials(); ContentBuilder.BuildProceduralMeshes();
            ContentBuilder.BuildResourcePrefabs(); ContentBuilder.BuildAgeResourcePrefabs();
            ContentBuilder.BuildItemPrefabs(); ContentBuilder.BuildAgeItemPrefabs();
            ContentBuilder.BuildBuildablePrefabs(); ContentBuilder.BuildData(); ContentBuilder.BuildNetworkPrefabs();
            ContentBuilder.RenderIcons(); ContentBuilder.BuildData(); ViewModelTools.BuildCatalog();
            AssetDatabase.SaveAssets();
            log.AppendLine("content rebuilt (tree prefabs use RealismTrees)");
            Debug.Log(log.ToString());
            return log.ToString();
        }
    }
}
