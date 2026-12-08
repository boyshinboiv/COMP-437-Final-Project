using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class SkeletonDebris
{
    internal static Renderer Scatter(Renderer source, Transform owner, Vector3 away, float scatterSpeed,
        Collider playerBody, List<Collider> otherPieces, List<Mesh> fallenMeshes, MaterialPropertyBlock properties)
    {
        Mesh mesh;
        Vector3 scale;
        if (source is SkinnedMeshRenderer skin && skin.bones.Length > 0)
        {
            mesh = FreezePose(skin);
            fallenMeshes.Add(mesh);
            scale = Vector3.one;
        }
        else
        {
            mesh = source is SkinnedMeshRenderer rigidSkin ? rigidSkin.sharedMesh :
                source.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh == null) return source;
            scale = source.transform.lossyScale;
        }

        // A scene-root rigidbody settles independently even while the boss turns or kneels.
        var piece = new GameObject(source.name + " debris").transform;
        SceneManager.MoveGameObjectToScene(piece.gameObject, owner.gameObject.scene);
        Vector3 center = Vector3.Scale(mesh.bounds.center, scale);
        piece.SetPositionAndRotation(source.transform.position + source.transform.rotation * center, source.transform.rotation);
        var visual = new GameObject(source.name).transform;
        visual.SetParent(piece, false);
        visual.localPosition = -center;
        visual.localScale = scale;
        visual.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = visual.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = source.sharedMaterials;
        source.GetPropertyBlock(properties);
        renderer.SetPropertyBlock(properties);
        source.enabled = false;

        var box = piece.gameObject.AddComponent<BoxCollider>();
        Vector3 size = Vector3.Scale(mesh.bounds.size, visual.localScale);
        box.size = new Vector3(Mathf.Max(0.04f, Mathf.Abs(size.x)), Mathf.Max(0.04f, Mathf.Abs(size.y)),
            Mathf.Max(0.04f, Mathf.Abs(size.z)));
        var rigid = piece.gameObject.AddComponent<Rigidbody>();
        // Equipment starts inside other pieces. Let the level catch the debris.
        foreach (Collider other in otherPieces) Physics.IgnoreCollision(box, other);
        otherPieces.Add(box);
        if (playerBody != null) Physics.IgnoreCollision(box, playerBody);

        rigid.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rigid.interpolation = RigidbodyInterpolation.Interpolate;
        Vector3 side = Vector3.Cross(Vector3.up, away);
        rigid.linearVelocity = away * (scatterSpeed * Random.Range(0.75f, 1.25f))
            + side * Random.Range(-1.2f, 1.2f) + Vector3.up * Random.Range(1.25f, 2.5f);
        rigid.angularVelocity = side * Random.Range(3f, 6f) + Random.insideUnitSphere * 2f;
        return renderer;
    }
    // Convert bind-pose vertices directly to a unit-scale snapshot. Each bone matrix
    // already includes the giant's scale, so the debris transform must not apply it again.
    private static Mesh FreezePose(SkinnedMeshRenderer skin)
    {
        Mesh source = skin.sharedMesh;
        Mesh snapshot = Object.Instantiate(source);
        Vector3[] vertices = source.vertices;
        BoneWeight[] weights = source.boneWeights;
        Matrix4x4[] matrices = source.bindposes;
        Transform[] bones = skin.bones;
        Matrix4x4 local = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one).inverse;
        for (int i = 0; i < matrices.Length; i++)
            matrices[i] = local * bones[i].localToWorldMatrix * matrices[i];
        for (int i = 0; i < vertices.Length; i++)
        {
            BoneWeight w = weights[i];
            Vector3 v = vertices[i];
            vertices[i] = matrices[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0
                + matrices[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1
                + matrices[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2
                + matrices[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
        }
        snapshot.vertices = vertices;
        snapshot.RecalculateNormals();
        snapshot.RecalculateBounds();
        return snapshot;
    }

    internal static void CleanUp(List<Collider> pieces, List<Mesh> meshes)
    {
        foreach (var piece in pieces)
            if (piece != null) Object.Destroy(piece.gameObject);
        foreach (var mesh in meshes) Object.Destroy(mesh);
    }
}