using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;
using BlendMode = UnityEngine.Rendering.BlendMode;
using Object = UnityEngine.Object;

// Converts the project's URP materials, cameras, lights, terrain and volumes to HDRP.
// URP content is recognised by shader and type names, so run this before removing the URP package.
// Safe to run again: anything already converted is skipped.
public static class UrpToHdrpConverter
{
    // Light intensities are converted for this fixed camera exposure, which is written into HDRP's default volume.
    private const float ExposureEV100 = 14f;

    // HDRP pre-exposes by 1 / (1.2 * 2^EV100) and its Lambert diffuse divides by π where URP's doesn't, so this
    // scale gives lit surfaces about the same on-screen brightness they had in URP.
    private static readonly float UrpToPhysicalIntensity = Mathf.PI * 1.2f * Mathf.Pow(2f, ExposureEV100);

    // Renderer whose SSAO and full-screen features the main camera used.
    private const string UrpRendererPath = "Assets/Settings/PC_Renderer.asset";
    private const string UrpPackagePath = "Packages/com.unity.render-pipelines.universal/";
    private const string ParticleShaderName = "Particles/Unlit";
    private const string DefaultParticleMaterialPath = "Assets/Visuals/Materials/DefaultParticle.mat";

    [MenuItem("Tools/Rendering/Convert URP Content To HDRP")]
    private static void Run()
    {
        if (GraphicsSettings.currentRenderPipeline is not HDRenderPipelineAsset)
        {
            Debug.LogError("URP to HDRP: make HDRP the active render pipeline first.");
            return;
        }
        if (Shader.Find("Universal Render Pipeline/Lit") == null)
        {
            Debug.LogError("URP to HDRP: the URP package has to stay installed until the conversion has run.");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        var report = new List<string>();
        SceneSetup[] openScenes = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            ConvertProjectSettings(report);
            ConvertMaterials(report);
            ConvertDefaultVolumeProfile(report);
            ConvertPrefabs(report);
            ConvertScenes(report);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            if (openScenes.Length > 0)
                EditorSceneManager.RestoreSceneManagerSetup(openScenes);
        }

        Debug.Log("URP to HDRP conversion finished:\n- " + string.Join("\n- ", report));
    }

    // ---------------------------------------------------------------- Project settings

