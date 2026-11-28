// Assets/Tests/Editor/MonsterSpawnerTests.cs
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S5-04 — El monstruo se instancia al cargar el nivel: respeta el prefab y la posición del nivel,
/// aplica el perfil y no se duplica; un nivel sin amenazas o sin prefab no lo crea.
/// </summary>
public class MonsterSpawnerTests
{
    private readonly List<GameObject> spawned = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < spawned.Count; i++)
        {
            if (spawned[i] != null)
            {
                Object.DestroyImmediate(spawned[i]);
            }
        }

        spawned.Clear();
    }

    private GameObject NewObject(string name)
    {
        GameObject go = new GameObject(name);
        spawned.Add(go);
        return go;
    }

    private LevelDefinition NewLevel(MonsterProfile profile, bool threats, GameObject prefab)
    {
        GameObject go = NewObject("Level_Test");
        go.transform.position = new Vector3(1000f, 0f, 1000f);
        LevelDefinition level = go.AddComponent<LevelDefinition>();
        level.Configure(
            1, "Test", threats, null, new LevelGoal[0], profile, prefab,
            new Vector3(0f, 0f, -20f));
        return level;
    }

    [Test]
    public void LevelWithoutPrefabDoesNotSpawn()
    {
        LevelDefinition level = NewLevel(MonsterProfile.Full, true, null);

        Assert.IsNull(MonsterSpawner.Spawn(level));
    }

    [Test]
    public void LevelWithoutThreatsDoesNotSpawn()
    {
        GameObject prefab = BuildPrefab();
        LevelDefinition level = NewLevel(MonsterProfile.Full, false, prefab);

        Assert.IsNull(MonsterSpawner.Spawn(level));
    }

    [Test]
    public void ReducedLevelSpawnsMonsterWithReducedProfile()
    {
        GameObject prefab = BuildPrefab();
        LevelDefinition level = NewLevel(MonsterProfile.Reduced, true, prefab);

        GameObject monster = MonsterSpawner.Spawn(level);
        spawned.Add(monster);

        Assert.IsNotNull(monster);
        Assert.Less(Vector3.Distance(level.MonsterSpawnWorld, monster.transform.position), 1e-3f);
        MonsterVehicleReactionController reactions = monster.GetComponent<MonsterVehicleReactionController>();
        Assert.AreEqual(201, reactions.Config.dentMinReaction);
        Assert.AreEqual(201, reactions.Config.destroyMinReaction);
    }

    [Test]
    public void FullLevelSpawnsMonsterWithFullProfile()
    {
        GameObject prefab = BuildPrefab();
        LevelDefinition level = NewLevel(MonsterProfile.Full, true, prefab);

        GameObject monster = MonsterSpawner.Spawn(level);
        spawned.Add(monster);

        MonsterVehicleReactionController reactions = monster.GetComponent<MonsterVehicleReactionController>();
        Assert.AreEqual(MonsterReactionConfig.DefaultDentMinReaction, reactions.Config.dentMinReaction);
    }

    [Test]
    public void ExistingMonsterIsNotDuplicated()
    {
        GameObject prefab = BuildPrefab();
        LevelDefinition level = NewLevel(MonsterProfile.Full, true, prefab);

        GameObject first = MonsterSpawner.Spawn(level);
        spawned.Add(first);
        GameObject second = MonsterSpawner.Spawn(level);

        Assert.AreSame(first, second);
    }

    private GameObject BuildPrefab()
    {
        // Plantilla mínima sin AssetDatabase: crear materiales en cada test dispara reimportaciones
        // que alargan la suite de spawner.
        GameObject prefab = NewObject("MonsterTemplate");
        prefab.AddComponent<MonsterController>();
        prefab.AddComponent<ProvisionalInterested>();
        prefab.AddComponent<MonsterAttentionController>();
        prefab.AddComponent<MonsterVehicleReactionController>();

        GameObject hitbox = NewObject("Hitbox");
        hitbox.transform.SetParent(prefab.transform, false);
        BoxCollider collider = hitbox.AddComponent<BoxCollider>();
        collider.isTrigger = true;
        hitbox.AddComponent<MonsterHitbox>();
        hitbox.AddComponent<MonsterContactController>();

        prefab.SetActive(false); // el original no debe contar como monstruo ya presente
        return prefab;
    }
}