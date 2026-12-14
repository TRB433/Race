using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Must be listed under Project Settings > Graphics > HDRP > Custom Post Process Orders > After Post Process.
[Serializable, VolumeComponentMenu("Post-processing/Custom/Dithering")]
public sealed class Dithering : CustomPostProcessVolumeComponent, IPostProcessComponent
{
    // Loaded with Shader.Find, so it has to be in Graphics > Always Included Shaders for player builds.
    public const string ShaderName = "Shader Graphs/Dithering";

    public BoolParameter enable = new BoolParameter(false);

    private Material material;

    public override CustomPostProcessInjectionPoint injectionPoint =>
        CustomPostProcessInjectionPoint.AfterPostProcess;

    public bool IsActive() => material != null && enable.value;

    public override void Setup()
    {
        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            Debug.LogError($"Dithering: shader '{ShaderName}' not found.");
            return;
        }

        material = CoreUtils.CreateEngineMaterial(shader);
    }

    public override void Render(CommandBuffer cmd, HDCamera camera, RTHandle source, RTHandle destination)
    {
        HDUtils.DrawFullScreen(cmd, material, destination, shaderPassId: 0);
    }

    public override void Cleanup()
    {
        CoreUtils.Destroy(material);
    }
}
