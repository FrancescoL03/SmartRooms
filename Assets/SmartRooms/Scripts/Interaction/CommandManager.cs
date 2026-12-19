using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

public class CommandManager : MonoBehaviour
{
    public CommandValidator validator;

    public SmartRoomTarget[] targets;

    public RobotController robot;

    [Header("Automatic door opening")]
    [Min(0.1f)] public float doorRotationTimeout = 10f;
    [Min(0.1f)] public float navMeshUpdateDelay = 0.6f;
    [Min(0.1f)] public float doorPassageTimeout = 4f;

    public enum CommandStatus
    {
        Ready, Initializing, Executing, Completed, Rejected, Failed
    }

    public CommandStatus Status { get; private set; } = CommandStatus.Ready;
    public string StatusMessage { get; private set; } = "Ready";

    public string LastQuery { get; private set; }
    public CommandValidator.Decision LastDecision { get; private set; }
    
    private void SetStatus(CommandStatus status, string message)
    {
        Status = status;
        StatusMessage = message;
    }

    private static string DescribeRejection(string reason)
    {
        switch (reason)
        {
            case "Negation": return "Negated commands are not supported";
            case "PossibleMultipleCommand": return "Send one command at a time";
            case "LowSimilarity": return "Command not recognized";
            case "LowMargin": return "Ambiguous command";
            default: return "Command not validated";
        }
    }

    private static string DescribeIntent(IntentData intent)
    {
        string target = intent.target.Replace('_', ' ');
        switch (intent.action)
        {
            case "TURN_ON": return "turn on " + target;
            case "TURN_OFF": return "turn off " + target;
            case "OPEN": return "open " + target;
            case "CLOSE": return "close " + target;
            default: return target;
        }
    }

    [TextArea(2, 4)]
    public string testQuery =
        "Turn on the bedroom floor lamp";


    public bool ExecuteCommand(string query)
    {
        if (validator == null ||
            validator.recognizer == null ||
            !validator.recognizer.IsReady)
        {
            SetStatus(CommandStatus.Initializing, "Waiting for AI");
            Debug.LogWarning("AI system not ready!");
            return false;
        }

        if (robot == null || !robot.isActiveAndEnabled)
        {
            SetStatus(CommandStatus.Failed, "Failed: robot unavailable");
            Debug.LogWarning("Robot not available!");
            return false;
        }

        if (robot.IsBusy || Status == CommandStatus.Executing)
        {
            Debug.LogWarning(
                "Robot is already executing a command!"
            );

            return false;
        }

        var decision =
            validator.RecognizeAndValidate(query);

        LastQuery = query;
        LastDecision = decision;

        IntentData intent = decision.ExecutableIntent;

        if (intent == null)
        {
            SetStatus(CommandStatus.Rejected, "Rejected: " +
                DescribeRejection(System.Convert.ToString(decision.reason)));
            Debug.LogWarning(
                "COMMAND REJECTED\n" +
                "Query: " + query + "\n" +
                "Reason: " + decision.reason
            );

            return false;
        }

        Debug.Log(
            "COMMAND ACCEPTED\n" +
            "Intent: " + intent.id + "\n" +
            "Target: " + intent.target + "\n" +
            "Action: " + intent.action
        );

        SmartRoomTarget target =
            FindTarget(intent.target);

        if (target == null)
        {
            SetStatus(CommandStatus.Failed, "Failed: target unavailable");
            Debug.LogWarning(
                "Target unavailable: " + intent.target
            );

            return false;
        }

        if (target.interactionPoint == null &&
            target.alternateInteractionPoint == null)
        {
            SetStatus(CommandStatus.Failed, "Failed: interaction point missing");
            Debug.LogWarning(
                "Interaction point missing: " +
                intent.target
            );

            return false;
        }

        string description = DescribeIntent(intent);
        SetStatus(CommandStatus.Executing, "Executing: " + description);

        StartCoroutine(ExecuteWithPlanning(intent, target, description));
        return true;
    }

    // Door controllers are already connected to the existing On Open events.
    // No new references need to be assigned in the Inspector.
    private static DoorController GetDoorController(SmartRoomTarget target)
    {
        if (target == null || target.onOpen == null)
            return null;

        UnityEvent evt = target.onOpen;
        for (int i = 0; i < evt.GetPersistentEventCount(); i++)
        {
            if (evt.GetPersistentMethodName(i) != "Open" ||
                evt.GetPersistentListenerState(i) == UnityEventCallState.Off)
                continue;

            if (evt.GetPersistentTarget(i) is DoorController controller)
                return controller;
        }

        return null;
    }

