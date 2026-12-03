using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class ScreenEdgePlacementTests
{
    private readonly List<GameObject> objects = new List<GameObject>();
    private GameObject Make(string name, params System.Type[] components)
    {
        var go = new GameObject(name, components); objects.Add(go); return go;
    }
    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        foreach (var obj in objects) if (obj != null) Object.Destroy(obj);
        objects.Clear(); yield return null;
    }

    [Test]
    public void AllBearingsSlideAlongScreenEdgesWithoutCrossingCornerHudPanels()
    {
        foreach (var size in new[] { new Vector2(1920, 1080), new Vector2(1280, 720), new Vector2(800, 600) })
        {
            var viewport = new Rect(20, 30, size.x, size.y);
            var panels = new List<Rect> {
                new Rect(viewport.xMin, viewport.yMin, size.x * 0.22f, size.y * 0.2f),
                new Rect(viewport.xMin, viewport.yMax - size.y * 0.2f, size.x * 0.22f, size.y * 0.2f),
                new Rect(viewport.xMax - size.x * 0.22f, viewport.yMax - size.y * 0.2f, size.x * 0.22f, size.y * 0.2f),
                new Rect(viewport.xMax - size.x * 0.32f, viewport.yMin, size.x * 0.32f, size.y * 0.6f)
            };
            for (int angle = 0; angle < 360; angle += 15)
            {
                float radians = angle * Mathf.Deg2Rad;
                var direction = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
                var half = new Vector2(40, 32);
                Assert.That(ScreenEdgePlacement.TryPlaceArrow(viewport, direction, half, panels, out var position), Is.True);
                var arrow = new Rect(position - half, half * 2);
                Assert.That(arrow.xMin, Is.GreaterThanOrEqualTo(viewport.xMin));
                Assert.That(arrow.yMin, Is.GreaterThanOrEqualTo(viewport.yMin));
                Assert.That(arrow.xMax, Is.LessThanOrEqualTo(viewport.xMax));
                Assert.That(arrow.yMax, Is.LessThanOrEqualTo(viewport.yMax));
                Assert.That(Mathf.Min(arrow.xMin - viewport.xMin, viewport.xMax - arrow.xMax,
                    arrow.yMin - viewport.yMin, viewport.yMax - arrow.yMax), Is.EqualTo(8).Within(0.1f));
                foreach (var panel in panels) Assert.That(arrow.Overlaps(panel), Is.False);
            }
        }
    }

    [Test]
    public void FullyBlockedPerimeterDoesNotPlaceAnArrowUnderTheOverlay()
    {
        var screen = new Rect(0, 0, 800, 600);
        Assert.That(ScreenEdgePlacement.TryPlaceArrow(screen, Vector2.right, new Vector2(40, 32),
            new[] { screen }, out _), Is.False);
        Assert.That(ScreenEdgePlacement.TryPlaceArrow(screen, Vector2.right, new Vector2(40, 32),
            new Rect[0], out var point), Is.True);
        Assert.That(point, Is.EqualTo(new Vector2(752, 300)));
    }

    [Test]
    public void TransparentStretchedHudContainerOnlyReservesVisibleArtwork()
    {
        var root = Make("HUD canvas", typeof(RectTransform), typeof(Canvas));
        root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var panel = Make("Transparent container", typeof(RectTransform), typeof(Image));
        var rect = panel.GetComponent<RectTransform>(); rect.SetParent(root.transform, false);
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.sizeDelta = Vector2.zero;
        panel.GetComponent<Image>().color = Color.clear;
        var art = Make("Visible HUD", typeof(RectTransform), typeof(Image));
        var artRect = art.GetComponent<RectTransform>(); artRect.SetParent(panel.transform, false);
        artRect.sizeDelta = new Vector2(100, 80);
        ScreenEdgeObstacle.Attach(panel, true);
        Canvas.ForceUpdateCanvases();
        var bounds = new List<Rect>(); ScreenEdgeObstacle.Collect(bounds);
        Assert.That(bounds.Count, Is.EqualTo(1));
        Assert.That(bounds[0].width, Is.EqualTo(100).Within(0.1f));
        Assert.That(bounds[0].height, Is.EqualTo(80).Within(0.1f));
        art.SetActive(false);
        ScreenEdgeObstacle.Collect(bounds);
        Assert.That(bounds, Is.Empty);
    }

    [Test]
    public void LivePanelResizeDisableAndCanvasScalingAreReflectedInArrowAndLabelPlacement()
    {
        var camera = Make("Camera", typeof(Camera)).GetComponent<Camera>();
        camera.transform.position = new Vector3(0, 0, -10); camera.orthographic = true;
        var root = Make("HUD", typeof(RectTransform), typeof(Canvas));
        var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.scaleFactor = 1.5f;
        var panel = Make("HUD corner", typeof(RectTransform), typeof(Image));
        var rect = panel.GetComponent<RectTransform>(); rect.SetParent(root.transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 0);
        rect.sizeDelta = new Vector2(Screen.width * 0.22f, Screen.height * 0.22f);
        ScreenEdgeObstacle.Attach(panel);
        var arrow = Make("Arrow", typeof(RectTransform)).AddComponent<PlayerRescueArrow>();
        arrow.transform.SetParent(root.transform, false);
        arrow.rectTransform.anchorMin = arrow.rectTransform.anchorMax = Vector2.zero;
        arrow.rectTransform.sizeDelta = new Vector2(68, 56);
        Canvas.ForceUpdateCanvases();
        arrow.PointTo(camera, new Vector3(100, -100, 0), true);
        AssertClear();
        Vector2 first = arrow.ScreenPosition;
        rect.sizeDelta *= 1.3f;
        Canvas.ForceUpdateCanvases(); // Final placement happens after HUD layout, without another PointTo.
        AssertClear();
        Assert.That(Vector2.Distance(first, arrow.ScreenPosition), Is.GreaterThan(1));
        var panels = new List<Rect>(); ScreenEdgeObstacle.Collect(panels);
        Assert.That(ScreenEdgePlacement.TryPlaceLabel(camera.pixelRect, panels[0].center, new Vector2(70, 25), out var label), Is.True);
        Assert.That(new Rect(label - new Vector2(70, 25), new Vector2(140, 50)).Overlaps(panels[0]), Is.False);
        panel.SetActive(false); arrow.PointTo(camera, new Vector3(100, -100, 0), true);
        Assert.That(Vector2.Distance(first, arrow.ScreenPosition), Is.GreaterThan(1));
        arrow.PointTo(camera, Vector3.zero, true);
        Assert.That(arrow.gameObject.activeSelf, Is.False);

        void AssertClear()
        {
            Assert.That(arrow.gameObject.activeSelf, Is.True);
            var points = new Vector3[4]; arrow.rectTransform.GetWorldCorners(points);
            Vector2 min = points[0], max = points[0];
            foreach (var p in points) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            var occupied = new List<Rect>(); ScreenEdgeObstacle.Collect(occupied);
            foreach (var hud in occupied) Assert.That(Rect.MinMaxRect(min.x, min.y, max.x, max.y).Overlaps(hud), Is.False);
        }
    }
}
