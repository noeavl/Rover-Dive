// Assets/Tests/Editor/MonsterVehicleReactionBrainTests.cs
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// S5-03 y S5-04 — Las decisiones de las Reacciones 1 a 5 del monstruo frente al vehículo (GDD 16.6):
/// selección por umbral de Reacción con el solapamiento 20-30 resuelto a favor del umbral más alto
/// (S5-03 Escenario 5) y con la abolladura previa decidiendo entre Abollar y Destruir (S5-04 Escenarios
/// 3 y 4), geometría del «lado más cercano», de «detrás del vehículo» y de «delante o detrás», y la
/// subida/bajada pasiva de Reacción dentro/fuera del Área (GDD 16.4/16.6). Todo sobre funciones puras: sin
/// GameObjects, sin Rigidbody y sin Play Mode.
/// </summary>
public class MonsterVehicleReactionBrainTests
{
    private MonsterReactionConfig config;

    [SetUp]
    public void SetUp()
    {
        config = MonsterReactionConfig.CreateDefault().Sanitized();
    }

    // ------------------------------------------- Escenario 5: activación por umbral, sin encadenar

    [TestCase(9, MonsterReactionLevel.None)]
    [TestCase(10, MonsterReactionLevel.Roaming)]
    [TestCase(19, MonsterReactionLevel.Roaming)]
    [TestCase(20, MonsterReactionLevel.Interaction)]
    [TestCase(30, MonsterReactionLevel.Interaction)]
    [TestCase(39, MonsterReactionLevel.Interaction)]
    [TestCase(40, MonsterReactionLevel.Following)]
    [TestCase(80, MonsterReactionLevel.Following)]
    [TestCase(81, MonsterReactionLevel.DentCabin)]
    [TestCase(200, MonsterReactionLevel.DentCabin)]
    public void EachLevelActivatesByItsOwnThreshold_IndependentlyOfOrder(int reaction, MonsterReactionLevel expected)
    {
        Assert.AreEqual(expected, MonsterVehicleReactionBrain.SelectLevel(reaction, false, config));
    }

    [Test]
    public void AtTwentyToThirtyInteractionWinsOverRoaming()
    {
        // Rondar (10-30) e Interacción (20-40) se solapan en 20-30: gana el umbral más alto.
        for (int reaction = 20; reaction < 30; reaction++)
        {
            Assert.AreEqual(
                MonsterReactionLevel.Interaction,
                MonsterVehicleReactionBrain.SelectLevel(reaction, false, config),
                $"Con Reacción {reaction}, Interacción debe ganar sobre Rondar");
        }
    }

    [Test]
    public void NullConfigNeverActivatesAnything()
    {
        Assert.AreEqual(MonsterReactionLevel.None, MonsterVehicleReactionBrain.SelectLevel(25, false, null));
        Assert.AreEqual(MonsterReactionLevel.None, MonsterVehicleReactionBrain.SelectLevel(25, true, null));
    }

    // ------------------------------- S5-04, Escenarios 3 y 4: la abolladura previa decide entre 4 y 5

    [Test]
    public void OverEightyWithoutAPreviousDentAlwaysPicksDentingNeverDestroying()
    {
        // Regla 4: «Sin abolladura previa, la Reacción 5 no se dispara aunque la Reacción supere 80».
        for (int reaction = 81; reaction <= 200; reaction += 7)
        {
            Assert.AreEqual(
                MonsterReactionLevel.DentCabin,
                MonsterVehicleReactionBrain.SelectLevel(reaction, false, config),
                $"Con Reacción {reaction} y sin abolladura previa, solo puede abollar");
        }
    }

    [Test]
    public void OverEightyWithAPreviousDentPicksDestroying()
    {
        for (int reaction = 81; reaction <= 200; reaction += 7)
        {
            Assert.AreEqual(
                MonsterReactionLevel.DestroyVehicle,
                MonsterVehicleReactionBrain.SelectLevel(reaction, true, config),
                $"Con Reacción {reaction} y la cabina ya abollada, toca destruir");
        }
    }

