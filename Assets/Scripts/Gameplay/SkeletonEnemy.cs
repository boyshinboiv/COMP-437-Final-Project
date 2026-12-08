using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(NavMeshAgent), typeof(CharacterController), typeof(DamageReceiver))]
public sealed class SkeletonEnemy : MonoBehaviour
{
    [Tooltip("Waypoints in local space, relative to the placed skeleton's starting pose.")]
    [SerializeField] private Vector3[] patrolRoute = { Vector3.right * 2f, Vector3.zero };
    [SerializeField, Min(0.1f)] private float patrolSpeed = 1.4f;
    [SerializeField, Min(0.1f)] private float chaseSpeed = 3.2f;
    [SerializeField, Min(1f)] private float sightRange = 8f;
    [SerializeField, Range(0, 360)] private float sightAngle = 150f;
    [SerializeField, Min(0.5f)] private float attackReach = 1.65f;
    [SerializeField] private Animator animator;
    [SerializeField, Min(0f)] private float scatterSpeed = 3.2f;
    [SerializeField, Min(0f)] private float flashDuration = 0.13f;

    [SerializeField] private AudioClip skeletonHit;
    [SerializeField] private AudioClip skeletonDeath;
    private AudioSource skeletonAudio;

    private enum Phase { Moving, Swing, Recoil }
    private Phase phase;
    private NavMeshAgent agent;
    private CharacterController body;
    private DamageReceiver health;
    private Renderer[] visuals;
    private MaterialPropertyBlock[] originalColors;
    private MaterialPropertyBlock tint;
    private Coroutine flash;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private KnightCombat knight;
    private DamageReceiver targetHealth;
    private Vector3[] waypoints;
    private int waypoint;
    private bool alerted, struck;
    private float started, nextPlan;
    private int attackLayer;
    private static readonly int Speed = Animator.StringToHash("Speed");
    private const float RecoilTime = 0.26f;

    private void Awake()
    {
        tint = new MaterialPropertyBlock();
        agent = GetComponent<NavMeshAgent>();
        body = GetComponent<CharacterController>();
        health = GetComponent<DamageReceiver>();
        skeletonAudio = GetComponent<AudioSource>();
        visuals = GetComponentsInChildren<Renderer>();
        originalColors = new MaterialPropertyBlock[visuals.Length];
        for (int i = 0; i < visuals.Length; i++)
        {
            originalColors[i] = new MaterialPropertyBlock();
            visuals[i].GetPropertyBlock(originalColors[i]);
        }
    }

    private void Start()
    {
        waypoints = new Vector3[patrolRoute.Length];
        for (int i = 0; i < waypoints.Length; i++)
            waypoints[i] = transform.TransformPoint(patrolRoute[i]);

        attackLayer = animator.GetLayerIndex("Overhead Attack");

        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            knight = player.GetComponent<KnightCombat>();
            targetHealth = player.GetComponent<DamageReceiver>();
        }

