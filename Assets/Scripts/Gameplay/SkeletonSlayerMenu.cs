using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The menu uses the level's camera, arena and music, so starting play needs no scene reload.
[DefaultExecutionOrder(-1000)]
public sealed class SkeletonSlayerMenu : MonoBehaviour
{
    [SerializeField] private KnightFollowCamera follow;
    private static string restartScene;
    private readonly List<Behaviour> pausedEnemies = new List<Behaviour>();
    private GameObject player;
    private KnightHeart[] hearts;
    private RectTransform overlay;
    private Button play;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession() => restartScene = null;

    public static void RestartLevel(Scene scene)
    {
        restartScene = scene.path;
        SceneManager.LoadScene(scene.buildIndex);
    }

    private void Awake()
    {
        bool restarting = restartScene == gameObject.scene.path;
        restartScene = null;
        if (restarting) { enabled = false; return; }

        player = GameObject.FindGameObjectWithTag("Player");
        player.SetActive(false);
        hearts = GetComponentsInChildren<KnightHeart>();
        foreach (var heart in hearts) heart.gameObject.SetActive(false);
        foreach (var enemy in FindObjectsByType<SkeletonEnemy>(FindObjectsSortMode.None)) PauseEnemy(enemy);
        foreach (var boss in FindObjectsByType<GiantSkeletonBoss>(FindObjectsSortMode.None))
        {
            if (boss.gameObject.scene != gameObject.scene) continue;
            PauseEnemy(boss);
            follow.enabled = false;
            Transform arena = boss.transform;
            Vector3 eye = arena.TransformPoint(new Vector3(-5.5f, 4.4f, 11f));
            Vector3 focus = arena.TransformPoint(new Vector3(2.5f, 2.4f, 0f));
            follow.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus - eye));
        }
        BuildMenu();
    }

    private void PauseEnemy(Behaviour enemy)
    {
        if (!enemy.enabled || enemy.gameObject.scene != gameObject.scene) return;
        enemy.enabled = false;
        pausedEnemies.Add(enemy);
    }

    private void Start()
    {
        if (EventSystem.current == null)
        {
            var input = new GameObject("Menu Input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            SceneManager.MoveGameObjectToScene(input, gameObject.scene);
        }
        EventSystem.current.SetSelectedGameObject(play.gameObject);
    }

    private void BuildMenu()
    {
        overlay = Element("Main Menu", transform, Vector2.zero, Vector2.zero);
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        overlay.offsetMin = overlay.offsetMax = Vector2.zero;
        overlay.gameObject.AddComponent<Image>().color = new Color32(15, 17, 26, 149);

        var title = Label("Skeleton Slayer", overlay, new Vector2(0, 44), new Vector2(820, 108), 76);
        title.fontStyle = FontStyle.Bold;
        title.color = new Color32(255, 235, 193, 255);
        title.resizeTextForBestFit = true;
        title.resizeTextMinSize = 30;
        title.resizeTextMaxSize = 76;
        var titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0.05f, 0.5f);
        titleRect.anchorMax = new Vector2(0.95f, 0.5f);
        titleRect.sizeDelta = new Vector2(0, 108);
        title.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -3);

        var frame = Element("Play", overlay, new Vector2(0, -61), new Vector2(188, 56));
        frame.gameObject.AddComponent<Image>().color = new Color32(224, 188, 128, 255);
        var face = Element("Button Face", frame, Vector2.zero, new Vector2(184, 52)).gameObject.AddComponent<Image>();
        face.color = Color.white;
        play = frame.gameObject.AddComponent<Button>();
        play.targetGraphic = face;
        var palette = play.colors;
        palette.normalColor = new Color32(73, 44, 49, 255);
        palette.highlightedColor = palette.selectedColor = new Color32(106, 63, 59, 255);
        palette.pressedColor = new Color32(53, 34, 39, 255);
        play.colors = palette;
        Label("Play", frame, Vector2.zero, frame.sizeDelta, 27);
        play.onClick.AddListener(() => StartCoroutine(EnterLevel()));
    }

    private IEnumerator EnterLevel()
    {
        play.interactable = false;
        // Let the submit or mouse press finish before enabling the knight's attack input.
        yield return null;
        Destroy(overlay.gameObject);
        player.SetActive(true);
        foreach (var heart in hearts) heart.gameObject.SetActive(true);
        foreach (var enemy in pausedEnemies) if (enemy != null) enemy.enabled = true;
        follow.enabled = true;
        enabled = false;
    }

    private static RectTransform Element(string label, Transform parent, Vector2 position, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(label, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = Vector2.one * 0.5f;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static Text Label(string value, Transform parent, Vector2 position, Vector2 size, int fontSize)
    {
        var text = Element(value, parent, position, size).gameObject.AddComponent<Text>();
        text.text = value;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        return text;
    }
}
