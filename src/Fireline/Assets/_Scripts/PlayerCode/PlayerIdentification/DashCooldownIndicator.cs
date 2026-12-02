using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shows the dash (combat roll) cooldown as a thin white arc just outside the player's ground
/// ring. The arc appears empty when you dash, fills as the cooldown runs, and pops and fades
/// when the dash is ready. At that moment the player also gives a quick, subtle grey blink.
///
/// It only listens to PlayerController's roll events (RollStarted, RollCooldownChanged,
/// RollReady); it never changes the roll. Put it on the Player prefab next to PlayerRing.
/// </summary>
[DisallowMultipleComponent]
public class DashCooldownIndicator : MonoBehaviour
{
    [Header("Arc")]
    [Tooltip("How much of a circle the arc covers. 180 = a half ring in front of the player, 360 = a full ring.")]
    [SerializeField, Range(30f, 360f)] private float arcDegrees = 180f;
    [Tooltip("Gap between the player's ring and the arc, in world units.")]
    [SerializeField, Min(0f)] private float gap = 0.06f;
    [Tooltip("Arc thickness in world units.")]
    [SerializeField, Min(0.01f)] private float width = 0.05f;
    [Tooltip("Arc size if the player has no PlayerRing (diameter in world units).")]
    [SerializeField, Min(0.1f)] private float fallbackDiameter = 1.2f;
    [SerializeField] private Color fillColor = new Color(1f, 1f, 1f, 0.85f);
    [Tooltip("The unfilled part of the arc, so you can see how far there is to go.")]
    [SerializeField] private Color trackColor = new Color(1f, 1f, 1f, 0.18f);
    [Tooltip("Seconds to fade out after the dash is ready.")]
    [SerializeField, Min(0.01f)] private float fadeOutTime = 0.35f;

    [Header("Ready Blink")]
    [Tooltip("Blink the player when the dash is ready.")]
    [SerializeField] private bool blinkWhenReady = true;
    [Tooltip("The color the player dips toward. Closer to white = subtler.")]
    [SerializeField] private Color blinkTint = new Color(0.7f, 0.7f, 0.75f);
    [Tooltip("Seconds for the whole blink.")]
    [SerializeField, Min(0.02f)] private float blinkTime = 0.22f;

    private const int Steps = 48; // fill resolution; arcs are built once and shared
    private static readonly Dictionary<(float arc, float inner), Sprite[]> ArcCache =
        new Dictionary<(float arc, float inner), Sprite[]>();

    private PlayerController _roll;
    private PlayerHealth _health;
    private PlayerRing _ring;

    private SpriteRenderer _track;
    private SpriteRenderer _fill;
    private SpriteRenderer[] _layers;
    private Sprite[] _arcs;
    private (float arc, float inner) _arcsKey;

    // Set by the roll events.
    private float _progress = 1f;     // 0 = just dashed, 1 = ready
    private bool _active;             // cooling down, or still fading after ready
    private float _readyAt = -1f;

    // Blink state.
    private SpriteRenderer[] _characterSprites = new SpriteRenderer[0];
    private Color[] _baseColors = new Color[0];
    private float _blinkStart = -1f;

    private void Awake()
    {
        _roll = GetComponent<PlayerController>();
        _health = GetComponent<PlayerHealth>();
        _ring = GetComponent<PlayerRing>();

        var root = new GameObject("Dash Cooldown", typeof(PlayerOverlayVisual)).transform;
        root.SetParent(transform, false);
        _track = Layer(root, "Track");
        _fill = Layer(root, "Fill");
        _layers = new[] { _track, _fill };
        Hide();
    }

    private void OnEnable()
    {
        if (_roll == null) return;
        _roll.RollStarted += OnRollStarted;
        _roll.RollCooldownChanged += OnCooldownChanged;
        _roll.RollReady += OnReady;
    }

    private void OnDisable()
    {
        if (_roll != null)
        {
            _roll.RollStarted -= OnRollStarted;
            _roll.RollCooldownChanged -= OnCooldownChanged;
            _roll.RollReady -= OnReady;
        }
        EndBlink();
        Hide();
    }

    // ------------------------------------------------------------------ listening

    private void OnRollStarted()
    {
        EndBlink(); // a new dash cancels a blink still in progress
        _progress = 0f;
        _active = true;
        _readyAt = -1f;
    }

    private void OnCooldownChanged(float remaining, float total)
    {
        _progress = total > 0f ? 1f - Mathf.Clamp01(remaining / total) : 1f;
        _active = true;
    }

    private void OnReady()
    {
        _progress = 1f;
        _readyAt = Time.time;
        if (blinkWhenReady) StartBlink();
    }

    // ------------------------------------------------------------------ drawing

