using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEngine;

namespace Race.Art.OldTimberBarn
{
    [Serializable] public sealed class BarnEntry
    {
        public string name, texture;
        public int triangles, texture_size, collision_triangles;
        public float[] dimensions_blender_xyz;
    }
    [Serializable] public sealed class BarnCatalogue { public BarnEntry[] items; }

    public sealed class OldTimberBarnImporter : AssetPostprocessor
    {
        internal const string Root = "Assets/Visuals/Models/Environment/OldTimberBarn";
        internal static BarnEntry[] Entries => JsonUtility.FromJson<BarnCatalogue>(File.ReadAllText(Root + "/BarnCatalogue.json")).items;
        internal static string MaterialPath(string name) => Root + "/Materials/" + name + ".mat";
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root + "/Textures/", StringComparison.Ordinal)) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default; t.sRGBTexture = true;
            t.alphaSource = TextureImporterAlphaSource.None;
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            t.maxTextureSize = 64; t.npotScale = TextureImporterNPOTScale.None;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            // Keep the 32px wood/roof tiles crisp and avoid cross-tile bleed.
            t.mipmapEnabled = false; t.anisoLevel = 0; t.isReadable = false;
        }
        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root + "/FBX/", StringComparison.Ordinal) && !assetPath.StartsWith(Root + "/Collision/", StringComparison.Ordinal)) return;
            var m = (ModelImporter)assetImporter;
            m.globalScale = 1; m.useFileScale = true; m.bakeAxisConversion = true;
            m.importAnimation = false; m.animationType = ModelImporterAnimationType.None;
            m.importCameras = false; m.importLights = false; m.importBlendShapes = false;
            m.importNormals = ModelImporterNormals.Import; m.importTangents = ModelImporterTangents.None;
            m.meshCompression = ModelImporterMeshCompression.Off;
            m.isReadable = true; // Retain access for validation and collision cooking.
            m.addCollider = false; m.generateSecondaryUV = false;
            m.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            if (!File.Exists(Root + "/BarnCatalogue.json")) return;
            var e = Entries.FirstOrDefault(x => x.name == Path.GetFileNameWithoutExtension(assetPath));
            if (e == null) return;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(e.texture));
            if (mat != null) m.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), e.texture), mat);
        }
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Any(p => p.StartsWith(Root + "/FBX/", StringComparison.Ordinal) || p.StartsWith(Root + "/Textures/", StringComparison.Ordinal) || p.StartsWith(Root + "/Collision/", StringComparison.Ordinal))) OldTimberBarnSetup.Queue();
        }
    }
    [InitializeOnLoad]
    public static class OldTimberBarnSetup
    {
        static bool queued;
        static OldTimberBarnSetup() { Queue(); }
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
        [MenuItem("Tools/Art/Old Timber Barn/Create Missing Prefabs")]
        public static void CreateMissingAssets()
        {
            const string root = OldTimberBarnImporter.Root;
            if (!File.Exists(root + "/BarnCatalogue.json")) return;
            Directory.CreateDirectory(root + "/Materials"); Directory.CreateDirectory(root + "/Prefabs");
            foreach (var e in OldTimberBarnImporter.Entries)
            {
                string modelPath = root + "/FBX/" + e.name + ".fbx";
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(root + "/Textures/" + e.texture + ".png");
                if (model == null || texture == null) continue;
                var mat = AssetDatabase.LoadAssetAtPath<Material>(OldTimberBarnImporter.MaterialPath(e.texture));
                if (mat == null)
                {
                    var shader = Shader.Find("HDRP/Lit");
                    if (shader == null) throw new InvalidOperationException("Old timber barn require HDRP/Lit.");
                    mat = new Material(shader) { name = e.texture, enableInstancing = true };
                    mat.SetTexture("_BaseColorMap", texture); mat.SetColor("_BaseColor", Color.white);
                    mat.SetFloat("_SurfaceType", 0); mat.SetFloat("_AlphaCutoffEnable", 0);
                    mat.SetFloat("_DoubleSidedEnable", 0); mat.SetFloat("_Metallic", 0); mat.SetFloat("_Smoothness", 0);
                    mat.SetFloat("_ReceivesSSR", 0); HDShaderUtils.ResetMaterialKeywords(mat);
                    AssetDatabase.CreateAsset(mat, OldTimberBarnImporter.MaterialPath(e.texture));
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
                    var collisionModel = AssetDatabase.LoadAssetAtPath<GameObject>(root + "/Collision/OldTimberBarn_Collider.fbx");
                    if (collisionModel == null) throw new InvalidOperationException("Missing barn collision hull.");
                    var hull = collisionModel.GetComponentInChildren<MeshFilter>().sharedMesh;
                    var collider = instance.AddComponent<MeshCollider>(); collider.sharedMesh = hull; collider.convex = true;
                    PrefabUtility.SaveAsPrefabAsset(instance, path);
                }
                finally { UnityEngine.Object.DestroyImmediate(instance); }
            }
            AssetDatabase.SaveAssets();
        }
        [MenuItem("Tools/Art/Old Timber Barn/Validate Pack")]
        public static void ValidatePack()
        {
            CreateMissingAssets();
            var report = new System.Text.StringBuilder("Unity " + Application.unityVersion + "\n");
            foreach (var e in OldTimberBarnImporter.Entries)
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>(OldTimberBarnImporter.Root + "/Prefabs/" + e.name + ".prefab");
                if (p == null || p.transform.localPosition != Vector3.zero || p.transform.localScale != Vector3.one || p.transform.localRotation != Quaternion.identity) throw new InvalidOperationException("Invalid prefab: " + e.name);
                var mf = p.GetComponentsInChildren<MeshFilter>(true).Single(); var renderer = mf.GetComponent<MeshRenderer>(); var mesh = mf.sharedMesh;
                if (!mesh.isReadable || mesh.subMeshCount != 1 || mesh.GetIndexCount(0)/3 != e.triangles) throw new InvalidOperationException("Mesh mismatch: " + e.name);
                var expected = new Vector3(e.dimensions_blender_xyz[0],e.dimensions_blender_xyz[2],e.dimensions_blender_xyz[1]);
                if (Mathf.Abs(renderer.bounds.min.y)>.001f || (renderer.bounds.size-expected).magnitude>.003f) throw new InvalidOperationException("Bounds mismatch: "+e.name);
                var mat = renderer.sharedMaterial; var tex = mat != null ? mat.GetTexture("_BaseColorMap") : null;
                if (mat == null || mat.shader.name != "HDRP/Lit" || tex == null || tex.width != 64 || tex.height != 64 || tex.filterMode != FilterMode.Point || mat.GetFloat("_SurfaceType") != 0) throw new InvalidOperationException("Material mismatch: "+e.name);
                var collider = p.GetComponent<MeshCollider>();
                if (collider == null || !collider.convex || collider.sharedMesh == null || collider.sharedMesh.GetIndexCount(0)/3 != e.collision_triangles) throw new InvalidOperationException("Collider mismatch: "+e.name);
                var b=collider.sharedMesh.bounds;
                if ((b.size-new Vector3(3.2f,3.03f,4.2f)).magnitude>.003f || Mathf.Abs(b.min.y)>.001f) throw new InvalidOperationException("Collider bounds mismatch");
                // Door/latch surfaces must face the +Z approach side after FBX conversion.
                var v=mesh.vertices;var n=mesh.normals;
                if (!Enumerable.Range(0,v.Length).Any(i=>mf.transform.TransformPoint(v[i]).z>2.25f && mf.transform.TransformDirection(n[i]).z>.9f)) throw new InvalidOperationException("Door front direction mismatch");
                report.AppendLine(e.name+": "+e.triangles+" render triangles, "+e.collision_triangles+" hull triangles; bounds "+renderer.bounds.size+"; ground pivot; +Z door front; HDRP material and convex collider valid.");
            }
            File.WriteAllText(OldTimberBarnImporter.Root+"/Source~/UnityValidation.txt",report.ToString());
            Debug.Log("OLD_TIMBER_BARN_VALIDATION_PASSED\n"+report);
        }
    }
}
