using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// 通关页面管理器：监听 GameEvents.OnAllWavesCompleted 事件。
/// 四波敌人全部清除后弹出「恭喜通关」面板并提供「MENU」按钮返回 Start 场景。
/// 场景中无需手动挂载或制作 UI —— 启动时自动初始化。
/// </summary>
public class Victory : MonoBehaviour
{
    public static Victory instance { get; private set; }

    [Tooltip("通关时显示的标题文字")]
    public string titleText = "恭喜通关";

    [Tooltip("返回菜单按钮文字")]
    public string menuButtonText = "MENU";

    [Tooltip("点击 MENU 按钮跳转的场景名称")]
    public string menuSceneName = "Start";

    [Tooltip("通关后是否暂停游戏（Time.timeScale = 0）")]
    public bool pauseGame = true;

    [Tooltip("按钮悬停缩放")]
    public float hoverScale = 1.05f;

    [Tooltip("按钮按下缩放")]
    public float pressScale = 0.975f;

    private GameObject panel;
    private bool shown;

    /// <summary>通关页面是否已经显示</summary>
    public static bool IsShown => instance != null && instance.shown;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureForScene(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureForScene(scene);
    }

    private static void EnsureForScene(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        if (instance != null && instance.gameObject.scene == scene && instance.isActiveAndEnabled) return;

        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            Victory[] existingList = roots[i].GetComponentsInChildren<Victory>(true);
            for (int j = 0; j < existingList.Length; j++)
            {
                if (existingList[j] != null && existingList[j].isActiveAndEnabled)
                {
                    instance = existingList[j];
                    return;
                }
            }
        }

