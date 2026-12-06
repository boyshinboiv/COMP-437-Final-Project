using UnityEngine;
using UnityEngine.Events;

public sealed class DamageReceiver : MonoBehaviour
{
    [SerializeField, Min(1)] private int hitPoints = 5;
    [SerializeField] private UnityEvent onHit;
    [SerializeField] private UnityEvent onBlocked;
    [SerializeField] private UnityEvent onDefeated;
    private KnightCombat guard;

    public int HitPoints => hitPoints;

    private void Awake() => guard = GetComponent<KnightCombat>();

    // Supply the attacker's position, or a point toward the incoming projectile.
    public bool TakeHit(int amount, Vector3 sourcePosition)
    {
        if (!isActiveAndEnabled || amount <= 0 || hitPoints <= 0) return false;
        if (guard != null && guard.BlocksHitFrom(sourcePosition))
        {
            onBlocked?.Invoke();
            return false;
        }

        hitPoints = Mathf.Max(0, hitPoints - amount);
        onHit?.Invoke();
        if (hitPoints == 0) onDefeated?.Invoke();
        return true;
    }
}
