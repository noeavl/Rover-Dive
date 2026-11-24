// Assets/Tests/Editor/MonsterBrainTests.cs
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// S5-02 — Las decisiones del monstruo (GDD 16.6): decisión 30/70 (Escenario 2), selección jerárquica del
/// objetivo con factor 0.5 por posición (Escenario 3), rango intermedio dentro del Área de Atracción
/// (Escenario 5) y desplazamiento aleatorio sin objetivo (Escenario 6). Todo se comprueba sobre funciones
/// puras: sin GameObjects, sin Rigidbody y sin Play Mode.
/// </summary>
public class MonsterBrainTests
{
    private const float BigMap = 4000f;

    private MonsterConfig config;
    private Bounds map;

    [SetUp]
    public void SetUp()
    {
        config = MonsterConfig.CreateDefault().Sanitized();
        map = new Bounds(Vector3.zero, new Vector3(BigMap, 10f, BigMap));
    }

    private static MonsterTargetSnapshot Target(Vector3 position, int amount, float radius = 120f)
    {
        return new MonsterTargetSnapshot(position, amount, radius, radius);
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        Vector3 delta = a - b;
        delta.y = 0f;
        return delta.magnitude;
    }

    // ------------------------------------------------- Escenario 2: decisión 30/70

    [Test]
    public void JustUnderThirtyPercentWanders_AtThirtyPercentItActsOnATarget()
    {
        Assert.IsTrue(MonsterBrain.ChoosesWander(0.2999f, 30f), "Por debajo del 30 % toma la acción aleatoria");
        Assert.IsFalse(MonsterBrain.ChoosesWander(0.30f, 30f), "En el 30 % justo ya ejecuta la «Acción determinada»");
        Assert.IsFalse(MonsterBrain.ChoosesWander(0.99f, 30f));
        Assert.IsTrue(MonsterBrain.ChoosesWander(0f, 30f));
    }

    [Test]
    public void TheProportionIsAdjustableAndSurvivesItsExtremes()
    {
        Assert.IsFalse(MonsterBrain.ChoosesWander(0f, 0f), "Con 0 % nunca vaga");
        Assert.IsTrue(MonsterBrain.ChoosesWander(1f, 100f), "Con 100 % vaga incluso con la tirada de 1.0 exacta");
        Assert.IsTrue(MonsterBrain.ChoosesWander(0.69f, 70f), "La proporción se puede invertir desde la configuración");
        Assert.IsFalse(MonsterBrain.ChoosesWander(0.70f, 70f));
    }

    [Test]
    public void SevenOutOfTenEvenlySpreadRollsTakeTheDeterminedAction()
    {
        int wandered = 0;
        for (int i = 0; i < 10; i++)
        {
            if (MonsterBrain.ChoosesWander(i / 10f, config.wanderPercentage))
            {
                wandered++;
            }
        }

        Assert.AreEqual(3, wandered, "3 de cada 10 vagan y 7 ejecutan la «Acción determinada»");
        Assert.AreEqual(70f, config.DeterminedPercentage, 1e-4f);
    }

    // ------------------------------------------- Escenario 3: selección jerárquica

    [Test]
    public void WithNoObjectsThereIsNoTarget()
    {
        Assert.AreEqual(-1, MonsterBrain.PickTargetIndex(new List<MonsterTargetSnapshot>(), 0.5f, 0.5f));
        Assert.AreEqual(-1, MonsterBrain.PickTargetIndex(null, 0.5f, 0.5f));
    }

    [Test]
    public void WithASingleObjectItIsAlwaysTheTarget()
    {
        var targets = new List<MonsterTargetSnapshot> { Target(Vector3.forward * 50f, 24) };

        for (int i = 0; i <= 10; i++)
        {
            Assert.AreEqual(0, MonsterBrain.PickTargetIndex(targets, 0.5f, i / 10f));
        }
    }

