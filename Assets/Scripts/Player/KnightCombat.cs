using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class KnightCombat : MonoBehaviour
{
    [SerializeField, Range(0f, 360f)] private float blockArc = 120f;
    [SerializeField, Min(0.1f)] private float swingDuration = 0.45f;
    [SerializeField, Min(0.1f)] private float swordReach = 1.65f;
    [SerializeField, Min(1)] private int swordDamage = 1;
    [SerializeField] private Animator animator;

    [SerializeField] private AudioSource combatAudio;
    [SerializeField] private AudioClip swordSwing;

    private InputAction attack;
    private InputAction block;
    private float swingStarted;
    private bool swinging;
    private bool hitChecked;
    private readonly HashSet<DamageReceiver> struck = new HashSet<DamageReceiver>();
    private int swordLayer;
    private int shieldLayer;
    private static readonly int SwingProgress = Animator.StringToHash("SwingProgress");

    public bool IsBlocking => isActiveAndEnabled && !swinging && block != null && block.IsPressed();

    private void Awake()
    {
        attack = InputSystem.actions.FindAction("Player/Attack", true);
        block = InputSystem.actions.FindAction("Player/Block", true);
        swordLayer = animator.GetLayerIndex("Sword Arm");
        shieldLayer = animator.GetLayerIndex("Shield Arm");
    }

    private void OnDisable()
    {
        swinging = false;
        if (animator != null && animator.isInitialized) UpdatePose();
    }

    public void UpdateFacingAndAttack(Vector3 movement, float cameraYaw, Camera view, float turnSpeed, float dt)
    {
        if (!isActiveAndEnabled || dt <= 0f) return;

        if (swinging)
        {
            float progress = (Time.time - swingStarted) / swingDuration;
            if (!hitChecked && progress >= 0.4f)
            {
                Strike();
                hitChecked = true;
            }
            if (progress < 1f) return;
            swinging = false;
        }

        bool startSwing = attack.WasPressedThisFrame();
        bool mouseAim = (startSwing && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            || (IsBlocking && block.activeControl?.device is Mouse);
        Vector3 facing = movement;
        Vector2 stick = Gamepad.current?.rightStick.ReadValue() ?? Vector2.zero;

        if (mouseAim && view != null && Mouse.current != null)
        {
            var plane = new Plane(Vector3.up, transform.position);
            Ray ray = view.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (plane.Raycast(ray, out float distance))
                facing = ray.GetPoint(distance) - transform.position;
        }
        else if (stick.sqrMagnitude > 0.0001f)
        {
            // The Input System has already applied the stick dead zone.
            facing = Quaternion.Euler(0f, cameraYaw, 0f) * new Vector3(stick.x, 0f, stick.y);
        }

        facing.y = 0f;
        if (facing.sqrMagnitude > 0.0001f)
        {
            Quaternion desired = Quaternion.LookRotation(facing);
            transform.rotation = startSwing ? desired :
                Quaternion.RotateTowards(transform.rotation, desired, turnSpeed * dt);
        }

        if (startSwing)
        {
            swinging = true;
            hitChecked = false;
            swingStarted = Time.time;

            if (combatAudio != null && swordSwing != null)
                combatAudio.PlayOneShot(swordSwing);
        }
    }

    public bool BlocksHitFrom(Vector3 source)
    {
        Vector3 direction = Vector3.ProjectOnPlane(source - transform.position, Vector3.up);
        return IsBlocking && direction.sqrMagnitude > 0.000001f &&
            Vector3.Angle(transform.forward, direction) <= blockArc * 0.5f;
    }

    private void Strike()
    {
        Vector3 center = transform.position + Vector3.up * 0.9f;
        struck.Clear();
        Physics.SyncTransforms();
        GiantSkeletonPart closestPart = null;
        float bestDistance = float.PositiveInfinity;
        foreach (var other in Physics.OverlapSphere(center, swordReach, ~0, QueryTriggerInteraction.Collide))
        {
            if (other.TryGetComponent<GiantSkeletonPart>(out var part))
            {
                Vector3 contact = other.ClosestPoint(center) - center;
                Vector3 horizontal = Vector3.ProjectOnPlane(contact, Vector3.up);
                if (horizontal.sqrMagnitude > 0.0001f && Vector3.Angle(transform.forward, horizontal) > 60f) continue;
                float distance = (part.transform.position - (center + transform.forward * 0.85f)).sqrMagnitude;
                if (distance < bestDistance)
                {
                    closestPart = part;
                    bestDistance = distance;
                }
                continue;
            }
            var receiver = other.GetComponentInParent<DamageReceiver>();
            if (receiver == null || receiver.transform.IsChildOf(transform) || struck.Contains(receiver)) continue;

            Vector3 toHit = other.ClosestPointOnBounds(center) - center;
            toHit.y = 0f;
            if (toHit.sqrMagnitude > 0.0001f && Vector3.Angle(transform.forward, toHit) > 60f) continue;

            struck.Add(receiver);
            receiver.TakeHit(swordDamage, transform.position);
        }
        if (closestPart != null) closestPart.Hit(swordDamage, transform.position);
    }

    public void UpdatePose()
    {
        if (swordLayer >= 0)
        {
            animator.SetLayerWeight(swordLayer, swinging ? 1f : 0f);
            if (swinging)
                animator.SetFloat(SwingProgress, Mathf.Clamp01((Time.time - swingStarted) / swingDuration));
        }
        if (shieldLayer >= 0)
            animator.SetLayerWeight(shieldLayer, IsBlocking ? 1f : 0f);
    }
}
