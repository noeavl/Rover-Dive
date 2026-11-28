// Assets/Tests/Editor/MonsterAttentionControllerTests.cs
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// S5-04 — Atención única del monstruo (GDD 16.3/16.4): cuando varias Áreas lo cubren, atiende solo
/// una; al entrar en otra vuelve a sortear; la Reacción sube solo para el emisor atendido y los demás
/// decaen a 1/4 del ritmo de drenaje.
/// </summary>
public class MonsterAttentionControllerTests
{
    private readonly List<GameObject> spawned = new List<GameObject>();
    private readonly List<AttractionBody> areas = new List<AttractionBody>();

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < areas.Count; i++)
        {
            if (areas[i] != null)
            {
                AttractionRegistry.Unregister(areas[i]);
            }
        }

        areas.Clear();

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

    private GameObject NewMonster(out MonsterAttentionController attention)
    {
        GameObject monster = NewObject("Monster");
        monster.AddComponent<MonsterController>();
        monster.AddComponent<ProvisionalInterested>();
        attention = monster.AddComponent<MonsterAttentionController>();
        return monster;
    }

    private AttractionBody NewArea(string name, float radius, Vector3? position = null)
    {
        GameObject go = NewObject(name);
        go.transform.position = position ?? Vector3.zero;
        AttractionBody body = go.AddComponent<AttractionBody>();
        AttractionConfig config = AttractionConfig.CreateLaRocaDefault();
        config.turnsEnabled = false;
        config.maxAttraction = 100;
        config.initialAttraction = 100;
        config.areaRadius = radius;
        body.Initialize(config);
        AttractionRegistry.Register(body);
        areas.Add(body);
        return body;
    }

    private static int Index(IReadOnlyList<AttractionBody> candidates, AttractionBody body)
    {
        for (int i = 0; i < candidates.Count; i++)
        {
            if (candidates[i] == body)
            {
                return i;
            }
        }

        return -1;
    }

    private static int CountAttended()
    {
        int count = 0;
        IReadOnlyList<AttractionBody> all = AttractionRegistry.All;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] != null && all[i].IsAttended)
            {
                count++;
            }
        }

        return count;
    }

    [Test]
    public void AttendsExactlyOneArea_WhenSeveralOverlap()
    {
        GameObject monster = NewMonster(out MonsterAttentionController attention);
        AttractionBody a = NewArea("A", 10f);
        AttractionBody b = NewArea("B", 10f);
        attention.ChooseIndex = candidates => 0;

        attention.Tick(0.1f);

        Assert.AreEqual(1, CountAttended());
        Assert.IsTrue(a.IsAttended || b.IsAttended);
    }

    [Test]
    public void EnteringAnotherAreaRerollsAttention()
    {
        GameObject monster = NewMonster(out MonsterAttentionController attention);
        AttractionBody a = NewArea("A", 10f);
        AttractionBody b = NewArea("B", 10f, new Vector3(50f, 0f, 0f));
        attention.ChooseIndex = candidates => 0;

        attention.Tick(0.1f);
        AttractionBody first = attention.Attended;
        Assert.AreSame(a, first);

        b.transform.position = monster.transform.position;
        attention.ChooseIndex = candidates => (Index(candidates, first) + 1) % candidates.Count;
        attention.Tick(0.1f);

        Assert.AreNotSame(first, attention.Attended);
        Assert.AreSame(b, attention.Attended);
    }

    [Test]
    public void ReactionRisesOnlyForTheAttendedEmitter()
    {
        GameObject monster = NewMonster(out MonsterAttentionController attention);
        AttractionBody a = NewArea("A", 10f);
        AttractionBody b = NewArea("B", 10f);
        attention.ChooseIndex = candidates => Index(candidates, a);

        attention.Tick(4f);

        Assert.AreEqual(1, attention.ReactionTo(a.gameObject));
        Assert.AreEqual(0, attention.ReactionTo(b.gameObject));
    }

    [Test]
    public void LeavingAllAreasReleasesAttention()
    {
        GameObject monster = NewMonster(out MonsterAttentionController attention);
        AttractionBody a = NewArea("A", 10f, new Vector3(50f, 0f, 0f));

        attention.Tick(0.1f);
        Assert.IsNull(attention.Attended);

        a.transform.position = monster.transform.position;
        attention.Tick(0.1f);
        Assert.IsNotNull(attention.Attended);

        a.transform.position = new Vector3(100f, 0f, 0f);
        attention.Tick(0.1f);
        Assert.IsNull(attention.Attended);
        Assert.AreEqual(0, CountAttended());
    }

    [Test]
    public void OtherEmittersDecayAtOneQuarterOfTheDrainRate()
    {
        GameObject monster = NewMonster(out MonsterAttentionController attention);
        AttractionBody a = NewArea("A", 10f);
        AttractionBody b = NewArea("B", 10f, new Vector3(50f, 0f, 0f));
        ProvisionalInterested interested = monster.GetComponent<ProvisionalInterested>();
        interested.Configure(b.gameObject, 40);
        attention.ChooseIndex = candidates => Index(candidates, a);

        attention.Tick(8f);

        Assert.AreEqual(39, attention.ReactionTo(b.gameObject));
    }
}