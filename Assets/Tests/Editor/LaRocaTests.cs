// Assets/Tests/Editor/LaRocaTests.cs
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S5-04 — Acciones de La Roca frente al monstruo (GDD 16.7): «Soltar frutos» suma +120 hacia la roca,
/// expulsa y excluye la roca del turno siguiente; «Destrucción frutos» desactiva la roca y fuerza una
/// Acción determinada inmediata; el perfil reducido deshabilita la destructiva.
/// </summary>
public class LaRocaTests
{
    private readonly List<GameObject> spawned = new List<GameObject>();
    private readonly List<AttractionBody> registered = new List<AttractionBody>();

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < registered.Count; i++)
        {
            if (registered[i] != null)
            {
                AttractionRegistry.Unregister(registered[i]);
            }
        }

        registered.Clear();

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

    private AttractionBody AddAttraction(GameObject go, float radius, int amount)
    {
        AttractionBody body = go.AddComponent<AttractionBody>();
        AttractionConfig config = AttractionConfig.CreateLaRocaDefault();
        config.turnsEnabled = false;
        config.maxAttraction = amount;
        config.initialAttraction = amount;
        config.areaRadius = radius;
        body.Initialize(config);
        AttractionRegistry.Register(body);
        registered.Add(body);
        return body;
    }

    private LaRoca RockRig(out MonsterController monster, out ProvisionalInterested interested, out GameObject rover)
    {
        GameObject rockGO = NewObject("Roca_Test");
        rockGO.transform.position = Vector3.zero;
        AttractionBody attraction = AddAttraction(rockGO, 120f, 24);
        LaRoca rock = rockGO.AddComponent<LaRoca>();
        rock.Config = RockInteractionConfig.CreateDefault();

        GameObject monsterGO = NewObject("Monster_Test");
        monster = monsterGO.AddComponent<MonsterController>();
        monster.Config = MonsterConfig.CreateDefault();
        interested = monsterGO.AddComponent<ProvisionalInterested>();

        rover = NewObject("Rover_Test");
        rover.transform.position = new Vector3(30f, 0f, 0f);
        AddAttraction(rover, 20f, 30);

        return rock;
    }

    [Test]
    public void ReleaseFruitAdds120ToTheRockNotTheRover()
    {
        LaRoca rock = RockRig(out MonsterController monster, out ProvisionalInterested interested, out GameObject rover);
        interested.Configure(rock.gameObject, 5);
        interested.Configure(rover, 50);

        rock.TryReleaseFruit(monster, interested);

        Assert.AreEqual(125, interested.ReactionTo(rock.gameObject));
        Assert.AreEqual(50, interested.ReactionTo(rover));
    }

    [Test]
    public void ReleaseFruitExcludesTheRockForTheNextTurn()
    {
        LaRoca rock = RockRig(out MonsterController monster, out ProvisionalInterested interested, out GameObject rover);
        interested.Configure(rock.gameObject, 5);

        rock.TryReleaseFruit(monster, interested);

        IReadOnlyList<MonsterTargetSnapshot> targets = monster.CollectTargets();
        for (int i = 0; i < targets.Count; i++)
        {
            Assert.AreNotSame(rock.gameObject, targets[i].Identity, "La roca queda vedada el turno siguiente");
        }
    }

    [Test]
    public void DestroyFruitDisablesTheRockForTheAttempt()
    {
        LaRoca rock = RockRig(out MonsterController monster, out ProvisionalInterested interested, out GameObject rover);
        rock.DestructiveEnabled = true;

        rock.TryDestroyFruit(monster);

        Assert.IsTrue(rock.IsDisabled);
        Assert.IsFalse(rock.Attraction.isActiveAndEnabled);
    }

    [Test]
    public void DestroyFruitForcesOneImmediateDeterminedTurn()
    {
        LaRoca rock = RockRig(out MonsterController monster, out ProvisionalInterested interested, out GameObject rover);
        monster.Initialize();
        rock.DestructiveEnabled = true;

        rock.TryDestroyFruit(monster);

        Assert.AreEqual(MonsterTurnKind.Determined, monster.CurrentPlan.Kind);
    }

    [Test]
    public void ReducedProfileDisablesDestroyFruit()
    {
        LaRoca rock = RockRig(out MonsterController monster, out ProvisionalInterested interested, out GameObject rover);
        rock.DestructiveEnabled = false;

        rock.TryDestroyFruit(monster);

        Assert.IsFalse(rock.IsDisabled);
        Assert.IsTrue(rock.Attraction.isActiveAndEnabled);
    }

    [Test]
    public void DisabledRockIsNotACandidate()
    {
        LaRoca rock = RockRig(out MonsterController monster, out ProvisionalInterested interested, out GameObject rover);

        rock.TryDestroyFruit(monster);

        for (int i = 0; i < AttractionRegistry.All.Count; i++)
        {
            Assert.AreNotSame(rock.Attraction, AttractionRegistry.All[i]);
        }
    }

    [Test]
    public void ARockDoesNotDestroyItsFruitWhileTheMonsterHasNoReactionToIt()
    {
        // Regresión del golpe al iniciar el Nivel 2: el monstruo está dentro del Área de 120 m desde el
        // segundo cero, pero sin interés acumulado. Eso no puede romper los frutos de la roca.
        LaRoca rock = RockRig(out MonsterController monster, out ProvisionalInterested interested, out GameObject rover);
        interested.Configure(rock.gameObject, 0);

        rock.Tick(0.02f);

        Assert.IsFalse(rock.IsBroken, "Sin Reacción hacia la roca, no se destruyen sus frutos");
        Assert.IsFalse(rock.IsDisabled, "La roca sigue activa y con su Atracción");
    }

    [Test]
    public void ARockDestroysItsFruitOnceTheMonsterIsInterested()
    {
        LaRoca rock = RockRig(out MonsterController monster, out ProvisionalInterested interested, out GameObject rover);
        interested.Configure(rock.gameObject, 60);

        rock.Tick(0.02f);

        Assert.IsTrue(rock.IsBroken, "Con interés acumulado la roca sí rompe sus frutos");
        Assert.IsTrue(rock.IsDisabled);
    }
}