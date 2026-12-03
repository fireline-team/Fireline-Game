using UnityEngine;

/// <summary>
/// Marks an object as a UI overlay drawn on the player (ground ring, aim arrow, water gauge,
/// dash arc), not the character itself. Effects that tint the character skip these.
/// Added automatically by the components that build those overlays.
/// </summary>
public class PlayerOverlayVisual : MonoBehaviour
{
    /// <summary>True if this renderer belongs to an overlay rather than the character art.</summary>
    public static bool IsOverlay(Component renderer) =>
        renderer != null && renderer.GetComponentInParent<PlayerOverlayVisual>(true) != null;
}
