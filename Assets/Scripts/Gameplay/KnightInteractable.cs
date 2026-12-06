using UnityEngine;
using UnityEngine.Events;

[DisallowMultipleComponent]
public sealed class KnightInteractable : MonoBehaviour
{
    [SerializeField] private string prompt = "Interact";
    [SerializeField] private UnityEvent<GameObject> onInteract;

    public string Prompt => prompt;

    public void Interact(GameObject player)
    {
        if (isActiveAndEnabled) onInteract?.Invoke(player);
    }
}