    private static void ConvertProjectSettings(List<string> report)
    {
        var hdrpAsset = (HDRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;

        // A quality level that still holds a URP asset switches the whole project back to URP when it's selected.
        var qualitySettings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
        SerializedProperty levels = qualitySettings.FindProperty("m_QualitySettings");
        for (int i = 0; i < levels.arraySize; i++)
        {
            SerializedProperty level = levels.GetArrayElementAtIndex(i);
            SerializedProperty pipeline = level.FindPropertyRelative("customRenderPipeline");
            if (pipeline.objectReferenceValue is HDRenderPipelineAsset)
                continue;

            pipeline.objectReferenceValue = hdrpAsset;
            report.Add($"Quality level '{level.FindPropertyRelative("name").stringValue}' now uses {hdrpAsset.name}.");
        }
        qualitySettings.ApplyModifiedPropertiesWithoutUndo();

        // The UI camera renders into a render texture over a transparent background; R11G11B10 would drop that alpha.
        var hdrpSettings = new SerializedObject(hdrpAsset);
        SerializedProperty colorBufferFormat = hdrpSettings.FindProperty("m_RenderPipelineSettings.colorBufferFormat");
        if (colorBufferFormat.intValue != (int)RenderPipelineSettings.ColorBufferFormat.R16G16B16A16)
        {
            colorBufferFormat.intValue = (int)RenderPipelineSettings.ColorBufferFormat.R16G16B16A16;
            hdrpSettings.ApplyModifiedPropertiesWithoutUndo();
            report.Add($"{hdrpAsset.name}: color buffer format set to R16G16B16A16 so camera render textures keep alpha.");
        }

        RegisterCustomPostProcess<Dithering>(report);

        Shader ditheringShader = Shader.Find(Dithering.ShaderName);
        if (ditheringShader == null)
            report.Add($"ERROR: '{Dithering.ShaderName}' didn't compile for HDRP, so it wasn't added to Always Included Shaders.");
        else if (AddAlwaysIncludedShader(ditheringShader))
            report.Add($"Added '{Dithering.ShaderName}' to Always Included Shaders (the Dithering post process loads it by name).");
    }

    private static void RegisterCustomPostProcess<T>(List<string> report) where T : CustomPostProcessVolumeComponent
    {
        RenderPipelineGlobalSettings globalSettings = GraphicsSettings.GetSettingsForRenderPipeline<HDRenderPipeline>();
        var serializedSettings = new SerializedObject(globalSettings);
        string typeName = typeof(T).AssemblyQualifiedName;

        SerializedProperty property = serializedSettings.GetIterator();
        while (property.Next(true))
        {
            if (property.name != "m_AfterPostProcessCustomPostProcesses" || !property.propertyPath.StartsWith("m_Settings"))
                continue;

            SerializedProperty types = property.FindPropertyRelative("m_CustomPostProcessTypesAsString");
            for (int i = 0; i < types.arraySize; i++)
            {
                if (types.GetArrayElementAtIndex(i).stringValue == typeName)
                    return;
            }

            types.InsertArrayElementAtIndex(types.arraySize);
            types.GetArrayElementAtIndex(types.arraySize - 1).stringValue = typeName;
            serializedSettings.ApplyModifiedPropertiesWithoutUndo();
            report.Add($"Registered {typeof(T).Name} as an After Post Process custom post process.");
            return;
        }

        report.Add($"ERROR: couldn't find HDRP's custom post process order list; add {typeof(T).Name} by hand in Project Settings > Graphics > HDRP.");
    }

    private static bool AddAlwaysIncludedShader(Shader shader)
    {
        var graphicsSettings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
        SerializedProperty shaders = graphicsSettings.FindProperty("m_AlwaysIncludedShaders");
        for (int i = 0; i < shaders.arraySize; i++)
        {
            if (shaders.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                return false;
        }

        shaders.InsertArrayElementAtIndex(shaders.arraySize);
        shaders.GetArrayElementAtIndex(shaders.arraySize - 1).objectReferenceValue = shader;
        graphicsSettings.ApplyModifiedPropertiesWithoutUndo();
        return true;
    }

    // ---------------------------------------------------------------- Materials

    private static void ConvertMaterials(List<string> report)
    {
        Shader hdrpLit = Shader.Find("HDRP/Lit");
        Shader particleShader = Shader.Find(ParticleShaderName);

        foreach (string path in FindAssetPaths("t:Material").Where(p => p.EndsWith(".mat")))
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            string shaderName = material.shader.name;

            switch (shaderName)
            {
                case "Universal Render Pipeline/Lit":
                    ConvertLit(material, hdrpLit, report);
                    break;
                case "Universal Render Pipeline/Particles/Unlit":
                    ConvertParticles(material, particleShader);
                    break;
                default:
                    // Shader Graph materials keep their shader; HDRP just needs its keywords and render states set.
                    if (AssetDatabase.GetAssetPath(material.shader).EndsWith(".shadergraph") && HDMaterial.ValidateMaterial(material))
                    {
                        EditorUtility.SetDirty(material);
                        report.Add($"{path}: reset for the HDRP target of {shaderName}.");
                    }
                    else if (shaderName.StartsWith("Universal Render Pipeline/"))
                    {
                        report.Add($"WARNING {path}: no conversion rule for '{shaderName}'.");
                    }
                    continue;
            }

            EditorUtility.SetDirty(material);
            report.Add($"{path}: {shaderName} -> {material.shader.name}.");
        }
    }

    private static void ConvertLit(Material material, Shader hdrpLit, List<string> report)
    {
        string path = AssetDatabase.GetAssetPath(material);

        Texture baseMap = material.GetTexture("_BaseMap");
        Vector2 tiling = material.GetTextureScale("_BaseMap");
        Vector2 offset = material.GetTextureOffset("_BaseMap");
        Color baseColor = material.GetColor("_BaseColor");
        Texture normalMap = material.GetTexture("_BumpMap");
        float normalScale = material.GetFloat("_BumpScale");
        float metallic = material.GetFloat("_Metallic");
        float smoothness = material.GetFloat("_Smoothness");
        bool emissive = material.IsKeywordEnabled("_EMISSION");
        Texture emissionMap = material.GetTexture("_EmissionMap");
        Color emissionColor = material.GetColor("_EmissionColor");
        bool transparent = material.GetFloat("_Surface") == 1f;
        int urpBlend = (int)material.GetFloat("_Blend");
        bool alphaClip = material.GetFloat("_AlphaClip") == 1f;
        float cutoff = material.GetFloat("_Cutoff");
        var cull = (CullMode)material.GetFloat("_Cull");

        if (material.GetTexture("_MetallicGlossMap") != null || material.GetTexture("_OcclusionMap") != null)
            report.Add($"WARNING {path}: metallic/occlusion maps have to be packed into an HDRP mask map by hand.");
        if (material.GetFloat("_WorkflowMode") == 0f)
            report.Add($"WARNING {path}: specular workflow converted as metallic.");
        if (cull == CullMode.Front)
            report.Add($"WARNING {path}: front-face culling has no HDRP/Lit equivalent; back faces are culled instead.");
        if (transparent && urpBlend == 3)
            report.Add($"WARNING {path}: multiply blending has no HDRP/Lit equivalent; using alpha blending.");

        material.shader = hdrpLit;
        material.shaderKeywords = Array.Empty<string>();
        material.renderQueue = -1;

        material.SetTexture("_BaseColorMap", baseMap);
        material.SetTextureScale("_BaseColorMap", tiling);
        material.SetTextureOffset("_BaseColorMap", offset);
        material.SetColor("_BaseColor", baseColor);
        material.SetTexture("_NormalMap", normalMap);
        material.SetFloat("_NormalScale", normalScale);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);

        if (emissive)
        {
            material.SetTexture("_EmissiveColorMap", emissionMap);
            HDMaterial.SetEmissiveColor(material, emissionColor);
            // URP emission ignores exposure; a weight of 0 keeps HDRP from scaling it by the camera exposure.
            material.SetFloat("_EmissiveExposureWeight", 0f);
        }

        HDMaterial.SetSurfaceType(material, transparent);
        // HDRP blend mode values: Alpha = 0, Additive = 1, Premultiply = 4.
        material.SetFloat("_BlendMode", urpBlend switch { 1 => 4f, 2 => 1f, _ => 0f });
        HDMaterial.SetAlphaClipping(material, alphaClip);
        HDMaterial.SetAlphaCutoff(material, cutoff);
        material.SetFloat("_DoubleSidedEnable", cull == CullMode.Off ? 1f : 0f);

        HDMaterial.ValidateMaterial(material);
    }

