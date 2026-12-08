using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[RequireComponent(typeof(DamageReceiver))]
public sealed class KnightLife : MonoBehaviour
{
    private DamageReceiver health;
    private Renderer[] visuals;
    private MaterialPropertyBlock[] original;
    private MaterialPropertyBlock tint;
    private Canvas canvas;
    private KnightHeart[] hearts;
    private bool tinted, retrying;
    private float hitTime;

    private void Awake()
    {
        health = GetComponent<DamageReceiver>();
        visuals = GetComponentsInChildren<Renderer>();
        tint = new MaterialPropertyBlock();
        original = new MaterialPropertyBlock[visuals.Length];
        for (int i = 0; i < visuals.Length; i++)
        {
            original[i] = new MaterialPropertyBlock();
            visuals[i].GetPropertyBlock(original[i]);
        }
    }

    private void OnEnable() => health.Hurt += OnHurt;
    private void OnDisable()
    {
        health.Hurt -= OnHurt;
        SetTint(false);
    }

    private void Start()
    {
        var hud = new GameObject("Knight HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        hud.transform.SetParent(transform, false);
        canvas = hud.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = hud.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 0.5f;
        hearts = new KnightHeart[health.MaxHitPoints];
        for (int i = 0; i < hearts.Length; i++)
        {
            var slot = MakeRect("Heart " + (i + 1), hud.transform, Vector2.one,
                new Vector2(-38f - (hearts.Length - i - 1) * 41f, -36f), new Vector2(38f, 38f));
            hearts[i] = slot.gameObject.AddComponent<KnightHeart>();
            hearts[i].raycastTarget = false;
        }
    }

    private void Update()
    {
        for (int i = 0; i < hearts.Length; i++) hearts[i].Full = i < health.HitPoints;
        SetTint(health.InGracePeriod && Mathf.FloorToInt((Time.time - hitTime) / 0.085f) % 2 == 0);
    }

    private void OnHurt()
    {
        hitTime = Time.time;
        SetTint(true);
        if (health.HitPoints > 0) return;
        GetComponent<KnightMovement>().enabled = false;
        GetComponent<KnightCombat>().enabled = false;
        GetComponent<KnightInteraction>().enabled = false;
        GetComponent<CharacterController>().enabled = false;
        StartCoroutine(Fall());
    }

    private void SetTint(bool active)
    {
        if (active == tinted) return;
        tinted = active;
        var red = new Color(1f, 0.12f, 0.12f);
        for (int i = 0; i < visuals.Length; i++)
        {
            if (active)
            {
                visuals[i].GetPropertyBlock(tint);
                tint.SetColor("_BaseColor", red);
                tint.SetColor("_Color", red);
                visuals[i].SetPropertyBlock(tint);
            }
            else visuals[i].SetPropertyBlock(original[i].isEmpty ? null : original[i]);
        }
    }

    private IEnumerator Fall()
    {
        var rig = GetComponentInChildren<Animator>();
        rig.enabled = false;
        Transform model = rig.transform;
        Quaternion standing = model.rotation;
        Vector3 feet = model.position;
        Vector3 away = Vector3.ProjectOnPlane(transform.position - health.LastHitSource, Vector3.up).normalized;
        if (away.sqrMagnitude < 0.01f) away = -transform.forward;
        Quaternion fallen = Quaternion.AngleAxis(86f, Vector3.Cross(Vector3.up, away)) * standing;
        float t = 0f;
        while (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / 0.55f);
            model.rotation = Quaternion.Slerp(standing, fallen, t * t);
            model.position = feet + Vector3.up * (0.18f * t);
            yield return null;
        }
        ShowRetry();
    }

    private void ShowRetry()
    {
        if (EventSystem.current == null)
        {
            var events = new GameObject("Retry Input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(canvas.transform, false);
        }
        var rect = MakeRect("Retry", canvas.transform, new Vector2(0.5f, 0.32f), Vector2.zero, new Vector2(178f, 52f));
        var background = rect.gameObject.AddComponent<Image>();
        background.color = new Color32(58, 38, 47, 248);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        var label = MakeRect("Label", rect, Vector2.one * 0.5f, Vector2.zero, rect.sizeDelta).gameObject.AddComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.text = "Retry";
        label.fontSize = 26;
        label.alignment = TextAnchor.MiddleCenter;
        label.raycastTarget = false;
        button.onClick.AddListener(Retry);
        EventSystem.current.SetSelectedGameObject(rect.gameObject);
    }

    private void Retry()
    {
        if (retrying) return;
        retrying = true;
        SceneManager.LoadScene(gameObject.scene.buildIndex);
    }

    private static RectTransform MakeRect(string label, Transform parent, Vector2 anchor, Vector2 offset, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(label, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.anchoredPosition = offset;
        rect.sizeDelta = size;
        return rect;
    }
}