    private NavMeshQueryFilter GetFilter(NavMeshAgent agent)
    {
        return new NavMeshQueryFilter
        {
            agentTypeID = agent.agentTypeID,
            areaMask = agent.areaMask
        };
    }

    // A partial path is not a reachable destination.
    private bool CanReach(Vector3 origin, Vector3 destination,
        NavMeshQueryFilter filter)
    {
        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(origin, destination, filter, path) ||
            path.status != NavMeshPathStatus.PathComplete)
            return false;

        Vector3[] corners = path.corners;
        float tolerance = Mathf.Max(0.01f, robot.arrivalTolerance);

        return corners.Length > 0 &&
            Vector3.Distance(corners[0], origin) <= tolerance &&
            Vector3.Distance(corners[corners.Length - 1], destination) <= tolerance;
    }

    private bool CanReachTarget(Vector3 origin, SmartRoomTarget target,
        NavMeshQueryFilter filter)
    {
        return (target.interactionPoint != null &&
            CanReach(origin, target.interactionPoint.position, filter)) ||
            (target.alternateInteractionPoint != null &&
            CanReach(origin, target.alternateInteractionPoint.position, filter));
    }

    private class SearchNode
    {
        public Vector3 position;
        public SmartRoomTarget firstDoor;
    }

    // Breadth-first search: each edge represents one hypothetical door opening.
    // Normal NavMesh connections cost zero. At most two sides per door are visited.
    // Only the first door is executed, then the route is recalculated in reality.
    private SmartRoomTarget FindNextDoor(Vector3 origin,
        SmartRoomTarget destination, NavMeshQueryFilter filter,
        HashSet<SmartRoomTarget> attempted)
    {
        var queue = new Queue<SearchNode>();
        var visited = new HashSet<Transform>();
        queue.Enqueue(new SearchNode { position = origin });

        while (queue.Count > 0)
        {
            SearchNode current = queue.Dequeue();

            if (CanReachTarget(current.position, destination, filter))
                return current.firstDoor;

            foreach (SmartRoomTarget door in targets)
            {
                if (door == null || door == destination || attempted.Contains(door) ||
                    door.interactionPoint == null ||
                    door.alternateInteractionPoint == null)
                    continue;

                DoorController controller = GetDoorController(door);
                if (controller == null || !controller.isActiveAndEnabled ||
                    controller.IsOpen || !controller.IsAtTarget)
                    continue;

                Transform outside = door.interactionPoint;
                Transform inside = door.alternateInteractionPoint;
                bool canReachOutside = CanReach(current.position, outside.position, filter);
                bool canReachInside = CanReach(current.position, inside.position, filter);

                // If both sides are already connected, opening this door is unnecessary.
                if (canReachOutside == canReachInside)
                    continue;

                Transform exit = canReachOutside ? inside : outside;
                if (!visited.Add(exit))
                    continue;

                queue.Enqueue(new SearchNode
                {
                    position = exit.position,
                    firstDoor = current.firstDoor != null ? current.firstDoor : door
                });
            }
        }

        return null;
    }

    private IEnumerator MoveAndWait(SmartRoomTarget target, Action<bool> completed)
    {
        bool finished = false;
        bool success = false;

        if (!robot.MoveToTarget(target, reached =>
        {
            success = reached;
            finished = true;
        }))
        {
            completed(false);
            yield break;
        }

        while (!finished && robot != null && robot.isActiveAndEnabled)
            yield return null;

        completed(finished && success);
    }

    private IEnumerator WaitForDoor(DoorController door, bool expectedOpen,
        Action<bool> completed)
    {
        float deadline = Time.time + doorRotationTimeout;
        while (door != null && door.isActiveAndEnabled &&
            door.IsOpen == expectedOpen && !door.IsAtTarget && Time.time < deadline)
            yield return null;

        if (door == null || !door.isActiveAndEnabled ||
            door.IsOpen != expectedOpen || !door.IsAtTarget)
        {
            completed(false);
            yield break;
        }

        // Let dynamic carving settle after the rotation has finished.
        float delay = navMeshUpdateDelay;
        foreach (NavMeshObstacle obstacle in door.GetComponentsInChildren<NavMeshObstacle>())
        {
            if (obstacle.carving && obstacle.carveOnlyStationary)
                delay = Mathf.Max(delay, obstacle.carvingTimeToStationary + 0.1f);
        }

        yield return new WaitForSeconds(delay);
        yield return null;
        yield return null;
        completed(door != null && door.isActiveAndEnabled &&
            door.IsOpen == expectedOpen && door.IsAtTarget);
    }

    private void FailCommand(string intentId, string reason)
    {
        SetStatus(CommandStatus.Failed, "Failed: " + reason);
        Debug.LogWarning("COMMAND FAILED | " + intentId + " | " + reason);
    }

    private IEnumerator ExecuteWithPlanning(IntentData intent,
        SmartRoomTarget target, string description)
    {
        NavMeshAgent agent = robot.GetComponent<NavMeshAgent>();
        if (agent == null || !agent.isOnNavMesh)
        {
            FailCommand(intent.id, "robot unavailable");
            yield break;
        }

        var attempted = new HashSet<SmartRoomTarget>();

        // The array is also the maximum number of opening attempts.
        while (true)
        {
            if (robot == null || !robot.isActiveAndEnabled ||
                agent == null || !agent.isOnNavMesh || target == null)
            {
                FailCommand(intent.id, "robot or target unavailable");
                yield break;
            }

            NavMeshQueryFilter filter = GetFilter(agent);
            if (CanReachTarget(agent.nextPosition, target, filter))
                break;

            SmartRoomTarget door = FindNextDoor(agent.nextPosition, target, filter, attempted);
            if (door == null || attempted.Count >= targets.Length)
            {
                FailCommand(intent.id, "destination unreachable");
                yield break;
            }

            attempted.Add(door);
            DoorController controller = GetDoorController(door);
            string doorName = door.targetId.Replace('_', ' ');
            SetStatus(CommandStatus.Executing, "Opening " + doorName + "...");
            Debug.Log("AUTO DOOR REQUIRED | " + door.targetId);

            bool reached = false;
            yield return MoveAndWait(door, result => reached = result);

            if (!reached || door == null || controller == null ||
                !door.ExecuteAction("OPEN"))
            {
                FailCommand(intent.id, "unable to open " + doorName);
                yield break;
            }

            bool opened = false;
            yield return WaitForDoor(controller, true, result => opened = result);
            if (!opened)
            {
                FailCommand(intent.id, "door opening incomplete");
                yield break;
            }

            // Confirm the two sides are connected on the real NavMesh before continuing.
            float deadline = Time.time + doorPassageTimeout;
            bool passageAvailable = false;
            while (door != null && controller != null &&
                controller.IsOpen && controller.IsAtTarget && Time.time < deadline)
            {
                if (door.interactionPoint != null && door.alternateInteractionPoint != null &&
                    CanReach(door.interactionPoint.position,
                        door.alternateInteractionPoint.position, filter))
                {
                    passageAvailable = true;
                    break;
                }
                yield return null;
            }

            if (!passageAvailable)
            {
                FailCommand(intent.id, "door passage blocked");
                yield break;
            }

            Debug.Log("AUTO DOOR OPENED | " + door.targetId);
        }

        SetStatus(CommandStatus.Executing, "Executing: " + description);
        bool arrived = false;
        yield return MoveAndWait(target, result => arrived = result);

        if (!arrived || target == null)
        {
            FailCommand(intent.id, "target not reached");
            yield break;
        }

        if (!target.ExecuteAction(intent.action))
        {
            FailCommand(intent.id, "action unavailable");
            yield break;
        }

        // Explicit OPEN/CLOSE commands also wait for the physical motion.
        if (intent.action == "OPEN" || intent.action == "CLOSE")
        {
            DoorController controller = GetDoorController(target);
            if (controller != null)
            {
                bool completed = false;
                yield return WaitForDoor(controller, intent.action == "OPEN",
                    result => completed = result);
                if (!completed)
                {
                    FailCommand(intent.id, "door movement incomplete");
                    yield break;
                }
            }
        }

        SetStatus(CommandStatus.Completed, "Completed: " + description);
        Debug.Log("COMMAND COMPLETED | " + intent.id);
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        if (Status == CommandStatus.Executing)
            SetStatus(CommandStatus.Failed, "Failed: command interrupted");
    }


    private void Update()
    {
        if (Status == CommandStatus.Initializing &&
            validator != null &&
            validator.recognizer != null &&
            validator.recognizer.IsReady)
        {
            SetStatus(CommandStatus.Ready, "Ready");
        }
    }


    private SmartRoomTarget FindTarget(string targetId)
    {
        SmartRoomTarget found = null;

        if (targets == null)
            return null;

        foreach (SmartRoomTarget target in targets)
        {
            if (target != null &&
                target.targetId == targetId)
            {
                if (found != null)
                {
                    Debug.LogError(
                        "Duplicate target: " + targetId
                    );

                    return null;
                }

                found = target;
            }
        }

        return found;
    }


    [ContextMenu("Execute Test Command")]
    public void ExecuteTestCommand()
    {
        if (!Application.isPlaying)
            return;

        ExecuteCommand(testQuery);
    }
}
