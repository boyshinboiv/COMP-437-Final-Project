using UnityEditor;
using UnityEngine;

internal sealed class TreeTrunkImporter : AssetPostprocessor
{
    private void OnPostprocessModel(GameObject root) => AddTrunk(root);
    private void OnPostprocessPrefab(GameObject root) => AddTrunk(root);

    private void AddTrunk(GameObject root)
    {
        if (assetImporter.userData != "TreeTrunk" || root.TryGetComponent<Collider>(out _)) return;

        // These models and their standalone prefabs use the same mesh on the root.
        Mesh mesh = root.GetComponent<MeshFilter>().sharedMesh;
        Bounds bounds = mesh.bounds;
        float baseY = bounds.min.y;
        float cutoff = baseY + bounds.size.y * 0.08f;
        Vector3 min = bounds.max;
        Vector3 max = bounds.min;
        foreach (Vector3 vertex in mesh.vertices)
        {
            if (vertex.y > cutoff) continue;
            min = Vector3.Min(min, vertex);
            max = Vector3.Max(max, vertex);
        }

        float radius = Mathf.Max(max.x - min.x, max.z - min.z) * 0.5f;
        float top = baseY + bounds.size.y * 0.45f;
        float bottom = baseY - radius;
        var trunk = root.AddComponent<CapsuleCollider>();
        trunk.direction = 1;
        trunk.radius = radius;
        trunk.height = top - bottom;
        trunk.center = new Vector3((min.x + max.x) * 0.5f, (top + bottom) * 0.5f, (min.z + max.z) * 0.5f);
    }
}
