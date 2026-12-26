using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEngine;
namespace Race.Art.OldBrickBridgeSupports
{
    public sealed class OldBrickBridgeSupportsImporter : AssetPostprocessor
    {
        internal const string Root = "Assets/Visuals/Models/Environment/OldBrickBridgeSupports";
        internal const string Mat = Root + "/Materials/OldBrick.mat";
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root + "/Textures/", StringComparison.Ordinal)) return;
            var t=(TextureImporter)assetImporter;
            t.sRGBTexture=true; t.alphaSource=TextureImporterAlphaSource.None;
            t.filterMode=FilterMode.Point; t.wrapMode=TextureWrapMode.Clamp;
            t.maxTextureSize=64; t.npotScale=TextureImporterNPOTScale.None;
            t.textureCompression=TextureImporterCompression.Uncompressed;
            t.mipmapEnabled=false; t.anisoLevel=0;
        }
        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root + "/FBX/", StringComparison.Ordinal)) return;
            var m=(ModelImporter)assetImporter;
            m.globalScale=1; m.useFileScale=true; m.bakeAxisConversion=true;
            m.importAnimation=false; m.animationType=ModelImporterAnimationType.None;
            m.importCameras=false; m.importLights=false; m.importBlendShapes=false;
            m.importNormals=ModelImporterNormals.Import; m.importTangents=ModelImporterTangents.None;
            m.meshCompression=ModelImporterMeshCompression.Off; m.isReadable=false;
            m.addCollider=false; m.generateSecondaryUV=false;
            m.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Mat);
            if(mat!=null)m.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),"OldBrick"),mat);
        }
        static void OnPostprocessAllAssets(string[] imported,string[] deleted,string[] moved,string[] movedFrom)
        {
            if(imported.Any(p=>p.StartsWith(Root+"/FBX/",StringComparison.Ordinal)||p.StartsWith(Root+"/Textures/",StringComparison.Ordinal))) OldBrickBridgeSupportsSetup.Queue();
        }
    }
    [Serializable] public sealed class SupportEntry { public string name; public int triangles; public float[] dimensions_blender_xyz, collider_size; }
    [Serializable] public sealed class SupportCatalogue { public SupportEntry[] items; }
    [InitializeOnLoad]
    public static class OldBrickBridgeSupportsSetup
    {
        const string Root=OldBrickBridgeSupportsImporter.Root;
        static SupportEntry[] Entries => JsonUtility.FromJson<SupportCatalogue>(File.ReadAllText(Root+"/SupportCatalogue.json")).items;
        static bool queued;
        static OldBrickBridgeSupportsSetup(){Queue();}
        internal static void Queue()
        {
            if(queued)return;queued=true;
            EditorApplication.delayCall+=()=>{queued=false;if(EditorApplication.isCompiling||EditorApplication.isUpdating){Queue();return;}if(!EditorApplication.isPlayingOrWillChangePlaymode)CreateMissingAssets();};
        }
        [MenuItem("Tools/Art/Old Brick Bridge Supports/Create Missing Prefab")]
        public static void CreateMissingAssets()
        {
            if(!File.Exists(Root+"/SupportCatalogue.json"))return;
            foreach(var e in Entries)
            {
            string Model=Root+"/FBX/"+e.name+".fbx";
            string Prefab=Root+"/Prefabs/"+e.name+".prefab";
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Textures/OldBrick.png");
            if(model==null||tex==null)continue;
            Directory.CreateDirectory(Root+"/Materials");Directory.CreateDirectory(Root+"/Prefabs");
            var mat=AssetDatabase.LoadAssetAtPath<Material>(OldBrickBridgeSupportsImporter.Mat);
            if(mat==null)
            {
                var shader=Shader.Find("HDRP/Lit");if(shader==null)throw new InvalidOperationException("Support requires HDRP/Lit");
                mat=new Material(shader){name="OldBrick",enableInstancing=true};
                mat.SetTexture("_BaseColorMap",tex);mat.SetColor("_BaseColor",Color.white);
                mat.SetFloat("_SurfaceType",0);mat.SetFloat("_Metallic",0);mat.SetFloat("_Smoothness",0);mat.SetFloat("_ReceivesSSR",0);
                HDShaderUtils.ResetMaterialKeywords(mat);AssetDatabase.CreateAsset(mat,OldBrickBridgeSupportsImporter.Mat);
            }
            var importer=(ModelImporter)AssetImporter.GetAtPath(Model);
            var id=new AssetImporter.SourceAssetIdentifier(typeof(Material),"OldBrick");
            if(!importer.GetExternalObjectMap().TryGetValue(id,out var mapped)||mapped!=mat)
            {importer.AddRemap(id,mat);importer.SaveAndReimport();model=AssetDatabase.LoadAssetAtPath<GameObject>(Model);}
            if(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab)==null)
            {
                var o=UnityEngine.Object.Instantiate(model);
                try
                {
                    o.name=e.name;o.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);o.transform.localScale=Vector3.one;
                    foreach(var renderer in o.GetComponentsInChildren<MeshRenderer>())renderer.sharedMaterial=mat;
                    // Simple solid core collision; chipped trim remains visual.
                    var c=o.AddComponent<BoxCollider>();c.center=new Vector3(0,e.collider_size[1]/2,0);c.size=new Vector3(e.collider_size[0],e.collider_size[1],e.collider_size[2]);
                    PrefabUtility.SaveAsPrefabAsset(o,Prefab);
                }
                finally{UnityEngine.Object.DestroyImmediate(o);}
            }
            }
            AssetDatabase.SaveAssets();
        }
        [MenuItem("Tools/Art/Old Brick Bridge Supports/Validate Pack")]
        public static void ValidatePack()
        {
            CreateMissingAssets();
            var report=new System.Text.StringBuilder("Unity "+Application.unityVersion+"\n");
            foreach(var e in Entries)
            {
            string Prefab=Root+"/Prefabs/"+e.name+".prefab";
            var p=AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);if(p==null)throw new Exception("Missing support prefab");
            var mf=p.GetComponentsInChildren<MeshFilter>().Single();var mesh=mf.sharedMesh;var r=mf.GetComponent<MeshRenderer>();
            if(mesh.subMeshCount!=1||mesh.GetIndexCount(0)/3!=e.triangles)throw new Exception("Support triangle/submesh mismatch");
            var expected=new Vector3(e.dimensions_blender_xyz[0],e.dimensions_blender_xyz[2],e.dimensions_blender_xyz[1]);
            if((r.bounds.size-expected).magnitude>.003f||Mathf.Abs(r.bounds.min.y)>.001f)throw new Exception("Support bounds/pivot mismatch: "+r.bounds);
            if(p.transform.localScale!=Vector3.one||p.transform.localPosition!=Vector3.zero||p.transform.localRotation!=Quaternion.identity)throw new Exception("Invalid root transform");
            var mat=r.sharedMaterial;var tex=mat.GetTexture("_BaseColorMap");
            if(mat.shader.name!="HDRP/Lit"||tex.width!=64||tex.height!=64||tex.filterMode!=FilterMode.Point||mat.GetFloat("_Smoothness")!=0)throw new Exception("Support material mismatch");
            if(p.GetComponent<BoxCollider>()==null||p.GetComponent<Rigidbody>()!=null)throw new Exception("Support collision mismatch");
            report.AppendLine(e.name+": "+e.triangles+" triangles; bounds "+r.bounds.size+"; one renderer/material; ground pivot; HDRP texture and collider valid.");
            }
            File.WriteAllText(Root+"/Source~/UnityValidation.txt",report+"\n");Debug.Log("BRIDGE_SUPPORT_VALIDATION_PASSED: "+report);
        }
    }
}
