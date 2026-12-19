using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEngine;

namespace Race.Art.TreeLine
{
    [Serializable] public sealed class FoliageEntry
    {
        public string name;
        public string texture;
        public string material;
        public int[] triangles;
        public float[] dimensions_blender_xyz;
    }
    [Serializable] public sealed class FoliageCatalogue { public FoliageEntry[] items; }

    public sealed class TreeLineImporter : AssetPostprocessor
    {
        internal const string Root = "Assets/Visuals/Models/Environment/TreeLineShrubs";
        internal static FoliageEntry[] Entries => JsonUtility.FromJson<FoliageCatalogue>(File.ReadAllText(Root + "/FoliageCatalogue.json")).items;
        internal static string MaterialPath(string name) => Root + "/Materials/" + name + ".mat";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root + "/Textures/", StringComparison.Ordinal)) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default;
            t.sRGBTexture = true;
            t.alphaSource = TextureImporterAlphaSource.FromInput;
            t.alphaIsTransparency = true;
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            t.maxTextureSize = 128;
            t.npotScale = TextureImporterNPOTScale.None;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            t.mipmapEnabled = true;
            t.mipMapsPreserveCoverage = true;
            t.alphaTestReferenceValue = .5f;
            t.anisoLevel = 0;
            t.isReadable = false;
        }

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root + "/FBX/", StringComparison.Ordinal)) return;
            var m = (ModelImporter)assetImporter;
            m.globalScale = 1; m.useFileScale = true; m.bakeAxisConversion = true;
            m.importAnimation = false; m.animationType = ModelImporterAnimationType.None;
            m.importLights = false; m.importCameras = false; m.importBlendShapes = false;
            m.importNormals = ModelImporterNormals.Import; m.importTangents = ModelImporterTangents.None;
            m.meshCompression = ModelImporterMeshCompression.Off; m.isReadable = false;
            m.addCollider = false; m.generateSecondaryUV = false;
            m.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            if (!File.Exists(Root + "/FoliageCatalogue.json")) return;
            var entry = Entries.FirstOrDefault(e => e.name == Path.GetFileNameWithoutExtension(assetPath));
            if (entry == null) return;
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(entry.material));
            if (material != null) m.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), entry.material), material);
        }

        void OnPostprocessModel(GameObject model)
        {
            if (assetPath.StartsWith(Root + "/FBX/", StringComparison.Ordinal)) Configure(model);
        }

        internal static void Configure(GameObject model)
        {
            foreach (var old in model.GetComponentsInChildren<LODGroup>(true))
                if (old.gameObject != model) UnityEngine.Object.DestroyImmediate(old);
            var group = model.GetComponent<LODGroup>();
            if (group == null) group = model.AddComponent<LODGroup>();
            var renderers = model.GetComponentsInChildren<MeshRenderer>(true).OrderBy(r => r.name).ToArray();
            float[] thresholds = renderers.Length == 1 ? new[] { .012f } : new[] { .20f, .075f, .006f };
            var lods = new LOD[renderers.Length];
            for (int i = 0; i < renderers.Length; i++) lods[i] = new LOD(thresholds[i], new Renderer[] { renderers[i] });
            group.SetLODs(lods); group.fadeMode = LODFadeMode.None; group.RecalculateBounds();
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Any(p => p.StartsWith(Root + "/FBX/", StringComparison.Ordinal) || p.StartsWith(Root + "/Textures/", StringComparison.Ordinal)))
                TreeLineSetup.Queue();
        }
    }

    [InitializeOnLoad]
    public static class TreeLineSetup
    {
        static bool queued;
        static TreeLineSetup() { Queue(); }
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

        [MenuItem("Tools/Art/TreeLine/Create Missing Prefabs")]
        public static void CreateMissingAssets()
        {
            const string root = TreeLineImporter.Root;
            if (!File.Exists(root + "/FoliageCatalogue.json")) return;
            Directory.CreateDirectory(root + "/Materials"); Directory.CreateDirectory(root + "/Prefabs");
            foreach (var entry in TreeLineImporter.Entries)
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(root + "/Textures/" + entry.texture + ".png");
                var modelPath = root + "/FBX/" + entry.name + ".fbx";
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                if (texture == null || model == null) continue;
                var material = AssetDatabase.LoadAssetAtPath<Material>(TreeLineImporter.MaterialPath(entry.material));
                if (material == null)
                {
                    var shader = Shader.Find("HDRP/Lit");
                    if (shader == null) throw new InvalidOperationException("TreeLine foliage requires HDRP/Lit.");
                    material = new Material(shader) { name = entry.material, enableInstancing = true };
                    material.SetTexture("_BaseColorMap", texture); material.SetColor("_BaseColor", Color.white);
                    material.SetFloat("_SurfaceType", 0); material.SetFloat("_AlphaCutoffEnable", 1);
                    material.SetFloat("_AlphaCutoff", .5f); material.SetFloat("_AlphaCutoffShadow", .5f);
                    material.SetFloat("_DoubleSidedEnable", 1); material.SetFloat("_DoubleSidedNormalMode", 0);
                    material.SetFloat("_Smoothness", 0); material.SetFloat("_Metallic", 0);
                    material.SetFloat("_SupportDecals", 0); material.SetFloat("_ReceivesSSR", 0);
                    HDShaderUtils.ResetMaterialKeywords(material);
                    AssetDatabase.CreateAsset(material, TreeLineImporter.MaterialPath(entry.material));
                }
                var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
                var identifier = new AssetImporter.SourceAssetIdentifier(typeof(Material), entry.material);
                if (!importer.GetExternalObjectMap().TryGetValue(identifier, out var mapped) || mapped != material)
                {
                    importer.AddRemap(identifier, material); importer.SaveAndReimport();
                    model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                }
                string path = root + "/Prefabs/" + entry.name + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) continue;
                var instance = UnityEngine.Object.Instantiate(model);
                try
                {
                    instance.name = entry.name; instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    instance.transform.localScale = Vector3.one;
                    TreeLineImporter.Configure(instance);
                    foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>(true)) renderer.sharedMaterial = material;
                    // Decorative tree-line dressing deliberately has no collider or runtime script.
                    PrefabUtility.SaveAsPrefabAsset(instance, path);
                }
                finally { UnityEngine.Object.DestroyImmediate(instance); }
            }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Art/TreeLine/Validate Pack")]
        public static void ValidatePack()
        {
            CreateMissingAssets();
            var report = new System.Text.StringBuilder("Unity " + Application.unityVersion + "\n");
            foreach (var entry in TreeLineImporter.Entries)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TreeLineImporter.Root + "/Prefabs/" + entry.name + ".prefab");
                if (prefab == null) throw new InvalidOperationException("Missing " + entry.name);
                if (prefab.transform.localPosition != Vector3.zero || prefab.transform.localScale != Vector3.one || prefab.transform.localRotation != Quaternion.identity)
                    throw new InvalidOperationException("Invalid root transform: " + entry.name);
                var lods = prefab.GetComponent<LODGroup>().GetLODs();
                if (lods.Length != entry.triangles.Length || prefab.GetComponentsInChildren<Collider>(true).Length != 0)
                    throw new InvalidOperationException("Wrong LODs or unexpected collider: " + entry.name);
                for (int i = 0; i < lods.Length; i++)
                {
                    if (lods[i].renderers.Length != 1) throw new InvalidOperationException("Expected one renderer per LOD.");
                    var r = lods[i].renderers[0]; var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                    if (mesh.subMeshCount != 1 || mesh.GetIndexCount(0) / 3 != entry.triangles[i]) throw new InvalidOperationException("Mesh mismatch: " + entry.name);
                    var mat = r.sharedMaterial;
                    if (mat == null || mat.shader.name != "HDRP/Lit" || !mat.IsKeywordEnabled("_ALPHATEST_ON") || !mat.IsKeywordEnabled("_DOUBLESIDED_ON"))
                        throw new InvalidOperationException("Incorrect cutout material: " + entry.name);
                    var texture = mat.GetTexture("_BaseColorMap");
                    if (texture.width != 128 || texture.height != 64 || texture.filterMode != FilterMode.Point) throw new InvalidOperationException("Expected atlas of 32x32 tiles.");
                    if (Mathf.Abs(r.bounds.min.y) > .001f || Mathf.Abs(r.bounds.size.y - entry.dimensions_blender_xyz[2]) > .002f)
                        throw new InvalidOperationException("Ground pivot / height mismatch: " + entry.name);
                    report.AppendLine(entry.name + " LOD" + i + ": " + entry.triangles[i] + " tris; bounds " + r.bounds.size + "; 128x64 atlas / 32px tiles");
                }
            }
            Directory.CreateDirectory(TreeLineImporter.Root + "/Source~");
            File.WriteAllText(TreeLineImporter.Root + "/Source~/UnityValidation.txt", report.ToString());
            Debug.Log("TREELINE_VALIDATION_PASSED\n" + report);
        }
    }
}
