// Assets/Tests/Editor/ProvisionalInterestedTests.cs
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// S5-04 — El libro de Reacción del monstruo es por emisor (GDD 16.4): cada objeto con Atracción
/// lleva su propio contador de 0 a 200, la subida pasiva solo afecta al Área atendida y los métodos
/// legados siguen funcionando para no romper S3.
/// </summary>
public class ProvisionalInterestedTests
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
    public void ReactionIsTrackedPerEmitter_NotGlobally()
    {
        ProvisionalInterested interested = NewObject("Interested").AddComponent<ProvisionalInterested>();
        GameObject rover = NewObject("Rover");
        GameObject rock = NewObject("Rock");

        interested.Configure(rover, 10);
        interested.Configure(rock, 100);

        Assert.AreEqual(10, interested.ReactionTo(rover));
        Assert.AreEqual(100, interested.ReactionTo(rock));
    }

    [Test]
    public void PassiveRiseInsideAndDecayOutside()
    {
        ProvisionalInterested interested = NewObject("Interested").AddComponent<ProvisionalInterested>();
        GameObject emitter = NewObject("Emitter");

        interested.AdvancePassive(emitter, true, 0.25f, 0.125f, 4f);
        Assert.AreEqual(1, interested.ReactionTo(emitter));

        interested.AdvancePassive(emitter, false, 0.25f, 0.125f, 8f);
        Assert.AreEqual(0, interested.ReactionTo(emitter));
    }

    [Test]
    public void ReactionClampsToZeroAndTwoHundred()
    {
        ProvisionalInterested interested = NewObject("Interested").AddComponent<ProvisionalInterested>();
        GameObject emitter = NewObject("Emitter");

        interested.Configure(emitter, 199);
        interested.ApplyReactionPercentage(emitter, 100f);
        Assert.AreEqual(200, interested.ReactionTo(emitter));

        interested.Configure(emitter, 0);
        interested.AdvancePassive(emitter, false, 0.25f, 0.125f, 10f);
        Assert.AreEqual(0, interested.ReactionTo(emitter));
    }

    [Test]
    public void LegacyCurrentReactionFollowsThePrimaryEmitter()
    {
        ProvisionalInterested interested = NewObject("Interested").AddComponent<ProvisionalInterested>();
        GameObject rover = NewObject("Rover");

        interested.Configure(50);
        Assert.AreEqual(50, interested.CurrentReaction);

        interested.Configure(rover, 7);
        Assert.AreEqual(7, interested.CurrentReaction);
        Assert.AreEqual(7, interested.ReactionTo(rover));
    }

    [Test]
    public void SensorIncrementReachesTheSourceEmitter()
    {
        var manager = NewObject("ReactionManager").AddComponent<ProvisionalEnemyReaction>();
        ProvisionalInterested interested = NewObject("Interested").AddComponent<ProvisionalInterested>();
        GameObject rover = NewObject("Rover");
        GameObject rock = NewObject("Rock");
        rover.transform.position = Vector3.zero;
        rock.transform.position = new Vector3(100f, 0f, 0f);
        interested.Configure(rover, 10);
        interested.Configure(rock, 10);

        manager.IncreaseReaction(rover, 100f, 50f);

        Assert.AreEqual(20, interested.ReactionTo(rover), "El incremento del sensor llega al emisor fuente");
        Assert.AreEqual(10, interested.ReactionTo(rock), "No se filtra a otros emisores");
    }
}
