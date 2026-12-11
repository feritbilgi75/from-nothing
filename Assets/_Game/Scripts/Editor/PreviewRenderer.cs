using System.IO;
using UnityEditor;
using UnityEngine;

namespace FromNothing.EditorTools
{
    /// <summary>Editor-only helper: renders prefabs from a few angles to PNG for visual review of generated models.</summary>
    public static class PreviewRenderer
    {
        public static void Shot(Vector3 camPos, Vector3 look, string path, float fov = 40f, int w = 640, int h = 480)
        {
            var camGo = new GameObject("PreviewCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.78f, 0.86f);
            cam.fieldOfView = fov; cam.nearClipPlane = 0.02f;
            cam.transform.position = camPos; cam.transform.LookAt(look);
            var rt = new RenderTexture(w, h, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(camGo); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        }

        /// <summary>Front-right and back-left views; the rotor (if any) is turned 25° between them.</summary>
        public static string Buildable(string id, float dist, float height, string dir)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Buildables/Build_{id}.prefab");
            if (prefab == null) return id + ": missing";
            var origin = new Vector3(0, 300, 0);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.position = origin;
            var rotor = go.transform.Find("Model/Rotor") ?? go.transform.Find("Rotor");
            var target = origin + Vector3.up * height;
            Shot(origin + new Vector3(dist * 0.55f, height + dist * 0.15f, dist * 0.85f), target, $"{dir}/{id}_a.png");
            if (rotor != null) rotor.Rotate(Vector3.forward, 25f, Space.Self);
            Shot(origin + new Vector3(-dist * 0.9f, height + dist * 0.1f, dist * 0.4f), target, $"{dir}/{id}_b.png");
            Object.DestroyImmediate(go);
            return id + ": ok";
        }
    }
}