    [Test]
    public void EachPositionHalvesTheProbabilityOfTheOneBefore()
    {
        // Pesos 1, 0.5 y 0.25 sobre un total de 1.75: las fronteras caen en 4/7 y 6/7.
        var targets = new List<MonsterTargetSnapshot>
        {
            Target(Vector3.zero, 90),
            Target(Vector3.one, 50),
            Target(Vector3.right, 10)
        };

        Assert.AreEqual(0, MonsterBrain.PickTargetIndex(targets, 0.5f, 0f));
        Assert.AreEqual(0, MonsterBrain.PickTargetIndex(targets, 0.5f, 4f / 7f - 0.01f), "El mayor se lleva 4/7 de la probabilidad");
        Assert.AreEqual(1, MonsterBrain.PickTargetIndex(targets, 0.5f, 4f / 7f + 0.01f), "El segundo, la mitad: 2/7");
        Assert.AreEqual(1, MonsterBrain.PickTargetIndex(targets, 0.5f, 6f / 7f - 0.01f));
        Assert.AreEqual(2, MonsterBrain.PickTargetIndex(targets, 0.5f, 6f / 7f + 0.01f), "El tercero, la mitad del segundo: 1/7");
        Assert.AreEqual(2, MonsterBrain.PickTargetIndex(targets, 0.5f, 1f), "La tirada de 1.0 exacta no se sale de la lista");
    }

    [Test]
    public void TheRankingFollowsTheCurrentAmountNotTheRegistrationOrder()
    {
        var targets = new List<MonsterTargetSnapshot>
        {
            Target(Vector3.zero, 5),
            Target(Vector3.one, 80),
            Target(Vector3.right, 40)
        };

        Assert.AreEqual(1, MonsterBrain.PickTargetIndex(targets, 0.5f, 0f), "Gana el de más Atracción, no el primero de la lista");
        Assert.AreEqual(2, MonsterBrain.PickTargetIndex(targets, 0.5f, 0.7f));
        Assert.AreEqual(0, MonsterBrain.PickTargetIndex(targets, 0.5f, 0.95f), "El de menos Atracción queda el último");
    }

    [Test]
    public void TiesKeepTheRegistrationOrderSoTheProbabilityIsStable()
    {
        var targets = new List<MonsterTargetSnapshot>
        {
            Target(Vector3.zero, 24),
            Target(Vector3.one, 24),
            Target(Vector3.right, 24)
        };

        for (int i = 0; i < 25; i++)
        {
            Assert.AreEqual(0, MonsterBrain.PickTargetIndex(targets, 0.5f, 0.1f), "El empate lo gana siempre el mismo");
            Assert.AreEqual(1, MonsterBrain.PickTargetIndex(targets, 0.5f, 0.7f));
        }
    }

    [Test]
    public void TheHalvingFactorIsAdjustable()
    {
        var targets = new List<MonsterTargetSnapshot>
        {
            Target(Vector3.zero, 90),
            Target(Vector3.one, 50)
        };

        // Con factor 1 los dos pesan igual: la frontera se va al 50 %.
        Assert.AreEqual(0, MonsterBrain.PickTargetIndex(targets, 1f, 0.49f));
        Assert.AreEqual(1, MonsterBrain.PickTargetIndex(targets, 1f, 0.51f));

        // Con factor 0.5 el primero se lleva 2/3.
        Assert.AreEqual(0, MonsterBrain.PickTargetIndex(targets, 0.5f, 0.65f));
        Assert.AreEqual(1, MonsterBrain.PickTargetIndex(targets, 0.5f, 0.68f));
    }

    // --------------------------------- Escenario 5: rango intermedio, nunca el borde

    [Test]
    public void ComingFromOutsideItStopsInTheIntermediateBand()
    {
        MonsterTargetSnapshot target = Target(Vector3.zero, 24);
        config.maxStepMeters = 1000f;

        MonsterTurnPlan plan = MonsterBrain.PlanDeterminedTurn(
            new Vector3(0f, 0f, 300f), target, 0, config, map, 0.5f, 0f);

        float landing = HorizontalDistance(plan.LandingPoint, target.Position);
        Assert.Greater(landing, config.areaBandMinFraction * 120f - 0.01f, "Ni encima del objeto");
        Assert.Less(landing, config.areaBandMaxFraction * 120f + 0.01f, "Ni pegado al borde del Área");
        Assert.AreEqual(MonsterTurnKind.Determined, plan.Kind);
        Assert.AreEqual(0, plan.TargetIndex);
    }

