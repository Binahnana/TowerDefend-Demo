using System;
using UnityEngine;

[Serializable]
public class enemywaves
{
    [Tooltip("敌人预制体：拖 Assets/prefab 里的 prefab 资源，不要拖场景 Hierarchy 里的物体")]
    public GameObject enemyPrefab; // 敌人预制体

    [Tooltip("这一波生成多少只（填 0 就是不生成这一波）")]
    public int count;

    [Tooltip("这一波里每只敌人之间的间隔（秒），填 0 会用 GameManger 里的最小间隔")]
    public float rate = 1f;

    [Tooltip("取消勾选可以临时跳过这一波。注意：不要用列表元素左边的复选框来禁用，那样会清空里面的引用")]
    public bool enable = true;
}
