using System.Collections.Generic;
using UnityEngine;

namespace ChickenInvader
{
    [DisallowMultipleComponent]
    public sealed class SceneVfx : MonoBehaviour
    {
        [SerializeField] private RenderCameraShake cameraShake;
        private readonly Dictionary<ParticleSystem, List<ParticleSystem>> pools = new();
        private readonly List<ParticleSystem> playing = new();

        public void Play(ParticleSystem prefab, Vector3 position, float shakeStrength)
        {
            if (!isActiveAndEnabled) return;
            if (cameraShake != null) cameraShake.Shake(shakeStrength);
            if (prefab == null) return;
            if (!pools.TryGetValue(prefab, out var pool))
            {
                pool = new List<ParticleSystem>();
                pools.Add(prefab, pool);
            }
            ParticleSystem effect = null;
            foreach (var item in pool)
            {
                if (item.gameObject.activeSelf) continue;
                effect = item;
                break;
            }
            if (effect == null)
            {
                effect = Instantiate(prefab, position, Quaternion.identity, transform);
                pool.Add(effect);
            }
            effect.transform.position = position;
            effect.gameObject.SetActive(true);
            effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            effect.Play(true);
            playing.Add(effect);
        }

        private void Update()
        {
            for (int i = playing.Count - 1; i >= 0; i--)
            {
                var effect = playing[i];
                if (effect.IsAlive(true)) continue;
                effect.gameObject.SetActive(false);
                playing.RemoveAt(i);
            }
        }
    }
}
