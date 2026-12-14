// Reference-scene copy (Assembly-CSharp-Editor; the production copy is Assets/_Game/Scripts/Editor/GlbImport.cs).
// FROM NOTHING - Fundamental Realism experiment. Pipeline-agnostic glTF 2.0 binary (.glb) importer for static meshes:
// writes the embedded textures as files and each node's mesh as a Mesh asset (right-handed glTF -> Unity: x mirrored,
// winding reversed, v flipped). Used for the FoliMesh starter trees (LOD0-3 per species). No package dependency, so the
// same file works in the URP project and the isolated HDRP project.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace FromNothing.Realism.EditorTools
{
    public static class GlbImport
    {
        public sealed class Part { public string Node; public int Lod; public string Kind; public Mesh Mesh; public string Material; }
        public sealed class Result
        {
            public string Name;
            public readonly List<Part> Parts = new List<Part>();
            public readonly Dictionary<string, string> Textures = new Dictionary<string, string>(); // image name -> asset path
            public readonly Dictionary<string, Dictionary<string, object>> Materials = new Dictionary<string, Dictionary<string, object>>();
        }

        /// <summary>Imports (or reloads) a .glb into outDir. Mesh assets are rewritten only when missing.</summary>
        public static Result Import(string glbPath, string outDir)
        {
            var bytes = File.ReadAllBytes(glbPath);
            if (BitConverter.ToUInt32(bytes, 0) != 0x46546C67) throw new Exception("not a glb: " + glbPath);
            int jsonLen = (int)BitConverter.ToUInt32(bytes, 12);
            var json = (Dictionary<string, object>)MiniJson.Parse(Encoding.UTF8.GetString(bytes, 20, jsonLen));
            int binStart = 20 + jsonLen + 8;
            Directory.CreateDirectory(outDir);
            var res = new Result { Name = Path.GetFileNameWithoutExtension(glbPath) };

            var views = L(json, "bufferViews");
            var accessors = L(json, "accessors");
            // textures
            var images = L(json, "images");
            var textures = L(json, "textures");
            var imagePaths = new List<string>();
            for (int i = 0; i < images.Count; i++)
            {
                var img = (Dictionary<string, object>)images[i];
                string name = img.ContainsKey("name") ? (string)img["name"] : res.Name + "_img" + i;
                string ext = ((string)img["mimeType"]).Contains("png") ? ".png" : ".jpg";
                string path = $"{outDir}/{name}{ext}";
                if (!File.Exists(path))
                {
                    var bv = (Dictionary<string, object>)views[I(img["bufferView"])];
                    int off = binStart + (bv.ContainsKey("byteOffset") ? I(bv["byteOffset"]) : 0);
                    var data = new byte[I(bv["byteLength"])];
                    Buffer.BlockCopy(bytes, off, data, 0, data.Length);
                    File.WriteAllBytes(path, data);
                }
                imagePaths.Add(path);
                res.Textures[name] = path;
            }
            AssetDatabase.Refresh();
            foreach (var kv in res.Textures)
            {
                var ti = AssetImporter.GetAtPath(kv.Value) as TextureImporter;
                if (ti == null) continue;
                bool normal = kv.Key.Contains("normal");
                bool dirty = false;
                if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (kv.Key.Contains("leaves") && !normal && !ti.alphaIsTransparency) { ti.alphaIsTransparency = true; ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.5f; dirty = true; }
                if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            // materials (raw glTF dictionaries; texture indices resolved to image names)
            var mats = L(json, "materials");
            var matNames = new List<string>();
            foreach (Dictionary<string, object> m in mats)
            {
                string n = (string)m["name"];
                matNames.Add(n);
                res.Materials[n] = m;
                ResolveTex(m, "normalTexture", textures, images);
                if (m.TryGetValue("pbrMetallicRoughness", out var pbr)) ResolveTex((Dictionary<string, object>)pbr, "baseColorTexture", textures, images);
            }
            // meshes per node
            var meshes = L(json, "meshes");
            foreach (Dictionary<string, object> node in L(json, "nodes"))
            {
                if (!node.ContainsKey("mesh")) continue;
                string nodeName = (string)node["name"];
                string assetPath = $"{outDir}/{nodeName}.asset";
                var mdef = (Dictionary<string, object>)meshes[I(node["mesh"])];
                var prim = (Dictionary<string, object>)((List<object>)mdef["primitives"])[0];
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
                if (mesh == null)
                {
                    mesh = BuildMesh(nodeName, prim, accessors, views, bytes, binStart);
                    AssetDatabase.CreateAsset(mesh, assetPath);
                }
                int lod = 0; string kind = "";
                int li = nodeName.IndexOf("_LOD", StringComparison.Ordinal);
                if (li >= 0) { lod = nodeName[li + 4] - '0'; kind = nodeName.Substring(li + 6); }
                res.Parts.Add(new Part { Node = nodeName, Lod = lod, Kind = kind, Mesh = mesh, Material = prim.ContainsKey("material") ? matNames[I(prim["material"])] : null });
            }
            AssetDatabase.SaveAssets();
            return res;
        }

        private static void ResolveTex(Dictionary<string, object> owner, string key, List<object> textures, List<object> images)
        {
            if (!owner.TryGetValue(key, out var t)) return;
            var td = (Dictionary<string, object>)t;
            var tex = (Dictionary<string, object>)textures[I(td["index"])];
            var img = (Dictionary<string, object>)images[I(tex["source"])];
            td["image"] = img["name"];
        }

        private static Mesh BuildMesh(string name, Dictionary<string, object> prim, List<object> accessors, List<object> views, byte[] bytes, int bin)
        {
            var attrs = (Dictionary<string, object>)prim["attributes"];
            var pos = ReadFloats(accessors, views, bytes, bin, I(attrs["POSITION"]), out int pc);
            var nor = attrs.ContainsKey("NORMAL") ? ReadFloats(accessors, views, bytes, bin, I(attrs["NORMAL"]), out _) : null;
            var uv = attrs.ContainsKey("TEXCOORD_0") ? ReadFloats(accessors, views, bytes, bin, I(attrs["TEXCOORD_0"]), out _) : null;
            var col = attrs.ContainsKey("COLOR_0") ? ReadFloats(accessors, views, bytes, bin, I(attrs["COLOR_0"]), out int cc) : null;
            int n = pos.Length / pc;
            var v = new Vector3[n]; var nn = nor != null ? new Vector3[n] : null; var uu = uv != null ? new Vector2[n] : null;
            var cl = col != null ? new Color[n] : null;
            int ccomp = col != null ? col.Length / n : 0;
            for (int i = 0; i < n; i++)
            {
                v[i] = new Vector3(-pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]);
                if (nn != null) nn[i] = new Vector3(-nor[i * 3], nor[i * 3 + 1], nor[i * 3 + 2]);
                if (uu != null) uu[i] = new Vector2(uv[i * 2], 1f - uv[i * 2 + 1]);
                if (cl != null) cl[i] = new Color(col[i * ccomp], col[i * ccomp + 1], col[i * ccomp + 2], ccomp > 3 ? col[i * ccomp + 3] : 1f);
            }
            var idx = ReadIndices(accessors, views, bytes, bin, I(prim["indices"]));
            for (int i = 0; i < idx.Length; i += 3) { int t = idx[i + 1]; idx[i + 1] = idx[i + 2]; idx[i + 2] = t; }
            var mesh = new Mesh { name = name, indexFormat = n > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.vertices = v;
            if (nn != null) mesh.normals = nn;
            if (uu != null) mesh.uv = uu;
            if (cl != null) mesh.colors = cl;
            mesh.triangles = idx;
            if (nn == null) mesh.RecalculateNormals();
            if (uu != null) mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float[] ReadFloats(List<object> accessors, List<object> views, byte[] b, int bin, int ai, out int comps)
        {
            var a = (Dictionary<string, object>)accessors[ai];
            var bv = (Dictionary<string, object>)views[I(a["bufferView"])];
            int count = I(a["count"]);
            string type = (string)a["type"];
            comps = type == "SCALAR" ? 1 : type == "VEC2" ? 2 : type == "VEC3" ? 3 : 4;
            int ct = I(a["componentType"]);
            int csize = ct == 5126 || ct == 5125 ? 4 : ct == 5123 || ct == 5122 ? 2 : 1;
            int stride = bv.ContainsKey("byteStride") ? I(bv["byteStride"]) : comps * csize;
            int off = bin + (bv.ContainsKey("byteOffset") ? I(bv["byteOffset"]) : 0) + (a.ContainsKey("byteOffset") ? I(a["byteOffset"]) : 0);
            bool norm = a.ContainsKey("normalized") && (bool)a["normalized"];
            var r = new float[count * comps];
            for (int i = 0; i < count; i++)
            for (int c = 0; c < comps; c++)
            {
                int p = off + i * stride + c * csize;
                float f = ct == 5126 ? BitConverter.ToSingle(b, p)
                    : ct == 5123 ? BitConverter.ToUInt16(b, p) / (norm ? 65535f : 1f)
                    : ct == 5121 ? b[p] / (norm ? 255f : 1f)
                    : ct == 5125 ? BitConverter.ToUInt32(b, p) : BitConverter.ToInt16(b, p);
                r[i * comps + c] = f;
            }
            return r;
        }

        private static int[] ReadIndices(List<object> accessors, List<object> views, byte[] b, int bin, int ai)
        {
            var a = (Dictionary<string, object>)accessors[ai];
            var bv = (Dictionary<string, object>)views[I(a["bufferView"])];
            int count = I(a["count"]);
            int ct = I(a["componentType"]);
            int off = bin + (bv.ContainsKey("byteOffset") ? I(bv["byteOffset"]) : 0) + (a.ContainsKey("byteOffset") ? I(a["byteOffset"]) : 0);
            var r = new int[count];
            for (int i = 0; i < count; i++)
                r[i] = ct == 5125 ? (int)BitConverter.ToUInt32(b, off + i * 4) : ct == 5123 ? BitConverter.ToUInt16(b, off + i * 2) : b[off + i];
            return r;
        }

        private static List<object> L(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) ? (List<object>)v : new List<object>();
        private static int I(object o) => Convert.ToInt32(o);
    }

    /// <summary>Minimal JSON reader (objects, arrays, strings, numbers, true/false/null).</summary>
    public static class MiniJson
    {
        public static object Parse(string s) { int i = 0; return Value(s, ref i); }

        private static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        private static object Value(string s, ref int i)
        {
            Ws(s, ref i);
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>(); i++;
                Ws(s, ref i);
                if (s[i] == '}') { i++; return d; }
                while (true)
                {
                    Ws(s, ref i); string k = Str(s, ref i); Ws(s, ref i); i++; // ':'
                    d[k] = Value(s, ref i); Ws(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    i++; return d;
                }
            }
            if (c == '[')
            {
                var l = new List<object>(); i++;
                Ws(s, ref i);
                if (s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value(s, ref i)); Ws(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    i++; return l;
                }
            }
            if (c == '"') return Str(s, ref i);
            if (s.Substring(i).StartsWith("true")) { i += 4; return true; }
            if (s.Substring(i).StartsWith("false")) { i += 5; return false; }
            if (s.Substring(i).StartsWith("null")) { i += 4; return null; }
            int st = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(st, i - st), System.Globalization.CultureInfo.InvariantCulture);
        }

        private static string Str(string s, ref int i)
        {
            var sb = new StringBuilder(); i++;
            while (s[i] != '"')
            {
                if (s[i] == '\\') { i++; char e = s[i]; sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e == 'u' ? (char)Convert.ToInt32(s.Substring(i + 1, 4), 16) : e); if (e == 'u') i += 4; }
                else sb.Append(s[i]);
                i++;
            }
            i++;
            return sb.ToString();
        }
    }
}
