using UnityEngine;
using UnityEngine.Splines;

#if UNITY_EDITOR
using UnityEditor;
#endif

[ExecuteAlways]
[RequireComponent(typeof(SplineContainer))]
public class SplineTerrainSnap : MonoBehaviour
{
    [SerializeField] private Terrain terrain;
    [SerializeField] private float heightOffset = 0.05f;
    [SerializeField] private bool autoSnap = true;

    private void OnEnable()
    {
        TerrainCallbacks.heightmapChanged += OnTerrainChanged;
    }

    private void OnDisable()
    {
        TerrainCallbacks.heightmapChanged -= OnTerrainChanged;
    }

    private void OnTerrainChanged(
        Terrain changedTerrain,
        RectInt region,
        bool synched)
    {
        if (autoSnap && changedTerrain == terrain && synched)
        {
            SnapToTerrain();
        }
    }

    [ContextMenu("Snap To Terrain")]
    public void SnapToTerrain()
    {
        if (terrain == null)
            return;

        SplineContainer container = GetComponent<SplineContainer>();

#if UNITY_EDITOR
        Undo.RecordObject(container, "Snap Spline To Terrain");
#endif

        foreach (Spline spline in container.Splines)
        {
            for (int i = 0; i < spline.Count; i++)
            {
                BezierKnot knot = spline[i];

                Vector3 worldPosition =
                    transform.TransformPoint((Vector3)knot.Position);

                Vector3 relativePosition =
                    worldPosition - terrain.transform.position;

                Vector3 size = terrain.terrainData.size;

                if (relativePosition.x < 0 ||
                    relativePosition.z < 0 ||
                    relativePosition.x > size.x ||
                    relativePosition.z > size.z)
                    continue;

                worldPosition.y =
                    terrain.SampleHeight(worldPosition)
                    + terrain.transform.position.y
                    + heightOffset;

                knot.Position =
                    transform.InverseTransformPoint(worldPosition);

                spline[i] = knot;
            }
        }

#if UNITY_EDITOR
        EditorUtility.SetDirty(container);
#endif
    }
}