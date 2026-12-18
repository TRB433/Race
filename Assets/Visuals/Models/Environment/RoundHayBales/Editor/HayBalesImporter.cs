using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEngine;

namespace Race.Art.HayBales
{
    public sealed class HayBalesImporter : AssetPostprocessor
    {
        internal const string Root = "Assets/Visuals/Models/Environment/RoundHayBales";
        internal const string MaterialPath = Root + "/Materials/HayBales_HDRP.mat";
        internal const string TexturePath = Root + "/Textures/HayBales_Atlas.png";

        void OnPreprocessTexture()
        {
            if (assetPath != TexturePath) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 64;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false; // Keep adjacent 32px atlas tiles separate.
            importer.anisoLevel = 0;
            importer.isReadable = false;
        }

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root + "/FBX/", StringComparison.Ordinal)) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.isReadable = false;
            importer.addCollider = false;
            importer.generateSecondaryUV = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material != null)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "HayBales_HDRP"), material);
        }

        void OnPostprocessModel(GameObject model)
        {
            if (assetPath.StartsWith(Root + "/FBX/", StringComparison.Ordinal)) ConfigureLODs(model);
        }

        internal static void ConfigureLODs(GameObject model)
        {
            foreach (var old in model.GetComponentsInChildren<LODGroup>(true))
                if (old.gameObject != model) UnityEngine.Object.DestroyImmediate(old);
            var group = model.GetComponent<LODGroup>() ?? model.AddComponent<LODGroup>();
            var renderers = model.GetComponentsInChildren<MeshRenderer>(true);
            float[] thresholds = { .15f, .055f, .008f };
            var lods = new LOD[3];
            for (int i = 0; i < 3; i++)
                lods[i] = new LOD(thresholds[i], renderers.Where(r => r.name.EndsWith("_LOD" + i, StringComparison.Ordinal)).Cast<Renderer>().ToArray());
            group.SetLODs(lods);
            group.fadeMode = LODFadeMode.None;
            group.RecalculateBounds();
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Any(p => p.StartsWith(Root + "/FBX/", StringComparison.Ordinal) || p == TexturePath))
                HayBalesSetup.QueueSetup();
        }
    }

    [InitializeOnLoad]
    public static class HayBalesSetup
    {
        static readonly string[] Names = { "HayBale_Round", "HayBale_Small", "HayBale_Weathered", "HayBales_Stack3" };
        static bool queued;
        static HayBalesSetup() { QueueSetup(); }

        internal static void QueueSetup()
        {
            if (queued) return;
            queued = true;
            EditorApplication.delayCall += () =>
            {
                queued = false;
                if (EditorApplication.isCompiling || EditorApplication.isUpdating) { QueueSetup(); return; }
                if (!EditorApplication.isPlayingOrWillChangePlaymode) CreateMissingAssets();
            };
        }

        [MenuItem("Tools/Art/Hay Bales/Create Missing Prefabs")]
        public static void CreateMissingAssets()
        {
            const string root = HayBalesImporter.Root;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(HayBalesImporter.TexturePath);
            if (texture == null) return;
            var material = AssetDatabase.LoadAssetAtPath<Material>(HayBalesImporter.MaterialPath);
            if (material == null)
            {
                var shader = Shader.Find("HDRP/Lit");
                if (shader == null) throw new InvalidOperationException("Hay Bales requires HDRP/Lit.");
                material = new Material(shader) { name = "HayBales_HDRP", enableInstancing = true };
                material.SetTexture("_BaseColorMap", texture);
                material.SetColor("_BaseColor", Color.white);
                material.SetFloat("_SurfaceType", 0);
                material.SetFloat("_AlphaCutoffEnable", 0);
                material.SetFloat("_DoubleSidedEnable", 0);
                material.SetFloat("_Smoothness", 0);
                material.SetFloat("_Metallic", 0);
                material.SetFloat("_ReceivesSSR", 0);
                HDShaderUtils.ResetMaterialKeywords(material);
                Directory.CreateDirectory(root + "/Materials");
                AssetDatabase.CreateAsset(material, HayBalesImporter.MaterialPath);
            }
            Directory.CreateDirectory(root + "/Prefabs");
            foreach (string name in Names)
            {
                string modelPath = root + "/FBX/" + name + ".fbx";
                string prefabPath = root + "/Prefabs/" + name + ".prefab";
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                if (model == null) continue;
                var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
                var identifier = new AssetImporter.SourceAssetIdentifier(typeof(Material), "HayBales_HDRP");
                if (!importer.GetExternalObjectMap().TryGetValue(identifier, out var mapped) || mapped != material)
                {
                    importer.AddRemap(identifier, material);
                    importer.SaveAndReimport();
                    model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                }
                if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null) continue;
                var instance = UnityEngine.Object.Instantiate(model);
                try
                {
                    instance.name = name;
                    instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    instance.transform.localScale = Vector3.one;
                    HayBalesImporter.ConfigureLODs(instance);
                    foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>(true)) renderer.sharedMaterial = material;
                    var collisionMesh = instance.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name.EndsWith("_LOD1", StringComparison.Ordinal));
                    // Low-poly convex cylinder; the stack uses a single static hull.
                    var collider = collisionMesh.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh = collisionMesh.sharedMesh;
                    collider.convex = true;
                    // LODGroup switches renderers, not GameObjects; collision stays active.
                    PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                }
                finally { UnityEngine.Object.DestroyImmediate(instance); }
            }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Art/Hay Bales/Validate Pack")]
        public static void ValidatePack()
        {
            CreateMissingAssets();
            var report = new System.Text.StringBuilder("Unity " + Application.unityVersion + "\n");
            foreach (string name in Names)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HayBalesImporter.Root + "/Prefabs/" + name + ".prefab");
                if (prefab == null) throw new InvalidOperationException("Missing " + name);
                if (prefab.transform.localScale != Vector3.one || prefab.transform.localRotation != Quaternion.identity)
                    throw new InvalidOperationException("Non-identity root: " + name);
                var lods = prefab.GetComponent<LODGroup>().GetLODs();
                if (lods.Length != 3) throw new InvalidOperationException("Expected three LODs: " + name);
                int[] expected = name == "HayBales_Stack3" ? new[] { 288, 192, 72 } : new[] { 96, 64, 24 };
                for (int i = 0; i < 3; i++)
                {
                    if (lods[i].renderers.Length != 1) throw new InvalidOperationException("Expected one renderer per LOD: " + name);
                    var renderer = lods[i].renderers[0];
                    var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    if (mesh.subMeshCount != 1 || mesh.GetIndexCount(0) / 3 != expected[i])
                        throw new InvalidOperationException("Unexpected geometry: " + name + " LOD" + i);
                    if (renderer.sharedMaterial == null || renderer.sharedMaterial.shader.name != "HDRP/Lit")
                        throw new InvalidOperationException("Missing HDRP material: " + name);
                    if (renderer.bounds.size.y < .8f || renderer.bounds.size.y > 3.2f || Mathf.Abs(renderer.bounds.min.y) > .002f)
                        throw new InvalidOperationException("Incorrect scale / ground pivot: " + name);
                    report.AppendLine(name + " LOD" + i + ": " + expected[i] + " triangles; bounds " + renderer.bounds.size);
                }
                var collider = prefab.GetComponentInChildren<MeshCollider>();
                if (collider == null || !collider.convex || collider.sharedMesh == null)
                    throw new InvalidOperationException("Missing convex collider: " + name);
            }
            Directory.CreateDirectory(HayBalesImporter.Root + "/Source~");
            File.WriteAllText(HayBalesImporter.Root + "/Source~/UnityValidation.txt", report.ToString());
            Debug.Log("HAY_BALES_VALIDATION_PASSED\n" + report);
        }
    }
}
