using UnityEngine;
using UnityEngine.Rendering;

namespace ChickenInvader
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class RenderCameraShake : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float duration = 0.22f;
        [SerializeField, Min(0f)] private float amplitude = 0.12f;
        private Camera renderCamera;
        private float remaining;
        private float strength;
        private Vector3 offset;
        private Vector3 originalPosition;
        private bool shifted;

        private void Awake() => renderCamera = GetComponent<Camera>();
        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += BeforeRender;
            RenderPipelineManager.endCameraRendering += AfterRender;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeRender;
            RenderPipelineManager.endCameraRendering -= AfterRender;
            RestorePosition();
            remaining = 0f;
            strength = 0f;
            offset = Vector3.zero;
        }

        public void Shake(float multiplier)
        {
            if (!isActiveAndEnabled || multiplier <= 0f) return;
            // Several enemies can die on one frame. Keep the strongest shake instead of adding them.
            strength = Mathf.Max(strength, multiplier);
            remaining = Mathf.Max(0.01f, duration);
        }

        private void LateUpdate()
        {
            remaining = Mathf.Max(0f, remaining - Time.deltaTime);
            if (remaining <= 0f) strength = 0f;
            float fade = remaining / Mathf.Max(0.01f, duration);
            float phase = Time.time * 90f;
            offset = new Vector3(Mathf.Sin(phase), Mathf.Sin(phase * 1.47f), 0f) * (amplitude * strength * fade);
        }

        private void BeforeRender(ScriptableRenderContext _, Camera camera)
        {
            if (camera != renderCamera || Time.timeScale == 0f || offset == Vector3.zero) return;
            RestorePosition();
            originalPosition = transform.position;
            shifted = true;
            transform.position += offset;
        }

        private void AfterRender(ScriptableRenderContext _, Camera camera)
        {
            if (camera == renderCamera) RestorePosition();
        }

        private void RestorePosition()
        {
            if (!shifted) return;
            transform.position = originalPosition;
            shifted = false;
        }
    }
}