    [Test]
    public void TheStepCapNeverLeavesItGluedToTheAreaBorder()
    {
        // Entra justo por el borde del Área (119 m de 120) con un tope de paso que se queda corto:
        // el paso se alarga hasta la banda en vez de terminar en la franja prohibida.
        MonsterTargetSnapshot target = Target(Vector3.zero, 24);
        config.maxStepMeters = 10f;

        MonsterTurnPlan plan = MonsterBrain.PlanDeterminedTurn(
            new Vector3(0f, 0f, 119f), target, 0, config, map, 0.5f, 0f);

        float landing = HorizontalDistance(plan.LandingPoint, target.Position);
        float bandOuter = config.areaBandMaxFraction * 120f;
        Assert.LessOrEqual(landing, bandOuter + 0.01f, "No puede terminar entre la banda y el borde del Área");
        Assert.Greater(plan.Distance, config.maxStepMeters, "El rango intermedio manda sobre el tope de paso");
    }

    [Test]
    public void StandingOnTopOfTheObjectItBacksOutToTheBand()
    {
        MonsterTargetSnapshot target = Target(Vector3.zero, 24);
        config.maxStepMeters = 1000f;

        MonsterTurnPlan plan = MonsterBrain.PlanDeterminedTurn(
            new Vector3(0f, 0f, 2f), target, 0, config, map, 0.5f, 0f);

        float landing = HorizontalDistance(plan.LandingPoint, target.Position);
        Assert.Greater(landing, 2f, "Se aleja del objeto en vez de quedarse encima");
        Assert.Greater(landing, config.areaBandMinFraction * 120f - 0.01f);
        Assert.Less(landing, config.areaBandMaxFraction * 120f + 0.01f);
    }

    [Test]
    public void AtTheExactCentreItStillLeavesInSomeHorizontalDirection()
    {
        MonsterTargetSnapshot target = Target(Vector3.zero, 24);
        config.maxStepMeters = 1000f;

        MonsterTurnPlan plan = MonsterBrain.PlanDeterminedTurn(
            Vector3.zero, target, 0, config, map, 0.5f, 0.25f);

        Assert.Greater(plan.Distance, 1f, "Desde el centro exacto también se mueve");
        Assert.AreEqual(0f, plan.Direction.y, 1e-5f, "La dirección es horizontal");
        Assert.AreEqual(1f, plan.Direction.magnitude, 1e-4f);
    }

    [Test]
    public void TheBandUsesTheStableRadius_SoASensorExpandingTheAreaDoesNotPushItOutside()
    {
        // El Sensor Trasero duplica el Área del objeto durante 10 s: el radio vigente pasa a 240 m,
        // pero la banda se sigue midiendo sobre los 120 m reales.
        var inflated = new MonsterTargetSnapshot(Vector3.zero, 24, 120f, 240f);
        config.maxStepMeters = 1000f;

        MonsterTurnPlan plan = MonsterBrain.PlanDeterminedTurn(
            new Vector3(0f, 0f, 300f), inflated, 0, config, map, 1f, 0f);

        float landing = HorizontalDistance(plan.LandingPoint, inflated.Position);
        Assert.LessOrEqual(landing, 120f, "La banda nunca cae fuera del Área real");
        Assert.AreEqual(config.areaBandMaxFraction * 120f, landing, 0.01f);
    }

    [Test]
    public void ASmallAreaStillKeepsTheMinimumStandoff()
    {
        // Un Área de 10 m: el 35 % de su radio dejaría al monstruo a 3.5 m, encima del objeto.
        MonsterTargetSnapshot small = Target(Vector3.zero, 24, 10f);
        config.maxStepMeters = 1000f;

        MonsterTurnPlan plan = MonsterBrain.PlanDeterminedTurn(
            new Vector3(0f, 0f, 200f), small, 0, config, map, 0f, 0f);

        float landing = HorizontalDistance(plan.LandingPoint, small.Position);
        Assert.GreaterOrEqual(landing, config.minStandoffMeters - 0.01f, "La separación mínima absoluta manda");
    }

    [Test]
    public void TheBandIsVariable_SoTwoTurnsOnTheSameTargetDoNotLandOnTheSamePoint()
    {
        MonsterTargetSnapshot target = Target(Vector3.zero, 24);
        config.maxStepMeters = 1000f;
        Vector3 from = new Vector3(0f, 0f, 300f);

        float near = HorizontalDistance(
            MonsterBrain.PlanDeterminedTurn(from, target, 0, config, map, 0f, 0f).LandingPoint, target.Position);
        float far = HorizontalDistance(
            MonsterBrain.PlanDeterminedTurn(from, target, 0, config, map, 1f, 0f).LandingPoint, target.Position);

        Assert.AreEqual(config.areaBandMinFraction * 120f, near, 0.01f);
        Assert.AreEqual(config.areaBandMaxFraction * 120f, far, 0.01f);
        Assert.Greater(far - near, 30f, "El «rango intermedio variable» del GDD mueve al monstruo entre turnos");
    }