        // 只在包含刷怪管理器（GameManger）的关卡场景中自动创建，避免在 Start 菜单场景创建
        bool hasGameManger = false;
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i].GetComponentInChildren<GameManger>(true) != null)
            {
                hasGameManger = true;
                break;
            }
        }
        if (!hasGameManger) return;

        GameObject go = new GameObject("VictoryManager");
        SceneManager.MoveGameObjectToScene(go, scene);
        instance = go.AddComponent<Victory>();
    }

    private void Awake()
    {
        if (instance != null && instance != this && instance.gameObject.scene == gameObject.scene)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
    }

    private void OnEnable()
    {
        GameEvents.OnAllWavesCompleted += Show;
    }

    private void OnDisable()
    {
        GameEvents.OnAllWavesCompleted -= Show;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    /// <summary>显示通关面板</summary>
    public void Show()
    {
        if (shown) return;
        if (GameOver.IsShown) return;   // 已经失败时不弹出通关界面

        shown = true;

        if (panel == null)
        {
            panel = BuildVictoryPanel();
        }

        panel.SetActive(true);

        if (pauseGame) Time.timeScale = 0f;

        Debug.Log("[Victory] 所有波次通关，显示恭喜通关面板。", this);
    }

    /// <summary>点击 MENU 按钮返回 Start 场景</summary>
    public void GoToMenu()
    {
        Time.timeScale = 1f;

        if (string.IsNullOrEmpty(menuSceneName))
        {
            Debug.LogWarning("[Victory] menuSceneName 未设置。", this);
            return;
        }

        if (Application.CanStreamedLevelBeLoaded(menuSceneName))
        {
            SceneManager.LoadScene(menuSceneName);
        }
        else
        {
            Debug.LogWarning("[Victory] 场景 " + menuSceneName + " 不在 Build Settings 里，无法返回菜单。");
        }
    }

    private GameObject BuildVictoryPanel()
    {
        // 创建独立的高层级 Overlay Canvas，确保覆盖在所有游戏 UI 之上
        GameObject canvasGO = new GameObject("VictoryCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        // 全屏半透明遮罩背景 Panel
        GameObject overlayGO = new GameObject("VictoryPanel", typeof(RectTransform), typeof(Image));
        overlayGO.transform.SetParent(canvasGO.transform, false);

        RectTransform overlayRT = overlayGO.GetComponent<RectTransform>();
        overlayRT.anchorMin = Vector2.zero;
        overlayRT.anchorMax = Vector2.one;
        overlayRT.offsetMin = Vector2.zero;
        overlayRT.offsetMax = Vector2.zero;

        Image overlayImg = overlayGO.GetComponent<Image>();
        overlayImg.color = new Color(0f, 0f, 0f, 0.72f);

        // 动态加载系统字体，确保中文「恭喜通关」正常显示不会出现方框
        Font uiFont = ResolveChineseFont();

        // 居中卡片容器
        GameObject cardGO = new GameObject("Card", typeof(RectTransform), typeof(Image));
        cardGO.transform.SetParent(overlayGO.transform, false);

        RectTransform cardRT = cardGO.GetComponent<RectTransform>();
        cardRT.anchorMin = new Vector2(0.5f, 0.5f);
        cardRT.anchorMax = new Vector2(0.5f, 0.5f);
        cardRT.pivot = new Vector2(0.5f, 0.5f);
        cardRT.sizeDelta = new Vector2(760f, 440f);
        cardRT.anchoredPosition = Vector2.zero;

        Image cardImg = cardGO.GetComponent<Image>();
        cardImg.color = new Color(0.11f, 0.14f, 0.2f, 0.96f);

        // 标题文字：「恭喜通关」
        GameObject titleGO = new GameObject("Title", typeof(RectTransform), typeof(Text));
        titleGO.transform.SetParent(cardGO.transform, false);

        RectTransform titleRT = titleGO.GetComponent<RectTransform>();
        titleRT.anchorMin = new Vector2(0.5f, 0.66f);
        titleRT.anchorMax = new Vector2(0.5f, 0.66f);
        titleRT.pivot = new Vector2(0.5f, 0.5f);
        titleRT.sizeDelta = new Vector2(680f, 140f);
        titleRT.anchoredPosition = Vector2.zero;

        Text title = titleGO.GetComponent<Text>();
        title.text = titleText;
        title.font = uiFont;
        title.fontSize = 84;
        title.fontStyle = FontStyle.Bold;
        title.color = new Color(1f, 0.84f, 0.25f, 1f);
        title.alignment = TextAnchor.MiddleCenter;

        // MENU 按钮
        GameObject buttonGO = new GameObject("MenuButton", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonGO.transform.SetParent(cardGO.transform, false);

        RectTransform buttonRT = buttonGO.GetComponent<RectTransform>();
        buttonRT.anchorMin = new Vector2(0.5f, 0.30f);
        buttonRT.anchorMax = new Vector2(0.5f, 0.30f);
        buttonRT.pivot = new Vector2(0.5f, 0.5f);
        buttonRT.sizeDelta = new Vector2(360f, 108f);
        buttonRT.anchoredPosition = Vector2.zero;

        Image buttonImg = buttonGO.GetComponent<Image>();
        buttonImg.color = new Color(0.18f, 0.58f, 0.92f, 1f);

        Button button = buttonGO.GetComponent<Button>();
        button.targetGraphic = buttonImg;
        button.onClick.AddListener(GoToMenu);

        UIButtonPulse pulse = buttonGO.AddComponent<UIButtonPulse>();
        pulse.hoverScale = hoverScale;
        pulse.pressScale = pressScale;

        // 按钮文字：「MENU」
        GameObject btnLabelGO = new GameObject("Label", typeof(RectTransform), typeof(Text));
        btnLabelGO.transform.SetParent(buttonGO.transform, false);

        RectTransform btnLabelRT = btnLabelGO.GetComponent<RectTransform>();
        btnLabelRT.anchorMin = Vector2.zero;
        btnLabelRT.anchorMax = Vector2.one;
        btnLabelRT.offsetMin = Vector2.zero;
        btnLabelRT.offsetMax = Vector2.zero;

        Text btnLabel = btnLabelGO.GetComponent<Text>();
        btnLabel.text = menuButtonText;
        btnLabel.font = uiFont;
        btnLabel.fontSize = 48;
        btnLabel.fontStyle = FontStyle.Bold;
        btnLabel.color = Color.white;
        btnLabel.alignment = TextAnchor.MiddleCenter;

        return canvasGO;
    }

    private Font ResolveChineseFont()
    {
        Font dynamicFont = Font.CreateDynamicFontFromOSFont(
            new[] { "Microsoft YaHei", "SimHei", "PingFang SC", "Noto Sans CJK SC", "Arial" },
            64);

        if (dynamicFont != null) return dynamicFont;

        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }
}
