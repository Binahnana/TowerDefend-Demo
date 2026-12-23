using UnityEngine;
using UnityEngine.EventSystems;

// 给 uGUI 按钮加"悬停放大 / 按下缩小"的动效，不依赖 Animator：
// - 用 unscaledDeltaTime 驱动，所以 Time.timeScale = 0（游戏暂停）时照样能播；
// - 缩放是相对倍数（基于按钮原本的 scale），所以 450×150 和 72×30 的按钮都能用。
[DisallowMultipleComponent]
public class UIButtonPulse : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [Tooltip("鼠标悬停时放大到几倍")]
    public float hoverScale = 1.05f;

    [Tooltip("按下时缩小到几倍")]
    public float pressScale = 0.975f;

    [Tooltip("动画速度，越大越快")]
    public float speed = 14f;

    private Vector3 baseScale;   // 按钮原本的缩放
    private float current = 1f;  // 当前倍数
    private float target = 1f;   // 目标倍数

    private void Awake()
    {
        baseScale = transform.localScale;
        if (baseScale == Vector3.zero) baseScale = Vector3.one;
    }

    private void OnDisable()
    {
        current = 1f;
        target = 1f;
        transform.localScale = baseScale;
    }

    public void OnPointerEnter(PointerEventData eventData) { target = hoverScale; }
    public void OnPointerExit(PointerEventData eventData) { target = 1f; }
    public void OnPointerDown(PointerEventData eventData) { target = pressScale; }
    public void OnPointerUp(PointerEventData eventData) { target = hoverScale; }

    private void Update()
    {
        if (Mathf.Approximately(current, target)) return;

        current = Mathf.MoveTowards(current, target, Time.unscaledDeltaTime * speed);
        transform.localScale = baseScale * current;
    }
}