    [TestCase(79)]
    [TestCase(80)]
    public void AtOrUnderEightyADentedCabinChangesNothing(int reaction)
    {
        // El umbral es «mayor a 80»: la abolladura previa no adelanta la destrucción ni un punto.
        Assert.AreEqual(
            MonsterVehicleReactionBrain.SelectLevel(reaction, false, config),
            MonsterVehicleReactionBrain.SelectLevel(reaction, true, config),
            $"Con Reacción {reaction} la abolladura previa no debe cambiar la decisión");
    }

    [Test]
    public void DentingLastsAndAddsWhatTheGddSays()
    {
        Assert.AreEqual(
            MonsterReactionConfig.DefaultDentDurationSeconds,
            MonsterVehicleReactionBrain.DurationSeconds(MonsterReactionLevel.DentCabin, config));
        Assert.AreEqual(
            20,
            MonsterVehicleReactionBrain.ReactionDelta(MonsterReactionLevel.DentCabin, config),
            "La Reacción 4 suma 20 puntos planos (GDD 16.6)");
    }

    [Test]
    public void DestroyingAddsNoReactionBecauseTheAttemptIsOver()
    {
        Assert.AreEqual(
            MonsterReactionConfig.DefaultDestroyDurationSeconds,
            MonsterVehicleReactionBrain.DurationSeconds(MonsterReactionLevel.DestroyVehicle, config));
        Assert.AreEqual(
            0,
            MonsterVehicleReactionBrain.ReactionDelta(MonsterReactionLevel.DestroyVehicle, config));
    }

    [Test]
    public void NeitherOfTheTwoNewReactionsSpeedsUpTheReactionRise()
    {
        Assert.AreEqual(
            1f, MonsterVehicleReactionBrain.ReactionRiseMultiplier(MonsterReactionLevel.DentCabin, config));
        Assert.AreEqual(
            1f, MonsterVehicleReactionBrain.ReactionRiseMultiplier(MonsterReactionLevel.DestroyVehicle, config));
    }

    // ------------------------------------- S5-04, Escenario 3: «la parte trasera o delantera»

    [Test]
    public void TheNearestEndIsTheOneTheMonsterIsAlreadyOn()
    {
        Vector3 vehicle = new Vector3(5f, 0f, 5f);
        Vector3 forward = Vector3.forward;

        Assert.AreEqual(1, MonsterVehicleReactionBrain.NearestAxialSign(vehicle + forward * 9f, vehicle, forward));
        Assert.AreEqual(-1, MonsterVehicleReactionBrain.NearestAxialSign(vehicle - forward * 9f, vehicle, forward));
        Assert.AreEqual(
            1,
            MonsterVehicleReactionBrain.NearestAxialSign(vehicle, vehicle, forward),
            "Exactamente encima debe dar una salida determinista");
    }

    [Test]
    public void TheAxialPointSitsOnTheVehicleAxisAtTheGivenDistance()
    {
        Vector3 vehicle = new Vector3(-3f, 2f, 7f);
        Vector3 forward = new Vector3(0f, 4f, 1f); // con componente vertical: debe aplanarse

        Vector3 ahead = MonsterVehicleReactionBrain.AxialPoint(vehicle, forward, 1, 6f);
        Vector3 behind = MonsterVehicleReactionBrain.AxialPoint(vehicle, forward, -1, 6f);

        Assert.AreEqual(vehicle.z + 6f, ahead.z, 1e-3f);
        Assert.AreEqual(vehicle.z - 6f, behind.z, 1e-3f);
        Assert.AreEqual(vehicle.y, ahead.y, 1e-3f, "El eje frente/detrás es horizontal");
        Assert.AreEqual(vehicle.x, ahead.x, 1e-3f);
    }

    // ------------------------------------------------------------- Duraciones y deltas (Escenarios 1-3)

