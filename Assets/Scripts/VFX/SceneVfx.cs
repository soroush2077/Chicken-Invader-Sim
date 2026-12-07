using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ChickenInvader
{
    [DisallowMultipleComponent]
    public sealed class SceneVfx : MonoBehaviour
    {
        [SerializeField] private RenderCameraShake cameraShake;
        [SerializeField] private Material spriteMaterial;
        private readonly Dictionary<ParticleSystem, List<ParticleSystem>> pools = new();
        private readonly List<ParticleSystem> playing = new();
        private readonly List<SpriteRenderer> spritePool = new();

        public void PlayEggBreak(Sprite[] frames, Vector3 position)
        {
            if (!isActiveAndEnabled || spriteMaterial == null || frames == null || frames.Length == 0) return;
            foreach (var frame in frames)
                if (frame == null) return;
            StartCoroutine(EggBreak(frames, position));
        }

        private IEnumerator EggBreak(Sprite[] frames, Vector3 position)
        {
            var effect = GetSprite(frames[0], position, 20);
            const float duration = 0.36f;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                float progress = elapsed / duration;
                effect.sprite = frames[Mathf.Min((int)(progress * frames.Length), frames.Length - 1)];
                SetDiameter(effect, Mathf.Lerp(0.65f, 0.9f, progress));
                effect.color = new Color(1f, 1f, 1f, 1f - progress * progress);
                yield return null;
            }
            effect.gameObject.SetActive(false);
        }

        public void PlayNukeShockwave(Sprite ring, Sprite glow, Vector3 position)
        {
            if (!isActiveAndEnabled || spriteMaterial == null || ring == null || glow == null) return;
            var camera = Camera.main;
            if (camera == null || !camera.orthographic) return;
            // The nuke detonates at the viewport center; the diagonal reaches every corner.
            float diameter = 2f * camera.orthographicSize * Mathf.Sqrt(1f + camera.aspect * camera.aspect);
            StartCoroutine(NukeShockwave(ring, glow, position, diameter));
        }

        private IEnumerator NukeShockwave(Sprite ring, Sprite glow, Vector3 position, float diameter)
        {
            var ringEffect = GetSprite(ring, position, 22);
            var glowEffect = GetSprite(glow, position, 21);
            const float duration = 0.55f;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                float progress = elapsed / duration;
                float expansion = 1f - (1f - progress) * (1f - progress);
                SetDiameter(ringEffect, Mathf.Lerp(0.4f, diameter, expansion));
                SetDiameter(glowEffect, Mathf.Lerp(0.4f, diameter * 0.4f, expansion));
                ringEffect.color = new Color(1f, 0.85f, 0.45f, 0.65f * (1f - progress));
                glowEffect.color = new Color(1f, 0.85f, 0.45f, 0.2f * (1f - Mathf.Clamp01(progress * 2.5f)));
                yield return null;
            }
            ringEffect.gameObject.SetActive(false);
            glowEffect.gameObject.SetActive(false);
        }

        private SpriteRenderer GetSprite(Sprite sprite, Vector3 position, int sortingOrder)
        {
            SpriteRenderer effect = null;
            foreach (var item in spritePool)
            {
                if (item.gameObject.activeSelf) continue;
                effect = item;
                break;
            }
            if (effect == null)
            {
                effect = new GameObject("Sprite Burst").AddComponent<SpriteRenderer>();
                effect.transform.SetParent(transform, false);
                effect.sharedMaterial = spriteMaterial;
                spritePool.Add(effect);
            }
            effect.transform.SetPositionAndRotation(position, Quaternion.identity);
            effect.sprite = sprite;
            effect.sortingOrder = sortingOrder;
            effect.gameObject.SetActive(true);
            return effect;
        }

        private static void SetDiameter(SpriteRenderer effect, float diameter) =>
            effect.transform.localScale = Vector3.one * (diameter / effect.sprite.bounds.size.x);

        private void OnDisable()
        {
            StopAllCoroutines();
            foreach (var effect in spritePool)
                if (effect != null) effect.gameObject.SetActive(false);
        }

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
