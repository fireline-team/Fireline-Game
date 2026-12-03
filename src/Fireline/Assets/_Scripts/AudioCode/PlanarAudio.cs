using UnityEngine;

/// <summary>
/// Volume and stereo pan for sounds on the ground plane, measured from the spot the camera is
/// looking at rather than from the camera itself. The camera is tilted and high up, so Unity's
/// built-in 3D falloff would treat every sound as roughly equally far away.
/// </summary>
public static class PlanarAudio
{
    private static Camera _camera;
    private static int _frame = -1;
    private static Vector2 _listener;
    private static bool _hasListener;

    /// <summary>The point on the ground (z = 0) at the center of the main camera's view.</summary>
    public static bool TryGetListener(out Vector2 point)
    {
        if (_frame != Time.frameCount)
        {
            _frame = Time.frameCount;
            if (_camera == null || !_camera.isActiveAndEnabled) _camera = Camera.main;
            _hasListener = false;
            if (_camera != null)
            {
                Transform t = _camera.transform;
                Vector3 forward = t.forward;
                if (Mathf.Abs(forward.z) > 0.0001f)
                {
                    float distance = -t.position.z / forward.z;
                    Vector3 hit = t.position + forward * distance;
                    _listener = new Vector2(hit.x, hit.y);
                    _hasListener = true;
                }
                else
                {
                    _listener = t.position;
                    _hasListener = true;
                }
            }
        }
        point = _listener;
        return _hasListener;
    }

    /// <summary>1 within <paramref name="fullRadius"/>, fading smoothly to 0 at <paramref name="silentRadius"/>.</summary>
    public static float Falloff(Vector2 source, float fullRadius, float silentRadius)
    {
        if (!TryGetListener(out Vector2 listener)) return 1f;
        float distance = Vector2.Distance(source, listener);
        if (distance <= fullRadius) return 1f;
        if (distance >= silentRadius) return 0f;
        float t = (distance - fullRadius) / Mathf.Max(0.0001f, silentRadius - fullRadius);
        return 1f - t * t * (3f - 2f * t); // smoothstep out
    }

    /// <summary>-1 (left) to 1 (right) by sideways offset from the view center, capped by <paramref name="maxPan"/>.</summary>
    public static float Pan(Vector2 source, float halfWidth, float maxPan = 0.6f)
    {
        if (!TryGetListener(out Vector2 listener)) return 0f;
        return Mathf.Clamp((source.x - listener.x) / Mathf.Max(0.0001f, halfWidth), -1f, 1f) * maxPan;
    }
}
