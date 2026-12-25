using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

// 结束页面：监听 GameEvents.OnGameOver 事件（也保留 GameOver.Trigger() 兼容直接调用）。
// 场景里不用手动挂这个脚本 —— 通过 [RuntimeInitializeOnLoadMethod] 订阅 SceneManager.sceneLoaded，
// 在每次进入/重开包含 "GameOver" 面板的关卡场景时自动初始化管理器并隐藏面板。
public class GameOver : MonoBehaviour
{
    public static GameOver instance;

    [Tooltip("结束页面根物体（留空会自动找场景里名字叫 GameOver 的物体）")]
    public GameObject panel;

    [Tooltip("结束时暂停游戏（Time.timeScale = 0）")]
    public bool pauseGame = true;

    [Tooltip("自动在结束页面上生成一个「重新开始」按钮")]
    public bool createRestartButton = true;

    [Tooltip("标题文字。留空就用面板里原本的（你面板里现在写的是 Game Over）")]
    public string title = "";

    [Tooltip("按钮悬停时放大到几倍（1.05 = 只放大 5%，幅度很小）")]
    public float hoverScale = 1.05f;

    [Tooltip("按钮按下时缩小到几倍（0.975 = 只缩小 2.5%）")]
    public float pressScale = 0.975f;

    [Tooltip("点 Menu 按钮跳回哪个场景")]
    public string menuSceneName = "Start";

    private bool shown;

    /// <summary>结束页面是否已经显示（用于避免通关界面覆盖失败界面）</summary>
    public static bool IsShown => instance != null && instance.shown;

