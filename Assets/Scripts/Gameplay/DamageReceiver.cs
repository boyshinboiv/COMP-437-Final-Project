using UnityEngine;
using UnityEngine.Events;

public sealed class DamageReceiver : MonoBehaviour
{
    [SerializeField, Min(1)] private int hitPoints = 5;
    [SerializeField] private UnityEvent onHit;
    [SerializeField] private UnityEvent onBlocked;
    [SerializeField] private UnityEvent onDefeated;
    [SerializeField, Min(0f)] private float gracePeriod;
    private float protectedUntil;
    private KnightCombat guard;

    public int MaxHitPoints { get; private set; }
    public bool InGracePeriod => Time.time < protectedUntil;
    public event System.Action Hurt;

    public void Heal(int amount)
    {
        if (amount > 0 && hitPoints > 0)
            hitPoints += Mathf.Min(amount, MaxHitPoints - hitPoints);
    }

    public int HitPoints => hitPoints;
    public Vector3 LastHitSource { get; private set; }

    private void Awake()
    {
        guard = GetComponent<KnightCombat>();
        MaxHitPoints = hitPoints;
    }

    // Supply the attacker's position, or a point toward the incoming projectile.
    public bool TakeHit(int amount, Vector3 sourcePosition)
    {
        if (!isActiveAndEnabled || amount <= 0 || hitPoints <= 0) return false;
        if (guard != null && guard.BlocksHitFrom(sourcePosition))
        {
            onBlocked?.Invoke();
            return false;
        }

        if (InGracePeriod) return false;
        protectedUntil = Time.time + gracePeriod;
        LastHitSource = sourcePosition;
        hitPoints = Mathf.Max(0, hitPoints - amount);
        onHit?.Invoke();
        Hurt?.Invoke();
        if (hitPoints == 0) onDefeated?.Invoke();
        return true;
    }
}
