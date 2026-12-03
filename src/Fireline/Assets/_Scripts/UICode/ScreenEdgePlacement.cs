using System.Collections.Generic;
using UnityEngine;

/// <summary>Find clear positions on the screen perimeter, never over a registered HUD.</summary>
public static class ScreenEdgePlacement
{
    private const float Gap = 8f;
    private const float Epsilon = 0.05f;
    private static readonly List<Rect> blocked = new List<Rect>();
    public static bool TryPlaceArrow(Rect viewport, Vector2 direction, Vector2 halfSize, out Vector2 position)
    {
        ScreenEdgeObstacle.Collect(blocked);
        return TryPlaceArrow(viewport, direction, halfSize, blocked, out position);
    }

    public static bool TryPlaceArrow(Rect viewport, Vector2 direction, Vector2 halfSize, IList<Rect> obstacles, out Vector2 position)
    {
        Rect edge = Rect.MinMaxRect(viewport.xMin + halfSize.x + Gap, viewport.yMin + halfSize.y + Gap,
            viewport.xMax - halfSize.x - Gap, viewport.yMax - halfSize.y - Gap);
        position = viewport.center;
        if (edge.width <= 0 || edge.height <= 0) return false;
        if (direction.sqrMagnitude < 0.0001f) direction = Vector2.down;
        float scale = 1f / Mathf.Max(Mathf.Abs(direction.x) / (edge.width / 2), Mathf.Abs(direction.y) / (edge.height / 2));
        Vector2 ideal = edge.center + direction * scale;
        float origin = PerimeterPosition(edge, ideal), length = 2 * (edge.width + edge.height);
        float bestDistance = float.PositiveInfinity;
        Vector2 best = ideal;
        Consider(ideal);
        // Each obstacle only blocks intervals on the four perimeter segments. A nearest
        // free position is either the ideal point, a corner, or an interval endpoint.
        Consider(new Vector2(edge.xMin, edge.yMin)); Consider(new Vector2(edge.xMax, edge.yMin));
        Consider(new Vector2(edge.xMin, edge.yMax)); Consider(new Vector2(edge.xMax, edge.yMax));
        foreach (Rect obstacle in obstacles)
        {
            Rect grown = Expand(obstacle, halfSize + Vector2.one * Gap);
            foreach (float x in new[] { grown.xMin - Epsilon, grown.xMax + Epsilon })
            {
                float px = Mathf.Clamp(x, edge.xMin, edge.xMax);
                Consider(new Vector2(px, edge.yMin)); Consider(new Vector2(px, edge.yMax));
            }
            foreach (float y in new[] { grown.yMin - Epsilon, grown.yMax + Epsilon })
            {
                float py = Mathf.Clamp(y, edge.yMin, edge.yMax);
                Consider(new Vector2(edge.xMin, py)); Consider(new Vector2(edge.xMax, py));
            }
        }
        position = best;
        return !float.IsPositiveInfinity(bestDistance);

        void Consider(Vector2 point)
        {
            if (!Clear(point, halfSize, obstacles)) return;
            float distance = Mathf.Abs(PerimeterPosition(edge, point) - origin);
            distance = Mathf.Min(distance, length - distance);
            if (distance < bestDistance) { bestDistance = distance; best = point; }
        }
    }

    /// <summary>Keep a label near its arrow without covering HUD panels or leaving the viewport.</summary>
    public static bool TryPlaceLabel(Rect viewport, Vector2 preferred, Vector2 halfSize, out Vector2 position)
    {
        ScreenEdgeObstacle.Collect(blocked);
        Rect region = Rect.MinMaxRect(viewport.xMin + halfSize.x + Gap, viewport.yMin + halfSize.y + Gap,
            viewport.xMax - halfSize.x - Gap, viewport.yMax - halfSize.y - Gap);
        position = preferred;
        if (region.width <= 0 || region.height <= 0) return false;
        var xs = new List<float> { Mathf.Clamp(preferred.x, region.xMin, region.xMax), region.xMin, region.xMax };
        var ys = new List<float> { Mathf.Clamp(preferred.y, region.yMin, region.yMax), region.yMin, region.yMax };
        foreach (var rect in blocked)
        {
            Rect grown = Expand(rect, halfSize + Vector2.one * Gap);
            xs.Add(Mathf.Clamp(grown.xMin - Epsilon, region.xMin, region.xMax));
            xs.Add(Mathf.Clamp(grown.xMax + Epsilon, region.xMin, region.xMax));
            ys.Add(Mathf.Clamp(grown.yMin - Epsilon, region.yMin, region.yMax));
            ys.Add(Mathf.Clamp(grown.yMax + Epsilon, region.yMin, region.yMax));
        }
        float best = float.PositiveInfinity;
        foreach (float x in xs) foreach (float y in ys)
        {
            var point = new Vector2(x, y);
            float distance = (point - preferred).sqrMagnitude;
            if (distance < best && Clear(point, halfSize, blocked)) { best = distance; position = point; }
        }
        return !float.IsPositiveInfinity(best);
    }
    private static bool Clear(Vector2 point, Vector2 halfSize, IList<Rect> obstacles)
    {
        foreach (var obstacle in obstacles)
        {
            Rect grown = Expand(obstacle, halfSize + Vector2.one * Gap);
            if (point.x >= grown.xMin && point.x <= grown.xMax && point.y >= grown.yMin && point.y <= grown.yMax) return false;
        }
        return true;
    }
    private static Rect Expand(Rect rect, Vector2 amount) => Rect.MinMaxRect(rect.xMin - amount.x,
        rect.yMin - amount.y, rect.xMax + amount.x, rect.yMax + amount.y);
    private static float PerimeterPosition(Rect rect, Vector2 point)
    {
        if (Mathf.Abs(point.y - rect.yMin) < Epsilon) return point.x - rect.xMin;
        if (Mathf.Abs(point.x - rect.xMax) < Epsilon) return rect.width + point.y - rect.yMin;
        if (Mathf.Abs(point.y - rect.yMax) < Epsilon) return rect.width + rect.height + rect.xMax - point.x;
        return 2 * rect.width + rect.height + rect.yMax - point.y;
    }
}
