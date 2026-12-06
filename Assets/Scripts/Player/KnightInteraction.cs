using System;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class KnightInteraction : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float reach = 1.8f;
    [SerializeField, Range(0f, 180f)] private float arc = 100f;
    [SerializeField] private LayerMask layers = ~0;
    private InputAction interact;
    private Collider[] nearby = new Collider[16];
    private KnightInteractable target;

    private void Awake() => interact = InputSystem.actions.FindAction("Player/Interact", true);

    private void LateUpdate()
    {
        target = Time.timeScale > 0f ? FindTarget() : null;
        if (target != null && interact.WasPressedThisFrame())
            target.Interact(gameObject);
    }

    private KnightInteractable FindTarget()
    {
        Vector3 origin = transform.position + Vector3.up * 0.8f;
        int count;
        while ((count = Physics.OverlapSphereNonAlloc(origin, reach, nearby, layers,
                   QueryTriggerInteraction.Collide)) == nearby.Length)
            Array.Resize(ref nearby, nearby.Length * 2);

        KnightInteractable nearest = null;
        float best = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            Collider other = nearby[i];
            var item = other.GetComponentInParent<KnightInteractable>();
            if (item == null || !item.isActiveAndEnabled || item.transform.IsChildOf(transform)) continue;
            Vector3 offset = other.ClosestPointOnBounds(origin) - origin;
            float distance = offset.sqrMagnitude;
            offset.y = 0f;
            if (distance >= best || Vector3.Angle(transform.forward, offset) > arc * 0.5f) continue;
            nearest = item;
            best = distance;
        }
        return nearest;
    }

    private void OnGUI()
    {
        if (target == null || !target.isActiveAndEnabled) return;
        GUI.Box(new Rect((Screen.width - 240f) / 2f, Screen.height - 60f, 240f, 32f),
            "F / Cross (Xbox A)   " + target.Prompt);
    }
}
