using UnityEngine;

namespace ChickenInvader
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PooledObject))]
    public sealed class FoodPickup : MonoBehaviour
    {
        [SerializeField, Min(0)] private int score = 50;
        [SerializeField, Min(1)] private int progress = 20;
        [SerializeField, Min(0.1f)] private float fallSpeed = 3f;
        private PooledObject pooled;

        internal float FallSpeed => fallSpeed;
        internal bool IsAvailable => isActiveAndEnabled && pooled != null && pooled.IsSpawned;

        private void Awake() => pooled = GetComponent<PooledObject>();

        private void OnTriggerEnter2D(Collider2D other) => Collect(other);
        private void OnTriggerStay2D(Collider2D other) => Collect(other);

        private void Collect(Collider2D other)
        {
            if (!isActiveAndEnabled || !pooled.IsSpawned ||
                other.GetComponentInParent<PlayerHealth>() == null) return;
            var manager = GameManager.Instance;
            if (manager == null || !manager.AllowsGameplay) return;

            // Returning it immediately prevents multiple colliders from collecting the same spawn.
            pooled.Despawn();
            int previousBombs = manager.State.Bombs;
            manager.CollectFood(score, progress);
            GameAudio.Play(manager.State.Bombs > previousBombs ? AudioCue.NewNuke : AudioCue.Drumstick);
        }
    }
}
