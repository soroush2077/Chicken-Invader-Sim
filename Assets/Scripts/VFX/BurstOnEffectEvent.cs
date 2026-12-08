using UnityEngine;

namespace ChickenInvader
{
    [DisallowMultipleComponent]
    public sealed class BurstOnEffectEvent : MonoBehaviour
    {
        [SerializeField] private ParticleSystem effectPrefab;
        [SerializeField, Min(0f)] private float shakeStrength;
        [SerializeField] private Sprite[] eggBreakFrames;
        [SerializeField] private Sprite shockwaveRing;
        [SerializeField] private Sprite shockwaveGlow;
        [SerializeField] private bool chickenDeath;
        private Health health;
        private ContactDamage contact;
        private NukeProjectile nuke;
        private SceneVfx sceneVfx;
        private bool played;

        private void Awake()
        {
            health = GetComponent<Health>();
            contact = GetComponent<ContactDamage>();
            nuke = GetComponent<NukeProjectile>();
        }

        private void OnEnable()
        {
            played = false;
            if (health != null) health.Died += PlayEffect;
            if (contact != null && !chickenDeath) contact.Consumed += PlayEffect;
            if (nuke != null) nuke.Detonated += PlayEffect;
        }

        private void OnDisable()
        {
            if (health != null) health.Died -= PlayEffect;
            if (contact != null && !chickenDeath) contact.Consumed -= PlayEffect;
            if (nuke != null) nuke.Detonated -= PlayEffect;
        }

        private void PlayEffect()
        {
            if (played) return;
            played = true;
            if (chickenDeath) GameAudio.Play(TryGetComponent<BossController>(out _) ? AudioCue.BossDeath : AudioCue.ChickenDeath);
            else if (nuke != null) GameAudio.Play(AudioCue.NukeExplosion);
            else if (eggBreakFrames != null && eggBreakFrames.Length > 0) GameAudio.Play(AudioCue.EggCrack);
            if (sceneVfx == null || sceneVfx.gameObject.scene != gameObject.scene)
            {
                sceneVfx = null;
                foreach (var candidate in FindObjectsByType<SceneVfx>())
                {
                    if (candidate.gameObject.scene != gameObject.scene) continue;
                    sceneVfx = candidate;
                    break;
                }
            }
            if (sceneVfx == null) return;
            sceneVfx.Play(effectPrefab, transform.position, shakeStrength);
            if (chickenDeath) sceneVfx.PlayChickenDeath(transform.position, Mathf.Abs(transform.lossyScale.x));
            else if (nuke != null) sceneVfx.PlayNukeShockwave(shockwaveRing, shockwaveGlow, transform.position);
            else sceneVfx.PlayEggBreak(eggBreakFrames, transform.position);
        }
    }
}
