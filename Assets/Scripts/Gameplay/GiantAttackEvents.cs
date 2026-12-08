using UnityEngine;

public sealed class GiantAttackEvents : MonoBehaviour
{
    public void BossImpact() => GetComponentInParent<GiantSkeletonBoss>().Impact();
    public void BossRecover() => GetComponentInParent<GiantSkeletonBoss>().Recover();
}
