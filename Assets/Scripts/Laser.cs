using UnityEngine;

// 激光炮：继承 rigbody（所以"只转头部"那套照旧），把"发射子弹"换成"画一条光线并持续掉血"
public class Laser : rigbody
{
    [Tooltip("命中特效预制体（Assets/prefab/effect/LaserEffect.prefab）。激光打到谁，就在谁身上播")]
    public GameObject LaserEffect;

    [Tooltip("命中特效朝向修正（度）。粒子锥默认朝特效自身的 +Z，代码会把它对准炮塔")]
    public Vector3 effectEulerOffset = Vector3.zero;

    [Tooltip("命中特效缩放（敌人模型一般 3 倍大，特效太小就调大它）")]
    public float effectScale = 3f;

    [Tooltip("强制特效循环播放：激光会一直打同一个敌人，特效只播一次会显得断断续续")]
    public bool forceLoop = true;

    [Tooltip("特效离敌人表面再往外留多少余量（防止粒子一出生就被敌人模型挡住）")]
    public float effectSurfaceOffset = 0.3f;

    public float damagePerSecond = 60f;   // 激光每秒伤害
    public LineRenderer lineRenderer;     // 光线渲染器（Laser Beamer 预制体上的 laser 物体）
    public Transform Startpoint;          // 光束起点（留空就用 firePoint）

    [Tooltip("光线材质。预制体上没 LineRenderer 时，代码会自己加一个并用这个材质")]
    public Material lineMaterial;

    private Vector3 startLocal;           // 起点相对"炮塔头部"的局部坐标
    private bool hasStartLocal;

    private GameObject effectInstance;    // 当前正在播的命中特效实例（不是预制体本身）
    private Transform effectTarget;       // 这个特效跟着哪个敌人
    private float effectRadius = 1f;      // 目标"表面半径"（决定特效放在模型外面多远）

    protected override void OnReady()
    {
        Transform beamStart = Startpoint != null ? Startpoint : firePoint;
        Transform head = RotatingHead;

        if (beamStart != null && head != null)
        {
            // 把起点的世界坐标换算成"相对头部"的局部坐标：头部转，光束起点跟着转。
            // 场景里 Startpoint / firePoint 往往挂在根节点上（不跟着头部转），
            // 那样光束会一直从固定位置射出，看起来就像"炮塔没转"。
            startLocal = head.InverseTransformPoint(beamStart.position);
            hasStartLocal = true;
        }

        // 预制体上没挂 LineRenderer（比如升级版 variant）就在运行时自己加一个，保证光束能画出来
        if (lineRenderer == null)
        {
            lineRenderer = GetComponent<LineRenderer>();
            if (lineRenderer == null) lineRenderer = gameObject.AddComponent<LineRenderer>();
            lineRenderer.useWorldSpace = true;
            lineRenderer.positionCount = 2;
            lineRenderer.startWidth = 0.08f;
            lineRenderer.endWidth = 0.08f;
            if (lineMaterial != null) lineRenderer.material = lineMaterial;
            lineRenderer.enabled = false;
            Debug.Log("[Laser] " + name + " 没有 Line Renderer，已在运行时自动创建一个", this);
        }
        if (LaserEffect == null)
            Debug.LogWarning("[Laser] " + name + " 的 Laser Effect 没有赋值，打中敌人不会有特效。", this);
    }

    protected override void attack()
    {
        // 第一个还活着的敌人（GetFirstTarget 内部会清掉已销毁的）
        Transform target = GetFirstTarget();

        if (target == null)
        {
            if (lineRenderer != null) lineRenderer.enabled = false;   // 没敌人就收起光束
            DestroyEffect();
            return;
        }

        if (lineRenderer != null)
        {
            lineRenderer.positionCount = 2;
            lineRenderer.SetPosition(0, BeamStartPosition());
            lineRenderer.SetPosition(1, target.position);
            lineRenderer.enabled = true;
        }

        UpdateHitEffect(target);   // 敌人身上的命中特效（粒子朝炮塔方向喷）

        enemy targetEnemy = target.GetComponent<enemy>();
        if (targetEnemy != null) targetEnemy.TakeDamage(damagePerSecond * Time.deltaTime);
    }

