using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEngine;
namespace Race.Art.OldFieldTractor
{
    public sealed class OldFieldTractorImporter : AssetPostprocessor
    {
        internal const string Root = "Assets/Visuals/Models/Environment/OldFieldTractor";
        internal const string Mat = Root + "/Materials/Tractor_Atlas.mat";
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root + "/Textures/", StringComparison.Ordinal)) return;
            var t=(TextureImporter)assetImporter;
            t.sRGBTexture=true; t.alphaSource=TextureImporterAlphaSource.None;
            t.filterMode=FilterMode.Point; t.wrapMode=TextureWrapMode.Clamp;
            t.maxTextureSize=32; t.npotScale=TextureImporterNPOTScale.None;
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
            if(mat!=null)m.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),"Tractor_Atlas"),mat);
        }
        static void OnPostprocessAllAssets(string[] imported,string[] deleted,string[] moved,string[] movedFrom)
        {
            if(imported.Any(p=>p.StartsWith(Root+"/FBX/",StringComparison.Ordinal)||p.StartsWith(Root+"/Textures/",StringComparison.Ordinal))) OldFieldTractorSetup.Queue();
        }
    }
    [Serializable] public sealed class TractorEntry { public string name; public int triangles; public float[] dimensions_blender_xyz; }
    [InitializeOnLoad]
    public static class OldFieldTractorSetup
    {
        const string Root=OldFieldTractorImporter.Root;
        const string Model=Root+"/FBX/Tractor_Old_Field.fbx";
        const string Prefab=Root+"/Prefabs/Tractor_Old_Field.prefab";
        static bool queued;
        static OldFieldTractorSetup(){Queue();}
        internal static void Queue()
        {
            if(queued)return;queued=true;
            EditorApplication.delayCall+=()=>{queued=false;if(EditorApplication.isCompiling||EditorApplication.isUpdating){Queue();return;}if(!EditorApplication.isPlayingOrWillChangePlaymode)CreateMissingAssets();};
        }
        [MenuItem("Tools/Art/Old Field Tractor/Create Missing Prefab")]
        public static void CreateMissingAssets()
        {
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Textures/Tractor_Atlas.png");
            if(model==null||tex==null)return;
            Directory.CreateDirectory(Root+"/Materials");Directory.CreateDirectory(Root+"/Prefabs");
            var mat=AssetDatabase.LoadAssetAtPath<Material>(OldFieldTractorImporter.Mat);
            if(mat==null)
            {
                var shader=Shader.Find("HDRP/Lit");if(shader==null)throw new InvalidOperationException("Tractor requires HDRP/Lit");
                mat=new Material(shader){name="Tractor_Atlas",enableInstancing=true};
                mat.SetTexture("_BaseColorMap",tex);mat.SetColor("_BaseColor",Color.white);
                mat.SetFloat("_SurfaceType",0);mat.SetFloat("_Metallic",0);mat.SetFloat("_Smoothness",0);mat.SetFloat("_ReceivesSSR",0);
                HDShaderUtils.ResetMaterialKeywords(mat);AssetDatabase.CreateAsset(mat,OldFieldTractorImporter.Mat);
            }
            var importer=(ModelImporter)AssetImporter.GetAtPath(Model);
            var id=new AssetImporter.SourceAssetIdentifier(typeof(Material),"Tractor_Atlas");
            if(!importer.GetExternalObjectMap().TryGetValue(id,out var mapped)||mapped!=mat)
            {importer.AddRemap(id,mat);importer.SaveAndReimport();model=AssetDatabase.LoadAssetAtPath<GameObject>(Model);}
            if(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab)==null)
            {
                var o=UnityEngine.Object.Instantiate(model);
                try
                {
                    o.name="Tractor_Old_Field";o.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);o.transform.localScale=Vector3.one;
                    foreach(var renderer in o.GetComponentsInChildren<MeshRenderer>())renderer.sharedMaterial=mat;
                    // Cheap coarse collision for a background prop, no driving simulation.
                    var c=o.AddComponent<BoxCollider>();c.center=new Vector3(0,.85f,-.05f);c.size=new Vector3(2.27f,1.7f,3.38f);
                    PrefabUtility.SaveAsPrefabAsset(o,Prefab);
                }
                finally{UnityEngine.Object.DestroyImmediate(o);}
            }
            AssetDatabase.SaveAssets();
        }
        [MenuItem("Tools/Art/Old Field Tractor/Validate Pack")]
        public static void ValidatePack()
        {
            CreateMissingAssets();
            var e=JsonUtility.FromJson<TractorEntry>(File.ReadAllText(Root+"/TractorCatalogue.json"));
            var p=AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);if(p==null)throw new Exception("Missing tractor prefab");
            var mf=p.GetComponentsInChildren<MeshFilter>().Single();var mesh=mf.sharedMesh;var r=mf.GetComponent<MeshRenderer>();
            if(mesh.subMeshCount!=1||mesh.GetIndexCount(0)/3!=e.triangles)throw new Exception("Tractor triangle/submesh mismatch");
            var expected=new Vector3(e.dimensions_blender_xyz[0],e.dimensions_blender_xyz[2],e.dimensions_blender_xyz[1]);
            if((r.bounds.size-expected).magnitude>.003f||Mathf.Abs(r.bounds.min.y)>.001f)throw new Exception("Tractor bounds/pivot mismatch: "+r.bounds);
            if(p.transform.localScale!=Vector3.one||p.transform.localPosition!=Vector3.zero||p.transform.localRotation!=Quaternion.identity)throw new Exception("Invalid root transform");
            var mat=r.sharedMaterial;var tex=mat.GetTexture("_BaseColorMap");
            if(mat.shader.name!="HDRP/Lit"||tex.width!=32||tex.height!=32||tex.filterMode!=FilterMode.Point||mat.GetFloat("_Smoothness")!=0)throw new Exception("Tractor material mismatch");
            if(p.GetComponent<BoxCollider>()==null||p.GetComponent<Rigidbody>()!=null)throw new Exception("Tractor collision mismatch");
            string report="Unity "+Application.unityVersion+"; "+e.triangles+" triangles; bounds "+r.bounds.size+"; one renderer/material; ground pivot; HDRP texture and collider valid.";
            File.WriteAllText(Root+"/Source~/UnityValidation.txt",report+"\n");Debug.Log("OLD_TRACTOR_VALIDATION_PASSED: "+report);
        }
    }
}
