// Assets/Tests/Editor/LevelProfileTests.cs
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S5-04 — Perfiles del monstruo por nivel (GDD 17.1/17.2): el tutorial no tiene monstruo y el nivel 2
/// usa el completo. El perfil reducido (reacciones 1–3, «Soltar frutos», sin Abollar/Destruir) sigue
/// existiendo como configuración probada; el contacto sigue siendo letal.
/// </summary>
public class LevelProfileTests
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

    [Test]
    public void ReducedProfileDisablesDentAndDestroy()
    {
        MonsterReactionConfig config = MonsterReactionConfig.CreateDefault();

        config.ApplyProfile(MonsterProfile.Reduced);

        Assert.AreEqual(201, config.dentMinReaction);
        Assert.AreEqual(201, config.destroyMinReaction);
        Assert.AreEqual(MonsterReactionConfig.DefaultFollowingMaxReaction, config.followingMaxReaction);
    }

    [Test]
    public void FullProfileEnablesAllActions()
    {
        MonsterReactionConfig config = MonsterReactionConfig.CreateDefault();
        config.ApplyProfile(MonsterProfile.Reduced);
        config.ApplyProfile(MonsterProfile.Full);

        Assert.AreEqual(MonsterReactionConfig.DefaultDentMinReaction, config.dentMinReaction);
        Assert.AreEqual(MonsterReactionConfig.DefaultDestroyMinReaction, config.destroyMinReaction);
    }

    [Test]
    public void ReducedProfileDisablesRockDestruction()
    {
        var rockGO = NewObject("Rock");
        var rock = rockGO.AddComponent<LaRoca>();

        rock.ApplyProfile(MonsterProfile.Reduced);
        Assert.IsFalse(rock.DestructiveEnabled);

        rock.ApplyProfile(MonsterProfile.Full);
        Assert.IsTrue(rock.DestructiveEnabled);
    }

    [Test]
    public void Level1HasNoMonsterAndLevel2UsesFull()
    {
        Assert.AreEqual(MonsterProfile.None, Mision1TutorialLayout.Monster,
            "La Misión 1 (tutorial) no tiene monstruo");
        Assert.AreEqual(MonsterProfile.Full, Mision2PlanoLayout.Monster);
    }

    [Test]
    public void ReducedProfileStillKillsOnContact()
    {
        GameObject monster = MonsterBuilder.BuildMonsterHierarchy();
        spawned.Add(monster);
        MonsterContactController contact = monster.GetComponentInChildren<MonsterContactController>();
        MonsterHitbox hitbox = monster.GetComponentInChildren<MonsterHitbox>();
        hitbox.SetReduced(false);

        GameObject vehicle = NewObject("Vehicle_Profile_Test");
        vehicle.transform.position = new Vector3(700f, 0f, 700f);
        Rigidbody body = vehicle.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        Collider collider = vehicle.AddComponent<BoxCollider>();
        vehicle.AddComponent<VehicleMovementController>();
        vehicle.AddComponent<VehicleTerrainGuard>();
        var seat = NewObject("PlayerSeat");
        seat.transform.SetParent(vehicle.transform, false);
        seat.AddComponent<CabinDent>();
        VehicleCabinDamage damage = vehicle.AddComponent<VehicleCabinDamage>();
        damage.ResolveDependencies();

        contact.OnTriggerEnter(collider);

        Assert.IsTrue(damage.IsDestroyed, "El perfil reducido no desactiva la derrota por contacto");
    }

    [Test]
    public void LevelWithoutThreatsDoesNotSpawnTheMonster()
    {
        Assert.IsFalse(MonsterController.ShouldSpawn(MonsterProfile.Full, false));
        Assert.IsFalse(MonsterController.ShouldSpawn(MonsterProfile.Reduced, false));
        Assert.IsFalse(MonsterController.ShouldSpawn(MonsterProfile.None, true));
        Assert.IsTrue(MonsterController.ShouldSpawn(MonsterProfile.Reduced, true));
        Assert.IsTrue(MonsterController.ShouldSpawn(MonsterProfile.Full, true));
    }
}
