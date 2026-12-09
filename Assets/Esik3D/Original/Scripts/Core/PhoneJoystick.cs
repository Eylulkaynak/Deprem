using AfetUyanisi.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace AfetUyanisi.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PhoneJoystick : MaskableGraphic, IPointerDownHandler, IInitializePotentialDragHandler,
        IDragHandler, IPointerUpHandler
    {
        private const float DeadZone = .16f;
        private static PhoneJoystick active;
        private int? pointerId, touchId;
        private Vector2 thumb;

        protected override void OnEnable()
        {
            base.OnEnable();
            active = this;
        }

        protected override void OnDisable()
        {
            if (active == this)
            {
                CancelInput();
                active = null;
            }
            base.OnDisable();
        }

        private void Update()
        {
            if (pointerId.HasValue && (GameInput.GameplayLocked || Time.timeScale == 0f)) CancelInput();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) CancelInput();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) CancelInput();
        }

        internal static bool Captures(TouchControl touch)
        {
            if (!active) return false;
            return active.touchId == touch.touchId.ReadValue() ||
                (!active.pointerId.HasValue && RectTransformUtility.RectangleContainsScreenPoint(
                    active.rectTransform, touch.position.ReadValue(), null));
        }

        public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = false;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (pointerId.HasValue || eventData.button != PointerEventData.InputButton.Left ||
                GameInput.GameplayLocked || Time.timeScale == 0f) return;
            pointerId = eventData.pointerId;
            touchId = (eventData as ExtendedPointerEventData)?.touchId;
            MoveThumb(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (pointerId == eventData.pointerId) MoveThumb(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (pointerId != eventData.pointerId) return;
            Release();
        }

        private void MoveThumb(PointerEventData eventData)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, eventData.position,
                    eventData.pressEventCamera, out var point)) return;
            var rect = rectTransform.rect;
            float radius = Mathf.Max(1f, Mathf.Min(rect.width, rect.height) * .29f);
            thumb = Vector2.ClampMagnitude((point - rect.center) / radius, 1f);
            float magnitude = thumb.magnitude;
            GameInput.SetJoystickMove(thumb.normalized * Mathf.InverseLerp(DeadZone, 1f, magnitude));
            SetVerticesDirty();
        }

        private void Release()
        {
            pointerId = touchId = null;
            thumb = Vector2.zero;
            GameInput.SetJoystickMove(Vector2.zero);
            SetVerticesDirty();
        }

        private void CancelInput()
        {
            Release();
            GameInput.ResetJoystick();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = GetPixelAdjustedRect();
            float radius = Mathf.Min(rect.width, rect.height) * .5f;
            Vector2 center = rect.center;
            Vector2 knob = center + thumb * (radius * .58f);
            Disc(mesh, center, radius, new Color32(235, 241, 230, 155));
            Disc(mesh, center, radius * .94f, new Color32(12, 26, 40, 175));
            Disc(mesh, center, radius * .55f, new Color32(193, 212, 210, 50));
            Disc(mesh, knob, radius * .36f, new Color32(239, 246, 231, 236));
            Disc(mesh, knob, radius * .27f, new Color32(140, 173, 176, 235));
        }

        private static void Disc(VertexHelper mesh, Vector2 center, float radius, Color32 fill)
        {
            const int segments = 32;
            int start = mesh.currentVertCount;
            mesh.AddVert(center, fill, Vector2.zero);
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * (Mathf.PI * 2f / segments);
                mesh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, fill, Vector2.zero);
                if (i > 0) mesh.AddTriangle(start, start + i + 1, start + i);
            }
        }
    }
}
