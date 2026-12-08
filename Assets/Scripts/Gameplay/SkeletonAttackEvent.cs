using UnityEngine;

// Animation events are delivered to the GameObject with the Animator.
public sealed class SkeletonAttackEvent : MonoBehaviour
{
    public void SlamImpact() => GetComponentInParent<SkeletonEnemy>().ResolveSlam();
}