    private static void ConvertParticles(Material material, Shader particleShader)
    {
        Texture baseMap = material.GetTexture("_BaseMap");
        Vector2 tiling = material.GetTextureScale("_BaseMap");
        Vector2 offset = material.GetTextureOffset("_BaseMap");
        Color baseColor = material.GetColor("_BaseColor");
        bool transparent = material.GetFloat("_Surface") == 1f;
        int urpBlend = (int)material.GetFloat("_Blend");
        float cull = material.GetFloat("_Cull");

        material.shader = particleShader;
        material.shaderKeywords = Array.Empty<string>();
        material.renderQueue = -1;

        material.SetTexture("_BaseMap", baseMap);
        material.SetTextureScale("_BaseMap", tiling);
        material.SetTextureOffset("_BaseMap", offset);
        material.SetColor("_BaseColor", baseColor);
        material.SetFloat("_Cull", cull);

        // URP particle blend values: Alpha = 0, Premultiply = 1, Additive = 2, Multiply = 3.
        (BlendMode source, BlendMode destination) = !transparent
            ? (BlendMode.One, BlendMode.Zero)
            : urpBlend switch
            {
                1 => (BlendMode.One, BlendMode.OneMinusSrcAlpha),
                2 => (BlendMode.SrcAlpha, BlendMode.One),
                3 => (BlendMode.DstColor, BlendMode.Zero),
                _ => (BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha),
            };
        material.SetFloat("_SrcBlend", (float)source);
        material.SetFloat("_DstBlend", (float)destination);
        material.SetFloat("_ZWrite", transparent ? 0f : 1f);
    }

    private static Material GetDefaultParticleMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(DefaultParticleMaterialPath);
        if (material != null)
            return material;

