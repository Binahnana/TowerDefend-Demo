using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Menu : MonoBehaviour
{
    [Tooltip("按钮悬停时的缩放倍数（基于原大小）")]
    public float hoverScale = 1.05f;

    [Tooltip("按钮按下时的缩放倍数（基于原大小）")]
    public float pressScale = 0.975f;

    private void Awake()
    {
        SetupMenuButtons();
    }

    /// <summary>
    /// 主界面按钮原缩放为 (1, 1, 1)，而引用的 update.controller 把缩放写死成 6~9 倍，
    /// 选中/悬停时会突然放得很大。这里关闭其 Animator，改用 UIButtonPulse 做轻量相对缩放，
    /// 不影响 SampleScene 中使用同一控制器的世界空间按钮。
    /// </summary>
    private void SetupMenuButtons()
    {
        Button[] buttons = FindObjectsByType<Button>(FindObjectsSortMode.None);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button btn = buttons[i];

            Animator anim = btn.GetComponent<Animator>();
            if (anim != null)
            {
                anim.enabled = false;
            }

            if (btn.transition == Selectable.Transition.Animation)
            {
                btn.transition = Selectable.Transition.ColorTint;
            }

            btn.transform.localScale = Vector3.one;

            UIButtonPulse pulse = btn.GetComponent<UIButtonPulse>();
            if (pulse == null)
            {
                pulse = btn.gameObject.AddComponent<UIButtonPulse>();
            }
            pulse.hoverScale = hoverScale;
            pulse.pressScale = pressScale;
        }
    }

    public void OnStart()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("SampleScene");
    }

    public void OnExit()
    {
        Application.Quit();
    }
}
