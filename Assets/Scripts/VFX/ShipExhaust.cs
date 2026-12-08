using UnityEngine;

namespace ChickenInvader
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class ShipExhaust : MonoBehaviour
    {
        [SerializeField] private Material flameMaterial;
        [SerializeField] private Vector2 nozzleOffset = new Vector2(0f, -0.39f);
        private ParticleSystem exhaust;
        private ParticleSystemRenderer exhaustRenderer;
        private SpriteRenderer ship;

        private void Awake()
        {
            if (flameMaterial == null)
            {
                enabled = false;
                return;
            }

            ship = GetComponent<SpriteRenderer>();
            var emitter = new GameObject("Exhaust Particles") { layer = gameObject.layer };
            emitter.transform.SetParent(transform, false);
            emitter.transform.localPosition = nozzleOffset;
            exhaust = emitter.AddComponent<ParticleSystem>();
            exhaust.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = exhaust.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = 24;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.13f, 0.23f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.15f);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.13f, 0.19f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.25f, 0.36f);
            main.startSizeZ = 1f;

            var emission = exhaust.emission;
            emission.enabled = true;
            emission.rateOverTime = 52f;

            var shape = exhaust.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 7f;
            shape.radius = 0.025f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
            var color = exhaust.colorOverLifetime;
            color.enabled = true;
            color.color = fade;

            exhaustRenderer = emitter.GetComponent<ParticleSystemRenderer>();
            exhaustRenderer.sharedMaterial = flameMaterial;
            exhaustRenderer.sortingLayerID = ship.sortingLayerID;
            exhaustRenderer.sortingOrder = ship.sortingOrder - 2;
            exhaustRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        }

        private void OnEnable()
        {
            if (exhaust != null) exhaust.Play(false);
        }

        private void OnDisable()
        {
            if (exhaust != null) exhaust.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void LateUpdate() => exhaustRenderer.enabled = ship.enabled && ship.color.a > 0.25f;
    }
}
