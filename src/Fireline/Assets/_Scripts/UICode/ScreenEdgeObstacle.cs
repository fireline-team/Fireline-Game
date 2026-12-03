using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Marks a visible screen-space HUD panel that directional indicators must avoid.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(RectTransform))]
public sealed class ScreenEdgeObstacle : MonoBehaviour
{
    [Tooltip("Use visible artwork bounds instead of the container rectangle (useful for player HUDs).")]
    public bool includeChildGraphics;
    private static readonly List<ScreenEdgeObstacle> panels = new List<ScreenEdgeObstacle>();
    private static readonly List<ImmediatePanel> immediate = new List<ImmediatePanel>();
    private readonly Vector3[] corners = new Vector3[4];
    private readonly List<Graphic> graphics = new List<Graphic>();
    private readonly List<CanvasGroup> groups = new List<CanvasGroup>();
    private struct ImmediatePanel { public Behaviour owner; public int slot, frame; public Rect rect; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry() { panels.Clear(); immediate.Clear(); }
    private void OnEnable() { if (!panels.Contains(this)) panels.Add(this); }
    private void OnDisable() => panels.Remove(this);
    public static ScreenEdgeObstacle Attach(GameObject panel, bool children = false)
    {
        var obstacle = panel.GetComponent<ScreenEdgeObstacle>();
        if (obstacle == null) obstacle = panel.AddComponent<ScreenEdgeObstacle>();
        obstacle.includeChildGraphics |= children;
        return obstacle;
    }

    /// <summary>Register an IMGUI panel (top-left coordinates), refreshed by its owner while drawn.</summary>
    public static void RecordGUI(Behaviour owner, int slot, Rect rect)
    {
        var item = new ImmediatePanel { owner = owner, slot = slot, frame = Time.frameCount,
            rect = new Rect(rect.x, Screen.height - rect.yMax, rect.width, rect.height) };
        for (int i = 0; i < immediate.Count; i++)
            if (immediate[i].owner == owner && immediate[i].slot == slot) { immediate[i] = item; return; }
        immediate.Add(item);
    }

    public static void Collect(List<Rect> result)
    {
        result.Clear();
        foreach (var panel in panels)
            if (panel != null && panel.TryGetBounds(out Rect rect)) result.Add(rect);
        for (int i = immediate.Count - 1; i >= 0; i--)
        {
            var item = immediate[i];
            if (item.owner == null || !item.owner.isActiveAndEnabled || Time.frameCount - item.frame > 1)
                immediate.RemoveAt(i);
            else result.Add(item.rect);
        }
    }

    private bool TryGetBounds(out Rect rect)
    {
        rect = default;
        var canvas = GetComponentInParent<Canvas>();
        if (!isActiveAndEnabled || canvas == null || !canvas.isActiveAndEnabled || canvas.renderMode == RenderMode.WorldSpace) return false;
        GetComponentsInParent(false, groups);
        foreach (var group in groups) if (group.alpha <= 0.001f) return false;
        Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        rect = Bounds((RectTransform)transform, camera);
        if (includeChildGraphics)
        {
            bool found = false;
            GetComponentsInChildren(false, graphics);
            foreach (var graphic in graphics)
            {
                if (!graphic.isActiveAndEnabled || graphic.color.a <= 0.001f) continue;
                Rect child = Bounds(graphic.rectTransform, camera);
                rect = found ? Rect.MinMaxRect(Mathf.Min(rect.xMin, child.xMin), Mathf.Min(rect.yMin, child.yMin),
                    Mathf.Max(rect.xMax, child.xMax), Mathf.Max(rect.yMax, child.yMax)) : child;
                found = true;
            }
            if (!found) return false;
        }
        return rect.width > 0 && rect.height > 0;
    }
    private Rect Bounds(RectTransform rect, Camera camera)
    {
        rect.GetWorldCorners(corners);
        Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity), max = -min;
        foreach (var corner in corners)
        {
            Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, corner);
            min = Vector2.Min(min, point); max = Vector2.Max(max, point);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }
}
