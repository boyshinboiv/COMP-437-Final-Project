using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public sealed class GiantSkeletonBoss : MonoBehaviour
{
    [SerializeField, Min(1)] private int limbHits = 5;
    [SerializeField, Min(1)] private int skullHits = 2;
    [SerializeField, Min(1)] private float arenaRadius = 8f;
    [SerializeField] private Animator animator;

    [SerializeField] private AudioClip bossHit;
    [SerializeField] private AudioClip bossDeath;
    private AudioSource bossAudio;

    private sealed class Side
    {
        public Transform fist, knee, foot;
        public GiantSkeletonPart arm, leg;
    }

    private enum Attack { None, Slam, Stomp }
    private readonly Side[] sides = { new Side(), new Side() };
    private GiantSkeletonPart skull;
    private Transform hips, head;
    private Renderer[] torso;
    private CharacterController body, knight;
    private DamageReceiver playerHealth;
    private Vector3 home;
    private Attack attack;
    private int activeSide, nextSide;
    private bool impacted;
    private float nextAttack, kneel, fall, stride;
    private readonly List<Mesh> meshes = new List<Mesh>();
    private readonly List<Collider> debris = new List<Collider>();
    private MaterialPropertyBlock properties;
    private static readonly int Speed = Animator.StringToHash("Speed");
    private int attackLayer;
    private bool pendingImpact, fistExposed;

    private bool Legless => sides[0].leg.Broken && sides[1].leg.Broken;
    private bool Exposed => Legless && sides[0].arm.Broken && sides[1].arm.Broken;

    private void Awake()
    {
        attackLayer = animator.GetLayerIndex("Boss Attacks");
        home = transform.position;
        body = GetComponent<CharacterController>();
        bossAudio = GetComponent<AudioSource>();
        properties = new MaterialPropertyBlock();
        var hierarchy = animator.GetComponentsInChildren<Transform>();
        var visuals = animator.GetComponentsInChildren<Renderer>();
        Transform Bone(string name) => hierarchy.First(t => t.name == name);
        Renderer Piece(string name) => visuals.First(r => r.name == "Skeleton_Warrior_" + name);
        hips = Bone("hips");
        head = Bone("head");
        for (int i = 0; i < sides.Length; i++)
        {
            var side = sides[i];
            string suffix = i == 0 ? ".l" : ".r";
            string label = i == 0 ? "Left" : "Right";
            side.fist = Bone("hand" + suffix);
            side.knee = Bone("lowerleg" + suffix);
            side.foot = Bone("foot" + suffix);
            side.arm = NewPart(label + " arm", limbHits, 0.55f, Piece("Arm" + label));
            side.leg = NewPart(label + " leg", limbHits, 0.54f, Piece("Leg" + label));
        }
        skull = NewPart("Skull", skullHits, 0.72f, Piece("Head"), Piece("Helmet"), Piece("Eyes"), Piece("Jaw"));
        torso = new[] { Piece("Body"), Piece("Cloak") };
    }

    private GiantSkeletonPart NewPart(string label, int hits, float radius, params Renderer[] visuals)
    {
        var target = new GameObject(label);
        target.transform.SetParent(transform, false);
        var part = target.AddComponent<GiantSkeletonPart>();
        part.Configure(this, visuals, hits, radius);
        return part;
    }

    private void Start()
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;
        knight = player.GetComponent<CharacterController>();
        playerHealth = player.GetComponent<DamageReceiver>();
    }

    private void Update()
    {
        animator.SetFloat(Speed, 0f);
        if (playerHealth == null || playerHealth.HitPoints == 0 || Exposed)
        {
            StopAttack();
            return;
        }
        if (attack != Attack.None)
        {
            if (animator.GetCurrentAnimatorStateInfo(attackLayer).normalizedTime < 1f) return;
            StopAttack();
            nextAttack = Time.time + 0.5f;
        }

        Vector3 delta = Vector3.ProjectOnPlane(knight.transform.position - transform.position, Vector3.up);
        if (delta.magnitude > arenaRadius + 4f) return;
        if (delta.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(delta), 95f * Time.deltaTime);

        bool stomp = sides[0].arm.Broken && sides[1].arm.Broken;
        if (delta.magnitude <= (stomp ? 2.6f : 3.8f))
        {
            if (Time.time < nextAttack || Vector3.Angle(transform.forward, delta) > 24f) return;
            activeSide = nextSide;
            if ((stomp ? sides[activeSide].leg : sides[activeSide].arm).Broken) activeSide = 1 - activeSide;
            nextSide = 1 - activeSide;
            if (attackLayer < 0) return;
            attack = stomp ? Attack.Stomp : Attack.Slam;
            string move = stomp ? "Stomp" : Legless ? "KneelingSlam" : "Slam";
            string clip = move + (activeSide == 0 ? "Left" : "Right");
            animator.SetLayerWeight(attackLayer, 1f);
            animator.Play("Boss Attacks." + clip, attackLayer, 0f);
            impacted = false;
        }
        else if (!Legless)
        {
            bool limp = sides[0].leg.Broken || sides[1].leg.Broken;
            stride += Time.deltaTime * 6f;
            float speed = limp ? 1.1f + 0.45f * Mathf.Sin(stride) : 2.1f;
            Vector3 destination = home + Vector3.ClampMagnitude(knight.transform.position - home, arenaRadius);
            Vector3 next = Vector3.MoveTowards(transform.position, destination, speed * Time.deltaTime);
            if ((next - transform.position).sqrMagnitude > 0.00001f)
            {
                body.Move(Vector3.ProjectOnPlane(next - transform.position, Vector3.up) + Vector3.down * Time.deltaTime);
                animator.SetFloat(Speed, limp ? 0.35f : 0.55f);
            }
        }
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        kneel = Mathf.MoveTowards(kneel, Legless ? 1f : 0f, dt * 2.2f);
        fall = Mathf.MoveTowards(fall, Exposed ? 1f : 0f, dt * 1.5f);
        var model = animator.transform;
        model.localPosition = Vector3.zero;
        float lean = sides[0].leg.Broken == sides[1].leg.Broken ? 0f :
            (sides[0].leg.Broken ? 1f : -1f) * (8f + 3f * Mathf.Sin(stride));
        model.localRotation = Quaternion.Euler(fall * 83f, 0f, lean);
        float floor = transform.position.y;
        model.position += Vector3.up * ((floor + 0.7f - hips.position.y) * kneel);
        model.position += Vector3.up * ((floor + 0.75f - head.position.y) * fall);

        if (pendingImpact)
        {
            pendingImpact = false;
            var side = sides[activeSide];
            Vector3 contact = attack == Attack.Slam ? side.fist.position : side.foot.position;
            if (playerHealth != null && playerHealth.HitPoints > 0 &&
                Vector3.Distance(knight.transform.position + Vector3.up * 0.6f, contact) <= 1.6f)
                playerHealth.TakeHit(1, transform.position);
        }

        for (int i = 0; i < sides.Length; i++)
        {
            var limb = sides[i];
            limb.leg.Place(Vector3.Lerp(limb.foot.position, limb.knee.position, 0.44f), true);
            limb.arm.Place(limb.fist.position, attack == Attack.Slam && i == activeSide && fistExposed);
        }
        skull.Place(head.position, Exposed && fall >= 0.95f);
    }

    internal void Impact()
    {
        if (attack == Attack.None || impacted) return;
        impacted = true;
        pendingImpact = true;
        fistExposed = attack == Attack.Slam;
    }

    internal void Recover() => fistExposed = false;

    private void StopAttack()
    {
        if (attack == Attack.None) return;
        attack = Attack.None;
        pendingImpact = fistExposed = false;
        if (attackLayer >= 0) animator.SetLayerWeight(attackLayer, 0f);
    }

    internal Renderer Scatter(Renderer source, Vector3 attacker)
    {
        Vector3 away = Vector3.ProjectOnPlane(source.bounds.center - attacker, Vector3.up).normalized;
        if (away.sqrMagnitude < 0.01f) away = transform.forward;
        var piece = SkeletonDebris.Scatter(source, transform, away, 4f, knight, debris, meshes, properties);
        if (debris.Count > 0 && body.enabled) Physics.IgnoreCollision(debris[debris.Count - 1], body);
        return piece;
    }

    internal void PlayHitSound(GiantSkeletonPart part)
    {
        bool defeated = part == skull && part.Broken;
        AudioClip clip = defeated ? bossDeath : bossHit;

        if (bossAudio != null && clip != null)
            bossAudio.PlayOneShot(clip);
    }

    public bool IsDefeated => skull != null && skull.Broken;

    internal void PartBroken(GiantSkeletonPart part, Vector3 attacker)
    {
        

        if (part == skull)
        {
            body.enabled = false;
            foreach (var piece in torso) Scatter(piece, attacker);
            animator.enabled = false;
            enabled = false;
            if (knight != null) knight.GetComponent<KnightLife>()?.EnemyDefeated();
        }
        else if ((part == sides[activeSide].arm && attack == Attack.Slam) ||
                 (part == sides[activeSide].leg && attack == Attack.Stomp) || Exposed)
        {
            StopAttack();
            nextAttack = Time.time + 0.7f;
        }
    }

    private void OnDestroy()
    {
        SkeletonDebris.CleanUp(debris, meshes);
    }
}
