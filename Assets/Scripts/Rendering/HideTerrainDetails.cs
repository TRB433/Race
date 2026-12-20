using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Terrain details ignore the camera's culling mask, so this zeroes every active terrain's
// detail distance while this camera is being culled, then puts the original distances back.
[RequireComponent(typeof(Camera))]
public class HideTerrainDetails : MonoBehaviour
{
    private Camera cam;
    private readonly List<Terrain> terrains = new List<Terrain>();
    private readonly List<float> originalDistances = new List<float>();
    private bool hidden;

    void Awake()
    {
        cam = GetComponent<Camera>();
    }

    void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
        RenderPipelineManager.endContextRendering += OnEndContextRendering;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
        RenderPipelineManager.endContextRendering -= OnEndContextRendering;
        Restore();
    }

    // HDRP culls every camera before rendering any of them, and details are picked during culling,
    // so the distance has to come back as soon as the next camera starts, not when this one finishes.
    private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
    {
        if (camera == cam)
            Hide();
        else
            Restore();
    }

    private void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
    {
        if (camera == cam)
            Restore();
    }

    private void OnEndContextRendering(ScriptableRenderContext context, List<Camera> cameras)
    {
        Restore();
    }

    private void Hide()
    {
        if (hidden)
            return;
        hidden = true;

        Terrain.GetActiveTerrains(terrains);
        originalDistances.Clear();
        foreach (Terrain terrain in terrains)
        {
            originalDistances.Add(terrain.detailObjectDistance);
            terrain.detailObjectDistance = 0f;
        }
    }

    private void Restore()
    {
        if (!hidden)
            return;
        hidden = false;

        for (int i = 0; i < terrains.Count; i++)
        {
            if (terrains[i] != null)
                terrains[i].detailObjectDistance = originalDistances[i];
        }
    }
}
