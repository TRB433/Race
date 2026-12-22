using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEngine;

namespace Race.Art.CountryWalls
{
    [Serializable] public sealed class WallEntry
    {
        public string name, texture;
        public int triangles, texture_size;
        public float length;
        public float[] dimensions_blender_xyz;
    }
    [Serializable] public sealed class WallCatalogue { public WallEntry[] items; }

    public sealed class CountryWallsImporter : AssetPostprocessor
    {
        internal const string Root = "Assets/Visuals/Models/Environment/CountryBoundaryWalls";
        internal static WallEntry[] Entries => JsonUtility.FromJson<WallCatalogue>(File.ReadAllText(Root + "/WallCatalogue.json")).items;
        internal static string MaterialPath(string name) => Root + "/Materials/" + name + ".mat";
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root + "/Textures/", StringComparison.Ordinal)) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default; t.sRGBTexture = true;
            t.alphaSource = TextureImporterAlphaSource.None;
            t.filterMode = FilterMode.Point;
            t.wrapMode = assetPath.EndsWith("Wood_Dry.png", StringComparison.Ordinal) ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            t.maxTextureSize = 64; t.npotScale = TextureImporterNPOTScale.None;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            // No atlas bleed into neighbouring stone tiles, consistent with the existing bale pack.
            t.mipmapEnabled = false; t.anisoLevel = 0; t.isReadable = false;
        }
        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root + "/FBX/", StringComparison.Ordinal)) return;
            var m = (ModelImporter)assetImporter;
            m.globalScale = 1; m.useFileScale = true; m.bakeAxisConversion = true;
            m.importAnimation = false; m.animationType = ModelImporterAnimationType.None;
            m.importCameras = false; m.importLights = false; m.importBlendShapes = false;
            m.importNormals = ModelImporterNormals.Import; m.importTangents = ModelImporterTangents.None;
            m.meshCompression = ModelImporterMeshCompression.Off;
            m.isReadable = true; // Allow spline mesh deformers to access vertices.
            m.addCollider = false; m.generateSecondaryUV = false;
            m.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            if (!File.Exists(Root + "/WallCatalogue.json")) return;
            var e = Entries.FirstOrDefault(x => x.name == Path.GetFileNameWithoutExtension(assetPath));
            if (e == null) return;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(e.texture));
            if (mat != null) m.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), e.texture), mat);
        }
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Any(p => p.StartsWith(Root + "/FBX/", StringComparison.Ordinal) || p.StartsWith(Root + "/Textures/", StringComparison.Ordinal))) CountryWallsSetup.Queue();
        }
    }
    [InitializeOnLoad]
    public static class CountryWallsSetup
    {
        static bool queued;
        static CountryWallsSetup() { Queue(); }
        internal static void Queue()
        {
            if (queued) return;
            queued = true;
            EditorApplication.delayCall += () =>
            {
                queued = false;
                if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Queue(); return; }
                if (!EditorApplication.isPlayingOrWillChangePlaymode) CreateMissingAssets();
            };
        }
        [MenuItem("Tools/Art/Country Walls/Create Missing Prefabs")]
        public static void CreateMissingAssets()
        {
            const string root = CountryWallsImporter.Root;
            if (!File.Exists(root + "/WallCatalogue.json")) return;
            Directory.CreateDirectory(root + "/Materials"); Directory.CreateDirectory(root + "/Prefabs");
            foreach (var e in CountryWallsImporter.Entries)
            {
                string modelPath = root + "/FBX/" + e.name + ".fbx";
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(root + "/Textures/" + e.texture + ".png");
                if (model == null || texture == null) continue;
                var mat = AssetDatabase.LoadAssetAtPath<Material>(CountryWallsImporter.MaterialPath(e.texture));
                if (mat == null)
                {
                    var shader = Shader.Find("HDRP/Lit");
                    if (shader == null) throw new InvalidOperationException("Country walls require HDRP/Lit.");
                    mat = new Material(shader) { name = e.texture, enableInstancing = true };
                    mat.SetTexture("_BaseColorMap", texture); mat.SetColor("_BaseColor", Color.white);
                    mat.SetFloat("_SurfaceType", 0); mat.SetFloat("_AlphaCutoffEnable", 0);
                    mat.SetFloat("_DoubleSidedEnable", 0); mat.SetFloat("_Metallic", 0); mat.SetFloat("_Smoothness", 0);
                    mat.SetFloat("_ReceivesSSR", 0); HDShaderUtils.ResetMaterialKeywords(mat);
                    AssetDatabase.CreateAsset(mat, CountryWallsImporter.MaterialPath(e.texture));
                }
                var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), e.texture);
                if (!importer.GetExternalObjectMap().TryGetValue(id, out var mapped) || mapped != mat)
                {
                    importer.AddRemap(id, mat); importer.SaveAndReimport();
                    model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                }
                string path = root + "/Prefabs/" + e.name + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) continue;
                var instance = UnityEngine.Object.Instantiate(model);
                try
                {
                    instance.name = e.name; instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); instance.transform.localScale = Vector3.one;
                    foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>(true)) renderer.sharedMaterial = mat;
                    var box = instance.AddComponent<BoxCollider>();
                    bool fence = e.texture == "Wood_Dry";
                    box.size = new Vector3(fence ? .217f : .56f, fence ? 1.42f : 1.3f, 2f);
                    box.center = new Vector3(instance.GetComponentInChildren<MeshRenderer>().bounds.center.x, box.size.y / 2, 0);
                    PrefabUtility.SaveAsPrefabAsset(instance, path);
                }
                finally { UnityEngine.Object.DestroyImmediate(instance); }
            }
            AssetDatabase.SaveAssets();
        }
        static string Edge(MeshFilter mf, Transform root, float end)
        {
            return string.Join(";", mf.sharedMesh.vertices.Select(v => root.InverseTransformPoint(mf.transform.TransformPoint(v)))
                .Where(v => Mathf.Abs(v.z - end) < .0001f)
                .Select(v => Mathf.RoundToInt(v.x * 10000) + "," + Mathf.RoundToInt(v.y * 10000))
                .Distinct().OrderBy(x => x, StringComparer.Ordinal));
        }
        [MenuItem("Tools/Art/Country Walls/Validate Pack")]
        public static void ValidatePack()
        {
            CreateMissingAssets();
            var report = new System.Text.StringBuilder("Unity " + Application.unityVersion + "\n");
            var signatures = new System.Collections.Generic.Dictionary<string, string>();
            foreach (var e in CountryWallsImporter.Entries)
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>(CountryWallsImporter.Root + "/Prefabs/" + e.name + ".prefab");
                if (p == null || p.transform.localPosition != Vector3.zero || p.transform.localScale != Vector3.one || p.transform.localRotation != Quaternion.identity) throw new InvalidOperationException("Invalid prefab: " + e.name);
                var mf = p.GetComponentsInChildren<MeshFilter>(true).Single(); var r = mf.GetComponent<MeshRenderer>(); var mesh = mf.sharedMesh;
                if (!mesh.isReadable || mesh.subMeshCount != 1 || mesh.GetIndexCount(0) / 3 != e.triangles) throw new InvalidOperationException("Mesh mismatch: " + e.name);
                if (Mathf.Abs(r.bounds.min.y) > .001f || Mathf.Abs(r.bounds.min.z + 1) > .001f || Mathf.Abs(r.bounds.max.z - 1) > .001f || Mathf.Abs(r.bounds.size.y - e.dimensions_blender_xyz[2]) > .002f) throw new InvalidOperationException("Bounds mismatch: " + e.name);
                string left = Edge(mf, p.transform, -1), right = Edge(mf, p.transform, 1);
                if (left.Length == 0 || left != right || (signatures.TryGetValue(e.texture, out var expected) && expected != left)) throw new InvalidOperationException("Seam mismatch: " + e.name);
                signatures[e.texture] = left;
                var mat = r.sharedMaterial; var tex = mat != null ? mat.GetTexture("_BaseColorMap") : null;
                if (mat == null || mat.shader.name != "HDRP/Lit" || tex == null || tex.width != e.texture_size || tex.height != e.texture_size || tex.filterMode != FilterMode.Point) throw new InvalidOperationException("Material mismatch: " + e.name);
                var box = p.GetComponent<BoxCollider>();
                if (box == null || Mathf.Abs(box.size.z - 2) > .001f) throw new InvalidOperationException("Collider mismatch: " + e.name);
                report.AppendLine(e.name + ": " + e.triangles + " triangles, " + r.bounds.size + "; +/-Z connectors match all variants.");
            }
            File.WriteAllText(CountryWallsImporter.Root + "/Source~/UnityValidation.txt", report.ToString());
            Debug.Log("COUNTRY_WALLS_VALIDATION_PASSED\n" + report);
        }
    }
}