    // --------------------------------------------- Escenario 6: vagar sin objetivo

    [Test]
    public void TheWanderStepHasNoTargetAndItsDirectionIsHorizontal()
    {
        MonsterTurnPlan plan = MonsterBrain.PlanWanderTurn(Vector3.zero, config, map, 0.3f, 0.5f);

        Assert.AreEqual(MonsterTurnKind.Wander, plan.Kind);
        Assert.AreEqual(-1, plan.TargetIndex, "El comportamiento aleatorio no usa ningún objetivo de Atracción");
        Assert.AreEqual(0f, plan.Direction.y, 1e-5f);
        Assert.AreEqual(0f, plan.LandingPoint.y - plan.Origin.y, 1e-5f);
    }

    [Test]
    public void TheWanderDistanceStaysInsideTheConfiguredRange()
    {
        for (int i = 0; i <= 10; i++)
        {
            MonsterTurnPlan plan = MonsterBrain.PlanWanderTurn(Vector3.zero, config, map, i / 10f, i / 10f);

            Assert.GreaterOrEqual(plan.Distance, config.wanderStepMinMeters - 0.01f);
            Assert.LessOrEqual(plan.Distance, config.wanderStepMaxMeters + 0.01f);
        }
    }

    [Test]
    public void WithNoAttractionObjectsTheDeterminedActionBecomesAWander()
    {
        // rollAction = 0.9 pediría la «Acción determinada», pero el mapa no tiene emisores.
        MonsterTurnPlan plan = MonsterBrain.PlanTurn(
            Vector3.zero, new List<MonsterTargetSnapshot>(), config, map, 0.9f, 0.5f, 0.5f, 0.3f, 0.5f);

        Assert.AreEqual(MonsterTurnKind.Wander, plan.Kind);
        Assert.AreEqual(-1, plan.TargetIndex);
        Assert.Greater(plan.Distance, 0f, "Se mueve igual, solo que sin objetivo");
    }

    // ------------------------------------- Escenario 4: nunca sale del mapa

    [Test]
    public void APlanNeverLandsOutsideTheMap()
    {
        var smallMap = new Bounds(Vector3.zero, new Vector3(100f, 10f, 100f));
        float limit = 50f - config.edgeMarginMeters;

        for (int i = 0; i <= 20; i++)
        {
            MonsterTurnPlan plan = MonsterBrain.PlanWanderTurn(
                new Vector3(40f, 0f, 40f), config, smallMap, i / 20f, 1f);

            Assert.LessOrEqual(Mathf.Abs(plan.LandingPoint.x), limit + 0.01f);
            Assert.LessOrEqual(Mathf.Abs(plan.LandingPoint.z), limit + 0.01f);
        }
    }

    [Test]
    public void AgainstTheEdgeTheWanderBouncesInsteadOfFreezing()
    {
        var smallMap = new Bounds(Vector3.zero, new Vector3(200f, 10f, 200f));
        var corner = new Vector3(93f, 0f, 93f);

        // Dirección nordeste: sin rebote, el recorte dejaría al monstruo clavado en la esquina.
        MonsterTurnPlan plan = MonsterBrain.PlanWanderTurn(corner, config, smallMap, 0.125f, 1f);

        Assert.Greater(plan.Distance, 10f, "Rebota hacia dentro en vez de quedarse parado contra el borde");
        Assert.Less(plan.LandingPoint.x, corner.x);
        Assert.Less(plan.LandingPoint.z, corner.z);
    }

    [Test]
    public void WithoutMapBoundsNothingIsClamped()
    {
        MonsterTurnPlan plan = MonsterBrain.PlanWanderTurn(
            new Vector3(5000f, 0f, 5000f), config, new Bounds(Vector3.zero, Vector3.zero), 0.25f, 1f);

        Assert.AreEqual(config.wanderStepMaxMeters, plan.Distance, 0.01f);
    }
}
