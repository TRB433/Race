using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEngine;
using UnityEngine.Rendering;

namespace Race.Art.BritishTrees
{
    // Scoped to this pack. No project settings or existing scene objects are changed.
    public sealed class BritishTreesImporter : AssetPostprocessor
    {
        internal const string Root = "Assets/Visuals/Models/Environment/BritishCountrysideTrees";
        internal const string MaterialPath = Root + "/Materials/BritishTrees_HDRP.mat";
        internal const string TexturePath = Root + "/Textures/BritishTrees_Atlas.png";

        void OnPreprocessTexture()
        {
            if (assetPath != TexturePath) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 128;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            // The atlas has eight independent 32px tiles. Disabling mipmaps prevents
            // neighbouring bark and leaf colours bleeding together in small mips.
            importer.mipmapEnabled = false;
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
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "BritishTrees_HDRP"), material);
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.StartsWith(Root + "/FBX/", StringComparison.Ordinal)) return;
            ConfigureLODs(root);
        }

        internal static void ConfigureLODs(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            var existing = root.GetComponentsInChildren<LODGroup>(true);
            foreach (var old in existing)
                if (old.gameObject != root) UnityEngine.Object.DestroyImmediate(old);
            var group = root.GetComponent<LODGroup>() ?? root.AddComponent<LODGroup>();
            float[] screenHeights = { .25f, .10f, .015f };
            var lods = new LOD[3];
            for (int i = 0; i < lods.Length; i++)
            {
                string suffix = "_LOD" + i;
                lods[i] = new LOD(screenHeights[i], renderers.Where(r => r.name.EndsWith(suffix, StringComparison.Ordinal)).Cast<Renderer>().ToArray());
            }
            group.SetLODs(lods);
            group.fadeMode = LODFadeMode.None;
            group.RecalculateBounds();
        }
    }

    [InitializeOnLoad]
    public static class BritishTreesSetup
    {
        static readonly string[] Names = { "Oak_Field", "Ash_Tall", "Oak_Lane", "Hawthorn_Hedge", "Birch_Young", "Beech_Dry", "Ash_Dead", "Hawthorn_Dead" };
        static readonly float[] Radii = { .46f, .34f, .46f, .2f, .14f, .22f, .34f, .2f };
        static readonly float[] Heights = { 3.7f, 4.4f, 3.7f, 1.65f, 2.8f, 2.2f, 4.4f, 1.65f };
        static bool queued;

        static BritishTreesSetup() { QueueSetup(); }

        internal static void QueueSetup()
        {
            if (queued) return;
            queued = true;
            EditorApplication.delayCall += () =>
            {
                queued = false;
                if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                {
                    QueueSetup();
                    return;
                }
                if (!EditorApplication.isPlayingOrWillChangePlaymode) CreateMissingAssets();
            };
        }

        [MenuItem("Tools/Art/British Trees/Create Missing Prefabs")]
        public static void CreateMissingAssets()
        {
            const string root = BritishTreesImporter.Root;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(BritishTreesImporter.TexturePath);
            if (texture == null) return;
            var material = AssetDatabase.LoadAssetAtPath<Material>(BritishTreesImporter.MaterialPath);
            if (material == null)
            {
                var shader = Shader.Find("HDRP/Lit");
                if (shader == null) throw new InvalidOperationException("British Trees requires HDRP/Lit.");
                material = new Material(shader) { name = "BritishTrees_HDRP", enableInstancing = true };
                material.SetTexture("_BaseColorMap", texture);
                material.SetColor("_BaseColor", Color.white);
                material.SetFloat("_SurfaceType", 0);
                material.SetFloat("_AlphaCutoffEnable", 1);
                material.SetFloat("_AlphaCutoff", .5f);
                material.SetFloat("_AlphaCutoffShadow", .5f);
                material.SetFloat("_DoubleSidedEnable", 1);
                material.SetFloat("_DoubleSidedNormalMode", 0);
                material.SetFloat("_Smoothness", 0);
                material.SetFloat("_Metallic", 0);
                material.SetFloat("_SupportDecals", 0);
                material.SetFloat("_ReceivesSSR", 0);
                HDShaderUtils.ResetMaterialKeywords(material);
                Directory.CreateDirectory(root + "/Materials");
                AssetDatabase.CreateAsset(material, BritishTreesImporter.MaterialPath);
            }
            Directory.CreateDirectory(root + "/Prefabs");
            for (int i = 0; i < Names.Length; i++)
            {
                string modelPath = root + "/FBX/" + Names[i] + ".fbx";
                string prefabPath = root + "/Prefabs/" + Names[i] + ".prefab";
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                if (model == null) continue;
                // Keep direct FBX placement on the same shared HDRP material too.
                var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
                var identifier = new AssetImporter.SourceAssetIdentifier(typeof(Material), "BritishTrees_HDRP");
                if (!importer.GetExternalObjectMap().TryGetValue(identifier, out var mapped) || mapped != material)
                {
                    importer.AddRemap(identifier, material);
                    importer.SaveAndReimport();
                    model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                }
                // Never overwrite a designer's edited prefab on a domain reload.
                if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null) continue;
                var instance = UnityEngine.Object.Instantiate(model);
                try
                {
                    instance.name = Names[i];
                    instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    instance.transform.localScale = Vector3.one;
                    BritishTreesImporter.ConfigureLODs(instance);
                    foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        renderer.sharedMaterial = material;
                        renderer.shadowCastingMode = ShadowCastingMode.On;
                        renderer.receiveShadows = true;
                        renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
                        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
                    }
                    var collider = instance.AddComponent<CapsuleCollider>();
                    collider.direction = 1;
                    collider.radius = Radii[i];
                    collider.height = Heights[i];
                    collider.center = Vector3.up * Heights[i] * .5f;
                    PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                }
                finally { UnityEngine.Object.DestroyImmediate(instance); }
            }
            AssetDatabase.SaveAssets();
        }

        // Also usable with Unity -batchmode -executeMethod Race.Art.BritishTrees.BritishTreesSetup.ValidatePack.
        [MenuItem("Tools/Art/British Trees/Validate Pack")]
        public static void ValidatePack()
        {
            CreateMissingAssets();
            var report = new System.Text.StringBuilder();
            foreach (string name in Names)
            {
                string path = BritishTreesImporter.Root + "/Prefabs/" + name + ".prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) throw new InvalidOperationException("Missing prefab: " + path);
                if (prefab.transform.localScale != Vector3.one || prefab.transform.localRotation != Quaternion.identity)
                    throw new InvalidOperationException(name + ": root transform must be identity.");
                var lods = prefab.GetComponent<LODGroup>().GetLODs();
                if (lods.Length != 3) throw new InvalidOperationException(name + ": expected three LODs.");
                long lastCount = long.MaxValue;
                for (int i = 0; i < 3; i++)
                {
                    if (lods[i].renderers.Length != 1) throw new InvalidOperationException(name + ": expected one renderer per LOD.");
                    var renderer = lods[i].renderers[0];
                    var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    long triangles = (long)mesh.GetIndexCount(0) / 3;
                    if (mesh.subMeshCount != 1 || triangles >= lastCount)
                        throw new InvalidOperationException(name + ": unexpected submeshes or LOD triangle counts.");
                    lastCount = triangles;
                    if (renderer.sharedMaterial == null || renderer.sharedMaterial.shader.name != "HDRP/Lit")
                        throw new InvalidOperationException(name + ": missing HDRP material.");
                    if (i == 0 && (renderer.bounds.size.y < 3 || renderer.bounds.size.y > 20))
                        throw new InvalidOperationException(name + ": unexpected height or export orientation.");
                    report.AppendLine(name + " LOD" + i + ": " + triangles + " triangles, bounds " + renderer.bounds.size);
                }
            }
            Debug.Log("British Trees validation passed.\n" + report);
            File.WriteAllText(BritishTreesImporter.Root + "/Source~/UnityValidation.txt", "Unity " + Application.unityVersion + "\n" + report);
        }
    }

    public sealed class BritishTreesImportCompletion : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Any(p => p.StartsWith(BritishTreesImporter.Root + "/FBX/", StringComparison.Ordinal) || p == BritishTreesImporter.TexturePath))
                BritishTreesSetup.QueueSetup();
        }
    }
}
