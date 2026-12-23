using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManger : MonoBehaviour
{
    [Header("刷怪设置")]
    public Transform spawnPoint;          // 敌人出生点
    public List<enemywaves> waves;        // 波次列表

    [Header("时间设置")]
    public float startDelay = 0.5f;       // 开始刷怪前的等待
    public float minSpawnInterval = 0.5f; // 同一波内两只敌人之间的最小间隔，防止 rate=0 时同一帧全冒出来
    [Tooltip("上一波敌人全部清除后，再等几秒开始下一波（填 0 = 清完立刻开始）")]
    public float waveInterval = 1f;
    [Tooltip("单波最长等待秒数，超时就强制开下一波；填 0 = 一直等下去（推荐）")]
    public float waveTimeout = 0f;

    // 通过事件驱动追踪当前波次存活敌人数量，避免每帧遍历子物体
    private readonly HashSet<enemy> activeWaveEnemies = new HashSet<enemy>();

    private void OnEnable()
    {
        GameEvents.OnEnemyDespawned += HandleEnemyDespawned;
    }

    private void OnDisable()
    {
        GameEvents.OnEnemyDespawned -= HandleEnemyDespawned;
    }

    private void HandleEnemyDespawned(enemy despawnedEnemy)
    {
        if (despawnedEnemy == null) return;
        activeWaveEnemies.Remove(despawnedEnemy);
    }

    void Start()
    {
        StartCoroutine(SpawnWaves());
    }

    IEnumerator SpawnWaves()
    {
        if (spawnPoint == null)
        {
            Debug.LogError("[GameManger] spawnPoint（出生点）没有赋值，刷怪已停止。请把一个 Transform 拖进去。");
            yield break;
        }
        if (waves == null || waves.Count == 0)
        {
            Debug.LogWarning("[GameManger] waves 列表是空的，不会生成任何敌人。");
            yield break;
        }

        yield return new WaitForSeconds(startDelay);

        for (int w = 0; w < waves.Count; w++)
        {
            enemywaves wave = waves[w];

            // 列表里的元素有可能被“清空”，所以每一项都要判空
            if (wave == null || !wave.enable || wave.enemyPrefab == null || wave.count <= 0)
            {
                Debug.LogWarning("[GameManger] 第 " + (w + 1) + " 波没有敌人预制体 / 未勾选 / count<=0，已跳过。");
                continue;
            }

            activeWaveEnemies.Clear();
            int waveNumber = w + 1;
            GameEvents.RaiseWaveStarted(waveNumber);

            Debug.Log("[GameManger] 第 " + waveNumber + " 波开始，生成 " + wave.enemyPrefab.name + " x" + wave.count);

            for (int i = 0; i < wave.count; i++)
            {
                // 从对象池获取敌人，替代 Instantiate
                GameObject enemyGO = ObjectPoolManager.Instance.Get(wave.enemyPrefab, spawnPoint.position, Quaternion.identity);
                if (enemyGO != null)
                {
                    enemy e = enemyGO.GetComponent<enemy>();
                    if (e != null && e.enabled && !e.IsDead)
                    {
                        activeWaveEnemies.Add(e);
                    }
                }

                // 最后一只后面不用再等，直接进入等待清场
                if (i < wave.count - 1)
                    yield return new WaitForSeconds(Mathf.Max(wave.rate, minSpawnInterval));
            }

            // 等待当前波次敌人全部离场（由 OnEnemyDespawned 事件更新 activeWaveEnemies）
            float waited = 0f;
            while (CountAlive() > 0)
            {
                waited += Time.deltaTime;
                if (waveTimeout > 0f && waited >= waveTimeout)
                {
                    Debug.LogWarning("[GameManger] 第 " + waveNumber + " 波等待超过 " + waveTimeout + " 秒，强制开始下一波。");
                    break;
                }
                yield return null;
            }

            activeWaveEnemies.Clear();
            GameEvents.RaiseWaveCleared(waveNumber);
            Debug.Log("[GameManger] 第 " + waveNumber + " 波已全部清除。");

            if (waveInterval > 0f)
                yield return new WaitForSeconds(waveInterval);
        }

        GameEvents.RaiseAllWavesCompleted();
        Debug.Log("[GameManger] 所有波次结束。");
    }

    private int CountAlive()
    {
        activeWaveEnemies.RemoveWhere(e => e == null || !e.gameObject.activeInHierarchy || !e.enabled || e.IsDead);
        return activeWaveEnemies.Count;
    }

    public void OnExit()
    {
        SceneManager.LoadScene("Start");
    }
}