        material = new Material(Shader.Find(ParticleShaderName));
        AssetDatabase.CreateAsset(material, DefaultParticleMaterialPath);
        return material;
    }

    // ---------------------------------------------------------------- Volumes

    private static void ConvertDefaultVolumeProfile(List<string> report)
    {
        VolumeProfile profile = GraphicsSettings.GetRenderPipelineSettings<HDRPDefaultVolumeProfileSettings>().volumeProfile;

        Exposure exposure = GetOrAdd<Exposure>(profile);
        if (exposure.mode.value == ExposureMode.Fixed && exposure.fixedExposure.value == ExposureEV100)
            return;

        exposure.mode.Override(ExposureMode.Fixed);
        exposure.fixedExposure.Override(ExposureEV100);

        // The HDRI sky this profile ships with is far too dim next to a daylight-strength sun.
        VisualEnvironment environment = GetOrAdd<VisualEnvironment>(profile);
        environment.skyType.Override((int)SkyType.PhysicallyBased);
        environment.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
        GetOrAdd<PhysicallyBasedSky>(profile);

        EditorUtility.SetDirty(profile);
        report.Add($"{AssetDatabase.GetAssetPath(profile)}: fixed exposure EV {ExposureEV100} and a physically based sky.");
    }

    private static void ConvertVolumeProfile(VolumeProfile profile, List<string> report)
    {
        string path = AssetDatabase.GetAssetPath(profile);
        List<VolumeComponent> urpOverrides = profile.components
            .Where(c => c != null && c.GetType().Namespace == "UnityEngine.Rendering.Universal")
            .ToList();
        if (urpOverrides.Count == 0)
            return;

        foreach (VolumeComponent urp in urpOverrides)
        {
            switch (urp.GetType().Name)
            {
                case "Bloom":
                    Bloom bloom = GetOrAdd<Bloom>(profile, urp.active);
                    Copy(urp, "threshold", bloom.threshold);
                    Copy(urp, "intensity", bloom.intensity);
                    Copy(urp, "scatter", bloom.scatter);
                    Copy(urp, "tint", bloom.tint);
                    Copy(urp, "dirtTexture", bloom.dirtTexture);
                    Copy(urp, "dirtIntensity", bloom.dirtIntensity);
                    break;
                case "Vignette":
                    Vignette vignette = GetOrAdd<Vignette>(profile, urp.active);
                    Copy(urp, "color", vignette.color);
                    Copy(urp, "center", vignette.center);
                    Copy(urp, "intensity", vignette.intensity);
                    Copy(urp, "smoothness", vignette.smoothness);
                    Copy(urp, "rounded", vignette.rounded);
                    break;
                case "Tonemapping":
                    Copy(urp, "mode", GetOrAdd<Tonemapping>(profile, urp.active).mode);
                    break;
                case "MotionBlur":
                    Copy(urp, "intensity", GetOrAdd<MotionBlur>(profile, urp.active).intensity);
                    break;
                default:
                    report.Add($"WARNING {path}: removed URP override '{urp.GetType().Name}', which has no mapping to HDRP.");
                    break;
            }

            profile.components.Remove(urp);
            AssetDatabase.RemoveObjectFromAsset(urp);
            Object.DestroyImmediate(urp, true);
        }

        AddRendererFeatureOverrides(profile, report);

        EditorUtility.SetDirty(profile);
        report.Add($"{path}: replaced {urpOverrides.Count} URP overrides with HDRP ones.");
    }

    // URP renderer features become volume overrides in HDRP.
    private static void AddRendererFeatureOverrides(VolumeProfile profile, List<string> report)
    {
        foreach (Object feature in AssetDatabase.LoadAllAssetsAtPath(UrpRendererPath))
        {
            if (feature == null)
                continue;

            var serializedFeature = new SerializedObject(feature);
            SerializedProperty active = serializedFeature.FindProperty("m_Active");
            if (active == null || !active.boolValue)
                continue;

            switch (feature.GetType().Name)
            {
                case "ScreenSpaceAmbientOcclusion":
                    ScreenSpaceAmbientOcclusion ao = GetOrAdd<ScreenSpaceAmbientOcclusion>(profile);
                    ao.intensity.Override(serializedFeature.FindProperty("m_Settings.Intensity").floatValue);
                    ao.radius.Override(serializedFeature.FindProperty("m_Settings.Radius").floatValue);
                    ao.directLightingStrength.Override(serializedFeature.FindProperty("m_Settings.DirectLightingStrength").floatValue);
                    break;
                case "FullScreenPassRendererFeature":
                    var passMaterial = serializedFeature.FindProperty("passMaterial").objectReferenceValue as Material;
                    if (passMaterial != null && passMaterial.shader.name == Dithering.ShaderName)
                        GetOrAdd<Dithering>(profile).enable.Override(true);
                    else
                        report.Add($"WARNING: full-screen renderer feature '{feature.name}' has no HDRP equivalent set up.");
                    break;
            }
        }
    }

    private static T GetOrAdd<T>(VolumeProfile profile, bool active = true) where T : VolumeComponent
    {
        if (!profile.TryGet(out T component))
        {
            component = profile.Add<T>();
            AssetDatabase.AddObjectToAsset(component, profile);
        }

        component.active = active;
        return component;
    }

    private static void Copy<T>(VolumeComponent source, string field, VolumeParameter<T> destination)
    {
        if (source.GetType().GetField(field)?.GetValue(source) is not VolumeParameter parameter)
            return;

        object value = null;
        for (Type type = parameter.GetType(); type != null; type = type.BaseType)
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(VolumeParameter<>))
            {
                value = type.GetProperty("value").GetValue(parameter);
                break;
            }
        }

        destination.overrideState = parameter.overrideState;
        destination.value = typeof(T).IsEnum ? (T)Enum.ToObject(typeof(T), Convert.ToInt32(value)) : (T)value;
    }

    // ---------------------------------------------------------------- Prefabs and scenes

    private static void ConvertPrefabs(List<string> report)
    {
        // Nested prefabs first, so their parents load them already converted instead of recording overrides.
        IEnumerable<string> prefabs = FindAssetPaths("t:Prefab")
            .Where(p => p.EndsWith(".prefab"))
            .OrderBy(p => AssetDatabase.GetDependencies(p, true).Count(d => d.EndsWith(".prefab")));

        foreach (string path in prefabs)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (ConvertHierarchy(new[] { root }, path, report))
                    PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }

    private static void ConvertScenes(List<string> report)
    {
        foreach (string path in FindAssetPaths("t:Scene"))
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            GameObject[] roots = scene.GetRootGameObjects();

            if (ConvertHierarchy(roots, path, report))
                EditorSceneManager.SaveScene(scene);

            if (!roots.Any(r => r.GetComponentInChildren<Volume>(true) != null))
                report.Add($"{path}: no Volume, so it only gets HDRP's default volume profile.");
        }
    }

    private static bool ConvertHierarchy(GameObject[] roots, string context, List<string> report)
    {
        bool changed = false;
        foreach (GameObject root in roots)
        {
            foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
                changed |= ConvertCamera(camera, context, report);
            foreach (Light light in root.GetComponentsInChildren<Light>(true))
                changed |= ConvertLight(light, context, report);
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                changed |= ReplacePackageMaterials(renderer, context, report);
            foreach (Terrain terrain in root.GetComponentsInChildren<Terrain>(true))
                changed |= ConvertTerrain(terrain, context, report);
            foreach (Volume volume in root.GetComponentsInChildren<Volume>(true))
            {
                if (volume.sharedProfile != null)
                    ConvertVolumeProfile(volume.sharedProfile, report);
            }
        }
        return changed;
    }

    private static bool ConvertCamera(Camera camera, string context, List<string> report)
    {
        Component urpData = FindComponent(camera.gameObject, "UniversalAdditionalCameraData");
        bool hasHdrpData = camera.TryGetComponent(out HDAdditionalCameraData hdData);
        if (urpData == null && hasHdrpData)
            return false;

        bool urpPostProcessing = urpData == null || new SerializedObject(urpData).FindProperty("m_RenderPostProcessing").boolValue;
        if (urpData != null)
            Object.DestroyImmediate(urpData, true);
        if (!hasHdrpData)
            hdData = camera.gameObject.AddComponent<HDAdditionalCameraData>();

        // HDRP ignores Camera.clearFlags and clears to the sky unless told otherwise.
        switch (camera.clearFlags)
        {
            case CameraClearFlags.Skybox:
                hdData.clearColorMode = HDAdditionalCameraData.ClearColorMode.Sky;
                break;
            case CameraClearFlags.SolidColor:
                hdData.clearColorMode = HDAdditionalCameraData.ClearColorMode.Color;
                hdData.backgroundColorHDR = camera.backgroundColor.linear;
                break;
            default:
                hdData.clearColorMode = HDAdditionalCameraData.ClearColorMode.None;
                break;
        }

        string setup;
        if (camera.cullingMask == 1 << LayerMask.NameToLayer("UI"))
        {
            // Unlit UI composited over the game view: post-processing would tonemap it and fill in its alpha.
            DisableFrameSettings(hdData,
                FrameSettingsField.Postprocess, FrameSettingsField.ShadowMaps, FrameSettingsField.ContactShadows,
                FrameSettingsField.SSAO, FrameSettingsField.SSR, FrameSettingsField.Volumetrics,
                FrameSettingsField.AtmosphericScattering);
            setup = "UI camera, post-processing and lighting effects off";
        }
        else if (!urpPostProcessing)
        {
            // Exposure and tonemapping stay on: HDRP needs them to map physical light units to the screen.
            DisableFrameSettings(hdData,
                FrameSettingsField.Bloom, FrameSettingsField.MotionBlur, FrameSettingsField.Vignette,
                FrameSettingsField.DepthOfField, FrameSettingsField.FilmGrain, FrameSettingsField.ChromaticAberration,
                FrameSettingsField.LensDistortion, FrameSettingsField.PaniniProjection,
                FrameSettingsField.LensFlareDataDriven, FrameSettingsField.LensFlareScreenSpace);
            setup = "URP post-processing was off, so bloom/motion blur/vignette etc. are off";
        }
        else
        {
            setup = "default HDRP camera";
        }

        EditorUtility.SetDirty(hdData);
        report.Add($"{context}: camera '{camera.name}' ({setup}, clear: {hdData.clearColorMode}).");
        return true;
    }

    private static void DisableFrameSettings(HDAdditionalCameraData hdData, params FrameSettingsField[] fields)
    {
        hdData.customRenderingSettings = true;
        foreach (FrameSettingsField field in fields)
        {
            hdData.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field] = true;
            hdData.renderingPathCustomFrameSettings.SetEnabled(field, false);
        }
    }

    private static bool ConvertLight(Light light, string context, List<string> report)
    {
        Component urpData = FindComponent(light.gameObject, "UniversalAdditionalLightData");
        if (urpData != null)
            Object.DestroyImmediate(urpData, true);
        if (light.TryGetComponent(out HDAdditionalLightData _))
            return urpData != null;

        float urpIntensity = light.intensity;
        HDAdditionalLightData hdData = light.gameObject.AddComponent<HDAdditionalLightData>();
        HDAdditionalLightData.InitDefaultHDAdditionalLightData(hdData);

        switch (light.type)
        {
            case LightType.Directional:
                light.lightUnit = LightUnit.Lux;
                light.intensity = urpIntensity * UrpToPhysicalIntensity;
                break;
            case LightType.Point:
            case LightType.Spot:
                light.lightUnit = LightUnit.Candela;
                light.intensity = urpIntensity * UrpToPhysicalIntensity;
                break;
            default:
                report.Add($"WARNING {context}: {light.type} light '{light.name}' was given HDRP's default intensity.");
                break;
        }

        EditorUtility.SetDirty(light);
        report.Add($"{context}: light '{light.name}' {urpIntensity} -> {light.intensity:N0} {light.lightUnit}.");
        return true;
    }

    private static bool ReplacePackageMaterials(Renderer renderer, string context, List<string> report)
    {
        Material[] materials = renderer.sharedMaterials;
        bool changed = false;
        for (int i = 0; i < materials.Length; i++)
        {
            if (materials[i] == null || !AssetDatabase.GetAssetPath(materials[i]).StartsWith(UrpPackagePath))
                continue;

            Material replacement = renderer is ParticleSystemRenderer
                ? GetDefaultParticleMaterial()
                : GraphicsSettings.currentRenderPipeline.defaultMaterial;
            report.Add($"{context}: '{renderer.name}' URP built-in material {materials[i].name} -> {replacement.name}.");
            materials[i] = replacement;
            changed = true;
        }

        if (changed)
            renderer.sharedMaterials = materials;
        return changed;
    }

    private static bool ConvertTerrain(Terrain terrain, string context, List<string> report)
    {
        TerrainData data = terrain.terrainData;
        if (data != null && data.detailPrototypes.Any(p => !p.usePrototypeMesh))
            report.Add($"WARNING {context}: terrain '{terrain.name}' has grass-texture details, which HDRP doesn't render.");

        Material template = terrain.materialTemplate;
        if (template != null && !template.shader.name.StartsWith("Universal Render Pipeline/"))
            return false;

        terrain.materialTemplate = GraphicsSettings.currentRenderPipeline.defaultTerrainMaterial;
        report.Add($"{context}: terrain '{terrain.name}' now uses {terrain.materialTemplate.name}.");
        return true;
    }

    // ---------------------------------------------------------------- Helpers

    private static IEnumerable<string> FindAssetPaths(string filter) =>
        AssetDatabase.FindAssets(filter, new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Distinct();

    private static Component FindComponent(GameObject gameObject, string typeName) =>
        gameObject.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == typeName);
}
