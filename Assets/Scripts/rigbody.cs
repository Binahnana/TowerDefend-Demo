using UnityEngine;
using System.Collections.Generic;

// 挂在炮塔上：记录"攻击范围内有哪些敌人"、按间隔朝敌人发射子弹，
// 并且只让"炮塔头部（炮管/上半个炮塔）"转向敌人 —— 底座保持不动。
// 注意：类名必须和文件名一致（rigbody.cs -> class rigbody），否则 Unity 不允许挂载
public class rigbody : MonoBehaviour
{
    public float AttackRate = 1f;     // 攻击间隔（秒）
    private float nextAttackTime;     // 下一次攻击的时间点（Time.time）
    public GameObject Bullet;         // 子弹预制体（Assets/prefab/Bullet/bullet.prefab）
    public Transform firePoint;       // 发射点（留空就用炮塔头部的位置）

    [Tooltip("只旋转这个部件（炮塔头部/炮管）。留空会自动按名字找：Head / Main Turret / Turret")]
    public Transform Head;

    [Tooltip("自动判断炮管朝向（看头部模型往枢轴哪一侧伸得更远）。手动填了 Head Yaw Offset 就以手动值为准")]
    public bool autoDetectHeadDirection = true;

    [Tooltip("炮管偏转角度（度）。模型朝向不是 +Z 时手动填：90 / -90 / 180，填了就不自动判定")]
    public float HeadYawOffset = 0f;

    private Transform rotatePart;              // 运行时实际要旋转的部件（底座绝不动）
    private Quaternion initialWorldRotation;   // 头部一开始的世界朝向（模型自带的倾斜要保留）
    private float barrelYawAtRest;             // 静止时"炮管"实际指向的世界 Y 角

    // 加 [SerializeField] 才能在 Inspector 里看到这个列表
    [SerializeField] private List<GameObject> enemiesInTrigger = new List<GameObject>();

    /// <summary>范围内敌人的数量</summary>
    public int EnemyCount { get { return enemiesInTrigger.Count; } }

    /// <summary>范围内敌人列表（给炮塔找目标用）</summary>
    public List<GameObject> Enemies { get { return enemiesInTrigger; } }

    /// <summary>正在旋转的炮塔头部（子类里可以用它算发射点 / 光束起点）</summary>
    protected Transform RotatingHead { get { return rotatePart; } }

    private void OnEnable()
    {
        // 订阅敌人离场事件：对象池回收敌人时不会触发 OnTriggerExit，必须通过事件立即移除
        GameEvents.OnEnemyDespawned += HandleEnemyDespawned;
    }

    protected virtual void OnDisable()
    {
        GameEvents.OnEnemyDespawned -= HandleEnemyDespawned;
    }

    private void HandleEnemyDespawned(enemy despawnedEnemy)
    {
        if (despawnedEnemy == null) return;
        enemiesInTrigger.Remove(despawnedEnemy.gameObject);
    }

    /// <summary>
    /// 取"第一个还活着的敌人"，顺便把已经销毁或回池的从列表里清掉。
    /// </summary>
    protected Transform GetFirstTarget()
    {
        if (enemiesInTrigger == null) return null;

        for (int i = enemiesInTrigger.Count - 1; i >= 0; i--)
        {
            GameObject e = enemiesInTrigger[i];
            if (e == null || !e.activeInHierarchy)
            {
                enemiesInTrigger.RemoveAt(i);
                continue;
            }

            enemy enemyComp = e.GetComponent<enemy>();
            if (enemyComp != null && enemyComp.IsDead)
            {
                enemiesInTrigger.RemoveAt(i);
            }
        }

        for (int i = 0; i < enemiesInTrigger.Count; i++)
        {
            GameObject e = enemiesInTrigger[i];
            if (e != null && e.activeInHierarchy) return e.transform;
        }
        return null;
    }

    protected virtual void Start()
    {
        rotatePart = ResolveHead();

        if (rotatePart != null)
        {
            initialWorldRotation = rotatePart.rotation;
            barrelYawAtRest = ResolveBarrelYaw();
        }

        OnReady();   // 子类初始化（这时 rotatePart 已经算好了）
    }

    /// <summary>子类可以重写它做初始化（Start 末尾调用）</summary>
    protected virtual void OnReady() { }

    /// <summary>找出"该转的那部分"：优先用 Inspector 指定的 Head，否则按常见名字找</summary>
    private Transform ResolveHead()
    {
        if (Head != null) return Head;

        Transform[] all = GetComponentsInChildren<Transform>(true);
        string[] candidates = { "Head", "Main Turret", "Turret" };
        for (int i = 0; i < candidates.Length; i++)
        {
            for (int j = 0; j < all.Length; j++)
            {
                if (all[j] != transform && all[j].name == candidates[i]) return all[j];
            }
        }

        // 没找到：把现有子物体名列出来，方便手动拖一个进 Head
        List<string> names = new List<string>();
        for (int j = 0; j < all.Length; j++)
        {
            if (all[j] != transform) names.Add(all[j].name);
        }
        Debug.LogWarning("[rigbody] " + name + " 没找到可旋转的头部（Head / Main Turret / Turret），" +
                         "整个炮塔不会转向（底座保持不动）。现有子物体：" + string.Join(" / ", names.ToArray()) +
                         "；把要旋转的那个拖到 Inspector 的 Head 字段即可。", this);
        return null;
    }

