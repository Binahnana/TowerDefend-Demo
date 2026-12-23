using UnityEngine;

// 子弹：由炮塔（rigbody.attack）从对象池取出，取出后立刻调用 Seek(目标) 告诉它追谁
public class Bullet : MonoBehaviour, IPoolable
{
    public int damage = 10;              // 子弹伤害
    public float speed = 10f;            // 子弹速度
    public float hitDistance = 0.5f;     // 离目标多近算命中
    public float lifeTime = 5f;          // 保险：飞这么久还没命中就自动回收
    public GameObject explosionEffect;   // 命中特效（留空就不播）

    [Tooltip("自动把模型的长轴对齐到飞行方向（导弹这类细长模型用）。关掉就完全按 Model Euler Offset")]
    public bool autoAlignModel = true;

    [Tooltip("模型朝向修正（度）。炮弹横着飞/倒着飞时手动填：(90,0,0) / (-90,0,0) / (0,180,0)")]
    public Vector3 modelEulerOffset = Vector3.zero;

    private Transform target;            // 要追的目标
    private enemy targetEnemy;           // 缓存目标上的 enemy 组件，减少每帧/命中 GetComponent
    private Quaternion modelFix = Quaternion.identity;   // 模型自身朝向的修正
    private bool modelFixResolved;
    private float lifeTimer;

    /// <summary>由炮塔在生成子弹后调用，告诉子弹追谁</summary>
    public void Seek(Transform _target)
    {
        target = _target;
        targetEnemy = _target != null ? _target.GetComponent<enemy>() : null;
    }

    private void Awake()
    {
        EnsureModelFix();
    }

    void Start()
    {
        lifeTimer = lifeTime;
        EnsureModelFix();
    }

    /// <summary>从对象池取出时重置计时器</summary>
    public void OnSpawned()
    {
        lifeTimer = lifeTime;
        EnsureModelFix();
    }

    /// <summary>回收到对象池时清空目标引用</summary>
    public void OnDespawned()
    {
        target = null;
        targetEnemy = null;
        lifeTimer = 0f;
    }

    private void EnsureModelFix()
    {
        if (modelFixResolved) return;
        modelFix = ResolveModelFix();
        modelFixResolved = true;
    }

    /// <summary>
    /// 求出"模型长轴 → 飞行方向"的修正旋转。
    /// 模型（比如导弹）的长轴不一定是 +Z，直接 LookAt 会让它横着/倒着飞。
    /// </summary>
    private Quaternion ResolveModelFix()
    {
        // 1) 手动填了就用手动
        if (modelEulerOffset != Vector3.zero) return Quaternion.Euler(modelEulerOffset);

        // 2) 关掉自动对齐就按 +Z 处理
        if (!autoAlignModel) return Quaternion.identity;

        // 3) 自动：按局部包围盒的最长轴判断弹体朝向
        Vector3 size, center;
        if (!TryGetLocalBounds(out size, out center)) return Quaternion.identity;

        // 三轴一样长（球形子弹）就不用修正
        if (Mathf.Abs(size.y - size.x) < size.x * 0.1f && Mathf.Abs(size.z - size.x) < size.x * 0.1f)
            return Quaternion.identity;

        // 最长轴 = 弹体长轴；符号用"包围盒中心相对枢轴偏哪边"判断弹头方向
        Vector3 axisDir;
        float extent;
        if (size.y >= size.x && size.y >= size.z) { axisDir = Vector3.up; extent = size.y; }
        else if (size.x >= size.z) { axisDir = Vector3.right; extent = size.x; }
        else { axisDir = Vector3.forward; extent = size.z; }

        // 偏向不明显（枢轴在弹体中间）就按 + 侧当弹头，反了再用 Model Euler Offset 手动翻
        float offsetAlongAxis = Vector3.Dot(center, axisDir);
        float sign = offsetAlongAxis < -extent * 0.05f ? -1f : 1f;

        return Quaternion.FromToRotation(axisDir * sign, Vector3.forward);
    }

    /// <summary>把渲染器的世界包围盒换算成本物体的局部包围盒</summary>
    private bool TryGetLocalBounds(out Vector3 size, out Vector3 center)
    {
        size = Vector3.zero;
        center = Vector3.zero;

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0) return false;

        bool init = false;
        Vector3 min = Vector3.zero;
        Vector3 max = Vector3.zero;

        for (int r = 0; r < renderers.Length; r++)
        {
            Bounds b = renderers[r].bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3(
                    ((i & 1) == 0) ? b.min.x : b.max.x,
                    ((i & 2) == 0) ? b.min.y : b.max.y,
                    ((i & 4) == 0) ? b.min.z : b.max.z);

                Vector3 local = transform.InverseTransformPoint(corner);
                if (!init) { min = local; max = local; init = true; }
                else
                {
                    min = Vector3.Min(min, local);
                    max = Vector3.Max(max, local);
                }
            }
        }

        if (!init) return false;

        size = max - min;
        center = (min + max) * 0.5f;   // 相对枢轴的偏移：弹头那一侧更远
        return true;
    }

    void Update()
    {
        // 手动倒计时替代 Destroy(gameObject, lifeTime)，避免对象池复用时被旧的 Destroy 销毁
        lifeTimer -= Time.deltaTime;
        if (lifeTimer <= 0f)
        {
            ObjectPoolManager.Return(gameObject);
            return;
        }

        // 目标已销毁、已被回收到对象池、或已死亡时直接回收子弹
        if (target == null || !target.gameObject.activeInHierarchy || (targetEnemy != null && targetEnemy.IsDead))
        {
            ObjectPoolManager.Return(gameObject);
            return;
        }

        Vector3 toTarget = target.position - transform.position;
        float distance = toTarget.magnitude;

        // 命中判定用距离，不用物理碰撞：判定半径取 max(hitDistance, step)，防止高速穿模
        float step = speed * Time.deltaTime;

        if (distance <= Mathf.Max(hitDistance, step))
        {
            Hit();
            return;
        }

        Vector3 dir = toTarget / Mathf.Max(distance, 0.0001f);

        // 直线飞行用世界空间位移：朝向里带了模型修正（modelFix）
        transform.position += dir * step;

        // 朝向：先对准飞行方向，再叠上模型自身的朝向修正
        transform.rotation = Quaternion.LookRotation(dir) * modelFix;
    }

    private void Hit()
    {
        if (targetEnemy != null && !targetEnemy.IsDead)
        {
            targetEnemy.TakeDamage(damage);
        }

        if (explosionEffect != null)
        {
            ObjectPoolManager.Instance.PlayEffect(explosionEffect, transform.position, transform.rotation, 1f);
        }

        ObjectPoolManager.Return(gameObject);
    }
}
