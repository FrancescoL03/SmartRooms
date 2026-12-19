using UnityEngine;
using UnityEngine.AI;

public class RobotAnimationController : MonoBehaviour
{
    [SerializeField] private NavMeshAgent agent;
    [SerializeField] private Animator animator;

    [SerializeField] private float movementThreshold = 0.05f;

    private void Update()
    {
        bool isMoving = agent.velocity.magnitude > movementThreshold;

        animator.SetBool("IsMoving", isMoving);
    }
}