    /// <summary>
    /// 求出"静止时炮管到底朝向哪"（世界 Y 角）。
    /// 头部的 +Z 不等于炮管方向：模型常常把炮管做成 -X 或 -Z，
    /// Head 自身还带 90° / -90° 的烘焙旋转，所以必须单独算。
    /// </summary>
    private float ResolveBarrelYaw()
    {
        float headYaw = rotatePart.eulerAngles.y;

        // 1) 手动指定优先（HeadYawOffset = 需要补的偏转）
        if (Mathf.Abs(HeadYawOffset) > 0.01f) return headYaw - HeadYawOffset;

        // 2) 关掉自动判定就用头部本身的朝向（等于旧行为）
        if (!autoDetectHeadDirection) return headYaw;

        // 3) 自动：按头部模型相对枢轴往哪边伸得更远来判断炮管方向
        float detected = DetectBarrelYawFromBounds();
        if (detected != float.MaxValue) return detected;

        return headYaw;
    }

    /// <summary>
    /// 用头部所有网格的包围盒判断炮管朝向：炮管/炮塔上身总是相对枢轴向某一侧伸得更远。
    /// 返回世界 Y 角；判定不出来时返回 float.MaxValue。
    /// </summary>
    private float DetectBarrelYawFromBounds()
    {
        Renderer[] renderers = rotatePart.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0) return float.MaxValue;

        Bounds box = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) box.Encapsulate(renderers[i].bounds);

        Vector3 pivot = rotatePart.position;
        Vector3 outward = box.center - pivot;
        outward.y = 0f;

        // 水平方向几乎对称 —— 判不出来（比如圆盘形底座），交给手动 HeadYawOffset
        float horizontalSize = Mathf.Max(box.size.x, box.size.z);
        if (horizontalSize <= 0.0001f) return float.MaxValue;
        if (outward.magnitude < horizontalSize * 0.03f) return float.MaxValue;

        return Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg;
    }

    private void Update()
    {
        HandMove();   // 先转向，再用最新的朝向开火 / 画光束
        attack();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Enemy")) return;   // 敌人预制体的 Tag 必须是 Enemy

        enemy enemyComp = other.GetComponent<enemy>();
        if (enemyComp != null && enemyComp.IsDead) return;

        if (!enemiesInTrigger.Contains(other.gameObject))
        {
            enemiesInTrigger.Add(other.gameObject);   // 进入范围
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Enemy")) return;

        enemiesInTrigger.Remove(other.gameObject);    // 离开范围
    }

    protected virtual void attack()
    {
        // 第一个还活着的敌人（GetFirstTarget 内部会清掉已销毁/回池的）
        Transform target = GetFirstTarget();
        if (target == null) return;                // 范围内没有敌人

        // 没设置子弹就不开火
        if (Bullet == null) return;

        if (Time.time < nextAttackTime) return;    // 还没到下一次攻击时间

        // 发射点：firePoint > 炮塔头部 > 自身（都不为 null）
        Transform muzzle = firePoint != null ? firePoint : (rotatePart != null ? rotatePart : transform);

        // 让子弹朝着第一个敌人飞
        Vector3 dir = target.position - muzzle.position;
        Quaternion rot = dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir) : muzzle.rotation;

        // 从对象池获取子弹，替代 GameObject.Instantiate
        GameObject bulletGO = ObjectPoolManager.Instance.Get(Bullet, muzzle.position, rot);
        if (bulletGO == null) return;

        // 告诉子弹追谁
        Bullet bulletScript = bulletGO.GetComponent<Bullet>();
        if (bulletScript != null) bulletScript.Seek(target);

        nextAttackTime = Time.time + AttackRate;
    }

    /// <summary>只转炮塔头部：让"炮管"对准敌人，底座（父物体）完全不动</summary>
    private void HandMove()
    {
        if (rotatePart == null) return;            // 没有可转的部件就不转，绝不整炮塔转

        Transform target = GetFirstTarget();       // 第一个"还活着"的敌人
        if (target == null) return;

        Vector3 dir = target.position - rotatePart.position;
        dir.y = 0f;                                // 只在水平面上转，炮管不会抬头/低头
        if (dir.sqrMagnitude < 0.0001f) return;

        // 目标方向的世界 Y 角，减去"静止时炮管朝向"= 头还需要转多少
        float targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        float deltaYaw = Mathf.DeltaAngle(barrelYawAtRest, targetYaw);

        // 只绕世界竖直轴加这个差值，模型自带的俯仰/朝向不会被抹掉；
        // 并且只动这一个子物体，底座和父物体完全不受影响
        rotatePart.rotation = Quaternion.Euler(0f, deltaYaw, 0f) * initialWorldRotation;
    }
}
