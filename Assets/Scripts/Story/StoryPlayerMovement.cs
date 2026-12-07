using System;
using UnityEngine;
using UnityEngine.AI;

namespace Deprem.Story
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class StoryPlayerMovement : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private string speedParameter = "Speed";
        [SerializeField] private float turnSpeed = 12f;
        [SerializeField] private float arrivalPadding = 0.08f;
        [Header("Reachable Target Resolution")]
        [SerializeField, Min(0.25f)] private float directSampleRadius = 1.8f;
        [SerializeField, Min(1f)] private float fallbackSearchRadius = 6f;
        [SerializeField, Range(2, 6)] private int fallbackSearchRings = 5;
        [SerializeField, Range(8, 24)] private int fallbackSamplesPerRing = 16;

        private NavMeshAgent agent;
        private Action onArrived;
        private bool navigationEnabled = true;
        private bool destinationPending;
        private int speedHash;
        private NavMeshPath reusablePath;
        private bool faceOnArrival;
        private Vector3 arrivalFacing;
        private bool movementConstrained;
        private Vector3 movementConstraintCenter;
        private float movementConstraintRadius;
        private bool storyInputLocked;
        private Vector3 activeDestination;
        private bool scriptedFacing;
        private Quaternion scriptedFacingRotation;
        private Action onFaced;
        private bool authoredPoseActive;

        public bool NavigationEnabled => navigationEnabled;
        public bool StoryInputLocked => storyInputLocked;
        public bool IsMoving => agent != null && agent.isOnNavMesh && agent.hasPath && agent.remainingDistance > agent.stoppingDistance;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            animator ??= GetComponentInChildren<Animator>();
            speedHash = Animator.StringToHash(speedParameter);
            reusablePath = new NavMeshPath();
            agent.updateRotation = false;
        }

        private void Start()
        {
            if (!agent.isOnNavMesh && NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                agent.Warp(hit.position);

            ApplyAgentLockState();
        }

        private void Update()
        {
            if (agent == null || !agent.isOnNavMesh)
                return;

            if (storyInputLocked)
            {
                if (!agent.isStopped)
                    agent.isStopped = true;
                if (agent.hasPath || destinationPending || agent.velocity.sqrMagnitude > 0.0001f)
                    Stop();
                UpdateScriptedFacing();
                if (animator != null && animator.isActiveAndEnabled)
                    animator.SetFloat(speedHash, 0f);
                return;
            }

            Vector3 velocity = agent.velocity;
            velocity.y = 0f;
            if (scriptedFacing)
            {
                UpdateScriptedFacing();
            }
            else if (velocity.sqrMagnitude > 0.01f)
            {
                Quaternion targetRotation = FacingRotation(velocity.normalized);
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    targetRotation,
                    TurnBlend(Time.deltaTime));
            }

            if (animator != null && animator.isActiveAndEnabled)
                animator.SetFloat(speedHash, velocity.magnitude, 0.12f, Time.deltaTime);

            if (destinationPending && !agent.pathPending &&
                HasActuallyReachedDestination())
            {
                agent.ResetPath();
                destinationPending = false;
                Action callback = onArrived;
                onArrived = null;
                if (faceOnArrival)
                {
                    Vector3 facing = arrivalFacing;
                    facing.y = 0f;
                    if (facing.sqrMagnitude > 0.01f)
                    {
                        faceOnArrival = false;
                        BeginScriptedFacing(facing, callback);
                        return;
                    }
                }
                faceOnArrival = false;
                callback?.Invoke();
            }
        }

        public bool TrySetDestination(Vector3 worldPosition)
        {
            return TrySetDestination(worldPosition, null);
        }

        public bool TrySetDestination(Vector3 worldPosition, Action arrivedCallback)
        {
            return TrySetDestinationInternal(worldPosition, arrivedCallback, false, Vector3.zero);
        }

        private bool TrySetDestinationInternal(Vector3 worldPosition, Action arrivedCallback, bool shouldFaceOnArrival, Vector3 facing)
        {
            if (storyInputLocked || !navigationEnabled || agent == null || !agent.isOnNavMesh)
                return false;

            if (!TryResolveReachableDestination(worldPosition, out Vector3 resolvedDestination))
                return false;

            // The resolver leaves the complete path to the chosen point in reusablePath.
            if (!agent.SetPath(reusablePath))
                return false;

            CancelScriptedFacing();
            onArrived = arrivedCallback;
            faceOnArrival = shouldFaceOnArrival;
            arrivalFacing = facing;
            if (agent.isStopped)
                agent.isStopped = false;
            destinationPending = true;
            activeDestination = resolvedDestination;
            return true;
        }

        private bool HasActuallyReachedDestination()
        {
            float threshold = agent.stoppingDistance + arrivalPadding;
            if (agent.hasPath)
                return agent.remainingDistance <= threshold && agent.velocity.sqrMagnitude <= 0.01f;

            Vector3 offset = activeDestination - agent.nextPosition;
            offset.y = 0f;
            return offset.sqrMagnitude <= (threshold + 0.2f) * (threshold + 0.2f);
        }

        /// <summary>
        /// Mobilya, duvar ya da NavMesh dışındaki bir noktaya dokunulduğunda hedefi reddetmek
        /// yerine, dokunulan yere en yakın ve oyuncunun gerçekten ulaşabildiği zemin noktasını bulur.
        /// Bu yalnızca dokunma/etkileşim anında çalışır; frame başına arama veya allocation üretmez.
        /// </summary>
        public bool TryResolveReachableDestination(Vector3 requestedPosition, out Vector3 resolvedPosition)
        {
            resolvedPosition = default;
            if (!navigationEnabled || agent == null || !agent.isOnNavMesh)
                return false;

            reusablePath ??= new NavMeshPath();
            Vector3 flattenedRequest = requestedPosition;
            flattenedRequest.y = agent.nextPosition.y;
            if (TryReachableSample(flattenedRequest, directSampleRadius, out resolvedPosition))
                return true;

            Vector3 searchCenter = flattenedRequest;
            float bestScore = float.PositiveInfinity;
            bool found = false;
            int rings = Mathf.Max(2, fallbackSearchRings);
            int samples = Mathf.Max(8, fallbackSamplesPerRing);

            for (int ring = 1; ring <= rings; ring++)
            {
                float radius = fallbackSearchRadius * ring / rings;
                float sampleRadius = Mathf.Max(0.45f, radius / rings);
                // Farther rings cannot improve on a point inside their nearest possible edge.
                float minDistance = Mathf.Max(0f, radius - sampleRadius);
                if (minDistance * minDistance >= bestScore)
                    break;
                for (int sample = 0; sample < samples; sample++)
                {
                    float angle = sample * Mathf.PI * 2f / samples;
                    Vector3 candidate = searchCenter + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                    if (!TrySample(candidate, sampleRadius, out Vector3 reachable))
                        continue;

                    Vector3 delta = reachable - flattenedRequest;
                    delta.y = 0f;
                    float score = delta.sqrMagnitude;
                    if (score >= bestScore || !HasCompletePath(reachable))
                        continue;

                    bestScore = score;
                    resolvedPosition = reachable;
                    found = true;
                }
            }

            if (found)
                return HasCompletePath(resolvedPosition);

            // Çok uzaktaki bir duvara ya da duvarın arkasına dokunulduğunda, ışın çarpma noktası
            // NavMesh'ten tamamen kopuk olabilir. Oyuncudan dokunulan X/Z yönüne doğru geri tarayıp
            // erişilebilen en uzak noktayı seçmek, dokunmayı boşa çıkarmadan engelin önünde durdurur.
            Vector3 start = agent.nextPosition;
            start.y = flattenedRequest.y;
            for (int step = 9; step >= 1; step--)
            {
                Vector3 candidate = Vector3.Lerp(start, flattenedRequest, step / 10f);
                if (TryReachableSample(candidate, directSampleRadius, out resolvedPosition))
                    return true;
            }

            return false;
        }

        private bool TryReachableSample(Vector3 requestedPosition, float radius, out Vector3 reachablePosition)
        {
            return TrySample(requestedPosition, radius, out reachablePosition) && HasCompletePath(reachablePosition);
        }

        private bool HasCompletePath(Vector3 destination)
        {
            return agent.CalculatePath(destination, reusablePath) && reusablePath.status == NavMeshPathStatus.PathComplete;
        }

        private bool TrySample(Vector3 requestedPosition, float radius, out Vector3 reachablePosition)
        {
            reachablePosition = default;
            if (!NavMesh.SamplePosition(requestedPosition, out NavMeshHit sampled, radius, agent.areaMask))
                return false;
            if (!IsInsideMovementConstraint(sampled.position))
                return false;
            reachablePosition = sampled.position;
            return true;
        }

        private bool IsInsideMovementConstraint(Vector3 position)
        {
            if (!movementConstrained)
                return true;

            Vector3 offset = position - movementConstraintCenter;
            offset.y = 0f;
            return offset.sqrMagnitude <= movementConstraintRadius * movementConstraintRadius;
        }

        public bool MoveTo(Transform destination, Action arrivedCallback)
        {
            if (destination == null)
                return false;

            return TrySetDestinationInternal(destination.position, arrivedCallback, true, destination.forward);
        }

        public bool MoveTo(Transform destination, Vector3 lookAtPosition, Action arrivedCallback)
        {
            if (destination == null)
                return false;

            Vector3 facing = lookAtPosition - destination.position;
            return TrySetDestinationInternal(destination.position, arrivedCallback, true, facing);
        }

        public void FaceTowards(Vector3 worldPosition)
        {
            Vector3 facing = worldPosition - transform.position;
            facing.y = 0f;
            if (facing.sqrMagnitude > 0.01f)
            {
                Stop();
                BeginScriptedFacing(facing, null);
            }
        }

        private void BeginScriptedFacing(Vector3 direction, Action completed)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude <= 0.01f)
            {
                completed?.Invoke();
                return;
            }

            scriptedFacingRotation = FacingRotation(direction);
            scriptedFacing = true;
            onFaced = completed;
        }

        private void UpdateScriptedFacing()
        {
            if (!scriptedFacing)
                return;

            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                scriptedFacingRotation,
                TurnBlend(Time.deltaTime));
            if (Quaternion.Angle(transform.rotation, scriptedFacingRotation) > 0.6f)
                return;

            transform.rotation = scriptedFacingRotation;
            scriptedFacing = false;
            Action callback = onFaced;
            onFaced = null;
            callback?.Invoke();
        }

        private void CancelScriptedFacing()
        {
            scriptedFacing = false;
            onFaced = null;
        }

        private float TurnBlend(float deltaTime)
        {
            return 1f - Mathf.Exp(-Mathf.Max(2f, turnSpeed) * deltaTime);
        }

        private Quaternion FacingRotation(Vector3 direction)
        {
            return Quaternion.LookRotation(direction.normalized, Vector3.up);
        }

        public void SetMovementConstraint(Vector3 center, float radius)
        {
            movementConstraintCenter = center;
            movementConstraintRadius = Mathf.Max(0.5f, radius);
            movementConstrained = true;
        }

        public void ClearMovementConstraint()
        {
            movementConstrained = false;
        }

        public void SetNavigationEnabled(bool enabled)
        {
            navigationEnabled = enabled;
            if (!enabled)
                Stop();
        }

        public void SetStoryInputLocked(bool locked)
        {
            if (storyInputLocked == locked)
            {
                ApplyAgentLockState();
                return;
            }

            storyInputLocked = locked;
            if (locked)
                Stop();
            ApplyAgentLockState();
        }

        public void Stop()
        {
            onArrived = null;
            destinationPending = false;
            faceOnArrival = false;
            if (agent != null && agent.isOnNavMesh)
                agent.ResetPath();
            if (animator != null && animator.isActiveAndEnabled)
                animator.SetFloat(speedHash, 0f);
        }

        public void Warp(Vector3 worldPosition)
        {
            if (agent != null && agent.isOnNavMesh)
                agent.Warp(worldPosition);
            else
                transform.position = worldPosition;
        }

        public void SetAuthoredPose(Vector3 worldPosition, Quaternion worldRotation)
        {
            if (!authoredPoseActive)
            {
                Stop();
                navigationEnabled = false;
                CancelScriptedFacing();
                if (agent != null)
                {
                    if (agent.isOnNavMesh)
                    {
                        agent.ResetPath();
                        agent.isStopped = true;
                        agent.velocity = Vector3.zero;
                    }
                    agent.updatePosition = false;
                }
                authoredPoseActive = true;
            }

            transform.SetPositionAndRotation(worldPosition, worldRotation);
            if (animator != null && animator.isActiveAndEnabled)
                animator.SetFloat(speedHash, 0f);
        }

        public void ReleaseAuthoredPose(Vector3 preferredWorldPosition)
        {
            if (!authoredPoseActive)
                return;

            authoredPoseActive = false;
            if (agent != null)
            {
                agent.updatePosition = true;
                if (NavMesh.SamplePosition(preferredWorldPosition, out NavMeshHit hit, 2.5f, agent.areaMask))
                {
                    transform.position = hit.position;
                    agent.Warp(hit.position);
                }
                if (agent.isOnNavMesh)
                    agent.isStopped = false;
            }
            navigationEnabled = true;
        }

        private void ApplyAgentLockState()
        {
            if (agent == null || !agent.isOnNavMesh)
                return;

            agent.isStopped = storyInputLocked;
            if (!storyInputLocked)
                return;

            if (agent.hasPath)
                agent.ResetPath();
            agent.velocity = Vector3.zero;
        }
    }
}
