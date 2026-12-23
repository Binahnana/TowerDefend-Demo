using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class EnemyStatData
{
    public string id;
    public string name;
    public float maxHP = 100f;
    public float speed = 5f;
}

[Serializable]
public class WaveJsonData
{
    public int wave;
    public string enemyId;
    public int count;
    public float rate = 1f;
    public bool enable = true;
}

[Serializable]
public class EnemyConfigDatabase
{
    public List<EnemyStatData> enemies = new List<EnemyStatData>();
    public List<WaveJsonData> waves = new List<WaveJsonData>();
}

/// <summary>
/// 敌人 JSON 配置加载器：从 Assets/Resources/enemies.json 读取敌人属性与波次数据。
/// 使用 Unity 内置 JsonUtility，无需额外第三方库，支持全平台同步加载。
/// </summary>
public static class EnemyDataLoader
{
    public const string ResourcePath = "enemies";

    private static EnemyConfigDatabase database;
    private static Dictionary<string, EnemyStatData> statMap;
    private static bool loaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ResetCacheOnLoad()
    {
        loaded = false;
        database = null;
        statMap = null;
    }

    /// <summary>重新从 Resources/enemies.json 读取配置</summary>
    public static void Reload()
    {
        loaded = false;
        EnsureLoaded();
    }

    public static bool TryGetEnemyStat(string enemyId, out EnemyStatData stat)
    {
        EnsureLoaded();
        if (statMap != null && !string.IsNullOrEmpty(enemyId))
        {
            return statMap.TryGetValue(enemyId, out stat);
        }
        stat = null;
        return false;
    }

    public static List<WaveJsonData> GetWaves()
    {
        EnsureLoaded();
        if (database != null && database.waves != null)
        {
            return database.waves;
        }
        return null;
    }

    private static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;

        statMap = new Dictionary<string, EnemyStatData>(StringComparer.OrdinalIgnoreCase);

        TextAsset jsonAsset = Resources.Load<TextAsset>(ResourcePath);
        if (jsonAsset == null || string.IsNullOrWhiteSpace(jsonAsset.text))
        {
            Debug.LogWarning("[EnemyDataLoader] 未找到 Assets/Resources/" + ResourcePath + ".json，将使用预制体和 Inspector 中的默认配置。");
            database = null;
            return;
        }

        try
        {
            database = JsonUtility.FromJson<EnemyConfigDatabase>(jsonAsset.text);
        }
        catch (Exception ex)
        {
            Debug.LogError("[EnemyDataLoader] 解析 " + ResourcePath + ".json 失败：" + ex.Message);
            database = null;
            return;
        }

        if (database == null) return;

        if (database.enemies != null)
        {
            for (int i = 0; i < database.enemies.Count; i++)
            {
                EnemyStatData entry = database.enemies[i];
                if (entry == null || string.IsNullOrEmpty(entry.id)) continue;
                statMap[entry.id.Trim()] = entry;
            }
        }

        int waveCount = database.waves != null ? database.waves.Count : 0;
        Debug.Log("[EnemyDataLoader] 已加载 " + ResourcePath + ".json：敌人配置 " + statMap.Count + " 项，波次配置 " + waveCount + " 波。");
    }
}
