using UnityEngine;
using UnityEngine.UI;

// 炮塔信息面板：默认用代码控制缩放来显示/隐藏（不依赖 Animator 状态机，最稳），
// 位置由代码设置到炮塔上方；两个按钮（update / Destroy）在代码里自动接线。
public class UpdateUi : MonoBehaviour
{
    [Tooltip("面板出现/收起的速度，越大越快")]
    public float fadeSpeed = 8f;

    [Tooltip("面板完全显示时的缩放。世界空间 UI 一般是 0.01（面板太小/太大就改这个）")]
    public float panelScale = 0.01f;

    [Tooltip("勾上则用 Animator 的 show/hide 动画控制显隐（默认不勾，代码控制更稳）")]
    public bool useAnimator = false;

    [Tooltip("Animator 里控制显示/隐藏的 Bool 参数名（只有 useAnimator 勾上时才用）")]
    public string showParameter = "IsShow";

    [Tooltip("升级按钮。留空会自动在子物体里找名字含 update 的 Button")]
    public Button button;

    [Tooltip("销毁按钮。留空会自动在子物体里找名字含 Destroy 的 Button")]
    public Button destroyButton;

    private Animator animator;
    private bool wired;

    private Vector3 shownScale;   // 面板"完全显示"时的缩放（场景里写的是 0.01）
    private float showAmount;     // 0 = 收起，1 = 完全显示
    private bool wantShow;

    public void Awake()
    {
        // 显示尺寸固定用 panelScale（默认 0.01，世界空间 UI 的标准值）。
        // 不能拿 transform.localScale 当"显示尺寸"：上一次运行如果把它缩成过 0，
        // 再进 Play 就会读到 0，然后"放大到 0"—— 面板就等于不存在。
        float s = Mathf.Max(panelScale, 0.001f);
        shownScale = new Vector3(s, s, s);

        Debug.Log("[UpdateUi] 面板缩放=" + shownScale + "（场景里原值=" + transform.localScale + "）", this);

        animator = GetComponent<Animator>();
        if (animator == null) animator = GetComponentInChildren<Animator>(true);

        if (!useAnimator && animator != null)
        {
            // 关掉 Animator：它的状态机 + 默认状态没有 motion，会把面板锁在 scale 0 上不显示
            animator.enabled = false;
        }
    }

    public void Start()
    {
        WireButtons();
        HideImmediately();   // 开局先收起
    }

    private void Update()
    {
        if (useAnimator) return;   // 交给 Animator 管

        float goal = wantShow ? 1f : 0f;
        if (Mathf.Approximately(showAmount, goal)) return;

        showAmount = Mathf.MoveTowards(showAmount, goal, Time.unscaledDeltaTime * fadeSpeed);
        transform.localScale = shownScale * Mathf.Max(showAmount, 0.0001f);
    }

    /// <summary>在代码里给两个按钮接监听，不依赖场景里的 OnClick 绑定</summary>
    private void WireButtons()
    {
        if (wired) return;
        wired = true;

        if (button == null) button = FindButton("update");
        if (destroyButton == null) destroyButton = FindButton("Destroy");

        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(OnUpgradeClick);
            Debug.Log("[UpdateUi] 升级按钮 '" + button.name + "' 已接好", this);
        }
        else Debug.LogWarning("[UpdateUi] 没找到升级按钮（名字含 update 的 Button）", this);

        if (destroyButton != null)
        {
            destroyButton.onClick.RemoveAllListeners();
            destroyButton.onClick.AddListener(OnDestroyClick);
            Debug.Log("[UpdateUi] 销毁按钮 '" + destroyButton.name + "' 已接好", this);
        }
        else Debug.LogWarning("[UpdateUi] 没找到销毁按钮（名字含 Destroy 的 Button）", this);
    }

    private Button FindButton(string namePart)
    {
        Button[] buttons = GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i].name.IndexOf(namePart, System.StringComparison.OrdinalIgnoreCase) >= 0) return buttons[i];
        }
        return null;
    }

    private void OnUpgradeClick()
    {
        Debug.Log("[UpdateUi] 点击了 update");

        if (build.instance == null) { Debug.LogError("[UpdateUi] build.instance 是 null"); return; }
        if (build.instance.selectedTile == null) { Debug.LogWarning("[UpdateUi] 当前没有选中的地块"); return; }

        build.instance.selectedTile.Upgrade();
    }

    private void OnDestroyClick()
    {
        Debug.Log("[UpdateUi] 点击了 Destroy");

        if (build.instance == null) { Debug.LogError("[UpdateUi] build.instance 是 null"); return; }
        if (build.instance.selectedTile == null) { Debug.LogWarning("[UpdateUi] 当前没有选中的地块"); return; }

        build.instance.selectedTile.Sell();
    }

    /// <param name="position">面板要出现的位置（世界坐标，一般放在炮塔上方）</param>
    /// <param name="isUpdate">炮塔是否已经升级过：true 时升级按钮不可点</param>
    public void show(Vector3 position, bool isUpdate)
    {
        WireButtons();
        if (!gameObject.activeSelf) gameObject.SetActive(true);

        if (button != null) button.interactable = !isUpdate;
        transform.position = position;   // 面板跟着地块走

        Debug.Log("[UpdateUi] show：位置=" + position + "  已升级=" + isUpdate + "  目标缩放=" + shownScale, this);

        if (useAnimator)
        {
            if (animator != null)
            {
                animator.enabled = true;
                animator.SetBool(showParameter, true);
                animator.Play("show", 0, 0f);   // 直接强制播 show，不依赖过渡条件
            }
            return;
        }

        wantShow = true;
        if (showAmount <= 0.001f)
        {
            // 第一次弹出：从 0 开始放大，Update 里会推到 1
            transform.localScale = shownScale * 0.0001f;
        }
    }

    public void hide()
    {
        Debug.Log("[UpdateUi] hide", this);

        if (useAnimator)
        {
            if (animator != null)
            {
                animator.enabled = true;
                animator.SetBool(showParameter, false);
                animator.Play("hide", 0, 0f);
            }
            return;
        }

        wantShow = false;
    }

    /// <summary>立刻收起（不打动画），开局用</summary>
    private void HideImmediately()
    {
        wantShow = false;
        showAmount = 0f;
        transform.localScale = Vector3.zero;
    }
}
