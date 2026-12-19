using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

[RequireComponent(typeof(NavMeshAgent), typeof(LineRenderer))]
public class RobotPathVisualizer : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Material pathMaterial;
    [SerializeField] private TMP_Text toggleLabel;

    [Header("Appearance")]
    [SerializeField, Min(0.005f)] private float pathWidth = 0.045f;
    [SerializeField, Min(0f)] private float heightOffset = 0.05f;
    [SerializeField, Min(0.02f)] private float refreshInterval = 0.05f;

    private NavMeshAgent agent;
    private LineRenderer line;
    private bool showPath;
    private float nextRefresh;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        line = GetComponent<LineRenderer>();

        line.useWorldSpace = true;
        line.loop = false;
        line.alignment = LineAlignment.View;
        line.widthMultiplier = pathWidth;
        line.widthCurve = AnimationCurve.Constant(0f, 1f, 1f);
        line.numCornerVertices = 4;
        line.numCapVertices = 4;
        line.startColor = Color.white;
        line.endColor = Color.white;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;

        if (pathMaterial != null)
            line.sharedMaterial = pathMaterial;
        else
            Debug.LogWarning("RobotPathVisualizer: assign a Path Material in the Inspector.", this);

        showPath = false;
        UpdateButtonLabel();
        ClearPath();
    }

    public void TogglePath()
    {
        showPath = !showPath;
        UpdateButtonLabel();
        nextRefresh = 0f;

        if (!showPath)
            ClearPath();
    }

    private void LateUpdate()
    {
        // Never show an outdated, partial, or already completed path.
        if (!showPath || pathMaterial == null || !agent.isActiveAndEnabled ||
            !agent.isOnNavMesh || agent.isStopped || agent.pathPending ||
            !agent.hasPath || agent.pathStatus != NavMeshPathStatus.PathComplete)
        {
            ClearPath();
            return;
        }

        // Reading the current path does not calculate a new path.
        if (Time.unscaledTime < nextRefresh)
            return;

        nextRefresh = Time.unscaledTime + refreshInterval;
        Vector3[] corners = agent.path.corners;

        if (corners.Length < 2)
        {
            ClearPath();
            return;
        }

        // Lift the line slightly above the navigation surface to avoid z-fighting.
        for (int i = 0; i < corners.Length; i++)
            corners[i] += Vector3.up * heightOffset;

        line.widthMultiplier = pathWidth;
        line.positionCount = corners.Length;
        line.SetPositions(corners);
        line.enabled = true;
    }

    private void ClearPath()
    {
        if (line == null)
            return;

        line.enabled = false;
        line.positionCount = 0;
    }

    private void UpdateButtonLabel()
    {
        if (toggleLabel != null)
            toggleLabel.text = showPath ? "Hide Path" : "Show Path";
    }

    private void OnDisable()
    {
        ClearPath();
    }
}
