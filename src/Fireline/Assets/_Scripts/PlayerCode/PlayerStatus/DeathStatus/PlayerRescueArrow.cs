using UnityEngine;
using UnityEngine.UI;

/// <summary>Font-independent arrow pointing along local +X.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class PlayerRescueArrow : MaskableGraphic
{
    private Camera targetCamera;
    private Vector3 targetPosition;
    private bool requested;
    private readonly Vector3[] corners = new Vector3[4];
    public Vector2 ScreenPosition { get; private set; }

    protected override void OnEnable()
    {
        base.OnEnable();
        Canvas.willRenderCanvases += RefreshPlacement;
    }
    protected override void OnDisable()
    {
        Canvas.willRenderCanvases -= RefreshPlacement;
        base.OnDisable();
    }

    /// <summary>Shared screen-edge placement for teammate and mission guidance.</summary>
    public void PointTo(Camera camera, Vector3 worldPosition, bool show)
    {
        targetCamera = camera; targetPosition = worldPosition; requested = show;
        // Refresh immediately for IMGUI labels, and again after this frame's UI layout.
        RefreshPlacement();
    }

    public void RefreshPlacement()
    {
        if (targetCamera == null || !requested) { gameObject.SetActive(false); return; }
        Vector3 point = targetCamera.WorldToScreenPoint(targetPosition);
        Rect bounds = targetCamera.pixelRect;
        bool offscreen = point.z <= 0f || !bounds.Contains(new Vector2(point.x, point.y));
        if (!offscreen) { gameObject.SetActive(false); return; }
        Vector2 direction = new Vector2(point.x, point.y) - bounds.center;
        if (point.z <= 0f) direction = -direction;
        if (direction.sqrMagnitude < 0.001f) direction = Vector2.down;
        rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        // Measure actual pixels after rotation and canvas scaling, not unscaled sizeDelta.
        Camera uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        rectTransform.GetWorldCorners(corners);
        Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity), max = -min;
        foreach (var corner in corners)
        {
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(uiCamera, corner);
            min = Vector2.Min(min, screen); max = Vector2.Max(max, screen);
        }
        if (!ScreenEdgePlacement.TryPlaceArrow(bounds, direction, (max - min) / 2, out Vector2 position))
        { gameObject.SetActive(false); return; }
        gameObject.SetActive(true);
        ScreenPosition = position;
        if (rectTransform.parent is RectTransform parent
            && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, position, uiCamera, out Vector2 local))
            rectTransform.position = parent.TransformPoint(local);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = GetPixelAdjustedRect();
        vh.AddVert(new Vector3(r.xMax, r.center.y), color, Vector2.zero);
        vh.AddVert(new Vector3(r.xMin, r.yMax), color, Vector2.zero);
        vh.AddVert(new Vector3(r.xMin + r.width * 0.25f, r.center.y), color, Vector2.zero);
        vh.AddVert(new Vector3(r.xMin, r.yMin), color, Vector2.zero);
        vh.AddTriangle(0, 1, 2);
        vh.AddTriangle(0, 2, 3);
    }
}
