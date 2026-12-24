using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEngine;

namespace Race.Art.BritishRoadSigns
{
    [Serializable] public sealed class SignEntry
    {
        public string name, texture;
        public int triangles, texture_size, face_tile;
        public string kind, direction_or_limit;
        public float[] dimensions_blender_xyz;
    }
    [Serializable] public sealed class SignCatalogue { public SignEntry[] items; }

    public sealed class BritishRoadSignsImporter : AssetPostprocessor
    {
        internal const string Root = "Assets/Visuals/Models/Environment/BritishRoadSigns";
        internal static SignEntry[] Entries => JsonUtility.FromJson<SignCatalogue>(File.ReadAllText(Root + "/SignCatalogue.json")).items;
        internal static string MaterialPath(string name) => Root + "/Materials/" + name + ".mat";
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root + "/Textures/", StringComparison.Ordinal)) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default; t.sRGBTexture = true;
            t.alphaSource = TextureImporterAlphaSource.None;
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            t.maxTextureSize = 256; t.npotScale = TextureImporterNPOTScale.None;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            // Preserve 64px face artwork and avoid atlas bleed into adjacent signs.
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
            m.isReadable = true; // Small meshes remain readable for validation and placement tools.
            m.addCollider = false; m.generateSecondaryUV = false;
            m.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            if (!File.Exists(Root + "/SignCatalogue.json")) return;
            var e = Entries.FirstOrDefault(x => x.name == Path.GetFileNameWithoutExtension(assetPath));
            if (e == null) return;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(e.texture));
            if (mat != null) m.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), e.texture), mat);
        }
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Any(p => p.StartsWith(Root + "/FBX/", StringComparison.Ordinal) || p.StartsWith(Root + "/Textures/", StringComparison.Ordinal))) BritishRoadSignsSetup.Queue();
        }
    }
    [InitializeOnLoad]
    public static class BritishRoadSignsSetup
    {
        static bool queued;
        static BritishRoadSignsSetup() { Queue(); }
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
        [MenuItem("Tools/Art/British Road Signs/Create Missing Prefabs")]
        public static void CreateMissingAssets()
        {
            const string root = BritishRoadSignsImporter.Root;
            if (!File.Exists(root + "/SignCatalogue.json")) return;
            Directory.CreateDirectory(root + "/Materials"); Directory.CreateDirectory(root + "/Prefabs");
            foreach (var e in BritishRoadSignsImporter.Entries)
            {
                string modelPath = root + "/FBX/" + e.name + ".fbx";
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(root + "/Textures/" + e.texture + ".png");
                if (model == null || texture == null) continue;
                var mat = AssetDatabase.LoadAssetAtPath<Material>(BritishRoadSignsImporter.MaterialPath(e.texture));
                if (mat == null)
                {
                    var shader = Shader.Find("HDRP/Lit");
                    if (shader == null) throw new InvalidOperationException("British road signs require HDRP/Lit.");
                    mat = new Material(shader) { name = e.texture, enableInstancing = true };
                    mat.SetTexture("_BaseColorMap", texture); mat.SetColor("_BaseColor", Color.white);
                    mat.SetFloat("_SurfaceType", 0); mat.SetFloat("_AlphaCutoffEnable", 0);
                    mat.SetFloat("_DoubleSidedEnable", 0); mat.SetFloat("_Metallic", 0); mat.SetFloat("_Smoothness", 0);
                    mat.SetFloat("_ReceivesSSR", 0); HDShaderUtils.ResetMaterialKeywords(mat);
                    AssetDatabase.CreateAsset(mat, BritishRoadSignsImporter.MaterialPath(e.texture));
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
                    var post = instance.AddComponent<CapsuleCollider>();
                    post.direction = 1; post.radius = .075f; post.height = 2.16f;
                    post.center = new Vector3(0, 1.08f, 0);
                    PrefabUtility.SaveAsPrefabAsset(instance, path);
                }
                finally { UnityEngine.Object.DestroyImmediate(instance); }
            }
            AssetDatabase.SaveAssets();
        }
        [MenuItem("Tools/Art/British Road Signs/Validate Pack")]
        public static void ValidatePack()
        {
            CreateMissingAssets();
            var report = new System.Text.StringBuilder("Unity " + Application.unityVersion + "\n");
            var entries = BritishRoadSignsImporter.Entries;
            if (entries.Length != 11) throw new InvalidOperationException("Expected 11 road signs.");
            foreach (var e in entries)
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>(BritishRoadSignsImporter.Root + "/Prefabs/" + e.name + ".prefab");
                if (p == null || p.transform.localPosition != Vector3.zero || p.transform.localScale != Vector3.one || p.transform.localRotation != Quaternion.identity) throw new InvalidOperationException("Invalid prefab: " + e.name);
                var mf = p.GetComponentsInChildren<MeshFilter>(true).Single(); var renderer = mf.GetComponent<MeshRenderer>(); var mesh = mf.sharedMesh;
                if (!mesh.isReadable || mesh.subMeshCount != 1 || mesh.GetIndexCount(0) / 3 != e.triangles) throw new InvalidOperationException("Mesh mismatch: " + e.name);
                var size = renderer.bounds.size;
                var expected = new Vector3(e.dimensions_blender_xyz[0],e.dimensions_blender_xyz[2],e.dimensions_blender_xyz[1]);
                if (Mathf.Abs(renderer.bounds.min.y) > .001f || (size-expected).magnitude > .003f) throw new InvalidOperationException("Bounds mismatch: " + e.name);
                var vertices = mesh.vertices; var normals = mesh.normals; var uvs = mesh.uv; var tris = mesh.triangles;
                var front = new System.Collections.Generic.HashSet<int>();
                for (int i=0;i<tris.Length;i+=3)
                {
                    var uv=(uvs[tris[i]]+uvs[tris[i+1]]+uvs[tris[i+2]])/3;
                    if (Mathf.FloorToInt(uv.x*4)==e.face_tile%4 && Mathf.FloorToInt((1-uv.y)*4)==e.face_tile/4)
                        for (int j=0;j<3;j++) front.Add(tris[i+j]);
                }
                if (front.Count<3) throw new InvalidOperationException("Missing face UVs: "+e.name);
                float meanU=front.Average(i=>uvs[i].x), meanV=front.Average(i=>uvs[i].y);
                float meanX=front.Average(i=>mf.transform.TransformPoint(vertices[i]).x), meanY=front.Average(i=>mf.transform.TransformPoint(vertices[i]).y);
                float horizontal=front.Sum(i=>(uvs[i].x-meanU)*(mf.transform.TransformPoint(vertices[i]).x-meanX));
                float vertical=front.Sum(i=>(uvs[i].y-meanV)*(mf.transform.TransformPoint(vertices[i]).y-meanY));
                float frontZ=front.Average(i=>mf.transform.TransformDirection(normals[i]).z);
                if (frontZ<.99f || horizontal>=0 || vertical<=0) throw new InvalidOperationException("Front orientation/UV mirror: "+e.name+" normalZ="+frontZ+" uvX="+horizontal+" uvY="+vertical);
                var mat = renderer.sharedMaterial; var tex = mat != null ? mat.GetTexture("_BaseColorMap") : null;
                if (mat == null || mat.shader.name != "HDRP/Lit" || tex == null || tex.width != 256 || tex.height != 256 || tex.filterMode != FilterMode.Point || mat.GetFloat("_SurfaceType") != 0 || mat.GetFloat("_AlphaCutoffEnable") != 0) throw new InvalidOperationException("Material mismatch: " + e.name);
                var post = p.GetComponent<CapsuleCollider>();
                if (post == null || post.direction != 1 || Mathf.Abs(post.height-2.16f)>.001f || Mathf.Abs(post.radius-.075f)>.001f || post.center != new Vector3(0,1.08f,0)) throw new InvalidOperationException("Collider mismatch: " + e.name);
                report.AppendLine(e.name + ": " + e.triangles + " triangles, " + size + "; +Z front; artwork upright and unmirrored; pole collider valid.");
            }
            File.WriteAllText(BritishRoadSignsImporter.Root + "/Source~/UnityValidation.txt", report.ToString());
            Debug.Log("BRITISH_ROAD_SIGNS_VALIDATION_PASSED\n" + report);
        }
    }
}
