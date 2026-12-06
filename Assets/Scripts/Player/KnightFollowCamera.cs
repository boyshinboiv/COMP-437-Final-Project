using UnityEngine;

[RequireComponent(typeof(Camera))]
public sealed class KnightFollowCamera : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 offset = new Vector3(0f, 8f, -4.5f);
    [SerializeField] private float lookHeight = 0.8f;

    private void LateUpdate()
    {
        if (target == null) return;

        Vector3 position = target.position + offset;
        Vector3 focus = target.position + Vector3.up * lookHeight;
        transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
    }
}
