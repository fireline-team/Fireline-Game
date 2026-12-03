using System.Collections.Generic;
using Fireline.Shared.Horde;
using UnityEngine;
using PlaneVector = System.Numerics.Vector2;

namespace Game.Runtime
{
    /// <summary>
    /// Moves every enemy each frame (seek players, keep spacing, slide along walls) and runs
    /// their abilities. Abilities see it only as IHordeTargets.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class HordeManager : MonoBehaviour, IHordeTargets
    {
        public static HordeManager Instance { get; private set; }

        [Header("Targeting")]
        [SerializeField] private string playerTag = "Player";
        [Tooltip("How often (seconds) to re-scan for Player-tagged objects. Scanning allocates, so don't do it every frame.")]
        [SerializeField, Min(0.05f)] private float playerRefreshInterval = 0.5f;
        [Tooltip("Enemies stop pushing forward once this close to their target.")]
        [SerializeField, Min(0f)] private float stopDistance = 0.6f;

        [Header("Pathfinding")]
        [Tooltip("Routes enemies around obstacles. Leave empty to use the HordeNavGrid in the scene, if any. With none, enemies walk straight at players.")]
        [SerializeField] private HordeNavGrid navGrid;

        [Header("Separation (crowd spacing)")]
        [Tooltip("Enemies closer than this push each other apart. Roughly one enemy width.")]
        [SerializeField, Min(0.01f)] private float separationRadius = 0.8f;
        [SerializeField, Min(0f)] private float separationStrength = 3f;
        [Tooltip("Cap on neighbors each enemy reacts to. Keeps dense clumps from spiking the frame time.")]
        [SerializeField, Min(1)] private int maxNeighbors = 8;

        [Header("Facing")]
        [Tooltip("Flip each enemy's SpriteRenderer so it faces the way it walks. Art is assumed to face right unless its EnemyDefinition says otherwise.")]
        [SerializeField] private bool flipSpriteToFaceMovement = true;
        [Tooltip("Ignore tiny sideways movement so sprites don't flicker when walking almost straight up/down.")]
        [SerializeField, Min(0f)] private float flipDeadZone = 0.1f;

        [Header("Knockback")]
        [Tooltip("How quickly hose knockback wears off. Higher = enemies stop sliding sooner.")]
        [SerializeField, Min(0f)] private float knockbackDamping = 8f;
        
        private readonly List<HordeEnemy> _enemies = new List<HordeEnemy>(512);
        private readonly List<PlayerHealth> _playerHealth = new List<PlayerHealth>(4);
        private readonly List<Transform> _playerTransforms = new List<Transform>(4);
        private readonly List<PlaneVector> _playerPositions = new List<PlaneVector>(4);
        private readonly List<int> _neighborBuffer = new List<int>(64);
        private readonly System.Diagnostics.Stopwatch _stopwatch = new System.Diagnostics.Stopwatch();

        private PlaneVector[] _positions = new PlaneVector[512];
        private SpatialHash _hash;
        private float _refreshTimer;

        public int EnemyCount => _enemies.Count;
        public int PlayerCount => _playerPositions.Count;
        public float LastUpdateMs { get; private set; }

        private static PlaneVector ToPlane(Vector3 v) => new PlaneVector(v.x, v.y);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("Two HordeManagers in the scene; destroying the extra one.", this);
                Destroy(this);
                return;
            }
            Instance = this;
            // Cell size = separation radius, so a 3x3 query always covers the full radius.
            _hash = new SpatialHash(separationRadius);
        }

        private void Start()
        {
            if (navGrid == null) navGrid = HordeNavGrid.Instance;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnValidate()
        {
            // Keep the hash in sync if you tweak the radius in the Inspector during play.
            if (Application.isPlaying && _hash != null && !Mathf.Approximately(_hash.CellSize, separationRadius))
                _hash = new SpatialHash(separationRadius);
        }

        public void Register(HordeEnemy enemy)
        {
            if (enemy.ManagerIndex >= 0) return;
            enemy.ManagerIndex = _enemies.Count;
            _enemies.Add(enemy);
        }

        public void Unregister(HordeEnemy enemy)
        {
            int i = enemy.ManagerIndex;
            if (i < 0 || i >= _enemies.Count || _enemies[i] != enemy) return;
            
            int last = _enemies.Count - 1;
            HordeEnemy moved = _enemies[last];
            _enemies[i] = moved;
            moved.ManagerIndex = i;
            _enemies.RemoveAt(last);
            enemy.ManagerIndex = -1;
        }

        private void RefreshPlayerList()
        {
            _playerTransforms.Clear();
            _playerHealth.Clear();
            GameObject[] found = GameObject.FindGameObjectsWithTag(playerTag);
            for (int i = 0; i < found.Length; i++)
            {
                _playerTransforms.Add(found[i].transform);
                _playerHealth.Add(found[i].GetComponent<PlayerHealth>());
            }
        }

        private void SnapshotPlayerPositions()
        {
            _playerPositions.Clear();
            for (int i = 0; i < _playerTransforms.Count; i++)
            {
                Transform t = _playerTransforms[i];
                if (t == null || !t.gameObject.activeInHierarchy
                    || (_playerHealth[i] != null && _playerHealth[i].IsDead)) continue;
                _playerPositions.Add(ToPlane(t.position));
            }
        }

        private void Update()
        {
            _stopwatch.Restart();

            _refreshTimer -= Time.deltaTime;
            if (_refreshTimer <= 0f)
            {
                RefreshPlayerList();
                _refreshTimer = playerRefreshInterval;
            }
            SnapshotPlayerPositions();
            FlowField field = navGrid != null ? navGrid.Tick(_playerPositions, Time.deltaTime) : null;

            int count = _enemies.Count;
            if (count == 0)
            {
                LastUpdateMs = 0f;
                return;
            }

            if (_positions.Length < count)
                _positions = new PlaneVector[Mathf.NextPowerOfTwo(count)];
            
            _hash.Clear();
            for (int i = 0; i < count; i++)
            {
                PlaneVector p = ToPlane(_enemies[i].CachedTransform.position);
                _positions[i] = p;
                _hash.Insert(i, p);
            }

            float dt = Time.deltaTime;
            float now = Time.time;
            float knockbackKeep = Mathf.Exp(-knockbackDamping * dt);

            for (int i = 0; i < count; i++)
            {
                HordeEnemy enemy = _enemies[i];
                PlaneVector pos = _positions[i];
                if (enemy.IsFlashing) enemy.UpdateFlash(now);

                // Rising out of the ground or channeling an ability: stand still.
                bool still = enemy.IsRising || enemy.IsHeld;
                PlaneVector seek = still ? PlaneVector.Zero
                    : ChooseDirection(pos, field, Mathf.Max(stopDistance, enemy.KeepDistance));

                _hash.QueryNeighbors(pos, _neighborBuffer);
                PlaneVector push = HordeSteering.Separation(i, _positions, _neighborBuffer, separationRadius, maxNeighbors);

                Vector2 knockback = enemy.KnockbackVelocity;
                PlaneVector velocity = enemy.IsRising ? PlaneVector.Zero
                                       : seek * (enemy.MoveSpeed * enemy.SpeedMultiplier)
                                         + push * separationStrength
                                         + new PlaneVector(knockback.x, knockback.y);
                PlaneVector newPos = pos + velocity * dt;
                if (field != null) newPos = field.Slide(pos, newPos); // slide along walls instead of walking through them

                if (knockback != Vector2.zero)
                {
                    knockback *= knockbackKeep;
                    enemy.KnockbackVelocity = knockback.sqrMagnitude < 0.0001f ? Vector2.zero : knockback;
                }

                Transform tr = enemy.CachedTransform;
                tr.position = new Vector3(newPos.X, newPos.Y, tr.position.z);
                
                enemy.MoveDirection = new Vector2(seek.X, seek.Y);

                if (flipSpriteToFaceMovement && enemy.Sprite != null && Mathf.Abs(seek.X) > flipDeadZone)
                    enemy.Sprite.flipX = (seek.X < 0f) != enemy.ArtFacesLeft;
            }

            // Abilities run after movement. They may spawn enemies (added to the end of the list)
            // or end their own enemy's life (swapped out of the list), so walk backwards.
            for (int i = Mathf.Min(count, _enemies.Count) - 1; i >= 0; i--)
            {
                if (i >= _enemies.Count) continue;
                _enemies[i].TickBehaviors(dt, this);
            }

            _stopwatch.Stop();
            LastUpdateMs = (float)_stopwatch.Elapsed.TotalMilliseconds;
        }

        // Which way an enemy wants to walk (unit length, or zero when close enough to its target).
        private PlaneVector ChooseDirection(PlaneVector pos, FlowField field, float stopDistance)
        {
            if (_playerPositions.Count == 0) return PlaneVector.Zero;

            if (field != null)
            {
                switch (field.Sample(pos, out PlaneVector direction, out int target))
                {
                    case FlowSample.Direct: // a player is in plain view: walk straight at their live position
                        if (target >= 0 && target < _playerPositions.Count)
                            return HordeSteering.Seek(pos, _playerPositions[target], stopDistance);
                        break;
                    case FlowSample.Follow: // walls in the way: follow the field around them
                        return direction;
                }
            }

            // No grid, outside it, or walled off from everyone: straight at the nearest player, as before.
            int nearest = HordeSteering.FindNearest(pos, _playerPositions);
            return nearest >= 0 ? HordeSteering.Seek(pos, _playerPositions[nearest], stopDistance) : PlaneVector.Zero;
        }

        /// <summary>How many living enemies are within <paramref name="radius"/> of a point (e.g. crowding a player).</summary>
        public int CountEnemiesWithin(Vector2 point, float radius)
        {
            float r2 = radius * radius;
            int count = 0;
            for (int i = 0; i < _enemies.Count; i++)
            {
                HordeEnemy enemy = _enemies[i];
                if (enemy == null) continue;
                Vector2 offset = (Vector2)enemy.CachedTransform.position - point;
                if (offset.sqrMagnitude <= r2) count++;
            }
            return count;
        }

        public bool TryGetNearestPlayer(Vector2 from, out Vector2 position)
        {
            int nearest = HordeSteering.FindNearest(new PlaneVector(from.x, from.y), _playerPositions);
            if (nearest < 0)
            {
                position = default;
                return false;
            }
            position = new Vector2(_playerPositions[nearest].X, _playerPositions[nearest].Y);
            return true;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.35f);
            for (int i = 0; i < _enemies.Count; i++)
                Gizmos.DrawWireSphere(_enemies[i].CachedTransform.position, separationRadius * 0.5f);
        }
#endif
    }
}