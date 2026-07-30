using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Drives the walkthrough experience: a start menu (begin / quit), a pause menu
/// (resume / back to menu / quit) and the in-game free-roam HUD. Only free
/// roaming is offered - there is no automatic tour any more.
/// </summary>
public class RoamManager : MonoBehaviour
{
    [Tooltip("The first-person player controller.")]
    public FirstPersonController player;

    enum State { Menu, Roaming, Paused }
    State state = State.Menu;

    Font uiFont;
    GameObject startPanel;
    GameObject pausePanel;
    GameObject hudPanel;

    Vector3 startPlayerPos;
    Quaternion startPlayerRot;

    void Start()
    {
        uiFont = Font.CreateDynamicFontFromOSFont(new string[] { "Microsoft YaHei", "SimHei", "Arial" }, 20);

        if (player != null)
        {
            startPlayerPos = player.transform.position;
            startPlayerRot = player.transform.rotation;
        }

        BuildUI();
        EnterMenu();
    }

    void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (state == State.Roaming)
        {
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                Pause();
            }
            else if (mouse != null && mouse.leftButton.wasPressedThisFrame &&
                     Cursor.lockState != CursorLockMode.Locked)
            {
                if (UnityEngine.EventSystems.EventSystem.current == null ||
                    !UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
                {
                    LockCursor(true);
                }
            }
        }
        else if (state == State.Paused)
        {
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Resume();
        }
    }

    // ---------------- state transitions ----------------

    void EnterMenu()
    {
        state = State.Menu;
        if (player != null)
        {
            player.enabled = false;
            var cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.transform.position = startPlayerPos;
            player.transform.rotation = startPlayerRot;
            if (cc != null) cc.enabled = true;
        }
        if (startPanel != null) startPanel.SetActive(true);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (hudPanel != null) hudPanel.SetActive(false);
        LockCursor(false);
    }

    public void StartRoam()
    {
        state = State.Roaming;
        if (player != null) player.enabled = true;
        if (startPanel != null) startPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (hudPanel != null) hudPanel.SetActive(true);
        LockCursor(true);
    }

    void Pause()
    {
        state = State.Paused;
        if (player != null) player.enabled = false;
        if (pausePanel != null) pausePanel.SetActive(true);
        LockCursor(false);
    }

    public void Resume()
    {
        state = State.Roaming;
        if (player != null) player.enabled = true;
        if (pausePanel != null) pausePanel.SetActive(false);
        LockCursor(true);
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    // ---------------- UI construction ----------------

    void BuildUI()
    {
        var canvasGO = new GameObject("RoamCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem),
                typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));

        BuildHud(canvasGO.transform);
        BuildStartPanel(canvasGO.transform);
        BuildPausePanel(canvasGO.transform);
    }

    void BuildHud(Transform parent)
    {
        hudPanel = new GameObject("HUD", typeof(RectTransform)).GetComponent<RectTransform>().gameObject;
        hudPanel.transform.SetParent(parent, false);
        var hudRt = hudPanel.GetComponent<RectTransform>();
        hudRt.anchorMin = Vector2.zero; hudRt.anchorMax = Vector2.one;
        hudRt.offsetMin = Vector2.zero; hudRt.offsetMax = Vector2.zero;

        // centre crosshair
        var dot = new GameObject("Crosshair", typeof(Image));
        dot.transform.SetParent(hudPanel.transform, false);
        dot.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.6f);
        var dotRt = dot.GetComponent<RectTransform>();
        dotRt.sizeDelta = new Vector2(5, 5);
        dotRt.anchoredPosition = Vector2.zero;

        // subtle bottom hint
        var hint = MakeText(hudPanel.transform, "WASD Move   Shift Run   Space Jump   Mouse Look   Esc Menu", 16, new Vector2(0, 12), new Vector2(1000, 24), TextAnchor.LowerCenter, new Color(1f, 1f, 1f, 0.5f));
        hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        hint.rectTransform.pivot = new Vector2(0.5f, 0f);
    }

    void BuildStartPanel(Transform parent)
    {
        startPanel = MakeFullScreen(parent, "StartPanel", new Color(0.05f, 0.04f, 0.03f, 0.92f));

        MakeText(startPanel.transform, "DESERT OASIS", 72, new Vector2(0, 150), new Vector2(1000, 100), TextAnchor.MiddleCenter, new Color(1f, 0.87f, 0.6f));
        MakeText(startPanel.transform, "SCENE EXPLORATION", 26, new Vector2(0, 78), new Vector2(1000, 40), TextAnchor.MiddleCenter, new Color(0.9f, 0.8f, 0.65f, 0.85f));

        MakeMenuButton(startPanel.transform, "START EXPLORING", new Vector2(0, -30), StartRoam);
        MakeMenuButton(startPanel.transform, "QUIT GAME", new Vector2(0, -120), QuitGame);
    }

    void BuildPausePanel(Transform parent)
    {
        pausePanel = MakeFullScreen(parent, "PausePanel", new Color(0.03f, 0.03f, 0.03f, 0.75f));

        MakeText(pausePanel.transform, "PAUSED", 56, new Vector2(0, 170), new Vector2(1000, 90), TextAnchor.MiddleCenter, new Color(1f, 0.87f, 0.6f));

        MakeMenuButton(pausePanel.transform, "RESUME", new Vector2(0, 40), Resume);
        MakeMenuButton(pausePanel.transform, "MAIN MENU", new Vector2(0, -50), EnterMenu);
        MakeMenuButton(pausePanel.transform, "QUIT GAME", new Vector2(0, -140), QuitGame);

        pausePanel.SetActive(false);
    }

    // ---------- factory helpers ----------

    GameObject MakeFullScreen(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        return go;
    }

    void MakeMenuButton(Transform parent, string label, Vector2 anchoredCenterPos, UnityEngine.Events.UnityAction onClick)
    {
        var size = new Vector2(320, 70);
        var go = new GameObject("Button_" + label, typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredCenterPos;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.color = new Color(0.95f, 0.65f, 0.2f, 0.95f);
        var btn = go.GetComponent<Button>();
        btn.onClick.AddListener(onClick);
        var colors = btn.colors;
        colors.highlightedColor = new Color(1f, 0.78f, 0.35f, 1f);
        colors.pressedColor = new Color(0.8f, 0.52f, 0.15f, 1f);
        btn.colors = colors;

        var txt = MakeText(go.transform, label, 30, Vector2.zero, size, TextAnchor.MiddleCenter, new Color(0.15f, 0.1f, 0.03f));
        txt.rectTransform.anchorMin = Vector2.zero;
        txt.rectTransform.anchorMax = Vector2.one;
        txt.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        txt.rectTransform.anchoredPosition = Vector2.zero;
        txt.rectTransform.sizeDelta = Vector2.zero;
    }

    Image MakePanel(Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject("Panel", typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = pivot;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return img;
    }

    Text MakeText(Transform parent, string content, int size, Vector2 pos, Vector2 dims, TextAnchor anchor, Color color)
    {
        var go = new GameObject("Text", typeof(Text));
        go.transform.SetParent(parent, false);
        var txt = go.GetComponent<Text>();
        txt.font = uiFont;
        txt.fontSize = size;
        txt.text = content;
        txt.alignment = anchor;
        txt.color = color;
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        var rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos; rt.sizeDelta = dims;
        return txt;
    }
}
