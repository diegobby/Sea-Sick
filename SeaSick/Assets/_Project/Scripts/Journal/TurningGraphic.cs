using UnityEngine;
using UnityEngine.UI;

// A UI image that can swing around its left edge like a book cover or page, with perspective:
// as it turns, the free edge comes toward the camera (gets taller), then lands on the other side.
//   angle 0   = lying flat to the right of the hinge
//   angle 90  = standing up, edge-on
//   angle 180 = lying flat to the left of the hinge
// The hinge is the left edge of this RectTransform. Drawn in thin strips so the art bends smoothly.
[RequireComponent(typeof(CanvasRenderer))]
public class TurningGraphic : MaskableGraphic
{
    public Sprite sprite;
    [Tooltip("Which part of the sprite to show, left to right, as 0-1 across its width. " +
             "The X value is at the hinge, Y at the free edge.")]
    public Vector2 uvRangeX = new Vector2(0f, 1f);
    [Range(0f, 180f)] public float angle;
    [Tooltip("How strongly the free edge grows as it swings toward you. 0 = flat squish.")]
    [Range(0f, 0.6f)] public float perspective = 0.3f;
    [Range(2, 32)] public int strips = 16;

    public override Texture mainTexture => sprite != null ? sprite.texture : s_WhiteTexture;

    public void SetAngle(float degrees)
    {
        degrees = Mathf.Clamp(degrees, 0f, 180f);
        if (Mathf.Approximately(degrees, angle)) return;
        angle = degrees;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = GetPixelAdjustedRect();
        float w = r.width, h = r.height;
        if (w <= 0f || h <= 0f) return;

        Vector4 uv = sprite != null ? UnityEngine.Sprites.DataUtility.GetOuterUV(sprite) : new Vector4(0, 0, 1, 1);
        float rad = angle * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
        float camDist = w / Mathf.Max(0.01f, perspective);   // farther camera = flatter look
        float hingeX = r.xMin, midY = r.center.y;
        Color32 c = color;

        for (int i = 0; i <= strips; i++)
        {
            float u = i / (float)strips;                        // 0 at the hinge, 1 at the free edge
            float x3 = u * w * cos;                             // sideways
            float z3 = u * w * sin;                             // toward the camera
            float f = perspective > 0f ? camDist / Mathf.Max(camDist - z3, camDist * 0.2f) : 1f;
            float px = hingeX + x3 * f;
            float half = h * 0.5f * f;

            float tu = Mathf.Lerp(uvRangeX.x, uvRangeX.y, u);
            float texU = Mathf.Lerp(uv.x, uv.z, tu);
            vh.AddVert(new Vector3(px, midY - half), c, new Vector2(texU, uv.y));
            vh.AddVert(new Vector3(px, midY + half), c, new Vector2(texU, uv.w));
        }
        for (int i = 0; i < strips; i++)
        {
            int b = i * 2;
            vh.AddTriangle(b, b + 1, b + 3);
            vh.AddTriangle(b, b + 3, b + 2);
        }
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        SetVerticesDirty();
    }
}
