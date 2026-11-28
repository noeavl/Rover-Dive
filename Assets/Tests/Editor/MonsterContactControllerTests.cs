// Assets/Tests/Editor/MonsterContactControllerTests.cs
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S5-04 — Contacto letal del monstruo (GDD 16.9/17.2): con la hitbox normal, tocar el vehículo
/// destruye por «Aplastamiento» aunque la Reacción sea 0 y no haya abolladura; con la hitbox reducida
/// no; restaurada vuelve a matar; y una sola derrota por intento.
/// </summary>
public class MonsterContactControllerTests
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

    private MonsterContactController ContactRig(out VehicleCabinDamage damage, out Collider vehicleCollider)
    {
        GameObject monster = MonsterBuilder.BuildMonsterHierarchy();
        spawned.Add(monster);
        MonsterContactController contact = monster.GetComponentInChildren<MonsterContactController>();
        MonsterHitbox hitbox = monster.GetComponentInChildren<MonsterHitbox>();
        hitbox.SetReduced(false);

        GameObject vehicle = NewObject("Vehicle_Contact_Test");
        vehicle.transform.position = new Vector3(500f, 0f, 500f);
        Rigidbody body = vehicle.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        vehicleCollider = vehicle.AddComponent<BoxCollider>();
        vehicle.AddComponent<VehicleMovementController>();
        vehicle.AddComponent<VehicleTerrainGuard>();
        var seat = NewObject("PlayerSeat");
        seat.transform.SetParent(vehicle.transform, false);
        seat.AddComponent<CabinDent>();
        damage = vehicle.AddComponent<VehicleCabinDamage>();
        damage.ResolveDependencies();

        return contact;
    }

    [Test]
    public void ContactWithNormalHitboxDestroysTheVehicle()
    {
        MonsterContactController contact = ContactRig(out VehicleCabinDamage damage, out Collider collider);

        contact.OnTriggerEnter(collider);

        Assert.IsTrue(damage.IsDestroyed);
        Assert.AreEqual(VehicleDestructionCause.Aplastamiento, damage.Guard.LastCause);
    }

    [Test]
    public void ContactAtReactionZeroStillDestroys()
    {
        MonsterContactController contact = ContactRig(out VehicleCabinDamage damage, out Collider collider);

        contact.OnTriggerEnter(collider);

        Assert.IsTrue(damage.IsDestroyed, "La derrota por contacto no depende de la Reacción");
    }

    [Test]
    public void ReducedHitboxDoesNotDestroyWhileDenting()
    {
        MonsterContactController contact = ContactRig(out VehicleCabinDamage damage, out Collider collider);
        MonsterHitbox hitbox = Object.FindFirstObjectByType<MonsterHitbox>();
        hitbox.SetReduced(true);

        contact.OnTriggerEnter(collider);

        Assert.IsFalse(damage.IsDestroyed, "El acercamiento de «Abollar cabina» no mata");
    }

    [Test]
    public void AfterRestoringTheHitboxContactDestroysAgain()
    {
        MonsterContactController contact = ContactRig(out VehicleCabinDamage damage, out Collider collider);
        MonsterHitbox hitbox = Object.FindFirstObjectByType<MonsterHitbox>();

        hitbox.SetReduced(true);
        contact.OnTriggerEnter(collider);
        Assert.IsFalse(damage.IsDestroyed);

        hitbox.SetReduced(false);
        contact.ResetContact();
        contact.OnTriggerEnter(collider);

        Assert.IsTrue(damage.IsDestroyed);
    }

    [Test]
    public void OnlyOneDefeatIsReportedForTheSameAttempt()
    {
        MonsterContactController contact = ContactRig(out VehicleCabinDamage damage, out Collider collider);
        int reports = 0;
        damage.Guard.Destroyed += _ => reports++;

        contact.OnTriggerEnter(collider);
        contact.OnTriggerEnter(collider);

        Assert.AreEqual(1, reports);
    }

    [Test]
    public void ContactWithAnotherObjectDoesNothing()
    {
        MonsterContactController contact = ContactRig(out VehicleCabinDamage damage, out Collider collider);
        var other = NewObject("Rock");
        var otherCollider = other.AddComponent<BoxCollider>();

        contact.OnTriggerEnter(otherCollider);

        Assert.IsFalse(damage.IsDestroyed);
    }
}