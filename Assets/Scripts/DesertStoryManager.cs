using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Half-finished linear story prototype for DesertRoam.
/// The implemented flow ends after the Lumberjack conversation.
/// EZPZ Interaction Toolkit provides the ray-based NPC interactions.
/// </summary>
public class DesertStoryManager : MonoBehaviour
{
    sealed class DialogueBeat
    {
        public readonly string speaker;
        public readonly string body;

        public DialogueBeat(string speaker, string body)
        {
            this.speaker = speaker;
            this.body = body;
        }
    }

    public enum QuestStage
    {
        Menu,
        TalkCowboy,
        TalkCowgirl,
        TalkLumberjack,
        PrototypeComplete
    }

    [Header("Half Prototype Story")]
    [SerializeField] float dialogueSeconds = 10f;
    [SerializeField] float typewriterCharactersPerSecond = 32f;
    [SerializeField] bool autoRunEditorValidation;
    [SerializeField] QuestStage currentStage = QuestStage.Menu;

    public QuestStage CurrentStage { get { return currentStage; } }
    public bool IsStoryRunning { get { return gameRunning && !paused; } }
    public string ValidationReport { get; private set; }

    FirstPersonController player;
    Camera playerCamera;
    Transform cowboy;
    Transform cowgirl;
    Transform lumberjack;
    RaycastInteractor rayInteractor;

    Vector3 playerStartPosition;
    Quaternion playerStartRotation;

    readonly Dictionary<string, GameObject> markers = new Dictionary<string, GameObject>();
    readonly Queue<DialogueBeat> dialogueQueue = new Queue<DialogueBeat>();

    Font uiFont;
    Canvas storyCanvas;
    GameObject startPanel;
    GameObject hudPanel;
    GameObject pausePanel;
    GameObject dialoguePanel;
    Text taskTitleText;
    Text taskBodyText;
    Text promptText;
    Text dialogueSpeakerText;
    Text dialogueBodyText;
    Text dialogueContinueText;

    GameObject stormWeatherRoot;
    ParticleSystem rainParticles;
    ParticleSystem windParticles;
    WindZone stormWind;

    bool gameRunning;
    bool paused;
    bool dialogueTyping;
    bool dialogueInteractive;
    float dialogueUntil;
    float dialogueVisibleCharacters;
    string dialogueFullText = "";
    UnityEngine.Events.UnityAction dialogueCompletion;

    readonly Color gold = new Color(1f, 0.72f, 0.24f, 1f);
    readonly Color cream = new Color(1f, 0.94f, 0.79f, 1f);
    readonly Color darkPanel = new Color(0.055f, 0.04f, 0.028f, 0.92f);
    readonly Color softPanel = new Color(0.055f, 0.04f, 0.028f, 0.84f);

    void Awake()
    {
        Application.runInBackground = true;
        FindSceneReferences();
        ConfigureActors();
        ConfigureEZPZTools();
        CacheMarkers();
        CreateStormWeather();
        BuildUI();
        EnterMenu();
        ValidateConfiguration(out _);
    }

    void Start()
    {
#if UNITY_EDITOR
        if (autoRunEditorValidation)
            StartCoroutine(RunHalfPrototypeSmokeTest());
#endif
    }

    void Update()
    {
        if (!gameRunning)
            return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            if (paused) ResumeStory();
            else PauseStory();
            return;
        }

        if (paused)
            return;

        UpdateDialogue();
        UpdatePrompt();
        UpdateStormWeather();

        Mouse mouse = Mouse.current;
        bool advanceDialogue =
            (keyboard != null &&
             (keyboard.eKey.wasPressedThisFrame || keyboard.digit1Key.wasPressedThisFrame ||
              keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame)) ||
            (mouse != null && mouse.leftButton.wasPressedThisFrame);

        if (dialogueInteractive && dialoguePanel != null && dialoguePanel.activeSelf && advanceDialogue)
        {
            AdvanceDialogue();
            return;
        }