    private void LateUpdate()
    {
        UpdateBlink();
        if (!_active) return;

        bool downed = _health != null && (_health.IsDowned || _health.IsDead);
        float fade = 1f;
        float pop = 0f;
        if (_readyAt >= 0f)
        {
            float t = (Time.time - _readyAt) / fadeOutTime;
            if (t >= 1f || downed)
            {
                Hide();
                return;
            }
            fade = 1f - t;
            pop = 1f - t; // brighter right as it completes
        }
        else if (downed)
        {
            _track.enabled = _fill.enabled = false;
            return;
        }

        EnsureArcs();
        Place();
        int step = Mathf.Clamp(Mathf.RoundToInt(_progress * Steps), 0, Steps);
        _track.sprite = _arcs[Steps];
        _fill.sprite = _arcs[step];
        _track.color = Alpha(trackColor, fade);
        _fill.color = Alpha(Color.Lerp(fillColor, Color.white, pop * 0.5f), fade);
        _fill.transform.localScale = _track.transform.localScale * (1f + pop * 0.06f);
        _track.enabled = true;
        _fill.enabled = step > 0;
    }

    private void Hide()
    {
        _active = false;
        _readyAt = -1f;
        if (_track != null) _track.enabled = false;
        if (_fill != null) _fill.enabled = false;
    }

    private void Place()
    {
        float diameter = (_ring != null ? _ring.Diameter : fallbackDiameter) + (gap + width) * 2f;
        Vector2 offset = _ring != null ? _ring.Offset : Vector2.zero;
        int order = (_ring != null ? _ring.SortingOrder : -5);
        // Every arc sprite has the same size, so size both layers from the full one.
        float scale = diameter / Mathf.Max(0.0001f, _arcs[Steps].bounds.size.x);
        foreach (var layer in _layers)
        {
            layer.transform.localPosition = new Vector3(offset.x, offset.y, 0f);
            layer.transform.localScale = new Vector3(scale, scale, 1f);
        }
        _track.sortingOrder = order;
        _fill.sortingOrder = order + 1;
    }

    private static Color Alpha(Color c, float a)
    {
        c.a *= a;
        return c;
    }

    private static SpriteRenderer Layer(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.AddComponent<SpriteRenderer>();
    }

    // ------------------------------------------------------------------ blink

    // Only the character art: overlays (ring, arrow, gauges, this arc) keep their colors.
    private void StartBlink()
    {
        EndBlink();
        var all = GetComponentsInChildren<SpriteRenderer>();
        var list = new List<SpriteRenderer>(all.Length);
        foreach (var sprite in all)
            if (!PlayerOverlayVisual.IsOverlay(sprite)) list.Add(sprite);
        _characterSprites = list.ToArray();
        _baseColors = new Color[_characterSprites.Length];
        for (int i = 0; i < _characterSprites.Length; i++) _baseColors[i] = _characterSprites[i].color;
        _blinkStart = Time.time;
    }

    private void UpdateBlink()
    {
        if (_blinkStart < 0f) return;
        float t = (Time.time - _blinkStart) / blinkTime;
        if (t >= 1f)
        {
            EndBlink();
            return;
        }
        float amount = Mathf.Sin(t * Mathf.PI); // in and back out
        for (int i = 0; i < _characterSprites.Length; i++)
        {
            var sprite = _characterSprites[i];
            if (sprite == null) continue;
            Color tinted = Color.Lerp(_baseColors[i], _baseColors[i] * blinkTint, amount);
            tinted.a = sprite.color.a; // leave alpha to the damage blink in PlayerHealth
            sprite.color = tinted;
        }
    }

    private void EndBlink()
    {
        if (_blinkStart < 0f) return;
        _blinkStart = -1f;
        for (int i = 0; i < _characterSprites.Length; i++)
        {
            var sprite = _characterSprites[i];
            if (sprite == null) continue;
            Color restored = _baseColors[i];
            restored.a = sprite.color.a;
            sprite.color = restored;
        }
    }

    // ------------------------------------------------------------------ arc sprites

    // Arcs are pre-drawn at Steps fill levels, so filling is just swapping sprites.
    private void EnsureArcs()
    {
        float inner = 1f - width / ((_ring != null ? _ring.Diameter : fallbackDiameter) * 0.5f + gap + width);
        inner = Mathf.Round(Mathf.Clamp(inner, 0.3f, 0.98f) * 100f) / 100f;
        var key = (Mathf.Round(arcDegrees), inner);
        if (_arcs != null && _arcsKey == key) return; // settings unchanged
        _arcsKey = key;
        if (ArcCache.TryGetValue(key, out _arcs)) return; // another player already built these
        _arcs = new Sprite[Steps + 1];
        for (int i = 0; i <= Steps; i++) _arcs[i] = BuildArc(key.Item1, inner, i / (float)Steps);
        ArcCache[key] = _arcs;
    }

    // A white arc band, centered on the front of the player (toward the camera), that fills
    // left to right. fill = 0..1 of the arc.
    private static Sprite BuildArc(float arcDegrees, float innerFraction, float fill)
    {
        const int size = 96;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };
        var pixels = new Color32[size * size];
        float center = size * 0.5f;
        float outer = center - 1f;
        float inner = outer * innerFraction;
        // Front of the player is -90 degrees (down in the texture = toward the camera).
        float start = -90f - arcDegrees * 0.5f;
        float sweep = arcDegrees * fill;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = x + 0.5f - center, dy = y + 0.5f - center;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float band = Mathf.Clamp01(outer - d + 0.5f) * Mathf.Clamp01(d - inner + 0.5f);
            if (band <= 0f || sweep <= 0f) continue;
            float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;           // -180..180
            float along = Mathf.Repeat(angle - start, 360f);             // 0..360 from the arc start
            if (along > sweep) continue;
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(band * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
