using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class NavTool
{
    public static string Inspect()
    {
        var nurse = GameObject.Find("NurseFPS");
        var hosp = GameObject.Find("Hospital_Structure");
        var spawn = GameObject.Find("PlayerSpawn");
        var surf = Object.FindFirstObjectByType<NavMeshSurface>();
        var agent = nurse != null ? nurse.GetComponent<NavMeshAgent>() : null;
        var s = NavMesh.GetSettingsByID(0);
        var pStart = spawn != null ? spawn.transform.position : (nurse != null ? nurse.transform.position : Vector3.zero);
        var pRoom = hosp != null ? hosp.transform.TransformPoint(new Vector3(12f, 0f, 17f)) : Vector3.zero;

        var path = new NavMeshPath();
        bool ok = NavMesh.CalculatePath(pStart, pRoom, NavMesh.AllAreas, path);

        NavMeshHit hStart, hRoom;
        bool onStart = NavMesh.SamplePosition(pStart, out hStart, 2f, NavMesh.AllAreas);
        bool onRoom = NavMesh.SamplePosition(pRoom, out hRoom, 2f, NavMesh.AllAreas);

        string cornerList = "";
        for (int i = 0; i < path.corners.Length; i++)
            cornerList += (i > 0 ? " -> " : "") + path.corners[i].ToString("F2");

        return $"nursePos={nurse?.transform.position}, spawnPos={pStart}, roomPos={pRoom}, " +
               $"settingRadius={s.agentRadius}, agentCompRadius={agent?.radius}, " +
               $"surfGeo={surf?.useGeometry}, surfHasData={surf?.navMeshData != null}, " +
               $"onStart={onStart}({hStart.position:F2}), onRoom={onRoom}({hRoom.position:F2}), " +
               $"calcOk={ok}, pathStatus={path.status}, corners=[{cornerList}]";
    }
}
