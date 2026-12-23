using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 可被对象池回收的对象接口。
/// 每次从池中取出时调用 OnSpawned，归还到池中时调用 OnDespawned。
/// </summary>
public interface IPoolable
{
    void OnSpawned();
    void OnDespawned();
}

/// <summary>
/// 挂载在池化实例上的轻量级标记组件，用于记录所属预制体和防止重复回收。
/// </summary>
public class PooledObject : MonoBehaviour
{
    public GameObject Prefab { get; private set; }
    public bool IsInPool { get; set; }
    public Vector3 PrefabLocalScale { get; private set; }
    public int SpawnToken { get; private set; }

    public void Init(GameObject prefab)
    {
        Prefab = prefab;
        PrefabLocalScale = prefab != null ? prefab.transform.localScale : transform.localScale;
        IsInPool = false;
    }

    public int NextSpawnToken()
    {
        SpawnToken++;
        return SpawnToken;
    }
}

/// <summary>
/// 通用对象池管理器（当前场景级单例，无需手动挂载到场景中）。
/// 统一复用子弹、敌人和粒子特效，减少频繁 Instantiate / Destroy 带来的 GC 与卡顿。
/// </summary>
public class ObjectPoolManager : MonoBehaviour
{
    private static ObjectPoolManager instance;
    private static bool isQuitting = false;

    public static ObjectPoolManager Instance
    {
        get
        {
            if (isQuitting) return null;
            if (instance == null)
            {
                instance = FindFirstObjectByType<ObjectPoolManager>();
                if (instance == null)
                {
                    GameObject go = new GameObject("[ObjectPoolManager]");
                    instance = go.AddComponent<ObjectPoolManager>();
                }
            }
            return instance;
        }
    }

    public static bool HasInstance => instance != null && !isQuitting;

