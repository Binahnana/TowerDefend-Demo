using UnityEngine;

public class Map : MonoBehaviour
{
    private GameObject turretGO;     // 这个地块上生成出来的炮塔
    private turret turretData;       // 这个地块上建的是哪种炮塔（数据）
    private int spentMoney;          // 这个地块上的炮塔一共花了多少钱（卖掉时按它退一半）
    public GameObject BuildEffects;  // 建造特效

    [Tooltip("炮塔信息面板显示在地块上方多高")]
    public float PanelHeight = 1.5f;

    /// <summary>这个地块上是不是已经有炮塔了</summary>
    public bool HasTurret { get { return turretGO != null; } }

    /// <summary>这个地块上的炮塔是不是已经升级过了</summary>
    public bool IsUpgraded { get; private set; }

    /// <summary>面板要显示的位置（炮塔上方一点）</summary>
    public Vector3 PanelPosition { get { return transform.position + Vector3.up * PanelHeight; } }

    /// <summary>
    /// 由 build（建造管理器）在点到这个地块时调用：
    /// 空地 → 建造；已经有炮塔 → 显示"升级 / 移除"面板。
    /// 注意：不再用 OnMouseDown —— 炮塔的攻击范围球（Is Trigger）会吃掉点击，
    /// 所以改成由 build 用忽略 Trigger 的射线来找地块。
    /// </summary>
    public void Build()
    {
        if (build.instance == null) return;   // 场景里没有建造管理器

        if (turretGO != null)
        {
            // 已经有炮塔：显示信息面板（第二个参数 = 已升级，传 true 时升级按钮会变灰）
            build.instance.selectedTile = this;   // 面板上的按钮要操作这块地
            build.instance.Show(this,PanelPosition, IsUpgraded);
            return;
        }

        // 空地：造手上选中的炮塔
        BuildTurret(build.instance.turretData);
    }

    private void BuildTurret(turret _turretData)
    {
        turret selectedTurret = build.instance.turretData;
        // 没在商店里选炮塔就不建造。注意 turretData 可能是场景里序列化出来的空副本
        // （对象不为 null，但 TurretPrefab 为 null），所以两个都要判。
        if (selectedTurret == null || selectedTurret.TurretPrefab == null) return;
        if (_turretData == null) return;

        // 预制体引用失效时（预制体被删除 / 重建过，Inspector 里显示 Missing）先报错返回，
        // 否则 Instantiate 会抛 MissingReferenceException，而且钱已经被扣掉了
        if (_turretData.TurretPrefab == null)
        {
            Debug.LogError("[Map] " + _turretData.Type + " 的 Turret Prefab 引用失效，请在 GameManger 的 Build 组件里重新拖一次预制体。");
            return;
        }

        // 钱不够就不建造（IsEnough 内部会顺便让金额文字抖一下）
        if (!build.instance.IsEnough(_turretData.Cost)) return;

        build.instance.ChangeMoney(-_turretData.Cost);   // 扣钱
        spentMoney = _turretData.Cost;                   // 记下来，卖掉时退一半

        turretData = _turretData;
        IsUpgraded = false;
        turretGO = GameObject.Instantiate(_turretData.TurretPrefab, transform.position + Vector3.up * 0.5f, Quaternion.identity);   // 抬到地块顶面（半格）

        // 建造完把面板收起来（之前可能显示着别的地块的炮塔信息）
        HidePanel();

        // 建造特效：从对象池播放，放在炮塔上方一点，免得被炮塔模型挡住
        if (BuildEffects == null) return;
        ObjectPoolManager.Instance.PlayEffect(BuildEffects, transform.position + Vector3.up * 1f, Quaternion.identity, 2f);
    }

    /// <summary>升级：换成升级版炮塔（给面板上的 upgrade 按钮绑定这个方法）</summary>
    public void Upgrade()
    {
        if (build.instance == null)
        {
            Debug.LogError("[Map] build.instance 为 null（场景里没有 build 组件？），升级无法进行");
            return;
        }
        if (turretGO == null || turretData == null)
        {
            Debug.LogWarning("[Map] 这块地上没有炮塔，无法升级");
            return;
        }
        if (IsUpgraded)
        {
            Debug.Log("[Map] 这块地上的炮塔已经是升级版了，不用再升");
            return;
        }
        if (turretData.TurretUpgradedPrefab == null)
        {
            Debug.LogError("[Map] " + turretData.Type + " 的 Turret Upgraded Prefab 引用失效" +
                           "（预制体被删除/重建过，Inspector 里显示 Missing），请在 GameManger 的 Build 组件里重新拖一次升级版预制体");
            return;
        }

        if (!build.instance.IsEnough(turretData.CostUpgraded))
        {
            Debug.Log("[Map] 钱不够升级：需要 " + turretData.CostUpgraded + "，当前 " + build.instance.Money);
            return;
        }

        build.instance.ChangeMoney(-turretData.CostUpgraded);
        spentMoney += turretData.CostUpgraded;   // 升级也是一笔开销，卖掉时一起算

        Destroy(turretGO);
        turretGO = GameObject.Instantiate(turretData.TurretUpgradedPrefab, transform.position + Vector3.up * 0.5f, Quaternion.identity);
        IsUpgraded = true;

        build.instance.Show(PanelPosition, IsUpgraded);   // 刷新面板：升级按钮变灰
    }

    /// <summary>移除炮塔并返还一半钱（给面板上的 destroy 按钮绑定这个方法）</summary>
    public void Sell()
    {
        if (build.instance == null)
        {
            Debug.LogError("[Map] build.instance 为 null（场景里没有 build 组件？），销毁无法进行");
            return;
        }
        if (turretGO == null || turretData == null)
        {
            Debug.LogWarning("[Map] 这块地上没有炮塔，没有东西可以销毁");
            return;
        }

        int refund = Mathf.RoundToInt(spentMoney * 0.5f);   // 返还一半：建造价（+ 升级价）
        build.instance.ChangeMoney(refund);
        Debug.Log("[Map] 已移除 " + turretData.Type + "，返还 " + refund);

        Destroy(turretGO);
        turretGO = null;
        turretData = null;
        IsUpgraded = false;
        spentMoney = 0;
        build.instance.selectedTile = null;   // 面板上的按钮不再指向这块地

        HidePanel();
    }

    /// <summary>收起炮塔信息面板</summary>
    public void HidePanel()
    {
        if (build.instance != null) build.instance.Hide();
    }

    private void OnMouseEnter()
    {
        // 鼠标悬停时，地块变色提示
        Renderer rend = GetComponent<Renderer>();
        if (rend != null && rend.material != null)
        {
            rend.material.color = Color.yellow;
        }
    }

    private void OnMouseExit()
    {
        // 鼠标离开时，地块恢复原色
        Renderer rend = GetComponent<Renderer>();
        if (rend != null && rend.material != null)
        {
            rend.material.color = Color.white;
        }
    }
}