    [Test]
    public void DurationsMatchTheGdd()
    {
        Assert.AreEqual(12f, MonsterVehicleReactionBrain.DurationSeconds(MonsterReactionLevel.Roaming, config), 1e-4f);
        Assert.AreEqual(9f, MonsterVehicleReactionBrain.DurationSeconds(MonsterReactionLevel.Interaction, config), 1e-4f);
        Assert.AreEqual(15f, MonsterVehicleReactionBrain.DurationSeconds(MonsterReactionLevel.Following, config), 1e-4f);
        Assert.AreEqual(0f, MonsterVehicleReactionBrain.DurationSeconds(MonsterReactionLevel.None, config), 1e-4f);
    }

    [Test]
    public void OnlyInteractionAndFollowingAddFlatReactionPoints()
    {
        Assert.AreEqual(0, MonsterVehicleReactionBrain.ReactionDelta(MonsterReactionLevel.Roaming, config), "Rondar no suma nada al terminar");
        Assert.AreEqual(10, MonsterVehicleReactionBrain.ReactionDelta(MonsterReactionLevel.Interaction, config));
        Assert.AreEqual(4, MonsterVehicleReactionBrain.ReactionDelta(MonsterReactionLevel.Following, config));
    }

    [Test]
    public void TheReactionRiseMultiplierOnlyAppliesWhileFollowing()
    {
        Assert.AreEqual(1f, MonsterVehicleReactionBrain.ReactionRiseMultiplier(MonsterReactionLevel.Roaming, config), 1e-4f);
        Assert.AreEqual(1f, MonsterVehicleReactionBrain.ReactionRiseMultiplier(MonsterReactionLevel.Interaction, config), 1e-4f);
        Assert.AreEqual(1f, MonsterVehicleReactionBrain.ReactionRiseMultiplier(MonsterReactionLevel.None, config), 1e-4f);
        Assert.AreEqual(1.5f, MonsterVehicleReactionBrain.ReactionRiseMultiplier(MonsterReactionLevel.Following, config), 1e-4f);
    }

    // -------------------------------------------------------- Geometría: lado más cercano y detrás

    [Test]
    public void NearestSideIsWhicheverSideOfTheVehicleTheMonsterIsOn()
    {
        Vector3 vehicle = new Vector3(100f, 0f, 100f);
        Vector3 right = Vector3.right;

        Assert.AreEqual(1, MonsterVehicleReactionBrain.NearestSideSign(vehicle + Vector3.right * 5f, vehicle, right), "A la derecha");
        Assert.AreEqual(-1, MonsterVehicleReactionBrain.NearestSideSign(vehicle - Vector3.right * 5f, vehicle, right), "A la izquierda");
        Assert.AreEqual(1, MonsterVehicleReactionBrain.NearestSideSign(vehicle, vehicle, right), "Exactamente encima: salida determinista a la derecha");
    }

    [Test]
    public void SidePointIsAtTheStandoffDistanceToTheChosenSide()
    {
        Vector3 vehicle = new Vector3(10f, 0f, 20f);
        Vector3 right = Vector3.right;

        Vector3 pointRight = MonsterVehicleReactionBrain.SidePoint(vehicle, right, 1, 6f);
        Vector3 pointLeft = MonsterVehicleReactionBrain.SidePoint(vehicle, right, -1, 6f);

        Assert.AreEqual(new Vector3(16f, 0f, 20f), pointRight);
        Assert.AreEqual(new Vector3(4f, 0f, 20f), pointLeft);
    }

    [Test]
    public void BehindPointIsOppositeTheVehicleForward()
    {
        Vector3 vehicle = new Vector3(0f, 0f, 0f);
        Vector3 forward = Vector3.forward;

        Vector3 behind = MonsterVehicleReactionBrain.BehindPoint(vehicle, forward, 10f);

        Assert.AreEqual(new Vector3(0f, 0f, -10f), behind);
    }

