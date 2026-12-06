using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController), typeof(KnightCombat))]
public sealed class KnightMovement : MonoBehaviour
{
    [SerializeField, Min(0f)] private float moveSpeed = 4f;
    [SerializeField, Min(0f)] private float turnSpeed = 720f;
    [SerializeField] private Animator animator;

    private static readonly int Speed = Animator.StringToHash("Speed");
    private CharacterController controller;
    private InputAction move;
    private Camera view;
    private KnightCombat combat;
    private Vector3 spawnPosition;
    private float verticalSpeed;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        combat = GetComponent<KnightCombat>();
        move = InputSystem.actions.FindAction("Player/Move", true);
        spawnPosition = transform.position;
    }

    private void Start()
    {
        view = Camera.main;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        Vector2 input = Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f);
        float yaw = view != null ? view.transform.eulerAngles.y : 0f;
        Vector3 direction = Quaternion.Euler(0f, yaw, 0f) * new Vector3(input.x, 0f, input.y);

        combat.UpdateFacingAndAttack(direction, yaw, view, turnSpeed, dt);
        combat.UpdatePose();
        float speedScale = combat.IsBlocking ? 0.5f : 1f;

        verticalSpeed = controller.isGrounded ? -2f : verticalSpeed + Physics.gravity.y * dt;
        controller.Move((direction * (moveSpeed * speedScale) + Vector3.up * verticalSpeed) * dt);
        animator.SetFloat(Speed, input.magnitude * speedScale, 0.08f, dt);

        // Return to this level's starting point if the knight walks off the floor.
        if (transform.position.y < spawnPosition.y - 10f)
        {
            controller.enabled = false;
            transform.position = spawnPosition;
            controller.enabled = true;
            verticalSpeed = 0f;
        }
    }
}
