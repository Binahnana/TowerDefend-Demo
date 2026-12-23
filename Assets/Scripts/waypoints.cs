using System.Collections.Generic;
using UnityEngine;

public class waypoints : MonoBehaviour
{
    public static waypoints Instance { get; private set; }
    private List<Transform> waypointsList;
    void Awake()
    {
        Instance = this;
        begin();
    }

    /// <summary>
    /// 安全获取实例：Awake 还没跑（脚本执行顺序不定）或者实例已经丢掉时，
    /// 现场在场景里再找一次，避免 enemy 那边直接空引用刷屏。
    /// </summary>
    public static waypoints Get()
    {
        if (Instance == null)
        {
            Instance = Object.FindFirstObjectByType<waypoints>();
        }
        return Instance;
    }
   private void begin()
    {
    
        Transform[]  tansform= GetComponentsInChildren<Transform>();
        waypointsList = new List<Transform>(tansform);
        waypointsList.RemoveAt(0);
    }

   public int Getlength()
    {
        return waypointsList.Count;
    }
    public Transform GetWaypoint(int index)
    {
        if (index >= 0 && index < waypointsList.Count)
        {
            return waypointsList[index];
        }
        else
        {
            Debug.LogError("Index out of range: " + index);
            return null;
        }
    }
}
