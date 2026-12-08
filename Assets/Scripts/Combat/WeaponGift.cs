using UnityEngine;

namespace ChickenInvader
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class WeaponGift : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float fallSpeed = 2f;
        [SerializeField, Min(0.1f)] private float lifetime = 12f;
        [SerializeField, Min(0)] private int maxPowerScore = 300;
        private bool collected;
        private float expiresAt;
        private Camera playAreaCamera;
        internal bool IsAvailable => isActiveAndEnabled && !collected;

        private void OnEnable()
        {
            collected = false;
            expiresAt = Time.time + lifetime;
            playAreaCamera = Camera.main;
            GetComponent<Rigidbody2D>().linearVelocity = Vector2.down * fallSpeed;
        }

        private void Update()
        {
            if (Time.time >= expiresAt || (playAreaCamera != null &&
                playAreaCamera.WorldToViewportPoint(transform.position).y < -0.2f))
            {
                collected = true;
                Destroy(gameObject);
            }
        }

        private void OnTriggerEnter2D(Collider2D other) => Collect(other);
        private void OnTriggerStay2D(Collider2D other) => Collect(other);

        private void Collect(Collider2D other)
        {
            if (collected || !isActiveAndEnabled || other.GetComponentInParent<PlayerHealth>() == null) return;
            var manager = GameManager.Instance;
            if (manager == null || !manager.AllowsGameplay) return;
            collected = true;
            if (!manager.UpgradeWeapon()) manager.AddScore(maxPowerScore);
            GameAudio.Play(AudioCue.LaserUpgrade);
            Destroy(gameObject);
        }
    }
}