    /// <summary>光束起点：跟着炮塔头部一起转</summary>
    private Vector3 BeamStartPosition()
    {
        Transform head = RotatingHead;
        if (hasStartLocal && head != null) return head.TransformPoint(startLocal);

        if (Startpoint != null) return Startpoint.position;
        if (firePoint != null) return firePoint.position;
        return transform.position;
    }

    /// <summary>
    /// 命中特效：同一个敌人只保持一个实例（绝不能每帧 Instantiate，也不能直接挪预制体）。
    /// 位置贴着敌人，朝向让粒子锥的 +Z 指向炮塔 —— 火花就是朝炮台方向溅出来的。
    /// </summary>
    private void UpdateHitEffect(Transform target)
    {
        if (LaserEffect == null) return;

        // 从敌人指向炮塔（粒子要朝这个方向喷）
        Vector3 toTurret = BeamStartPosition() - target.position;
        Vector3 dirToTurret = toTurret.sqrMagnitude > 0.0001f ? toTurret.normalized : transform.forward;

        // 换目标了：先收掉旧的，再给新目标创建一个
        if (effectInstance == null || effectTarget != target)
        {
            DestroyEffect();

            // 关键：不能把特效直接放在敌人中心。敌人是个 3 倍大的球，
            // 粒子从球心出发、飞得又短（speed 3.39 × lifetime 0.34 ≈ 1.1），
            // 整段都埋在模型里面 —— 看起来就是"根本没有特效"。
            // 所以贴在"朝炮塔那一面"的表面上，粒子再朝炮塔喷出去。
            effectRadius = TargetRadius(target);
            Vector3 spawnPos = target.position + dirToTurret * effectRadius;

            effectInstance = ObjectPoolManager.Instance.Get(LaserEffect, spawnPos, Quaternion.identity);
            // ObjectPoolManager.Get 每次都会恢复 prefab 原始 localScale，因此这里乘以 effectScale 不会无限叠加
            effectInstance.transform.localScale = effectInstance.transform.localScale * Mathf.Max(effectScale, 0.01f);
            effectTarget = target;

            // 保险：把特效里所有粒子系统强制播一遍（含被禁用的子物体）
            ParticleSystem[] particleSystems = effectInstance.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < particleSystems.Length; i++)
            {
                if (forceLoop)
                {
                    // 激光会持续打同一个敌人，特效只播一次就停会显得断断续续
                    ParticleSystem.MainModule main = particleSystems[i].main;
                    main.loop = true;
                }
                particleSystems[i].Clear();
                particleSystems[i].Play(true);
            }

            if (particleSystems.Length == 0)
                Debug.LogWarning("[Laser] 特效预制体 " + LaserEffect.name + " 里没有 ParticleSystem，确认拖进来的是特效预制体", this);
            else
                Debug.Log("[Laser] 命中特效已生成：" + target.name + " 位置=" + spawnPos + " 半径=" + effectRadius, this);
        }

        if (effectInstance == null || effectTarget == null) return;

        // 跟着敌人走，并且始终贴在"朝炮塔那一面"
        effectInstance.transform.position = effectTarget.position + dirToTurret * effectRadius;

        // 朝向：粒子锥的 +Z 对准炮塔
        if (toTurret.sqrMagnitude > 0.0001f)
        {
            effectInstance.transform.rotation = Quaternion.LookRotation(toTurret) * Quaternion.Euler(effectEulerOffset);
        }
    }

    /// <summary>敌人"表面半径"：取所有碰撞体的水平半径 + 一点余量，用来把特效放在模型外面</summary>
    private float TargetRadius(Transform target)
    {
        float radius = 0f;

        Collider[] colliders = target.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            if (!colliders[i].enabled) continue;
            Bounds b = colliders[i].bounds;
            float e = Mathf.Max(b.extents.x, b.extents.z);   // 只用水平半径
            if (e > radius) radius = e;
        }

        if (radius <= 0.01f) radius = 1f;   // 没有碰撞体的敌人（比如纯 Mesh）用一个保守值

        return radius + Mathf.Max(effectSurfaceOffset, 0f);
    }

    private void DestroyEffect()
    {
        if (effectInstance != null) ObjectPoolManager.Return(effectInstance);
        effectInstance = null;
        effectTarget = null;
    }

    protected override void OnDisable()
    {
        base.OnDisable();  // 确保取消 rigbody 中注册的 OnEnemyDespawned 事件
        DestroyEffect();   // 炮塔被销毁 / 关掉时，把特效归还对象池
    }
}