        // Level maps use physics colliders. Share one navigation surface per scene.
        if (!NavMesh.SamplePosition(transform.position, out var spawn, 2f, NavMesh.AllAreas))
        {
            NavMeshSurface surface = NavMeshSurface.activeSurfaces.Find(s => s.gameObject.scene == gameObject.scene);
            if (surface == null)
            {
                var host = new GameObject("Skeleton Navigation");
                SceneManager.MoveGameObjectToScene(host, gameObject.scene);
                surface = host.AddComponent<NavMeshSurface>();
                surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            }
            if (surface.navMeshData == null) surface.BuildNavMesh();
            if (!NavMesh.SamplePosition(transform.position, out spawn, 2f, NavMesh.AllAreas))
            {
                Debug.LogWarning("Place this skeleton on walkable ground.", this);
                enabled = false;
                return;
            }
        }
        transform.position = spawn.position;
        agent.updatePosition = false;
        agent.enabled = true;
        agent.updateRotation = false;
    }

    private void Update()
    {
        // The agent plans each step. The controller sweeps it against the knight and walls.
        body.Move(agent.nextPosition - transform.position);
        agent.nextPosition = transform.position;
        float elapsed = Time.time - started;
        if (targetHealth != null && targetHealth.HitPoints == 0)
        {
            if (agent.hasPath) agent.ResetPath();
            animator.SetLayerWeight(attackLayer, 0f);
            animator.SetFloat(Speed, 0f);
            enabled = false;
            return;
        }
        if (phase == Phase.Recoil && elapsed < RecoilTime)
        {
            agent.Move(-transform.forward * (0.1f / RecoilTime) * Time.deltaTime);
            return;
        }
        if (phase == Phase.Swing && animator.GetCurrentAnimatorStateInfo(attackLayer).normalizedTime < 1f) return;
        if (phase != Phase.Moving) animator.SetLayerWeight(attackLayer, 0f);
        phase = Phase.Moving;

        if (Time.time >= nextPlan)
        {
            nextPlan = Time.time + 0.15f;
            if (!alerted && knight != null)
            {
                Vector3 delta = knight.transform.position - transform.position;
                alerted = delta.magnitude <= sightRange && Vector3.Angle(transform.forward, delta) <= sightAngle * 0.5f && CanSeePlayer();
            }

            if (alerted && knight != null)
            {
                Vector3 delta = knight.transform.position - transform.position;
                if (delta.magnitude <= attackReach && CanSeePlayer())
                {
                    agent.ResetPath();
                    Face(delta);
                    if (WithinStrike())
                    {
                        phase = Phase.Swing;
                        animator.SetLayerWeight(attackLayer, 1f);
                        animator.Play("Overhead Attack.OverheadSlam", attackLayer, 0f);
                        struck = false;
                        started = Time.time;
                        animator.SetFloat(Speed, 0f);
                    }
                    return;
                }
                agent.speed = chaseSpeed;
                agent.SetDestination(knight.transform.position);
            }
            else if (waypoints.Length > 0)
            {
                if (Vector3.ProjectOnPlane(waypoints[waypoint] - transform.position, Vector3.up).magnitude < 0.4f)
                    waypoint = (waypoint + 1) % waypoints.Length;
                agent.speed = patrolSpeed;
                agent.SetDestination(waypoints[waypoint]);
            }
        }
        Vector3 facing = alerted && knight != null && !agent.hasPath ? knight.transform.position - transform.position : agent.desiredVelocity;
        Face(facing);
        animator.SetFloat(Speed, Mathf.Clamp01(agent.velocity.magnitude / chaseSpeed), 0.08f, Time.deltaTime);
    }

    private void Face(Vector3 direction)
    {
        direction.y = 0;
        if (direction.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 480f * Time.deltaTime);
    }

    private bool CanSeePlayer()
    {
        Vector3 eye = transform.position + Vector3.up;
        Vector3 ray = knight.transform.position + Vector3.up - eye;
        return !Physics.Raycast(eye, ray, out var hit, ray.magnitude, ~0, QueryTriggerInteraction.Ignore)
            || hit.transform.IsChildOf(knight.transform);
    }

    private bool WithinStrike()
    {
        if (knight == null || targetHealth == null) return false;
        Vector3 delta = knight.transform.position - transform.position;
        return delta.magnitude <= attackReach + 0.15f && Vector3.Angle(transform.forward, delta) < 55f && CanSeePlayer();
    }

    // Called by the impact event on the editable OverheadSlam clip.
    public void ResolveSlam()
    {
        if (!isActiveAndEnabled || phase != Phase.Swing || struck) return;
        struck = true;
        if (!WithinStrike() || targetHealth.HitPoints == 0) return;
        bool blocked = knight.BlocksHitFrom(transform.position);
        targetHealth.TakeHit(1, transform.position);
        if (blocked)
        {
            phase = Phase.Recoil;
            started = Time.time;
        }
    }

    public void AlertOnHit()
    {
        alerted = true;
        if (health.HitPoints > 0 && skeletonAudio != null && skeletonHit != null)
            skeletonAudio.PlayOneShot(skeletonHit);
        if (flash != null) StopCoroutine(flash);
        SetHurtTint(true);
        flash = StartCoroutine(ClearFlash());
    }

    private IEnumerator ClearFlash()
    {
        yield return new WaitForSeconds(flashDuration);
        SetHurtTint(false);
        flash = null;
    }

    private void SetHurtTint(bool hurt)
    {
        var red = new Color(1f, 0.12f, 0.12f);
        for (int i = 0; i < visuals.Length; i++)
        {
            if (!hurt)
            {
                visuals[i].SetPropertyBlock(originalColors[i].isEmpty ? null : originalColors[i]);
                continue;
            }
            visuals[i].GetPropertyBlock(tint);
            tint.SetColor(BaseColor, red);
            tint.SetColor(ColorId, red);
            visuals[i].SetPropertyBlock(tint);
        }
    }

    public bool IsDefeated => health != null && health.HitPoints == 0;

    public void Collapse()
    {
        if (skeletonDeath != null)
            AudioSource.PlayClipAtPoint(skeletonDeath, transform.position);
        enabled = false;
        agent.enabled = false;
        body.enabled = false;
        animator.enabled = false;

        Vector3 away = Vector3.ProjectOnPlane(transform.position - health.LastHitSource, Vector3.up);
        away = away.sqrMagnitude > 0.0001f ? away.normalized : -transform.forward;

        Collider playerBody = knight != null ? knight.GetComponent<CharacterController>() : null;
        for (int i = 0; i < visuals.Length; i++)
        {
            Renderer source = visuals[i];
            if (!source.enabled) continue;

            visuals[i] = SkeletonDebris.Scatter(source, transform, away, scatterSpeed, playerBody, otherPieces, fallenMeshes, tint);
        }
        if (knight != null) knight.GetComponent<KnightLife>()?.EnemyDefeated();
    }

    private readonly List<Collider> otherPieces = new List<Collider>();
    private readonly List<Mesh> fallenMeshes = new List<Mesh>();
    private void OnDestroy()
    {
        SkeletonDebris.CleanUp(otherPieces, fallenMeshes);
    }

    private void OnDrawGizmosSelected()
    {
        if (patrolRoute == null || patrolRoute.Length == 0) return;
        Gizmos.color = Color.cyan;
        for (int i = 0; i < patrolRoute.Length; i++)
        {
            Vector3[] points = waypoints;
            Vector3 a = points == null ? transform.TransformPoint(patrolRoute[i]) : points[i];
            int next = (i + 1) % patrolRoute.Length;
            Vector3 b = points == null ? transform.TransformPoint(patrolRoute[next]) : points[next];
            Gizmos.DrawLine(a, b);
            Gizmos.DrawWireSphere(a, 0.12f);
        }
    }
}
