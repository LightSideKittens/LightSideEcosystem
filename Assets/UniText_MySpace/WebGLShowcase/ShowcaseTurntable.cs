using UnityEngine;

namespace LightSide.Showcase
{
    /// <summary>Swings a 3D stage gently and lets a visitor turn it by dragging; it lets go and returns on release.</summary>
    public sealed class ShowcaseTurntable : MonoBehaviour
    {
        private const float DegreesPerScreen = 160f;
        private const float ReturnRate = 1.6f;

        [SerializeField] private Camera view;
        [SerializeField] private DragHint hint;

        [Tooltip("Camera aspect the stage is framed for; a narrower camera shrinks the stage to keep it in frame.")]
        [SerializeField] private float designAspect = 1.5f;

        [Tooltip("How far the stage swings to each side by itself, in degrees.")]
        [SerializeField] private float swingDegrees = 26f;

        [Tooltip("Swings per second, in radians.")]
        [SerializeField] private float swingRate = 1.1f;

        [Tooltip("Turn the stage rests at, in degrees around X and Y.")]
        [SerializeField] private Vector2 rest;

        [Tooltip("How far a drag tilts the stage up or down, in degrees.")]
        [SerializeField] private float maxPitch = 35f;

        private Vector2 dragged;
        private Vector2 pointer;
        private bool dragging;
        private float swung;
        private int ownAntiAliasing;

        private void OnEnable()
        {
            ownAntiAliasing = QualitySettings.antiAliasing;
            QualitySettings.antiAliasing = 4;
            view.forceIntoRenderTexture = true;
            Cursors.Set(this, CursorType.Grab);
        }

        private void OnDisable()
        {
            QualitySettings.antiAliasing = ownAntiAliasing;
            if (view != null) view.forceIntoRenderTexture = false;
            Cursors.Clear(this);
        }

        private void Update()
        {
            transform.localScale = Vector3.one * Mathf.Min(1f, view.aspect / designAspect);
            Drag();
            if (!dragging) swung += Time.deltaTime;
            var swing = Mathf.Sin(swung * swingRate);
            if (hint != null) hint.Sweep(swing);
            transform.localRotation = Quaternion.Euler(
                rest.x + 4f * Mathf.Sin(swung * 0.5f) + dragged.y,
                rest.y - swingDegrees * swing + dragged.x, 0f);
        }

        private void Drag()
        {
            if (!InputUtils.GetPointerPressed())
            {
                if (dragging) Cursors.Set(this, CursorType.Grab);
                dragging = false;
                dragged = Vector2.Lerp(dragged, Vector2.zero, 1f - Mathf.Exp(-Time.deltaTime * ReturnRate));
                return;
            }
            var position = InputUtils.MousePosition;
            if (dragging)
            {
                var delta = (position - pointer) / Screen.height * DegreesPerScreen;
                dragged.x -= delta.x;
                dragged.y = Mathf.Clamp(dragged.y + delta.y, -maxPitch, maxPitch);
                if (delta.sqrMagnitude > 0f && hint != null) hint.Dismiss();
            }
            else Cursors.Set(this, CursorType.Grabbing);
            dragging = true;
            pointer = position;
        }
    }
}
