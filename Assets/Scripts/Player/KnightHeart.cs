using UnityEngine;
using UnityEngine.UI;

// Draw filled and empty hearts with the same outline so missing health stays visible.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class KnightHeart : MaskableGraphic
{
    private bool full = true;
    public bool Full
    {
        set
        {
            if (full == value) return;
            full = value;
            SetVerticesDirty();
        }
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = GetPixelAdjustedRect();
        DrawHeart(mesh, rect, 1f, new Color32(35, 20, 32, 255));
        DrawHeart(mesh, rect, 0.88f, full ? new Color32(255, 166, 148, 255) : new Color32(176, 152, 148, 255));
        DrawHeart(mesh, rect, 0.73f, full ? new Color32(205, 45, 64, 255) : new Color32(55, 43, 55, 255));
    }

    private static void DrawHeart(VertexHelper mesh, Rect rect, float scale, Color32 tint)
    {
        const int segments = 48;
        int center = mesh.currentVertCount;
        mesh.AddVert(rect.center, tint, Vector2.zero);
        for (int i = 0; i < segments; i++)
        {
            float t = i * (2f * Mathf.PI / segments);
            float x = Mathf.Pow(Mathf.Sin(t), 3f);
            float y = (13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t) + 2.5f) / 16f;
            mesh.AddVert(rect.center + new Vector2(x * rect.width, y * rect.height) * (scale * 0.5f), tint, Vector2.zero);
        }
        for (int i = 0; i < segments; i++)
            mesh.AddTriangle(center, center + 1 + i, center + 1 + (i + 1) % segments);
    }
}