        if (keyboard != null && keyboard.eKey.wasPressedThisFrame &&
            rayInteractor != null && rayInteractor.hitSubject != null &&
            IsCurrentInteractionTarget(rayInteractor.hitSubject.transform))
        {
            rayInteractor.ForceInteract();
        }
    }

    void FindSceneReferences()
    {
        GameObject playerObject = GameObject.Find("RoamSystem/NPCs/Player");
        if (playerObject != null)
        {
            player = playerObject.GetComponent<FirstPersonController>();
            playerStartPosition = playerObject.transform.position;
            playerStartRotation = playerObject.transform.rotation;
        }

        playerCamera = Camera.main;
        cowboy = FindPath("RoamSystem/NPCs/man_cowboy");
        cowgirl = FindPath("RoamSystem/NPCs/woman_cowgirl");
        lumberjack = FindPath("RoamSystem/NPCs/man_lumberjack");
    }

    static Transform FindPath(string path)
    {
        GameObject go = GameObject.Find(path);
        return go != null ? go.transform : null;
    }

    void ConfigureActors()
    {
        SimpleNPC[] npcs = FindObjectsByType<SimpleNPC>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < npcs.Length; i++)
            if (npcs[i] != null) npcs[i].enabled = false;

        if (playerCamera != null)
        {
            TourCameraController tour = playerCamera.GetComponent<TourCameraController>();
            FreeRoamController freeRoam = playerCamera.GetComponent<FreeRoamController>();
            if (tour != null) tour.enabled = false;
            if (freeRoam != null) freeRoam.enabled = false;
        }

        if (player != null)
            player.enabled = false;
    }

    void ConfigureEZPZTools()
    {
        if (playerCamera != null)
        {
            rayInteractor = playerCamera.GetComponent<RaycastInteractor>();
            if (rayInteractor != null)
            {
                rayInteractor.rayPointer = playerCamera.transform;
                rayInteractor.rayLength = 5f;
                rayInteractor.holdingDistanceDefault = 2.8f;
                rayInteractor.layerMask = ~0;
                rayInteractor.environmentLayer = ~0;
            }
        }

        BindInteractable(cowboy, TalkToCowboy);
        BindInteractable(cowgirl, TalkToCowgirl);
        BindInteractable(lumberjack, TalkToLumberjack);
    }

    static void BindInteractable(Transform target, UnityEngine.Events.UnityAction callback)
    {
        if (target == null) return;
        InteractableGeneral interactable = target.GetComponent<InteractableGeneral>();
        if (interactable == null) return;
        interactable.onPrimaryInteract.RemoveListener(callback);
        interactable.onPrimaryInteract.AddListener(callback);
    }

    void CacheMarkers()
    {
        Transform[] allTransforms = FindObjectsByType<Transform>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allTransforms.Length; i++)
        {
            Transform item = allTransforms[i];
            if (item != null && item.gameObject.scene.IsValid() &&
                item.name.StartsWith("Marker_"))
                item.gameObject.SetActive(false);
        }

        CacheMarker("Marker_Cowboy", cowboy);
        CacheMarker("Marker_Cowgirl", cowgirl);
        CacheMarker("Marker_Lumberjack", lumberjack);

        foreach (KeyValuePair<string, GameObject> pair in markers)
        {
            LookAtRotate look = pair.Value.GetComponent<LookAtRotate>();
            if (look != null && playerCamera != null)
            {
                look.target = playerCamera.transform;
                look.subject = pair.Value.transform;
                look.constantTracking = true;
                look.yLookOnly = true;
            }
            pair.Value.SetActive(false);
        }
    }

    void CacheMarker(string name, Transform expectedParent)
    {
        if (expectedParent == null) return;
        Transform found = expectedParent.Find(name);
        if (found != null)
            markers[name] = found.gameObject;
    }

    void CreateStormWeather()
    {
        stormWeatherRoot = new GameObject("Story_StormWeather");
        rainParticles = CreateStormParticles("DrivingRain", new Vector3(0f, 13f, 0f),
            new Vector3(34f, 1f, 34f), new Vector3(-6.5f, -21f, 2.2f),
            390f, 760, 1.2f, 0.012f, new Color(0.68f, 0.78f, 0.88f, 0.52f), true);
        windParticles = CreateStormParticles("WindStreaks", new Vector3(0f, 5f, 0f),
            new Vector3(30f, 9f, 30f), new Vector3(-17f, 0.35f, 5f),
            52f, 170, 1.35f, 0.026f, new Color(0.72f, 0.68f, 0.58f, 0.12f), true);

        GameObject windObject = new GameObject("StrongDirectionalWind", typeof(WindZone));
        windObject.transform.SetParent(stormWeatherRoot.transform, false);
        windObject.transform.rotation = Quaternion.Euler(0f, 250f, 0f);
        stormWind = windObject.GetComponent<WindZone>();
        stormWind.mode = WindZoneMode.Directional;
        stormWind.windMain = 1.35f;
        stormWind.windTurbulence = 0.95f;
        stormWind.windPulseMagnitude = 0.8f;
        stormWind.windPulseFrequency = 0.35f;
        SetStormWeatherActive(false);
    }

    ParticleSystem CreateStormParticles(string objectName, Vector3 localPosition,
        Vector3 boxSize, Vector3 velocity, float rate, int maxParticles,
        float lifetime, float size, Color color, bool stretched)
    {
        GameObject effect = new GameObject(objectName, typeof(ParticleSystem));
        effect.transform.SetParent(stormWeatherRoot.transform, false);
        effect.transform.localPosition = localPosition;
        ParticleSystem particles = effect.GetComponent<ParticleSystem>();

        ParticleSystem.MainModule main = particles.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = maxParticles;
        main.startLifetime = lifetime;
        main.startSpeed = 0f;
        main.startSize = size;
        main.startColor = color;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = rate;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = boxSize;

        ParticleSystem.VelocityOverLifetimeModule velocityModule = particles.velocityOverLifetime;
        velocityModule.enabled = true;
        velocityModule.space = ParticleSystemSimulationSpace.World;
        velocityModule.x = velocity.x;
        velocityModule.y = velocity.y;
        velocityModule.z = velocity.z;

        ParticleSystem.NoiseModule noise = particles.noise;
        noise.enabled = true;
        noise.strength = stretched ? 0.65f : 0.25f;
        noise.frequency = 0.28f;
        noise.scrollSpeed = 0.45f;

        ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = stretched
            ? ParticleSystemRenderMode.Stretch
            : ParticleSystemRenderMode.Billboard;
        renderer.lengthScale = objectName == "DrivingRain" ? 2.35f : 3.1f;
        renderer.velocityScale = stretched ? 0.11f : 0f;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader != null)
        {
            Material material = new Material(shader);
            material.name = objectName + "_StormMaterial";
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            renderer.material = material;
        }

        return particles;
    }

    void UpdateStormWeather()
    {
        if (stormWeatherRoot == null || !stormWeatherRoot.activeSelf || player == null) return;
        stormWeatherRoot.transform.position = player.transform.position;
        float gust = Mathf.Sin(Time.unscaledTime * 2.2f) * 0.5f + 0.5f;
        if (stormWind != null)
            stormWind.windMain = Mathf.Lerp(1.05f, 1.75f, gust);
    }

    void SetStormWeatherActive(bool active)
    {
        if (stormWeatherRoot == null) return;
        if (active)
        {
            stormWeatherRoot.SetActive(true);
            if (rainParticles != null) rainParticles.Play(true);
            if (windParticles != null) windParticles.Play(true);
        }
        else
        {
            if (rainParticles != null)
                rainParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (windParticles != null)
                windParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            stormWeatherRoot.SetActive(false);
        }
    }

    void BuildUI()
    {
        uiFont = Font.CreateDynamicFontFromOSFont(
            new string[] { "Arial", "Segoe UI", "Microsoft YaHei UI" }, 24);

        GameObject canvasObject = new GameObject(
            "DesertStoryCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        storyCanvas = canvasObject.GetComponent<Canvas>();
        storyCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        storyCanvas.sortingOrder = 20;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            new GameObject("EventSystem",
                typeof(UnityEngine.EventSystems.EventSystem),
                typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
        }

        BuildStartUI(canvasObject.transform);
        BuildHudUI(canvasObject.transform);
        BuildPauseUI(canvasObject.transform);
    }

    void BuildStartUI(Transform parent)
    {
        startPanel = MakeFullScreen(
            parent, "StoryStartPanel", new Color(0.035f, 0.025f, 0.02f, 0.94f));

        Text title = MakeText(startPanel.transform,
            "THE WAY HOME THROUGH THE STORM", 54,
            new Vector2(0f, 130f), new Vector2(1200f, 90f),
            TextAnchor.MiddleCenter, gold);
        AddOutline(title, new Color(0f, 0f, 0f, 0.75f), new Vector2(2f, -2f));

        MakeButton(startPanel.transform, "START STORY",
            new Vector2(0f, -10f), StartStory);
        MakeButton(startPanel.transform, "QUIT GAME",
            new Vector2(0f, -100f), QuitGame);
    }

    void BuildHudUI(Transform parent)
    {
        hudPanel = new GameObject("StoryHUD", typeof(RectTransform));
        hudPanel.transform.SetParent(parent, false);
        StretchFull(hudPanel.GetComponent<RectTransform>());

        Image taskPanel = MakePanel(hudPanel.transform, "TaskPanel",
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(28f, -28f), new Vector2(540f, 238f), softPanel);

        taskTitleText = MakeText(taskPanel.transform, "MAIN QUEST", 22,
            new Vector2(22f, -18f), new Vector2(496f, 34f),
            TextAnchor.MiddleLeft, gold);
        SetTopLeft(taskTitleText.rectTransform);

        taskBodyText = MakeText(taskPanel.transform, "", 23,
            new Vector2(22f, -60f), new Vector2(496f, 158f),
            TextAnchor.UpperLeft, cream);
        SetTopLeft(taskBodyText.rectTransform);
        taskBodyText.lineSpacing = 1.12f;

        GameObject crosshairObject = new GameObject("Crosshair", typeof(Image));
        crosshairObject.transform.SetParent(hudPanel.transform, false);
        Image crosshair = crosshairObject.GetComponent<Image>();
        crosshair.color = new Color(1f, 0.86f, 0.52f, 0.86f);
        RectTransform crosshairRect = crosshairObject.GetComponent<RectTransform>();
        crosshairRect.anchorMin = crosshairRect.anchorMax = new Vector2(0.5f, 0.5f);
        crosshairRect.sizeDelta = new Vector2(6f, 6f);

        Image promptPanel = MakePanel(hudPanel.transform, "PromptPanel",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 30f), new Vector2(650f, 62f), darkPanel);
        promptText = MakeText(promptPanel.transform, "", 25,
            Vector2.zero, new Vector2(610f, 42f),
            TextAnchor.MiddleCenter, cream);
        promptPanel.gameObject.SetActive(false);

        dialoguePanel = MakePanel(hudPanel.transform, "DialoguePanel",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 150f), new Vector2(940f, 250f), darkPanel).gameObject;

        dialogueSpeakerText = MakeText(dialoguePanel.transform, "", 23,
            new Vector2(24f, -18f), new Vector2(892f, 34f),
            TextAnchor.MiddleLeft, gold);
        SetTopLeft(dialogueSpeakerText.rectTransform);

        dialogueBodyText = MakeText(dialoguePanel.transform, "", 22,
            new Vector2(24f, -58f), new Vector2(892f, 142f),
            TextAnchor.UpperLeft, cream);
        SetTopLeft(dialogueBodyText.rectTransform);
        dialogueBodyText.lineSpacing = 1.1f;

        dialogueContinueText = MakeText(dialoguePanel.transform, "", 18,
            new Vector2(-24f, 16f), new Vector2(500f, 28f),
            TextAnchor.MiddleRight, new Color(1f, 0.78f, 0.38f, 0.95f));
        RectTransform continueRect = dialogueContinueText.rectTransform;
        continueRect.anchorMin = continueRect.anchorMax = new Vector2(1f, 0f);
        continueRect.pivot = new Vector2(1f, 0f);

        dialoguePanel.SetActive(false);
        hudPanel.SetActive(false);
    }

    void BuildPauseUI(Transform parent)
    {
        pausePanel = MakeFullScreen(
            parent, "PausePanel", new Color(0.02f, 0.018f, 0.016f, 0.82f));

        MakeText(pausePanel.transform, "STORY PAUSED", 54,
            new Vector2(0f, 145f), new Vector2(900f, 80f),
            TextAnchor.MiddleCenter, gold);
        MakeButton(pausePanel.transform, "RESUME STORY",
            new Vector2(0f, 25f), ResumeStory);
        MakeButton(pausePanel.transform, "QUIT GAME",
            new Vector2(0f, -70f), QuitGame);
        pausePanel.SetActive(false);
    }

    public void StartStory()
    {
        dialogueCompletion = null;
        dialogueInteractive = false;
        CloseDialogue();

        gameRunning = true;
        paused = false;
        currentStage = QuestStage.TalkCowboy;
        Time.timeScale = 1f;

        if (player != null)
        {
            CharacterController controller = player.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            player.transform.position = playerStartPosition;
            player.transform.rotation = playerStartRotation;
            if (controller != null) controller.enabled = true;
            player.enabled = true;
        }

        if (startPanel != null) startPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (hudPanel != null) hudPanel.SetActive(true);

        SetStormWeatherActive(true);
        SetCursorLocked(true);
        SetTask("The Way Home", "Talk to the Cowboy at the village entrance");
        HideAllMarkers();
        SetMarker("Marker_Cowboy", true, "!");

        ShowDialogue("Narrator",
            "Dark clouds press over the village as its people hurry home through the rain.\n" +
            "At the evening headcount, the Farmer and his faithful donkey are still missing.\n" +
            "The wind is tearing at the bridge ropes, and timber cracks in the canyon. " +
            "They must be found before nightfall.");
    }

    void EnterMenu()
    {
        dialogueCompletion = null;
        dialogueInteractive = false;
        CloseDialogue();

        gameRunning = false;
        paused = false;
        currentStage = QuestStage.Menu;
        Time.timeScale = 1f;

        if (player != null) player.enabled = false;
        if (startPanel != null) startPanel.SetActive(true);
        if (hudPanel != null) hudPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);

        SetStormWeatherActive(false);
        HideAllMarkers();
        SetCursorLocked(false);
    }

    public void PauseStory()
    {
        if (!gameRunning) return;
        paused = true;
        Time.timeScale = 0f;
        if (player != null) player.enabled = false;
        if (pausePanel != null) pausePanel.SetActive(true);
        SetCursorLocked(false);
    }

    public void ResumeStory()
    {
        if (!gameRunning) return;
        paused = false;
        Time.timeScale = 1f;
        if (player != null) player.enabled = true;
        if (pausePanel != null) pausePanel.SetActive(false);
        SetCursorLocked(true);
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void TalkToCowboy()
    {
        if (currentStage != QuestStage.TalkCowboy || dialogueInteractive) return;

        StartConversation(FinishCowboyConversation,
            new DialogueBeat("Cowboy",
                "The Farmer took his donkey across the canyon before dawn. " +
                "He promised to return by sunset."),
            new DialogueBeat("Me",
                "But the sun is already going down. Is he usually this late?"),
            new DialogueBeat("Cowboy",
                "Never. He always returns before we light the village lamps, " +
                "and the donkey knows the road."),
            new DialogueBeat("Me",
                "Then something happened out there. Where should I start looking?"),
            new DialogueBeat("Cowboy",
                "Ask the Cowgirl. She was the last to see them, " +
                "and she just heard timber breaking in the canyon."));
    }

    void FinishCowboyConversation()
    {
        currentStage = QuestStage.TalkCowgirl;
        SetTask("The Way Home", "Ask the Cowgirl where the Farmer went");
        SetMarker("Marker_Cowboy", false, "");
        SetMarker("Marker_Cowgirl", true, "!");
    }

    void TalkToCowgirl()
    {
        if (currentStage != QuestStage.TalkCowgirl || dialogueInteractive) return;

        StartConversation(FinishCowgirlConversation,
            new DialogueBeat("Me",
                "The Cowboy said you saw the Farmer last. Which way did he go?"),
            new DialogueBeat("Cowgirl",
                "At noon, he led the donkey across the first suspension bridge " +
                "to collect his tools deeper in the canyon."),
            new DialogueBeat("Cowgirl",
                "The wind suddenly pulled at the ropes and a bridge plank snapped. " +
                "The donkey heard it and refused to move."),
            new DialogueBeat("Me",
                "If both bridges are damaged, they may be trapped on the far side. " +
                "Who knows their condition?"),
            new DialogueBeat("Cowgirl",
                "The Lumberjack just came back that way. " +
                "He inspected both bridges and may have spare planks."),
            new DialogueBeat("Me",
                "Understood. I will repair the route first, then keep searching."));
    }

    void FinishCowgirlConversation()
    {
        currentStage = QuestStage.TalkLumberjack;
        SetTask("The Way Home", "Ask the Lumberjack about the road");
        SetMarker("Marker_Cowgirl", false, "");
        SetMarker("Marker_Lumberjack", true, "!");
    }

    void TalkToLumberjack()
    {
        if (currentStage != QuestStage.TalkLumberjack || dialogueInteractive) return;

        StartConversation(FinishLumberjackConversation,
            new DialogueBeat("Lumberjack",
                "Just in time. Both old suspension bridges have gaps: " +
                "two on the near bridge and two on the far one."),
            new DialogueBeat("Me",
                "Do I need to carry each plank to the open gaps?"),
            new DialogueBeat("Lumberjack",
                "All four planks are sound. Use them wherever the bridge deck is missing."),
            new DialogueBeat("Lumberjack",
                "I salvaged four pieces strong enough to hold weight " +
                "and left them beside trees around the village."),
            new DialogueBeat("Me",
                "I will collect all four, then repair both bridges in order."),
            new DialogueBeat("Lumberjack",
                "Hurry. The harder the wind blows, the less stable the ropes become. " +
                "No one should cross until every gap is repaired."));
    }

    void FinishLumberjackConversation()
    {
        currentStage = QuestStage.PrototypeComplete;
        SetMarker("Marker_Lumberjack", false, "");
        SetTask("The Way Home", "The current prototype ends here");
    }

    bool IsCurrentInteractionTarget(Transform hit)
    {
        return (currentStage == QuestStage.TalkCowboy && hit == cowboy) ||
               (currentStage == QuestStage.TalkCowgirl && hit == cowgirl) ||
               (currentStage == QuestStage.TalkLumberjack && hit == lumberjack);
    }

    void UpdatePrompt()
    {
        string message = "";

        if (rayInteractor != null && rayInteractor.hitSubject != null)
        {
            Transform hit = rayInteractor.hitSubject.transform;
            if (currentStage == QuestStage.TalkCowboy && hit == cowboy)
                message = "[E] TALK TO COWBOY";
            else if (currentStage == QuestStage.TalkCowgirl && hit == cowgirl)
                message = "[E] TALK TO COWGIRL";
            else if (currentStage == QuestStage.TalkLumberjack && hit == lumberjack)
                message = "[E] TALK TO LUMBERJACK";
        }

        GameObject panel = promptText != null
            ? promptText.transform.parent.gameObject
            : null;
        if (panel != null)
        {
            panel.SetActive(!string.IsNullOrEmpty(message));
            promptText.text = message;
        }
    }

    void UpdateDialogue()
    {
        if (dialoguePanel == null || !dialoguePanel.activeSelf) return;

        if (dialogueTyping)
        {
            dialogueVisibleCharacters +=
                typewriterCharactersPerSecond * Time.unscaledDeltaTime;
            int count = Mathf.Clamp(
                Mathf.FloorToInt(dialogueVisibleCharacters), 0, dialogueFullText.Length);
            dialogueBodyText.text = dialogueFullText.Substring(0, count);

            if (count >= dialogueFullText.Length)
            {
                dialogueTyping = false;
                dialogueBodyText.text = dialogueFullText;
                if (dialogueInteractive)
                {
                    dialogueContinueText.text = dialogueQueue.Count > 0
                        ? "E / 1 / LEFT CLICK  NEXT"
                        : "E / 1 / LEFT CLICK  CLOSE";
                }
                else
                {
                    dialogueUntil = Time.unscaledTime + dialogueSeconds;
                }
            }
            return;
        }

        if (!dialogueInteractive && Time.unscaledTime >= dialogueUntil)
            CloseDialogue();
    }

    void ShowDialogue(string speaker, string body)
    {
        if (dialoguePanel == null || dialogueInteractive) return;
        dialogueQueue.Clear();
        dialogueCompletion = null;
        dialogueInteractive = false;
        BeginDialogueLine(new DialogueBeat(speaker, body));
    }

    void StartConversation(
        UnityEngine.Events.UnityAction onComplete, params DialogueBeat[] beats)
    {
        if (dialoguePanel == null || beats == null || beats.Length == 0) return;

        dialogueQueue.Clear();
        for (int i = 0; i < beats.Length; i++)
            if (beats[i] != null) dialogueQueue.Enqueue(beats[i]);

        dialogueCompletion = onComplete;
        dialogueInteractive = true;
        ShowNextDialogueBeat();
    }

    void ShowNextDialogueBeat()
    {
        if (dialogueQueue.Count <= 0)
        {
            FinishConversation();
            return;
        }

        BeginDialogueLine(dialogueQueue.Dequeue());
    }

    void BeginDialogueLine(DialogueBeat beat)
    {
        dialogueSpeakerText.text = beat.speaker;
        dialogueFullText = beat.body ?? "";
        dialogueVisibleCharacters = 0f;
        dialogueTyping = true;
        dialogueBodyText.text = "";
        dialogueContinueText.text = dialogueInteractive
            ? "E / 1 / LEFT CLICK  SHOW ALL"
            : "";
        dialoguePanel.SetActive(true);
    }

    void AdvanceDialogue()
    {
        if (dialoguePanel == null || !dialoguePanel.activeSelf) return;

        if (dialogueTyping)
        {
            dialogueVisibleCharacters = dialogueFullText.Length;
            dialogueBodyText.text = dialogueFullText;
            dialogueTyping = false;
            dialogueContinueText.text = dialogueQueue.Count > 0
                ? "E / 1 / LEFT CLICK  NEXT"
                : "E / 1 / LEFT CLICK  CLOSE";
            return;
        }

        if (dialogueInteractive)
            ShowNextDialogueBeat();
        else
            CloseDialogue();
    }

    void FinishConversation()
    {
        UnityEngine.Events.UnityAction completion = dialogueCompletion;
        dialogueCompletion = null;
        dialogueInteractive = false;
        CloseDialogue();
        if (completion != null) completion.Invoke();
    }

    void CloseDialogue()
    {
        dialogueQueue.Clear();
        dialogueTyping = false;
        dialogueFullText = "";
        if (dialogueContinueText != null) dialogueContinueText.text = "";
        if (dialoguePanel != null) dialoguePanel.SetActive(false);
    }

    IEnumerator CompleteConversationForSmokeTest()
    {
        int guard = 64;
        while (dialogueInteractive && guard-- > 0)
        {
            AdvanceDialogue();
            yield return null;
        }

        if (guard <= 0)
            Debug.LogError(
                "[HalfPrototype Dialogue] FAIL: Dialogue queue did not finish.");
    }

    IEnumerator RunHalfPrototypeSmokeTest()
    {
        yield return new WaitForSecondsRealtime(0.5f);
        StartStory();
        yield return new WaitForSecondsRealtime(0.2f);

        InteractableGeneral cowboyTool =
            cowboy != null ? cowboy.GetComponent<InteractableGeneral>() : null;
        InteractableGeneral cowgirlTool =
            cowgirl != null ? cowgirl.GetComponent<InteractableGeneral>() : null;
        InteractableGeneral lumberTool =
            lumberjack != null ? lumberjack.GetComponent<InteractableGeneral>() : null;

        if (cowboyTool != null) cowboyTool.onPrimaryInteract.Invoke();
        yield return StartCoroutine(CompleteConversationForSmokeTest());
        bool cowboyStep = currentStage == QuestStage.TalkCowgirl;

        if (cowgirlTool != null) cowgirlTool.onPrimaryInteract.Invoke();
        yield return StartCoroutine(CompleteConversationForSmokeTest());
        bool cowgirlStep = currentStage == QuestStage.TalkLumberjack;

        if (lumberTool != null) lumberTool.onPrimaryInteract.Invoke();
        yield return StartCoroutine(CompleteConversationForSmokeTest());
        bool lumberStep = currentStage == QuestStage.PrototypeComplete;

        bool markersHidden = true;
        foreach (KeyValuePair<string, GameObject> pair in markers)
            markersHidden = markersHidden && pair.Value != null && !pair.Value.activeSelf;

        bool layoutOk = ValidateActiveTextLayout();
        string report;
        bool configOk = ValidateConfiguration(out report);
        bool result = cowboyStep && cowgirlStep && lumberStep &&
                      markersHidden && layoutOk && configOk;

        Debug.Log("[HalfPrototype Smoke] result=" + (result ? "PASS" : "FAIL") +
                  "; cowboy=" + cowboyStep +
                  "; cowgirl=" + cowgirlStep +
                  "; lumberjack=" + lumberStep +
                  "; markersHidden=" + markersHidden +
                  "; layout=" + layoutOk +
                  "; " + report +
                  "; final=" + DebugStateSummary());

        yield return new WaitForSecondsRealtime(0.3f);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    bool ValidateActiveTextLayout()
    {
        Canvas.ForceUpdateCanvases();
        if (storyCanvas == null)
        {
            Debug.LogError("[HalfPrototype Layout] Missing canvas.");
            return false;
        }

        bool ok = true;
        Text[] texts = storyCanvas.GetComponentsInChildren<Text>(false);
        for (int i = 0; i < texts.Length; i++)
        {
            Text text = texts[i];
            RectTransform rect = text.rectTransform;
            if (text.preferredHeight > rect.rect.height + 2f)
            {
                ok = false;
                Debug.LogError(
                    "[HalfPrototype Layout] Text overflow: " + text.text);
            }

            Vector3[] corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            for (int c = 0; c < corners.Length; c++)
            {
                if (corners[c].x < -1f || corners[c].x > Screen.width + 1f ||
                    corners[c].y < -1f || corners[c].y > Screen.height + 1f)
                {
                    ok = false;
                    Debug.LogError(
                        "[HalfPrototype Layout] Text outside screen: " + text.text);
                    break;
                }
            }
        }

        Debug.Log("[HalfPrototype Layout] " + (ok ? "PASS" : "FAIL") +
                  ", activeTextCount=" + texts.Length);
        return ok;
    }

    void SetTask(string title, string body)
    {
        if (taskTitleText != null)
            taskTitleText.text = "MAIN QUEST · " + title;
        if (taskBodyText != null)
            taskBodyText.text = body;
    }

    void SetMarker(string key, bool visible, string text)
    {
        GameObject marker;
        if (!markers.TryGetValue(key, out marker) || marker == null)
            return;

        TMP_Text tmp = marker.GetComponentInChildren<TMP_Text>(true);
        if (tmp != null)
        {
            tmp.text = text;
            tmp.color = gold;
            tmp.fontSize = 10.5f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.outlineColor = new Color32(28, 18, 8, 255);
            tmp.outlineWidth = 0.22f;
        }

        marker.SetActive(visible);
    }

    void HideAllMarkers()
    {
        foreach (KeyValuePair<string, GameObject> pair in markers)
            if (pair.Value != null) pair.Value.SetActive(false);
    }

    public bool ValidateConfiguration(out string report)
    {
        List<string> issues = new List<string>();
        Require(player != null,
            "Missing player FirstPersonController", issues);
        Require(playerCamera != null,
            "Missing main camera", issues);
        Require(cowboy != null && cowgirl != null && lumberjack != null,
            "The three prototype NPCs are incomplete", issues);
        Require(rayInteractor != null,
            "EZPZ RaycastInteractor is not configured", issues);
        Require(cowboy != null &&
                cowboy.GetComponent<InteractableGeneral>() != null,
            "Cowboy has no EZPZ InteractableGeneral", issues);
        Require(cowgirl != null &&
                cowgirl.GetComponent<InteractableGeneral>() != null,
            "Cowgirl has no EZPZ InteractableGeneral", issues);
        Require(lumberjack != null &&
                lumberjack.GetComponent<InteractableGeneral>() != null,
            "Lumberjack has no EZPZ InteractableGeneral", issues);
        Require(markers.Count == 3,
            "The three prototype quest markers are incomplete", issues);
        Require(storyCanvas != null && taskBodyText != null &&
                promptText != null && dialoguePanel != null,
            "Half-prototype UI was not created correctly", issues);

        ValidationReport = issues.Count == 0
            ? "PASS: Half-prototype references, EZPZ interactions, markers, and UI are configured."
            : "FAIL: " + string.Join("; ", issues.ToArray());
        report = ValidationReport;
        Debug.Log("[HalfPrototype Validation] " + ValidationReport);
        return issues.Count == 0;
    }

    static void Require(
        bool condition, string message, List<string> issues)
    {
        if (!condition) issues.Add(message);
    }

    public string DebugStateSummary()
    {
        return string.Format(
            "stage={0}; markers={1}; running={2}",
            currentStage, markers.Count, gameRunning);
    }

    GameObject MakeFullScreen(Transform parent, string objectName, Color color)
    {
        GameObject go = new GameObject(objectName, typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        StretchFull(go.GetComponent<RectTransform>());
        return go;
    }

    Image MakePanel(Transform parent, string objectName,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 position, Vector2 size, Color color)
    {
        GameObject go = new GameObject(objectName, typeof(Image));
        go.transform.SetParent(parent, false);

        Image image = go.GetComponent<Image>();
        image.color = color;

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return image;
    }

    Text MakeText(Transform parent, string content, int fontSize,
        Vector2 position, Vector2 dimensions,
        TextAnchor alignment, Color color)
    {
        GameObject go = new GameObject("Text", typeof(Text));
        go.transform.SetParent(parent, false);

        Text text = go.GetComponent<Text>();
        text.font = uiFont;
        text.fontSize = fontSize;
        text.text = content;
        text.alignment = alignment;
        text.color = color;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.resizeTextForBestFit = false;

        RectTransform rect = text.rectTransform;
        rect.anchoredPosition = position;
        rect.sizeDelta = dimensions;
        return text;
    }

    void MakeButton(Transform parent, string label,
        Vector2 position, UnityEngine.Events.UnityAction callback)
    {
        GameObject go = new GameObject(
            "Button_" + label, typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(340f, 68f);

        Image image = go.GetComponent<Image>();
        image.color = new Color(0.92f, 0.56f, 0.16f, 0.96f);

        Button button = go.GetComponent<Button>();
        button.onClick.AddListener(callback);

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.86f, 0.58f, 1f);
        colors.pressedColor = new Color(0.78f, 0.65f, 0.42f, 1f);
        button.colors = colors;

        Text text = MakeText(go.transform, label, 28, Vector2.zero,
            new Vector2(320f, 58f), TextAnchor.MiddleCenter,
            new Color(0.16f, 0.09f, 0.025f, 1f));
        text.raycastTarget = false;
    }

    static void AddOutline(Text text, Color color, Vector2 distance)
    {
        Outline outline = text.gameObject.AddComponent<Outline>();
        outline.effectColor = color;
        outline.effectDistance = distance;
    }

    static void SetTopLeft(RectTransform rect)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
    }

    static void StretchFull(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked
            ? CursorLockMode.Locked
            : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
