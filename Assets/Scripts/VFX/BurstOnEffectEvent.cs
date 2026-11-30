using UnityEngine;

namespace ChickenInvader
{
    [DisallowMultipleComponent]
    public sealed class BurstOnEffectEvent : MonoBehaviour
    {
        [SerializeField] private ParticleSystem effectPrefab;
        [SerializeField, Min(0f)] private float shakeStrength;
        private Health health;
        private ContactDamage contact;
        private NukeProjectile nuke;
        private SceneVfx sceneVfx;

        private void Awake()
        {
            health = GetComponent<Health>();
            contact = GetComponent<ContactDamage>();
            nuke = GetComponent<NukeProjectile>();
        }

        private void OnEnable()
        {
            if (health != null) health.Died += PlayEffect;
            if (contact != null) contact.Consumed += PlayEffect;
            if (nuke != null) nuke.Detonated += PlayEffect;
        }

        private void OnDisable()
        {
            if (health != null) health.Died -= PlayEffect;
            if (contact != null) contact.Consumed -= PlayEffect;
            if (nuke != null) nuke.Detonated -= PlayEffect;
        }

        private void PlayEffect()
        {
            if (sceneVfx == null) sceneVfx = FindAnyObjectByType<SceneVfx>();
            if (sceneVfx != null && sceneVfx.gameObject.scene == gameObject.scene)
                sceneVfx.Play(effectPrefab, transform.position, shakeStrength);
        }
    }
}