    private readonly Dictionary<GameObject, Queue<GameObject>> pools = new Dictionary<GameObject, Queue<GameObject>>();
    private readonly Dictionary<GameObject, Transform> poolContainers = new Dictionary<GameObject, Transform>();

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        isQuitting = false;
    }

    private void OnApplicationQuit()
    {
        isQuitting = true;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
        pools.Clear();
        poolContainers.Clear();
    }

    /// <summary>
    /// 预热指定预制体的对象池，避免首次大量生成时卡顿。
    /// </summary>
    public void Prewarm(GameObject prefab, int count)
    {
        if (prefab == null || count <= 0) return;

        Queue<GameObject> queue = GetOrCreateQueue(prefab);
        Transform container = GetOrCreateContainer(prefab);

        for (int i = 0; i < count; i++)
        {
            GameObject obj = CreateNewInstance(prefab, container);
            obj.SetActive(false);

            PooledObject pooled = obj.GetComponent<PooledObject>();
            pooled.IsInPool = true;
            queue.Enqueue(obj);
        }
    }

    /// <summary>
    /// 从对象池取出一个实例（池为空时自动扩容实例化）。
    /// </summary>
    public GameObject Get(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
    {
        if (prefab == null) return null;

        Queue<GameObject> queue = GetOrCreateQueue(prefab);
        GameObject obj = null;

        while (queue.Count > 0)
        {
            GameObject candidate = queue.Dequeue();
            if (candidate != null)
            {
                obj = candidate;
                break;
            }
        }

        if (obj == null)
        {
            obj = CreateNewInstance(prefab, parent);
        }

        PooledObject pooled = obj.GetComponent<PooledObject>();
        pooled.IsInPool = false;
        pooled.NextSpawnToken();

        Transform t = obj.transform;
        t.SetParent(parent, false);
        t.position = position;
        t.rotation = rotation;
        t.localScale = pooled.PrefabLocalScale;

        obj.SetActive(true);

        IPoolable[] poolables = obj.GetComponents<IPoolable>();
        for (int i = 0; i < poolables.Length; i++)
        {
            poolables[i].OnSpawned();
        }

        return obj;
    }

    /// <summary>
    /// 便捷方法：从对象池播放一次性的粒子特效，并在指定时间后自动回收。
    /// </summary>
    public GameObject PlayEffect(GameObject effectPrefab, Vector3 position, Quaternion rotation, float duration)
    {
        if (effectPrefab == null) return null;

        GameObject effect = Get(effectPrefab, position, rotation);
        if (effect == null) return null;

        ParticleSystem[] particleSystems = effect.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < particleSystems.Length; i++)
        {
            particleSystems[i].Clear(true);
            particleSystems[i].Play(true);
        }

        if (duration > 0f)
        {
            Return(effect, duration);
        }

        return effect;
    }

    /// <summary>
    /// 静态安全回收：若实例来自对象池则回收，否则退回 Destroy。
    /// </summary>
    public static void Return(GameObject obj)
    {
        if (obj == null) return;

        if (!HasInstance || obj.GetComponent<PooledObject>() == null)
        {
            Destroy(obj);
            return;
        }

        instance.ReturnInternal(obj);
    }

    /// <summary>
    /// 延迟回收：在指定秒数后自动归还到对象池（带令牌校验，防止对象已被提前复用后误回收）。
    /// </summary>
    public static void Return(GameObject obj, float delay)
    {
        if (obj == null) return;

        if (delay <= 0f)
        {
            Return(obj);
            return;
        }

        if (!HasInstance)
        {
            Destroy(obj, delay);
            return;
        }

        PooledObject pooled = obj.GetComponent<PooledObject>();
        if (pooled == null)
        {
            Destroy(obj, delay);
            return;
        }

        instance.StartCoroutine(instance.ReturnAfterDelay(obj, pooled, pooled.SpawnToken, delay));
    }

    private IEnumerator ReturnAfterDelay(GameObject obj, PooledObject pooled, int token, float delay)
    {
        yield return new WaitForSeconds(delay);

        if (obj == null || pooled == null) yield break;
        if (pooled.IsInPool || pooled.SpawnToken != token) yield break;

        ReturnInternal(obj);
    }

    private void ReturnInternal(GameObject obj)
    {
        if (obj == null) return;

        PooledObject pooled = obj.GetComponent<PooledObject>();
        if (pooled == null || pooled.Prefab == null)
        {
            Destroy(obj);
            return;
        }

        if (pooled.IsInPool) return;
        pooled.IsInPool = true;

        IPoolable[] poolables = obj.GetComponents<IPoolable>();
        for (int i = 0; i < poolables.Length; i++)
        {
            poolables[i].OnDespawned();
        }

        // 停止粒子系统，防止下次取出时残留旧粒子
        ParticleSystem[] particleSystems = obj.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < particleSystems.Length; i++)
        {
            particleSystems[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        Transform container = GetOrCreateContainer(pooled.Prefab);
        obj.SetActive(false);
        obj.transform.SetParent(container, false);

        Queue<GameObject> queue = GetOrCreateQueue(pooled.Prefab);
        queue.Enqueue(obj);
    }

    private GameObject CreateNewInstance(GameObject prefab, Transform parent)
    {
        GameObject obj = Instantiate(prefab, parent);
        PooledObject pooled = obj.GetComponent<PooledObject>();
        if (pooled == null)
        {
            pooled = obj.AddComponent<PooledObject>();
        }
        pooled.Init(prefab);
        return obj;
    }

    private Queue<GameObject> GetOrCreateQueue(GameObject prefab)
    {
        if (!pools.TryGetValue(prefab, out Queue<GameObject> queue))
        {
            queue = new Queue<GameObject>();
            pools[prefab] = queue;
        }
        return queue;
    }

    private Transform GetOrCreateContainer(GameObject prefab)
    {
        if (!poolContainers.TryGetValue(prefab, out Transform container) || container == null)
        {
            GameObject containerGO = new GameObject("Pool_" + prefab.name);
            containerGO.transform.SetParent(transform, false);
            container = containerGO.transform;
            poolContainers[prefab] = container;
        }
        return container;
    }
}
