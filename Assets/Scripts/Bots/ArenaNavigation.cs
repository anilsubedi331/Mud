using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Works out where bots can walk when the scene starts, from the solid parts of the arena.</summary>
[DefaultExecutionOrder(-100)]
public class ArenaNavigation : MonoBehaviour
{
    [SerializeField] Transform arena;
    [SerializeField] float bodyRadius = 0.42f;
    [SerializeField] float bodyHeight = 1.7f;
    [SerializeField] float stepHeight = 0.3f;

    NavMeshDataInstance instance;

    void OnEnable()
    {
        var sources = new List<NavMeshBuildSource>();
        var ignored = new List<NavMeshBuildMarkup>();
        foreach (MudPuddle puddle in arena.GetComponentsInChildren<MudPuddle>())
            ignored.Add(new NavMeshBuildMarkup { root = puddle.transform, ignoreFromBuild = true });

        NavMeshBuilder.CollectSources(arena, Physics.AllLayers, NavMeshCollectGeometry.PhysicsColliders, 0, ignored, sources);

        NavMeshBuildSettings settings = NavMesh.GetSettingsByIndex(0);
        settings.agentRadius = bodyRadius;
        settings.agentHeight = bodyHeight;
        settings.agentClimb = stepHeight;

        var bounds = new Bounds(arena.position, Vector3.one * 60f);
        instance = NavMesh.AddNavMeshData(NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity));
    }

    void OnDisable() => instance.Remove();
}
