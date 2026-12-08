using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Deprem.Jam.Pixalien
{
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(NavMeshAgent))]
    public class PlayerMovement : MonoBehaviour
    {
        private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        private Camera gameCamera;
        private NavMeshAgent agent;
        private int cleanFrame = -1;

        public bool CleaningPressed => cleanFrame == Time.frameCount;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            gameCamera = Camera.main;
        }

        private void Update()
        {
            if (!GameMenu.IsPlaying || Time.timeScale <= 0f || !agent.isOnNavMesh || !gameCamera) return;

            var touch = Touchscreen.current?.primaryTouch;
            var mouse = Mouse.current;
            bool tapped = touch != null && touch.press.wasPressedThisFrame;
            bool walk = tapped || (mouse != null && mouse.rightButton.wasPressedThisFrame);
            bool clean = tapped || (mouse != null && mouse.leftButton.wasPressedThisFrame);
            if (!walk && !clean) return;

            Vector2 position = tapped ? touch.position.ReadValue() : mouse.position.ReadValue();
            if (!gameCamera.pixelRect.Contains(position)) return;
            var events = EventSystem.current;
            if (events)
            {
                events.RaycastAll(new PointerEventData(events) { position = position }, uiHits);
                bool touchesInterface = uiHits.Count > 0;
                uiHits.Clear();
                if (touchesInterface) return;
            }

            if (clean) cleanFrame = Time.frameCount;
            if (walk)
            {
                Ray ray = gameCamera.ScreenPointToRay(position);
                Plane pavement = new Plane(Vector3.up, agent.nextPosition);
                if (pavement.Raycast(ray, out float distance) &&
                    NavMesh.SamplePosition(ray.GetPoint(distance), out var hit, 2f, agent.areaMask))
                    agent.SetDestination(hit.position);
            }
        }
    }
}

