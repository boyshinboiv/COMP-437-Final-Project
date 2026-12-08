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
    [SerializeField] private Canvas canvas;
    private bool ownsCanvas;
    private KnightHeart[] hearts;
    private bool tinted, retrying;
    private bool checkVictory, won;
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
        if (canvas != null)
        {
            hearts = canvas.GetComponentsInChildren<KnightHeart>();
            return;
        }
        var hud = new GameObject("Knight HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        SceneManager.MoveGameObjectToScene(hud, gameObject.scene);
        ownsCanvas = true;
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

    private void OnDestroy()
    {
        if (ownsCanvas && canvas != null) Destroy(canvas.gameObject);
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
        DisableControls();
        StartCoroutine(Fall());
    }

    internal void EnemyDefeated() => checkVictory = true;

    private void LateUpdate()
    {
        if (!checkVictory) return;
        checkVictory = false;
        if (won || health.HitPoints == 0) return;
        var scene = gameObject.scene;
        foreach (var enemy in FindObjectsByType<SkeletonEnemy>(FindObjectsSortMode.None))
            if (enemy.gameObject.scene == scene && !enemy.IsDefeated) return;
        foreach (var boss in FindObjectsByType<GiantSkeletonBoss>(FindObjectsSortMode.None))
            if (boss.gameObject.scene == scene && !boss.IsDefeated) return;

        won = true;
        DisableControls();
        GetComponentInChildren<Animator>().SetFloat("Speed", 0f);
        var panel = MakeRect("Victory Screen", canvas.transform, Vector2.zero, Vector2.zero, Vector2.zero);
        panel.anchorMax = Vector2.one;
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        panel.gameObject.AddComponent<Image>().color = new Color32(18, 14, 22, 210);
        var heading = MakeRect("Victory Title", panel, new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(360f, 80f));
        var title = heading.gameObject.AddComponent<Text>();
        title.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        title.text = "You won!";
        title.fontSize = 54;
        title.fontStyle = FontStyle.Bold;
        title.alignment = TextAnchor.MiddleCenter;
        title.color = new Color32(255, 226, 160, 255);
        title.raycastTarget = false;
        ShowRestartButton(panel, "Play Again", 0.42f);
    }

    private void DisableControls()
    {
        GetComponent<KnightMovement>().enabled = false;
        GetComponent<KnightCombat>().enabled = false;
        GetComponent<KnightInteraction>().enabled = false;
        GetComponent<CharacterController>().enabled = false;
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
        ShowRestartButton(canvas.transform, "Retry", 0.32f);
    }

    private void ShowRestartButton(Transform parent, string caption, float height)
    {
        if (EventSystem.current == null)
        {
            var events = new GameObject("Retry Input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(canvas.transform, false);
        }
        var rect = MakeRect(caption, parent, new Vector2(0.5f, height), Vector2.zero, new Vector2(178f, 52f));
        var background = rect.gameObject.AddComponent<Image>();
        background.color = new Color32(58, 38, 47, 248);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        var label = MakeRect("Label", rect, Vector2.one * 0.5f, Vector2.zero, rect.sizeDelta).gameObject.AddComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.text = caption;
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
        SkeletonSlayerMenu.RestartLevel(gameObject.scene);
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
