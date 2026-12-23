using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

// 建造管理器：三种炮塔的数据都挂在这里，
// Inspector 里会显示成 Standard Turret Data / Missile Turret Data / Laser Turret Data 三组。
public class build : MonoBehaviour
{
    public static build instance { get; private set; }
    public UpdateUi updateUi; // UI 更新脚本引用

    public turret standardTurretData;
    public turret missileTurretData;
    public turret laserTurretData;
    public turret turretData;              // 商店里当前选中的炮塔数据

    public TextMeshProUGUI moneyText;      // 显示金额的文字
    public Animator moneyTextAnimator;     // 金额文字的 Animator（钱不够时播 "flicker"）
    public Camera cam;                     // 留空就用 Camera.main

    [SerializeField] private int money = 1000;           // 实际金额（Inspector 里可以改初始值）
    [SerializeField] private string moneyPrefix = "$";   // 显示在金额前面的符号，可在 Inspector 里改
    [SerializeField] private string flickerParameter = "enough";   // 动画触发器名字，必须和 Animator 里的参数名一模一样

    /// <summary>对外暴露的金额：外部直接改 Money，通过事件通知 UI 自动刷新</summary>
    public int Money
    {
        get { return money; }
        set
        {
            money = value;
            GameEvents.RaiseMoneyChanged(money);
        }
    }

    private void OnEnable()
    {
        GameEvents.OnMoneyChanged += HandleMoneyChanged;
        GameEvents.OnMoneyInsufficient += HandleMoneyInsufficient;
    }

    private void OnDisable()
    {
        GameEvents.OnMoneyChanged -= HandleMoneyChanged;
        GameEvents.OnMoneyInsufficient -= HandleMoneyInsufficient;
    }

    private void HandleMoneyChanged(int currentMoney)
    {
        UpdateMoneyText(currentMoney);
    }

    private void HandleMoneyInsufficient()
    {
        MoneyFlicker();
    }

    public void Awake()
    {
        instance = this;
        // 开局没有选中任何炮塔。turretData 在场景里被序列化成一个"空副本"
        // （TurretPrefab 为 null），不清掉的话点地块会走进 BuildTurret 打出
        // "Turret Prefab 引用失效" 的误报。
        turretData = null;
        UpdateMoneyText(money);   // 开局先把钱数显示出来
    }

    // 统一的"点地块建造"处理：不再依赖地块自己的 OnMouseDown，
    // 因为炮塔的攻击范围球是 Trigger，会把点击吃掉。
    void Update()
    {
        if (!Input.GetMouseButtonDown(0)) return;   // 只处理鼠标左键

        // 点在 UI 上就不建造
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        Camera clickCamera = cam != null ? cam : Camera.main;
        if (clickCamera == null) return;

        Ray ray = clickCamera.ScreenPointToRay(Input.mousePosition);

        // 关键：QueryTriggerInteraction.Ignore —— 忽略所有 Trigger 碰撞体（炮塔的攻击范围球），
        // 否则点在已经建过炮塔的射程范围里，射线会先打中那个范围球，地块永远收不到点击。
        RaycastHit[] hits = Physics.RaycastAll(ray, 1000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));   // 由近到远

        for (int i = 0; i < hits.Length; i++)
        {
            Map tile = hits[i].collider.GetComponentInParent<Map>();
            if (tile != null)
            {
                tile.Build();   // 找到最近的地块，交给它建造
                return;
            }
        }

        // 点到的不是地块（空地 / 地面）：把炮塔信息面板收起来
        Hide();
    }

    private void UpdateMoneyText(int currentMoney)
    {
        if (moneyText != null) moneyText.text = moneyPrefix + currentMoney.ToString();   // 显示成 $1000
    }

    public void StandardTurret(bool IsOn)
    {
        if (IsOn)
        {
            turretData = standardTurretData;
        }
    }
    public void MissileTurret(bool IsOn)
    {
        if (IsOn)
        {
            turretData = missileTurretData;
        }
    }
    public void LaserTurret(bool IsOn)
    {
        if (IsOn)
        {
            turretData = laserTurretData;
        }
    }

    /// <summary>钱够不够：够就返回 true；不够会抖一下金额文字，并返回 false</summary>
    public bool IsEnough(int need)
    {
        if (need <= money)
        {
            return true;
        }
        else
        {
            GameEvents.RaiseMoneyInsufficient();
            return false;
        }
    }

    public void ChangeMoney(int value)
    {
        this.money += value;
        GameEvents.RaiseMoneyChanged(this.money);
    }

    private void MoneyFlicker()
    {
        if (moneyTextAnimator != null) moneyTextAnimator.SetTrigger(flickerParameter);
    }
    public void Show(Vector3 postion, bool Isdisable)
    {
        if (updateUi == null) return;   // 场景里没拖 UpdateUi 引用就什么都不做，别抛空引用
        updateUi.show(postion, Isdisable);
    }

    /// <summary>
    /// 带地块的版本：显示面板，并记住这块地
    /// （面板是共用的，点"升级 / 移除"时要靠 selectedTile 知道操作哪块地）
    /// </summary>
    public void Show(Map tile, Vector3 position, bool isDisabled)
    {
        selectedTile = tile;
        Show(position, isDisabled);
    }

    public void Hide()
    {
        if (updateUi == null) return;
        updateUi.hide();
    }

    // 当前面板对应的地块：面板上的"升级 / 移除"按钮通过它去操作那块地
    public Map selectedTile;

    /// <summary>面板上的 upgrade 按钮绑这个</summary>
    public void UpgradeSelected()
    {
        if (selectedTile == null)
        {
            Debug.LogWarning("[build] UpgradeSelected：selectedTile 为空（面板不是被地块调出来的）");
            return;
        }
        selectedTile.Upgrade();
    }

    /// <summary>面板上的 destroy 按钮绑这个</summary>
    public void SellSelected()
    {
        if (selectedTile == null)
        {
            Debug.LogWarning("[build] SellSelected：selectedTile 为空（面板不是被地块调出来的）");
            return;
        }
        selectedTile.Sell();
    }
}
