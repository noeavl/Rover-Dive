// Assets/Tests/Editor/MonsterBuilderTests.cs
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S5-02 — El prefab del monstruo: cuerpo físico con el mismo modelo que el vehículo pero sin gravedad y
/// sin colliders (atraviesa obstáculos y no cae por los bordes, GDD 1.1 §17.2), sin emisión de Atracción
/// (regla 7: es «Interesado», no emisor) y con el marcador que el Sensor Trasero necesita para pintar su
/// punto azul.
/// </summary>
public class MonsterBuilderTests
{
    private GameObject monster;

    [SetUp]
    public void SetUp()
    {
        monster = MonsterBuilder.BuildMonsterHierarchy();
    }

    [TearDown]
    public void TearDown()
    {
        if (monster != null)
        {
            Object.DestroyImmediate(monster);
        }
    }

    [Test]
    public void TheSilhouetteHasNoCollidersButTheHitboxIsATrigger()
    {
        Transform silhouette = monster.transform.Find(MonsterBuilder.SilhouetteName);
        Assert.IsEmpty(
            silhouette.GetComponentsInChildren<Collider>(true),
            "La silueta no tiene colliders: atraviesa paredes, rocas y hoyos");

        Collider[] all = monster.GetComponentsInChildren<Collider>(true);
        Assert.AreEqual(1, all.Length, "Solo la hitbox de contacto tiene collider");
        Assert.IsTrue(all[0].isTrigger, "Es un trigger: detecta el choque sin empujar al vehículo");
        Assert.AreEqual(MonsterBuilder.HitboxName, all[0].transform.name);
    }

    [Test]
    public void TheBodyIsTheSameModelAsTheVehicleButNeitherFallsNorRotates()
    {
        var body = monster.GetComponent<Rigidbody>();

        Assert.IsNotNull(body);
        Assert.IsFalse(body.isKinematic, "Mismo modelo físico que el vehículo (decisión de PM)");
        Assert.IsFalse(body.useGravity, "Nunca cae por un borde del mapa");
        Assert.AreEqual(RigidbodyConstraints.FreezeRotation, body.constraints);
        Assert.AreEqual(MonsterConfig.DefaultMassKg, body.mass, 1e-4f);
        Assert.AreEqual(MonsterConfig.DefaultLinearDamping, body.linearDamping, 1e-4f);
    }

    [Test]
    public void TheMonsterEmitsNoAttraction()
    {
        Assert.IsEmpty(
            monster.GetComponentsInChildren<AttractionBody>(true),
            "El monstruo es «Interesado», no emisor (regla 7 de la HU)");
    }

    [Test]
    public void TheRearSensorCanFindItsMarker()
    {
        Assert.IsNotNull(monster.GetComponent<RearSensorMonster>());
    }

    [Test]
    public void ItCarriesItsOwnBehaviourController()
    {
        Assert.IsNotNull(monster.GetComponent<MonsterController>());
        Assert.AreEqual(1, monster.GetComponentsInChildren<MonsterController>(true).Length);
    }

    // ---------------------------------------------- Reacciones 1 a 3 frente al vehículo (S5-03)

    [Test]
    public void ItCarriesItsReactionToTheVehicleAsAnInterestedStartingAtZero()
    {
        var interested = monster.GetComponent<ProvisionalInterested>();

        Assert.IsNotNull(interested, "ProvisionalEnemyReaction lo encuentra junto con el resto de Interesados");
        Assert.AreEqual(0, interested.CurrentReaction, "No reacciona a un vehículo que todavía no se ha acercado");
    }

    [Test]
    public void ItCarriesItsVehicleReactionController()
    {
        Assert.IsNotNull(monster.GetComponent<MonsterVehicleReactionController>());
    }

    [Test]
    public void ItStillDoesNotImplementIEnemyReaction()
    {
        // La HU no implementa IEnemyReaction en el monstruo: eso desplazaría la resolución de
        // SensorEffectsManager.ResolveProvider para toda la escena, no solo para el monstruo.
        foreach (Component component in monster.GetComponentsInChildren<Component>(true))
        {
            Assert.IsFalse(component is IEnemyReaction, $"{component.GetType().Name} no debería implementar IEnemyReaction");
        }
    }

    [Test]
    public void TheSilhouetteIsVisibleAndStandsOnItsOrigin()
    {
        Renderer[] renderers = monster.GetComponentsInChildren<Renderer>(true);
        Assert.IsNotEmpty(renderers, "Hace falta un volumen reconocible para calibrar en la vista de Escena");

        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers)
        {
            bounds.Encapsulate(renderer.bounds);
        }

        Assert.GreaterOrEqual(bounds.min.y, -0.2f, "El origen del prefab está a los pies, como el resto del proyecto");
        Assert.Greater(bounds.size.y, 2f, "Se ve desde la vista de Escena");
    }

    // ---------------------------------------------- Colocación de calibración (Misión 2)

    [Test]
    public void TheCalibrationSpotIsInsideTheMapOfMission2()
    {
        Vector3 spot = MonsterBuilder.Mission2CalibrationPosition();
        Bounds map = MonsterBuilder.Mission2MapBounds();

        Assert.IsTrue(map.Contains(new Vector3(spot.x, map.center.y, spot.z)), "Se coloca dentro del mapa");
    }

    [Test]
    public void TheCalibrationSpotIsInsideTheAreaOfLaRoca()
    {
        LevelLayout layout = Mision2PlanoLayout.Create();
        Vector3 roca = layout.CellCenter(Mision2PlanoLayout.LaRocaCell);
        Vector3 spot = MonsterBuilder.Mission2CalibrationPosition() - Mision2PlanoLayout.WorldOrigin;

        float distance = new Vector2(spot.x - roca.x, spot.z - roca.z).magnitude;
        AttractionConfig laRoca = AttractionConfig.CreateLaRocaDefault();

        Assert.Less(distance, laRoca.areaRadius, "Arranca dentro del Área de La Roca: hay algo que perseguir desde el primer turno");
    }

    [Test]
    public void TheMapBoundsCoverTheWholeLevelGrid()
    {
        LevelLayout layout = Mision2PlanoLayout.Create();
        Bounds map = MonsterBuilder.Mission2MapBounds();

        Assert.AreEqual(layout.Width * layout.CellSize, map.size.x, 1e-3f);
        Assert.AreEqual(layout.Height * layout.CellSize, map.size.z, 1e-3f);
        Assert.AreEqual(Mision2PlanoLayout.WorldOrigin.x, map.min.x, 1e-3f);
        Assert.AreEqual(Mision2PlanoLayout.WorldOrigin.z, map.min.z, 1e-3f);
    }

    // ------------------------------------------------- S5-04, regla 7: tocarlo no mata

    [Test]
    public void TheMonsterHasOneTriggerHitboxSoContactIsDetected()
    {
        GameObject monster = MonsterBuilder.BuildMonsterHierarchy();

        try
        {
            Collider[] colliders = monster.GetComponentsInChildren<Collider>(true);

            Assert.AreEqual(1, colliders.Length, "Una sola hitbox de contacto");
            Assert.IsTrue(colliders[0].isTrigger, "Trigger: el contacto no bloquea el movimiento");
            Assert.AreEqual(MonsterBuilder.HitboxName, colliders[0].transform.name);
        }
        finally
        {
            Object.DestroyImmediate(monster);
        }
    }

    [Test]
    public void MonsterProvidesItsPositionToTheRearSensor()
    {
        Assert.IsNotNull(monster.GetComponent<RearSensorMonster>());
    }
}
