using System;

/// <summary>
/// 全局事件总线（观察者模式），用于解耦敌人、炮塔、波次管理、经济系统和结束界面之间的直接引用。
/// 订阅者需在 OnEnable 中注册事件、在 OnDisable 中注销事件，避免内存泄漏和空引用。
/// </summary>
public static class GameEvents
{
    // ---------- 敌人生命周期事件 ----------
    /// <summary>敌人生成/从对象池激活时触发</summary>
    public static event Action<enemy> OnEnemySpawned;

    /// <summary>敌人被击杀时触发</summary>
    public static event Action<enemy> OnEnemyDied;

    /// <summary>敌人到达终点时触发</summary>
    public static event Action<enemy> OnEnemyReachedGoal;

    /// <summary>敌人离开战场（被击杀或到达终点准备回池）时触发</summary>
    public static event Action<enemy> OnEnemyDespawned;

    // ---------- 波次事件 ----------
    /// <summary>新波次开始时触发（参数为从 1 开始的波次编号）</summary>
    public static event Action<int> OnWaveStarted;

    /// <summary>某波次全部敌人被清除时触发（参数为从 1 开始的波次编号）</summary>
    public static event Action<int> OnWaveCleared;

    /// <summary>所有波次结束时触发</summary>
    public static event Action OnAllWavesCompleted;

    // ---------- 经济与 UI 事件 ----------
    /// <summary>金币数量变化时触发（参数为当前总金额）</summary>
    public static event Action<int> OnMoneyChanged;

    /// <summary>金币不足时触发</summary>
    public static event Action OnMoneyInsufficient;

    // ---------- 游戏状态事件 ----------
    /// <summary>游戏结束时触发</summary>
    public static event Action OnGameOver;

    public static void RaiseEnemySpawned(enemy e) => OnEnemySpawned?.Invoke(e);
    public static void RaiseEnemyDied(enemy e) => OnEnemyDied?.Invoke(e);
    public static void RaiseEnemyReachedGoal(enemy e) => OnEnemyReachedGoal?.Invoke(e);
    public static void RaiseEnemyDespawned(enemy e) => OnEnemyDespawned?.Invoke(e);

    public static void RaiseWaveStarted(int waveNumber) => OnWaveStarted?.Invoke(waveNumber);
    public static void RaiseWaveCleared(int waveNumber) => OnWaveCleared?.Invoke(waveNumber);
    public static void RaiseAllWavesCompleted() => OnAllWavesCompleted?.Invoke();

    public static void RaiseMoneyChanged(int currentMoney) => OnMoneyChanged?.Invoke(currentMoney);
    public static void RaiseMoneyInsufficient() => OnMoneyInsufficient?.Invoke();

    public static void RaiseGameOver() => OnGameOver?.Invoke();
}
