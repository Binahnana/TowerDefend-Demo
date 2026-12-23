using System;
using UnityEngine;

// 炮塔种类：Inspector 里会显示成 Standard Turret / Missile Turret / Laser Turret
public enum TurretType
{
    StandardTurret,
    MissileTurret,
    LaserTurret
}

// 纯数据类（不是 MonoBehaviour），所以可以当作字段嵌在 build 里，
// Inspector 中会显示成 "Standard Turret Data" 那样的折叠组。
[Serializable]
public class turret
{
    public GameObject TurretPrefab;
    public int Cost;
    public GameObject TurretUpgradedPrefab;
    public int CostUpgraded;
    public TurretType Type;
}
