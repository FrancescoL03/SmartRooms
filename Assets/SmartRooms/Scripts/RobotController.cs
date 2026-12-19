
using System;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class RobotController : MonoBehaviour
{
    private NavMeshAgent agent;

    public Transform testDestination;

    public float arrivalTolerance = 0.15f;
    public float movementTimeout = 30f;

    public bool IsBusy { get; private set; }

    private Vector3 currentDestination;
    private float movementStartTime;

    private Action<bool> onMovementCompleted;

    // Orientamento finale (solo per le porte)
    private Vector3? doorLookPoint;
    private bool isAligning;
    private Quaternion alignmentRotation;
    private bool previousUpdateRotation;


    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
    }


    // Calcolo e verifica del percorso
    private bool TryGetPath(
        Vector3 destination,
        out NavMeshPath path,
        out float length)
    {
        path = new NavMeshPath();
        length = 0f;

        if (!agent.isOnNavMesh)
            return false;

        if (!agent.CalculatePath(destination, path))
            return false;

        if (path.status != NavMeshPathStatus.PathComplete)
            return false;

        Vector3[] corners = path.corners;

        if (corners.Length == 0)
            return false;

        // Verifica che il percorso termini vicino
        // all'effettivo Interaction Point
        if (Vector3.Distance(
            corners[corners.Length - 1],
            destination) > arrivalTolerance)
        {
            return false;
        }

        for (int i = 1; i < corners.Length; i++)
        {
            length += Vector3.Distance(
                corners[i - 1],
                corners[i]
            );
        }

        return true;
    }


    // Movimento verso uno SmartRoomTarget
    public bool MoveToTarget(
        SmartRoomTarget target,
        Action<bool> onCompleted)
    {
        if (IsBusy || !agent.isOnNavMesh)
        {
            Debug.LogWarning("Robot unavailable!");
            return false;
        }

        if (target == null)
            return false;

        Transform[] points =
        {
            target.interactionPoint,
            target.alternateInteractionPoint
        };

        NavMeshPath bestPath = null;
        Transform bestPoint = null;

        float bestLength = float.PositiveInfinity;

        foreach (Transform point in points)
        {
            if (point == null)
                continue;

            if (TryGetPath(
                point.position,
                out NavMeshPath path,
                out float length))
            {
                if (length < bestLength)
                {
                    bestPath = path;
                    bestPoint = point;
                    bestLength = length;
                }
            }
        }

        if (bestPoint == null)
        {
            Debug.LogWarning(
                "Destination unreachable: " +
                target.targetId
            );

            return false;
        }

        Debug.Log(
            "SELECTED INTERACTION POINT\n" +
            "Target: " + target.targetId + "\n" +
            "Point: " + bestPoint.name + "\n" +
            "Path length: " +
            bestLength.ToString("F2")
        );

        // Il punto medio tra i due lati della porta
        // approssima il centro del vano.
        Vector3? lookPoint = null;

        if (target.targetId != null &&
            target.targetId.EndsWith("_door",
                StringComparison.OrdinalIgnoreCase) &&
            target.interactionPoint != null &&
            target.alternateInteractionPoint != null)
        {
            lookPoint = (target.interactionPoint.position +
                target.alternateInteractionPoint.position) * 0.5f;
        }

        return StartMovement(
            bestPath,
            bestPoint.position,
            onCompleted,
            lookPoint
        );
    }


    // Movimento verso una posizione generica
    public bool MoveTo(Vector3 destination)
    {
        if (IsBusy || !agent.isOnNavMesh)
            return false;

        if (!TryGetPath(
            destination,
            out NavMeshPath path,
            out float length))
        {
            Debug.LogWarning("Destination unreachable!");
            return false;
        }

        return StartMovement(
            path,
            destination,
            null
        );
    }


    private bool StartMovement(
        NavMeshPath path,
        Vector3 destination,
        Action<bool> onCompleted,
        Vector3? lookPoint = null)
    {
        if (!agent.SetPath(path))
        {
            Debug.LogWarning("Unable to assign path!");
            return false;
        }

        currentDestination = destination;
        onMovementCompleted = onCompleted;
        doorLookPoint = lookPoint;
        isAligning = false;

        movementStartTime = Time.time;

        IsBusy = true;
        agent.isStopped = false;

        Debug.Log("ROBOT MOVING TO DESTINATION");

        return true;
    }


    private void Update()
    {
        if (!IsBusy)
            return;

        if (!agent.isOnNavMesh)
        {
            FinishMovement(false, "Robot left NavMesh");
            return;
        }

        if (Time.time - movementStartTime >
            movementTimeout)
        {
            FinishMovement(false, "Movement timeout");
            return;
        }

        // Durante la rotazione il robot rimane occupato,
        // ma non deve più controllare il percorso.
        if (isAligning)
        {
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                alignmentRotation,
                Mathf.Max(1f, agent.angularSpeed) * Time.deltaTime
            );

            if (Quaternion.Angle(transform.rotation,
                alignmentRotation) <= 0.5f)
            {
                transform.rotation = alignmentRotation;
                FinishMovement(true, "Destination reached and door aligned");
            }

            return;
        }

        if (agent.pathPending)
            return;

        if (agent.hasPath &&
            agent.pathStatus != NavMeshPathStatus.PathComplete)
        {
            FinishMovement(false, "Path no longer valid");
            return;
        }

        float distance = Vector3.Distance(
            transform.position,
            currentDestination
        );

        bool nearDestination =
            distance <= arrivalTolerance;

        bool pathFinished =
            !agent.hasPath ||
            agent.remainingDistance <=
            agent.stoppingDistance + 0.02f;

        bool robotStopped =
            agent.velocity.sqrMagnitude < 0.0025f;

        if (nearDestination &&
            pathFinished &&
            robotStopped)
        {
            if (doorLookPoint.HasValue &&
                BeginDoorAlignment(doorLookPoint.Value))
            {
                return;
            }

            FinishMovement(true, "Destination reached");
            return;
        }

        if (!agent.hasPath && !nearDestination)
        {
            FinishMovement(false, "Path lost");
        }
    }


    // Ferma la navigazione e ruota solo sull'asse verticale.
    private bool BeginDoorAlignment(Vector3 lookPoint)
    {
        Vector3 direction = lookPoint - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.000001f)
            return false;

        alignmentRotation = Quaternion.LookRotation(direction, Vector3.up);

        agent.isStopped = true;
        agent.ResetPath();

        previousUpdateRotation = agent.updateRotation;
        agent.updateRotation = false;
        isAligning = true;

        Debug.Log("ROBOT ALIGNING WITH DOOR");
        return true;
    }


    private void FinishMovement(
        bool success,
        string reason)
    {
        if (agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }

        // Ripristina la rotazione automatica anche in caso di errore.
        if (isAligning)
            agent.updateRotation = previousUpdateRotation;

        isAligning = false;
        doorLookPoint = null;
        IsBusy = false;

        Action<bool> callback = onMovementCompleted;
        onMovementCompleted = null;

        if (success)
            Debug.Log("ROBOT ARRIVED | " + reason);
        else
            Debug.LogWarning("ROBOT FAILED | " + reason);

        callback?.Invoke(success);
    }


    private void OnDisable()
    {
        if (IsBusy)
            FinishMovement(false, "Robot disabled");
    }


    [ContextMenu("Move To Test Destination")]
    public void MoveToTestDestination()
    {
        if (!Application.isPlaying)
            return;

        if (testDestination == null)
        {
            Debug.LogWarning(
                "Test destination not assigned!"
            );

            return;
        }

        MoveTo(testDestination.position);
    }
}
