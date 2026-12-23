using UnityEngine;
using UnityEngine.UI;

public class enemy : MonoBehaviour, IPoolable
{
    [Tooltip("对应 Assets/Resources/enemies.json 中的 id；留空会自动使用预制体名称（如 1 / 2）")]
    public string configId;

    private int PointIndex = 0;
    private Vector3 targetposition = Vector3.zero;
    public float speed = 5f;
    public float HP = 100f;      // 血量（也是初始血量）
    public float maxHP = 100f;   // 最大血量：血条按 HP / maxHP 显示
    public GameObject DeadEffect;

    private Slider hpSlider;     // 血条 Slider（在子物体里自动找，不写死名字）
    private bool isDead = false; // 死亡只结算一次：被打死那一帧可能还有别的子弹同时命中
    private bool isDespawning = false;
    private float initialHP;
    private float initialMaxHP;
    private bool initialized;

    public bool IsDead { get { return isDead; } }

    private void Awake()
    {
        initialHP = HP;
        initialMaxHP = maxHP;
        hpSlider = GetComponentInChildren<Slider>(true);
    }

    void Start()
    {
        // 非对象池直接放在场景里的敌人，首次 Start 时也要走初始化
        if (!initialized)
        {
            ResetState();
        }
    }

    /// <summary>从对象池取出时重置敌人状态</summary>
    public void OnSpawned()
    {
        ResetState();
    }

    /// <summary>回收到对象池时清理运行状态</summary>
    public void OnDespawned()
    {
        initialized = false;
        isDespawning = false;
    }

    private void ApplyJsonConfig()
    {
        string lookupId = !string.IsNullOrEmpty(configId) ? configId.Trim() : ResolveDefaultId();

        if (EnemyDataLoader.TryGetEnemyStat(lookupId, out EnemyStatData stat) && stat != null)
        {
            if (stat.maxHP > 0f)
            {
                maxHP = stat.maxHP;
                HP = stat.maxHP;
            }
            if (stat.speed > 0f)
            {
                speed = stat.speed;
            }
        }
    }

    private string ResolveDefaultId()
    {
        PooledObject pooled = GetComponent<PooledObject>();
        if (pooled != null && pooled.Prefab != null)
        {
            return pooled.Prefab.name;
        }
        return gameObject.name.Replace("(Clone)", "").Trim();
    }

    private void ResetState()
    {
        initialized = true;
        isDead = false;
        isDespawning = false;
        enabled = true;
        PointIndex = 0;

        maxHP = initialMaxHP > 0f ? initialMaxHP : initialHP;
        if (maxHP <= 0f) maxHP = 1f;     // 防止下面除以 0
        HP = Mathf.Clamp(initialHP > 0f ? initialHP : maxHP, 0f, maxHP);

        // 从 enemies.json 覆盖血量与速度配置
        ApplyJsonConfig();

        waypoints wp = waypoints.Get();
        if (wp == null)
        {
            // 场景里没有路点管理器，这个敌人永远走不到终点，直接关掉自己
            Debug.LogError("[enemy] 场景里找不到带 waypoints 组件的物体，敌人已关闭。");
            enabled = false;
            return;
        }

        Transform first = wp.GetWaypoint(PointIndex);
        if (first == null)
        {
            // 路点列表是空的
            enabled = false;
            return;
        }
        targetposition = first.position;

        if (hpSlider == null)
        {
            hpSlider = GetComponentInChildren<Slider>(true);
        }

        if (hpSlider == null)
        {
            Debug.LogWarning("[enemy] " + name + " 的子物体里找不到 Slider，血条不会显示（敌人照常会死）。", this);
        }
        UpdateHPBar();

        // 通知观察者：敌人已生成/激活
        GameEvents.RaiseEnemySpawned(this);
    }

    void Update()
    {
        if (isDead) return;   // 已经死了就不要再往前走

        // MoveTowards 会精确停在目标点上，不会因为 speed * deltaTime 过大而冲过头来回抖动
        transform.position = Vector3.MoveTowards(transform.position, targetposition, speed * Time.deltaTime);

        if (Vector3.Distance(transform.position, targetposition) <= 0.1f)
        {
            move();
        }
    }

    private void move()
    {
        waypoints wp = waypoints.Get();
        if (wp == null)
        {
            // 路点管理器没了（被销毁 / 场景里没有），这个敌人不可能再走完路，直接回收
            Despawn();
            return;
        }

        PointIndex++;

        // 走完最后一个路点后才消失：索引 0 ~ Getlength()-1
        if (PointIndex >= wp.Getlength())
        {
            isDead = true;

            // 通过事件总线解耦：不再直接依赖 GameOver.Trigger()
            GameEvents.RaiseEnemyReachedGoal(this);
            GameEvents.RaiseGameOver();

            Despawn();
            return;
        }

        Transform next = wp.GetWaypoint(PointIndex);
        if (next == null)
        {
            Despawn();
            return;
        }
        targetposition = next.position;
    }

    /// <summary>受到伤害（子弹调用）</summary>
    public void TakeDamage(float damage)
    {
        if (isDead) return;   // 已经死了就别再扣血，避免同时被两颗子弹打死播两次特效

        HP -= damage;
        UpdateHPBar();

        if (HP <= 0f) Die();   // 注意：这一句必须在血条更新之后、且不能被 null 引用打断
    }

    /// <summary>死亡：播特效 + 触发死亡事件 + 回收到对象池</summary>
    public void Die()
    {
        if (isDead) return;
        isDead = true;

        if (DeadEffect != null)
        {
            ObjectPoolManager.Instance.PlayEffect(DeadEffect, transform.position, transform.rotation, 1f);
        }

        GameEvents.RaiseEnemyDied(this);
        Despawn();
    }

    /// <summary>统一离场处理：通知观察者（炮塔、波次管理器等）并回收到对象池</summary>
    private void Despawn()
    {
        if (isDespawning) return;
        isDespawning = true;

        GameEvents.RaiseEnemyDespawned(this);
        ObjectPoolManager.Return(gameObject);
    }

    /// <summary>刷新血条（hpSlider 为空时什么都不做，绝不抛异常）</summary>
    private void UpdateHPBar()
    {
        if (hpSlider == null) return;

        hpSlider.value = maxHP > 0f ? Mathf.Clamp01(HP / maxHP) : 0f;
    }
}