    // 订阅场景加载事件：进入/重开包含 GameOver 面板的场景时自动初始化管理器并隐藏面板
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
            GameOver[] existingList = roots[i].GetComponentsInChildren<GameOver>(true);
            for (int j = 0; j < existingList.Length; j++)
            {
                if (existingList[j] != null && existingList[j].isActiveAndEnabled)
                {
                    instance = existingList[j];
                    return;
                }
            }
        }

        // 这个场景里没有结束页面（比如 Start 场景）就不建管理器，免得每次都刷一条警告
        if (FindPanelObject(scene) == null) return;

        GameObject go = new GameObject("GameOverManager");
        SceneManager.MoveGameObjectToScene(go, scene);
        instance = go.AddComponent<GameOver>();
    }

    /// <summary>敌人到达终点时调用（enemy.cs 的 move() 里已经调了）</summary>
    public static void Trigger()
    {
        if (instance == null)
        {
            GameObject go = new GameObject("GameOverManager");
            instance = go.AddComponent<GameOver>();
        }
        instance.Show();
    }

    private void OnEnable()
    {
        GameEvents.OnGameOver += Show;
    }

    private void OnDisable()
    {
        GameEvents.OnGameOver -= Show;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Awake()
    {
        if (instance != null && instance != this && instance.gameObject.scene == gameObject.scene)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;

        if (panel == null) panel = FindPanel();

        if (panel != null)
        {
            // 面板默认隐藏：游戏进行中不该看到 "Game Over"
            if (panel != gameObject) panel.SetActive(false);
        }
        else
        {
            Debug.LogWarning("[GameOver] 场景里没找到名字叫 GameOver 的结束页面物体，到终点时不会有画面。", this);
        }
    }

    private GameObject FindPanel()
    {
        return FindPanelObject(gameObject.scene);
    }

    /// <summary>找当前激活场景里的结束页面（面板可能是"未勾选"状态，所以要连未激活的物体一起找）</summary>
    private static GameObject FindPanelObject()
    {
        return FindPanelObject(SceneManager.GetActiveScene());
    }

    /// <summary>在指定场景里精确查找名字叫 GameOver 的结束页面（包括未激活物体，避免误命中其他场景或预制体）</summary>
    private static GameObject FindPanelObject(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return null;

        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            Transform[] transforms = roots[i].GetComponentsInChildren<Transform>(true);
            for (int j = 0; j < transforms.Length; j++)
            {
                if (transforms[j].name == "GameOver")
                {
                    return transforms[j].gameObject;
                }
            }
        }

        return null;
    }

    /// <summary>显示结束页面</summary>
    public void Show()
    {
        if (shown) return;
        shown = true;

        if (panel == null) panel = FindPanel();

        if (panel != null)
        {
            // 暂停后（timeScale = 0）Animator 默认会冻住，
            // 你这个页面上 End 文字带了一个 Animator（弹出动画），切成不受时间缩放的模式才会继续播
            Animator[] animators = panel.GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < animators.Length; i++)
            {
                animators[i].updateMode = AnimatorUpdateMode.UnscaledTime;
            }

            panel.SetActive(true);

            SetupButtons();   // 按钮动效 + 点击功能（restart / Exit 两个按钮）

            if (!string.IsNullOrEmpty(title)) SetTitle(title);
            if (createRestartButton) EnsureRestartButton();
        }

        if (pauseGame) Time.timeScale = 0f;

        Debug.Log("[GameOver] 敌人到达终点，显示结束页面（暂停=" + pauseGame + "）", this);
    }

    /// <summary>收起结束页面并恢复游戏（重新开始按钮失败时也会调它）</summary>
    public void Hide()
    {
        if (panel != null) panel.SetActive(false);
        shown = false;
        Time.timeScale = 1f;
    }

    /// <summary>重新开始：重载当前场景</summary>
    public void Restart()
    {
        Time.timeScale = 1f;

        string sceneName = SceneManager.GetActiveScene().name;

        if (Application.CanStreamedLevelBeLoaded(sceneName))
        {
            SceneManager.LoadScene(sceneName);
        }
        else
        {
            // 场景没加进 Build Settings 时 LoadScene 会失败，这里给个明确提示
            Debug.LogWarning("[GameOver] 场景 " + sceneName + " 不在 Build Settings 里，无法重新开始。" +
                             "把 Assets/Scenes/SampleScene.unity 拖进 File → Build Settings 即可。");
            Hide();
        }
    }

    /// <summary>
    /// 处理结束页面里的按钮：接上点击功能，并加"悬停放大 / 按下缩小"的动效。
    /// 注意：这两个按钮原本用 update.controller 做 Animation 过渡，但那个控制器里的 clip
    /// 把缩放写死成 6 → 9（是给面板里 scale = 6 的小按钮用的），套到 scale = 1 的按钮上
    /// 会瞬间放大到 9 倍，所以这里关掉它们的 Animator，改用 UIButtonPulse 做相对缩放。
    /// </summary>
    private void SetupButtons()
    {
        Button[] buttons = panel.GetComponentsInChildren<Button>(true);
        if (buttons.Length == 0) Debug.LogWarning("[GameOver] 面板里没有 Button", this);

        for (int i = 0; i < buttons.Length; i++)
        {
            Button b = buttons[i];

            Animator anim = b.GetComponent<Animator>();
            if (anim != null) anim.enabled = false;

            if (b.transition == Selectable.Transition.Animation)
            {
                b.transition = Selectable.Transition.ColorTint;
            }

            if (b.GetComponent<UIButtonPulse>() == null)
            {
                UIButtonPulse pulse = b.gameObject.AddComponent<UIButtonPulse>();
                pulse.hoverScale = hoverScale;
                pulse.pressScale = pressScale;
            }

            // 按"按钮上的文字"判断用途（玩家看到的是文字），名字兜底
            string key = (b.name + " " + LabelText(b)).ToLowerInvariant();

            b.onClick.RemoveAllListeners();

            if (key.Contains("restart") || key.Contains("重新"))
            {
                b.onClick.AddListener(Restart);
                Debug.Log("[GameOver] 按钮 '" + b.name + "'（" + LabelText(b) + "）→ 重新开始", this);
            }
            else if (key.Contains("menu") || key.Contains("菜单") || key.Contains("exit") || key.Contains("退出"))
            {
                b.onClick.AddListener(GoToMenu);
                Debug.Log("[GameOver] 按钮 '" + b.name + "'（" + LabelText(b) + "）→ 回到场景 " + menuSceneName, this);
            }
            else if (key.Contains("quit"))
            {
                b.onClick.AddListener(Quit);
                Debug.Log("[GameOver] 按钮 '" + b.name + "'（" + LabelText(b) + "）→ 退出游戏", this);
            }
            else
            {
                Debug.LogWarning("[GameOver] 按钮 '" + b.name + "'（" + LabelText(b) + "）认不出用途，没有接点击", this);
            }
        }
    }

    /// <summary>按钮上显示的文字（TMP）</summary>
    private string LabelText(Button b)
    {
        TextMeshProUGUI[] texts = b.GetComponentsInChildren<TextMeshProUGUI>(true);
        return texts.Length > 0 ? texts[0].text : "";
    }

    /// <summary>点 Menu 按钮：回到 Start 场景</summary>
    public void GoToMenu()
    {
        Time.timeScale = 1f;   // 离开前一定要恢复，否则 Start 场景会是暂停状态

        if (string.IsNullOrEmpty(menuSceneName))
        {
            Debug.LogWarning("[GameOver] menuSceneName（菜单场景名）没有设置", this);
            return;
        }

        if (Application.CanStreamedLevelBeLoaded(menuSceneName))
        {
            SceneManager.LoadScene(menuSceneName);
        }
        else
        {
            Debug.LogWarning("[GameOver] 场景 " + menuSceneName + " 不在 Build Settings 里，无法回到菜单。" +
                             "把 Assets/Scenes/Start.unity 拖进 File → Build Settings 即可。");
            Hide();
        }
    }

    /// <summary>退出游戏（编辑器里就是停止 Play）</summary>
    public void Quit()
    {
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    /// <summary>把面板里的文字改成指定内容</summary>
    private void SetTitle(string text)
    {
        TextMeshProUGUI[] texts = panel.GetComponentsInChildren<TextMeshProUGUI>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            texts[i].text = text;
            break;   // 只改第一个（你的 End 文字）
        }
    }

    /// <summary>在面板底部生成一个「重新开始」按钮（已经存在就跳过）</summary>
    private void EnsureRestartButton()
    {
        if (panel.transform.Find("RestartButton") != null) return;

        // 你自己已经做了 restart 按钮的话，别再生成一个
        Button[] existing = panel.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < existing.Length; i++)
        {
            if (existing[i].name.IndexOf("restart", System.StringComparison.OrdinalIgnoreCase) >= 0) return;
        }

        GameObject buttonGO = new GameObject("RestartButton", typeof(RectTransform));
        buttonGO.transform.SetParent(panel.transform, false);

        RectTransform rt = buttonGO.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.22f);
        rt.anchorMax = new Vector2(0.5f, 0.22f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(420f, 120f);
        rt.anchoredPosition = Vector2.zero;

        Image image = buttonGO.AddComponent<Image>();
        image.color = new Color(0.15f, 0.55f, 0.95f, 1f);

        Button button = buttonGO.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(Restart);

        GameObject labelGO = new GameObject("Label", typeof(RectTransform));
        labelGO.transform.SetParent(buttonGO.transform, false);

        RectTransform labelRT = labelGO.GetComponent<RectTransform>();
        labelRT.anchorMin = Vector2.zero;
        labelRT.anchorMax = Vector2.one;
        labelRT.offsetMin = Vector2.zero;
        labelRT.offsetMax = Vector2.zero;

        TextMeshProUGUI label = labelGO.AddComponent<TextMeshProUGUI>();
        label.text = "重新开始 / Restart";
        label.fontSize = 52f;
        label.color = Color.white;
        label.alignment = TextAlignmentOptions.Center;
    }
}