    [Test]
    public void OrbitRecentersOnTheVehicleIfItMoves()
    {
        // «Rondar» recalcula el punto de órbita sobre la posición ACTUAL del vehículo en cada tick: si se
        // mueve, el centro de la órbita se mueve con él en vez de quedar fijo en el punto original.
        Vector3 right = Vector3.right;
        Vector3 vehicleBefore = new Vector3(0f, 0f, 0f);
        Vector3 vehicleAfter = new Vector3(0f, 0f, 50f);

        Vector3 pointBefore = MonsterVehicleReactionBrain.SidePoint(vehicleBefore, right, 1, 6f);
        Vector3 pointAfter = MonsterVehicleReactionBrain.SidePoint(vehicleAfter, right, 1, 6f);

        Assert.AreNotEqual(pointBefore, pointAfter);
        Assert.AreEqual(50f, pointAfter.z - pointBefore.z, 1e-4f, "El punto sigue al vehículo exactamente");
    }

    // ---------------------------------------------------------------------- Dentro/fuera del Área

    [Test]
    public void IsInsideAreaComparesHorizontalDistanceToTheRadius()
    {
        Vector3 vehicle = Vector3.zero;

        Assert.IsTrue(MonsterVehicleReactionBrain.IsInsideArea(new Vector3(10f, 5f, 0f), vehicle, 10f), "El borde exacto cuenta como dentro");
        Assert.IsFalse(MonsterVehicleReactionBrain.IsInsideArea(new Vector3(10.1f, 0f, 0f), vehicle, 10f));
        Assert.IsFalse(MonsterVehicleReactionBrain.IsInsideArea(new Vector3(1f, 0f, 0f), vehicle, 0f), "Sin Área no hay dentro");
    }

    // ----------------------------------------------------- Subida/bajada pasiva de Reacción

    [Test]
    public void PassiveRiseIncreasesTheAccumulatorWhileInsideTheArea()
    {
        float next = MonsterVehicleReactionBrain.AdvancePassiveReaction(10f, 10, insideArea: true, riseMultiplier: 1f, config: config, deltaTime: 2f);

        Assert.AreEqual(10f + config.passiveRisePerSecond * 2f, next, 1e-4f);
    }

    [Test]
    public void PassiveDecayDecreasesTheAccumulatorOutsideTheArea()
    {
        float next = MonsterVehicleReactionBrain.AdvancePassiveReaction(10f, 10, insideArea: false, riseMultiplier: 1f, config: config, deltaTime: 2f);

        Assert.AreEqual(10f - config.passiveDecayPerSecond * 2f, next, 1e-4f);
    }

    [Test]
    public void TheRiseMultiplierScalesOnlyTheRiseNotTheDecay()
    {
        float risen = MonsterVehicleReactionBrain.AdvancePassiveReaction(0f, 0, insideArea: true, riseMultiplier: 1.5f, config: config, deltaTime: 1f);
        Assert.AreEqual(config.passiveRisePerSecond * 1.5f, risen, 1e-4f);

        float decayed = MonsterVehicleReactionBrain.AdvancePassiveReaction(10f, 10, insideArea: false, riseMultiplier: 1.5f, config: config, deltaTime: 1f);
        Assert.AreEqual(10f - config.passiveDecayPerSecond, decayed, 1e-4f, "El multiplicador de Seguir no afecta la bajada");
    }

    [Test]
    public void PassiveRiseReadsTheFreshValueSoASensorBoostIsNeverOverwritten()
    {
        // El acumulador cree que el valor sigue en 10, pero un sensor lo subió a 50 entre dos ticks.
        float next = MonsterVehicleReactionBrain.AdvancePassiveReaction(10f, 50, insideArea: true, riseMultiplier: 1f, config: config, deltaTime: 1f);

        Assert.AreEqual(50f + config.passiveRisePerSecond, next, 1e-4f, "Se re-basa en el valor fresco antes de sumar");
    }

    [Test]
    public void PassiveDecayNeverGoesBelowZero()
    {
        float next = MonsterVehicleReactionBrain.AdvancePassiveReaction(0.01f, 0, insideArea: false, riseMultiplier: 1f, config: config, deltaTime: 100f);

        Assert.AreEqual(0f, next, 1e-4f);
    }
}
