using UnityEngine;

/// <summary>
/// A complete look for a DirectionalSprite: the 5 idle poses and the 5 walk cycles.
/// Lets one prefab wear different art, e.g. each player's colored uniform.
/// Create > Fireline > Directional Sprite Set, then fill it like DirectionalSprite's own lists.
/// </summary>
[CreateAssetMenu(fileName = "SpriteSet", menuName = "Fireline/Directional Sprite Set")]
public class DirectionalSpriteSet : ScriptableObject
{
    [Tooltip("Idle poses. In order: Front (S), SouthWest, Side (W), NorthWest, Back (N)")]
    [SerializeField] private Sprite[] poses = new Sprite[5];

    [Tooltip("Walk frames per direction, same order as Poses: Front, Front-side, Side, Back-side, Back")]
    [SerializeField] private DirectionalSprite.FrameSet[] walkCycles = new DirectionalSprite.FrameSet[5];

    public Sprite[] Poses => poses;
    public DirectionalSprite.FrameSet[] WalkCycles => walkCycles;
}
