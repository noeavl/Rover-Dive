using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Instancia el monstruo del nivel al cargarlo (S5-04). El prefab y la posición los serializa
/// <see cref="LevelDefinition"/>; el perfil decide si debe existir y qué acciones tiene.
/// </summary>
public static class MonsterSpawner
{
    /// <summary>Crea el monstruo de <paramref name="level"/> si procede. Devuelve la instancia o null.</summary>
    public static GameObject Spawn(LevelDefinition level)
    {
        if (level == null || level.MonsterPrefab == null)
        {
            return null;
        }

        if (!MonsterController.ShouldSpawn(level.Monster, level.HasThreats))
        {
            return null;
        }

        MonsterController existing = Object.FindFirstObjectByType<MonsterController>();
        if (existing != null)
        {
            return existing.gameObject;
        }

        GameObject monster = Object.Instantiate(level.MonsterPrefab);
        monster.SetActive(true);
        monster.name = "Monstruo";
        monster.transform.position = level.MonsterSpawnWorld;

        MonsterController controller = monster.GetComponent<MonsterController>();
        if (controller != null && MonsterController.TryResolveMapBounds(level, out Bounds bounds))
        {
            controller.MapBounds = bounds;
        }

        MonsterVehicleReactionController reactions = monster.GetComponent<MonsterVehicleReactionController>();
        if (reactions != null)
        {
            reactions.ApplyProfile(level.Monster);
        }

        Physics.SyncTransforms();
        return monster;
    }
}