using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEngine;

namespace Race.Art.FloweringHedge
{
    [Serializable] public sealed class WallEntry
    {
        public string name, texture;
        public int triangles, texture_size;
        public float length;
        public float[] dimensions_blender_xyz;
    }
    [Serializable] public sealed class WallCatalogue { public WallEntry[] items; }

    public sealed class FloweringHedgeImporter : AssetPostprocessor
    {
        internal const string Root = "Assets/Visuals/Models/Environment/FloweringHedge";
        internal static WallEntry[] Entries => JsonUtility.FromJson<WallCatalogue>(File.ReadAllText(Root + "/HedgeCatalogue.json")).items;
        internal static string MaterialPath(string name) => Root + "/Materials/" + name + ".mat";
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root + "/Textures/", StringComparison.Ordinal)) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default; t.sRGBTexture = true;
            t.alphaSource = TextureImporterAlphaSource.FromInput; t.alphaIsTransparency = true;
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            t.maxTextureSize = 64; t.npotScale = TextureImporterNPOTScale.None;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            // Keep opaque leaves and cutout sprig tiles isolated in the tiny atlas.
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
            if (!File.Exists(Root + "/HedgeCatalogue.json")) return;
            var e = Entries.FirstOrDefault(x => x.name == Path.GetFileNameWithoutExtension(assetPath));
            if (e == null) return;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(e.texture));
            if (mat != null) m.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), e.texture), mat);
        }
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Any(p => p.StartsWith(Root + "/FBX/", StringComparison.Ordinal) || p.StartsWith(Root + "/Textures/", StringComparison.Ordinal))) FloweringHedgeSetup.Queue();
        }
    }
    [InitializeOnLoad]
    public static class FloweringHedgeSetup
    {
        static bool queued;
        static FloweringHedgeSetup() { Queue(); }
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
        [MenuItem("Tools/Art/Flowering Hedge/Create Missing Prefabs")]
        public static void CreateMissingAssets()
        {
            const string root = FloweringHedgeImporter.Root;
            if (!File.Exists(root + "/HedgeCatalogue.json")) return;
            Directory.CreateDirectory(root + "/Materials"); Directory.CreateDirectory(root + "/Prefabs");
            foreach (var e in FloweringHedgeImporter.Entries)
            {
                string modelPath = root + "/FBX/" + e.name + ".fbx";
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(root + "/Textures/" + e.texture + ".png");
                if (model == null || texture == null) continue;
                var mat = AssetDatabase.LoadAssetAtPath<Material>(FloweringHedgeImporter.MaterialPath(e.texture));
                if (mat == null)
                {
                    var shader = Shader.Find("HDRP/Lit");
                    if (shader == null) throw new InvalidOperationException("Flowering hedge require HDRP/Lit.");
                    mat = new Material(shader) { name = e.texture, enableInstancing = true };
                    mat.SetTexture("_BaseColorMap", texture); mat.SetColor("_BaseColor", Color.white);
                    mat.SetFloat("_SurfaceType", 0); mat.SetFloat("_AlphaCutoffEnable", 1); mat.SetFloat("_AlphaCutoff", .5f); mat.SetFloat("_AlphaCutoffShadow", .5f);
                    mat.SetFloat("_DoubleSidedEnable", 1); mat.SetFloat("_DoubleSidedNormalMode", 0); mat.SetFloat("_Metallic", 0); mat.SetFloat("_Smoothness", 0);
                    mat.SetFloat("_ReceivesSSR", 0); HDShaderUtils.ResetMaterialKeywords(mat);
                    AssetDatabase.CreateAsset(mat, FloweringHedgeImporter.MaterialPath(e.texture));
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
                    box.size = new Vector3(1.0f, 2.16f, 2f);
                    box.center = new Vector3(0, 1.08f, 0);
                    PrefabUtility.SaveAsPrefabAsset(instance, path);
                }
                finally { UnityEngine.Object.DestroyImmediate(instance); }
            }
            AssetDatabase.SaveAssets();
        }
        static Vector2[] Edge(MeshFilter mf, Transform root, float end)
        {
            return mf.sharedMesh.vertices.Select(v => root.InverseTransformPoint(mf.transform.TransformPoint(v)))
                .Where(v => Mathf.Abs(v.z - end) < .0001f).Select(v => new Vector2(v.x, v.y)).ToArray();
        }
        static bool SameEdge(Vector2[] a, Vector2[] b)
        {
            // FBX axis conversion can land on opposite sides of a rounding bin.
            // Compare actual distances in metres rather than quantized strings.
            return a.Length > 0 && b.Length > 0 &&
                a.All(x => b.Any(y => (x - y).sqrMagnitude < 0.00000001f)) &&
                b.All(x => a.Any(y => (x - y).sqrMagnitude < 0.00000001f));
        }
        [MenuItem("Tools/Art/Flowering Hedge/Validate Pack")]
        public static void ValidatePack()
        {
            CreateMissingAssets();
            var report = new System.Text.StringBuilder("Unity " + Application.unityVersion + "\n");
            var signatures = new System.Collections.Generic.Dictionary<string, Vector2[]>();
            foreach (var e in FloweringHedgeImporter.Entries)
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>(FloweringHedgeImporter.Root + "/Prefabs/" + e.name + ".prefab");
                if (p == null || p.transform.localPosition != Vector3.zero || p.transform.localScale != Vector3.one || p.transform.localRotation != Quaternion.identity) throw new InvalidOperationException("Invalid prefab: " + e.name);
                var mf = p.GetComponentsInChildren<MeshFilter>(true).Single(); var r = mf.GetComponent<MeshRenderer>(); var mesh = mf.sharedMesh;
                if (!mesh.isReadable || mesh.subMeshCount != 1 || mesh.GetIndexCount(0) / 3 != e.triangles) throw new InvalidOperationException("Mesh mismatch: " + e.name);
                if (Mathf.Abs(r.bounds.min.y) > .001f || Mathf.Abs(r.bounds.min.z + 1) > .001f || Mathf.Abs(r.bounds.max.z - 1) > .001f || Mathf.Abs(r.bounds.size.y - e.dimensions_blender_xyz[2]) > .002f) throw new InvalidOperationException("Bounds mismatch: " + e.name);
                var left = Edge(mf, p.transform, -1); var right = Edge(mf, p.transform, 1);
                if (!SameEdge(left, right) || (signatures.TryGetValue(e.texture, out var expected) && !SameEdge(expected, left))) throw new InvalidOperationException("Seam mismatch: " + e.name);
                signatures[e.texture] = left;
                var mat = r.sharedMaterial; var tex = mat != null ? mat.GetTexture("_BaseColorMap") : null;
                if (mat == null || mat.shader.name != "HDRP/Lit" || !mat.IsKeywordEnabled("_ALPHATEST_ON") || !mat.IsKeywordEnabled("_DOUBLESIDED_ON") || tex == null || tex.width != e.texture_size || tex.height != e.texture_size || tex.filterMode != FilterMode.Point) throw new InvalidOperationException("Material mismatch: " + e.name);
                var box = p.GetComponent<BoxCollider>();
                if (box == null || box.size != new Vector3(1, 2.16f, 2) || box.center != new Vector3(0, 1.08f, 0)) throw new InvalidOperationException("Collider mismatch: " + e.name);
                report.AppendLine(e.name + ": " + e.triangles + " triangles, " + r.bounds.size + "; +/-Z connectors match all variants.");
            }
            File.WriteAllText(FloweringHedgeImporter.Root + "/Source~/UnityValidation.txt", report.ToString());
            Debug.Log("FLOWERING_HEDGE_VALIDATION_PASSED\n" + report);
        }
    }
}
