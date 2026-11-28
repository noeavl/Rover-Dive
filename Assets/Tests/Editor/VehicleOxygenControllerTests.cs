using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// S4-03: el oxígeno baja a un ritmo que se acelera solo (30 % cada 10–15 s), avisa con una alarma de
/// 5 segundos a la novena subida consecutiva, entra en estado crítico por debajo del 20 % de su
/// capacidad y mata al jugador al llegar a 0. La palanca reinicia ritmo y conteo sin devolver oxígeno.
/// GDD 16.8.1 — Tanque de Oxígeno.
/// </summary>
public class VehicleOxygenControllerTests
{
    private GameObject oxygenObject;
    private VehicleOxygenController oxygen;
    private string tempConfigDir;

    /// <summary>Configuración de pruebas: la del GDD, con el sorteo del intervalo bajo control.</summary>
    private static VehicleStorageConfig GddConfig()
    {
        return VehicleStorageConfig.CreateDefault();
    }

    /// <summary>
    /// Configuración del GDD pero con el intervalo entre incrementos fuera de alcance, para medir el
    /// drenaje puro sin que ninguna subida lo contamine.
    /// </summary>
    private static VehicleStorageConfig ConfigWithoutIncrements()
    {
        VehicleStorageConfig config = GddConfig();
        config.oxygenIncrementMinSeconds = 100000f;
        config.oxygenIncrementMaxSeconds = 100000f;
        return config;
    }

    /// <summary>
    /// Configuración del GDD con un tanque enorme: deja encadenar muchas subidas sin que el oxígeno se
    /// agote por el camino, para poder observar el ritmo y la alarma de forma aislada.
    /// </summary>
    private static VehicleStorageConfig ConfigWithHugeTank()
    {
        VehicleStorageConfig config = GddConfig();
        config.oxygenCapacity = 1000000f;
        return config;
    }

    private void UseConfig(VehicleStorageConfig config, float interval = 12f)
    {
        oxygen.Config = config;
        oxygen.RandomRange = (min, max) => interval;
        oxygen.Initialize();
    }

    [SetUp]
    public void SetUp()
    {
        oxygenObject = new GameObject("OxygenController_Test");
        oxygen = oxygenObject.AddComponent<VehicleOxygenController>();
        UseConfig(GddConfig());

        tempConfigDir = Path.Combine(Path.GetTempPath(), "RoverDive_S4_03_" + Path.GetRandomFileName());
        Directory.CreateDirectory(tempConfigDir);
    }

    [TearDown]
    public void TearDown()
    {
        if (oxygenObject != null) Object.DestroyImmediate(oxygenObject);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }

    // ── Escenario 1: bajada inicial ───────────────────────────────────────────

    [Test]
    public void NewGame_StartsAt1500UnitsAndHalfAUnitPerSecond()
    {
        Assert.AreEqual(1500f, oxygen.CurrentOxygen, 1e-3f, "El oxígeno arranca en 1500 unidades.");
        Assert.AreEqual(1500f, oxygen.MaxOxygen, 1e-3f, "La capacidad del tanque es de 1500 unidades.");
        Assert.AreEqual(0.5f, oxygen.CurrentDrainRate, 1e-3f, "La bajada inicial es de 0.5 unidades por segundo.");
        Assert.AreEqual(1f, oxygen.Fill, 1e-3f, "El tanque empieza lleno.");
    }

    [Test]
    public void WithoutPlayerAction_TenSecondsDrainFiveUnits()
    {
        UseConfig(ConfigWithoutIncrements());

        oxygen.Tick(10f);

        Assert.AreEqual(1495f, oxygen.CurrentOxygen, 1e-3f, "A 0.5 u/s, diez segundos consumen 5 unidades.");
        Assert.AreEqual(0.5f, oxygen.CurrentDrainRate, 1e-3f, "Sin incrementos el ritmo no cambia.");
    }

    [Test]
    public void Drain_IsFramerateIndependent()
    {
        UseConfig(ConfigWithoutIncrements());
        for (int i = 0; i < 600; i++)
            oxygen.Tick(1f / 60f);

        // La tolerancia cubre el redondeo de acumular 600 restas sobre un float de cuatro cifras
        // (el épsilon de un float cerca de 1500 ya es ~1.2e-4): es ruido de precisión, no de reglas.
        Assert.AreEqual(1495f, oxygen.CurrentOxygen, 0.05f,
            "Diez segundos consumen lo mismo en 600 frames que de una sola vez.");
    }

    // ── Escenario 2: ritmo que se acelera solo ────────────────────────────────

    [Test]
    public void AfterTheDrawnInterval_TheRateGrowsThirtyPercent()
    {
        UseConfig(GddConfig(), interval: 12f);

        oxygen.Tick(11.9f);
        Assert.AreEqual(0.5f, oxygen.CurrentDrainRate, 1e-4f, "Antes del intervalo sorteado el ritmo no sube.");
        Assert.AreEqual(0, oxygen.ConsecutiveIncrements, "Tampoco se cuenta ninguna subida.");

        oxygen.Tick(0.2f);
        Assert.AreEqual(0.65f, oxygen.CurrentDrainRate, 1e-4f, "El primer incremento sube el ritmo un 30 %.");
        Assert.AreEqual(1, oxygen.ConsecutiveIncrements, "Se cuenta la primera subida consecutiva.");
    }

    [Test]
    public void TheIntervalIsDrawnAgainBetweenTenAndFifteenSeconds()
    {
        var drawn = new List<Vector2>();
        oxygen.Config = GddConfig();
        oxygen.RandomRange = (min, max) => { drawn.Add(new Vector2(min, max)); return 10f; };
        oxygen.Initialize();

        oxygen.Tick(10f);
        oxygen.Tick(10f);

        Assert.AreEqual(3, drawn.Count, "Se sortea al empezar y después de cada incremento.");
        foreach (Vector2 range in drawn)
        {
            Assert.AreEqual(10f, range.x, 1e-4f, "El intervalo se sortea desde 10 segundos.");
            Assert.AreEqual(15f, range.y, 1e-4f, "El intervalo se sortea hasta 15 segundos.");
        }
    }

    [Test]
    public void NineIncrements_CompoundOverTheCurrentRate()
    {
        UseConfig(GddConfig(), interval: 10f);

        for (int i = 0; i < 9; i++)
            oxygen.Tick(10f);

        float expected = 0.5f * Mathf.Pow(1.3f, 9);
        Assert.AreEqual(expected, oxygen.CurrentDrainRate, 1e-3f,
            "Cada incremento multiplica por 1.3 el ritmo actual, no el inicial.");
        Assert.AreEqual(9, oxygen.ConsecutiveIncrements, "Las nueve subidas son consecutivas.");
    }

    [Test]
    public void ALongFrame_DoesNotGiveAwayIncrements()
    {
        UseConfig(GddConfig(), interval: 10f);

        oxygen.Tick(30f);

        Assert.AreEqual(3, oxygen.ConsecutiveIncrements,
            "Un frame de 30 s con intervalos de 10 s aplica los tres incrementos que tocaban.");
    }

    // ── Escenario 3: alarma a la novena subida ────────────────────────────────

    [Test]
    public void TheAlarmFiresOnTheNinthIncrement_AndAnnouncesTheConfiguredSeconds()
    {
        UseConfig(GddConfig(), interval: 10f);
        var alarms = new List<float>();
        oxygen.AlarmTriggered += seconds => alarms.Add(seconds);

        for (int i = 0; i < 8; i++)
            oxygen.Tick(10f);
        Assert.AreEqual(0, alarms.Count, "Con ocho subidas todavía no hay alarma.");

        oxygen.Tick(10f);

        Assert.AreEqual(1, alarms.Count, "La novena subida consecutiva dispara la alarma.");
        Assert.AreEqual(5f, alarms[0], 1e-4f, "La alarma dura 5 segundos.");
    }

    [Test]
    public void AfterTheAlarm_TheRateKeepsGrowingWithoutSoundingAgain()
    {
        UseConfig(ConfigWithHugeTank(), interval: 10f);
        int alarms = 0;
        oxygen.AlarmTriggered += _ => alarms++;

        for (int i = 0; i < 18; i++)
            oxygen.Tick(10f);

        Assert.AreEqual(1, alarms, "Sin reinicio la alarma suena una sola vez, no cada nueve subidas.");
        Assert.AreEqual(18, oxygen.ConsecutiveIncrements, "El incremento continúa normalmente tras la alarma.");
    }

    [Test]
    public void AfterAReset_TheAlarmCanSoundAgainOnTheNinthIncrement()
    {
        UseConfig(GddConfig(), interval: 10f);
        int alarms = 0;
        oxygen.AlarmTriggered += _ => alarms++;

        for (int i = 0; i < 9; i++)
            oxygen.Tick(10f);
        oxygen.ResetDrain();
        Assert.IsFalse(oxygen.AlarmFired, "El reinicio limpia la alarma del ciclo.");

        for (int i = 0; i < 9; i++)
            oxygen.Tick(10f);

        Assert.AreEqual(2, alarms, "Tras reiniciar y volver a encadenar nueve subidas la alarma vuelve a sonar.");
    }

    // ── Escenario 4: la palanca reinicia el ritmo ─────────────────────────────

    [Test]
    public void ResetDrain_RestoresTheRateAndTheCountButNotTheOxygen()
    {
        UseConfig(GddConfig(), interval: 10f);
        for (int i = 0; i < 4; i++)
            oxygen.Tick(10f);

        float consumed = oxygen.CurrentOxygen;
        Assert.Less(consumed, 1500f, "Antes del reinicio ya se consumió oxígeno.");
        Assert.Greater(oxygen.CurrentDrainRate, 0.5f, "Y el ritmo estaba acelerado.");

        oxygen.ResetDrain();

        Assert.AreEqual(0.5f, oxygen.CurrentDrainRate, 1e-4f, "El ritmo vuelve a 0.5 unidades por segundo.");
        Assert.AreEqual(0, oxygen.ConsecutiveIncrements, "La cuenta de incrementos consecutivos vuelve a cero.");
        Assert.AreEqual(consumed, oxygen.CurrentOxygen, 1e-4f, "El tiempo consumido NO se devuelve.");
    }

    [Test]
    public void ResetDrain_DrawsTheIntervalAgainSoTheNextRiseIsNotImminent()
    {
        UseConfig(GddConfig(), interval: 15f);
        oxygen.Tick(14f);
        Assert.Less(oxygen.SecondsToNextIncrement, 1.5f, "La siguiente subida estaba a punto de llegar.");

        oxygen.ResetDrain();

        Assert.AreEqual(15f, oxygen.SecondsToNextIncrement, 1e-4f, "Tras el reinicio el intervalo arranca entero.");
    }

    [Test]
    public void ResetDrain_RaisesItsEvent()
    {
        int resets = 0;
        oxygen.DrainReset += () => resets++;

        oxygen.ResetDrain();

        Assert.AreEqual(1, resets, "El reinicio se anuncia una vez por recorrido completo.");
    }

    // ── Escenario 7: estado crítico del 20 % ──────────────────────────────────

    [Test]
    public void BelowTwentyPercent_TheCriticalStateBegins()
    {
        UseConfig(ConfigWithoutIncrements());
        var flancos = new List<bool>();
        oxygen.CriticalChanged += critical => flancos.Add(critical);

        // 1200 unidades a 0.5 u/s dejan el tanque exactamente en el umbral de 300.
        oxygen.Tick(2400f);
        Assert.AreEqual(300f, oxygen.CurrentOxygen, 1e-2f, "El tanque queda justo en el 20 % de 1500.");
        Assert.IsFalse(oxygen.IsCritical, "En el umbral exacto todavía no hay estado crítico: hay que bajar de él.");
        Assert.AreEqual(0, flancos.Count, "Y no se ha anunciado nada.");

        oxygen.Tick(2f);

        Assert.IsTrue(oxygen.IsCritical, "Por debajo de 300 unidades el estado crítico se percibe.");
        Assert.AreEqual(1, flancos.Count, "El flanco del estado crítico se anuncia una sola vez.");
        Assert.IsTrue(flancos[0], "Y se anuncia como entrada en estado crítico.");
    }

    [Test]
    public void TheCriticalThresholdFollowsTheConfiguredCapacity()
    {
        VehicleStorageConfig config = ConfigWithoutIncrements();
        config.oxygenCapacity = 400f;
        UseConfig(config);

        Assert.AreEqual(80f, oxygen.Config.OxygenCriticalUnits, 1e-3f, "El 20 % de 400 unidades son 80.");

        oxygen.Tick(639f);
        Assert.IsFalse(oxygen.IsCritical, "Con 80.5 unidades aún no es crítico.");

        oxygen.Tick(2f);
        Assert.IsTrue(oxygen.IsCritical, "Con menos de 80 unidades sí lo es.");
    }

    // ── Escenario 8: muerte en cero ───────────────────────────────────────────

    [Test]
    public void WhenOxygenReachesZero_ThePlayerDiesOnceAndTheTankStops()
    {
        UseConfig(ConfigWithoutIncrements());
        int deaths = 0;
        oxygen.Died += _ => deaths++;

        oxygen.Tick(4000f);

        Assert.AreEqual(0f, oxygen.CurrentOxygen, 1e-4f, "El oxígeno nunca baja de 0.");
        Assert.IsTrue(oxygen.IsDepleted, "El tanque queda vacío.");
        Assert.IsTrue(oxygen.IsDead, "Y el jugador muere.");
        Assert.AreEqual(1, deaths, "La muerte se anuncia una sola vez.");

        oxygen.Tick(10f);
        Assert.AreEqual(1, deaths, "Seguir avanzando el tiempo no vuelve a matar al jugador.");
        Assert.AreEqual(0f, oxygen.CurrentOxygen, 1e-4f, "Ni deja el oxígeno en negativo.");
    }

    [Test]
    public void OnceDead_TheLeverNoLongerDoesAnything()
    {
        UseConfig(ConfigWithoutIncrements());
        oxygen.Tick(4000f);

        int resets = 0;
        oxygen.DrainReset += () => resets++;
        oxygen.ResetDrain();

        Assert.AreEqual(0, resets, "Con el jugador muerto la palanca ya no reinicia nada.");
    }

    [Test]
    public void TheTankStopsDrainingOnceDepleted_SoItNeverGoesNegative()
    {
        UseConfig(ConfigWithoutIncrements());
        oxygen.Tick(3000f);
        Assert.AreEqual(0f, oxygen.CurrentOxygen, 1e-4f);

        for (int i = 0; i < 100; i++)
            oxygen.Tick(1f);

        Assert.AreEqual(0f, oxygen.CurrentOxygen, 1e-4f, "Cero es el suelo del tanque.");
    }

    // ── Escenario 9: parámetros ajustables y dial real ────────────────────────

    [Test]
    public void TheParametersComeFromTheExternalJsonWithoutRecompiling()
    {
        string json = "{\"energyPerTurn\":74.0,\"oxygenCapacity\":900.0,\"oxygenInitialDrainRate\":2.0," +
                      "\"oxygenIncrementPercent\":50.0,\"oxygenIncrementMinSeconds\":2.0," +
                      "\"oxygenIncrementMaxSeconds\":3.0,\"oxygenAlarmIncrementCount\":4," +
                      "\"oxygenAlarmSeconds\":1.5,\"oxygenCriticalPercent\":10.0}";
        File.WriteAllText(VehicleStorageConfigLoader.GetConfigJsonPath(tempConfigDir), json);

        VehicleStorageConfig config = VehicleStorageConfigLoader.LoadConfig(tempConfigDir);

        Assert.AreEqual(900f, config.oxygenCapacity, 1e-3f, "La capacidad inicial se calibra desde el archivo.");
        Assert.AreEqual(2f, config.oxygenInitialDrainRate, 1e-3f, "El ritmo también.");
        Assert.AreEqual(1.5f, config.OxygenIncrementFactor, 1e-3f, "El porcentaje se traduce en multiplicador.");
        Assert.AreEqual(2f, config.oxygenIncrementMinSeconds, 1e-3f, "El rango del intervalo también.");
        Assert.AreEqual(3f, config.oxygenIncrementMaxSeconds, 1e-3f);
        Assert.AreEqual(4, config.oxygenAlarmIncrementCount, "El conteo de alarma también.");
        Assert.AreEqual(1.5f, config.oxygenAlarmSeconds, 1e-3f);
        Assert.AreEqual(90f, config.OxygenCriticalUnits, 1e-3f, "Y el umbral crítico, en unidades reales.");

        UseConfig(config, interval: 2f);
        Assert.AreEqual(900f, oxygen.CurrentOxygen, 1e-3f, "El tanque arranca con la capacidad configurada.");

        int alarms = 0;
        oxygen.AlarmTriggered += _ => alarms++;
        for (int i = 0; i < 4; i++)
            oxygen.Tick(2f);

        Assert.AreEqual(4, oxygen.ConsecutiveIncrements, "Los intervalos configurados mandan.");
        Assert.AreEqual(2f * Mathf.Pow(1.5f, 4), oxygen.CurrentDrainRate, 1e-3f, "Y el porcentaje configurado también.");
        Assert.AreEqual(1, alarms, "La alarma suena al conteo configurado, no siempre a la novena.");
    }

    [Test]
    public void AMissingOrCorruptFileFallsBackToTheGddValues()
    {
        VehicleStorageConfig missing = VehicleStorageConfigLoader.LoadConfig(tempConfigDir);
        Assert.AreEqual(1500f, missing.oxygenCapacity, 1e-3f, "Sin archivo se usan los valores del GDD.");
        Assert.AreEqual(0.5f, missing.oxygenInitialDrainRate, 1e-3f);
        Assert.AreEqual(9, missing.oxygenAlarmIncrementCount);
        Assert.AreEqual(20f, missing.oxygenCriticalPercent, 1e-3f);
    }

    [Test]
    public void TheShippedJsonCarriesTheGddValues()
    {
        string shipped = VehicleStorageConfigLoader.GetConfigJsonPath();
        Assert.IsTrue(File.Exists(shipped), "El archivo de calibración se entrega con el proyecto: " + shipped);

        VehicleStorageConfig config = VehicleStorageConfigLoader.LoadConfig();

        Assert.AreEqual(1500f, config.oxygenCapacity, 1e-3f, "Capacidad inicial del GDD.");
        Assert.AreEqual(0.5f, config.oxygenInitialDrainRate, 1e-3f, "Ritmo inicial del GDD.");
        Assert.AreEqual(30f, config.oxygenIncrementPercent, 1e-3f, "Porcentaje de crecimiento del GDD.");
        Assert.AreEqual(10f, config.oxygenIncrementMinSeconds, 1e-3f, "Extremo inferior del intervalo.");
        Assert.AreEqual(15f, config.oxygenIncrementMaxSeconds, 1e-3f, "Extremo superior del intervalo.");
        Assert.AreEqual(9, config.oxygenAlarmIncrementCount, "Conteo de alarma del GDD.");
        Assert.AreEqual(5f, config.oxygenAlarmSeconds, 1e-3f, "Duración de la alarma del GDD.");
        Assert.AreEqual(20f, config.oxygenCriticalPercent, 1e-3f, "Umbral crítico de la mesa de sonido.");
        Assert.AreEqual(74f, config.energyPerTurn, 1e-3f, "Y la energía por giro de S4-01 sigue intacta.");
    }

    [Test]
    public void TheDialShowsTheRealLevelAndStopsUsingItsTestValue()
    {
        UseConfig(ConfigWithoutIncrements());

        var dialObject = new GameObject("OxygenDial_Test");
        var needle = new GameObject("Needle");
        needle.transform.SetParent(dialObject.transform, false);
        OxygenGaugeDial dial = dialObject.AddComponent<OxygenGaugeDial>();
        dial.Configure(needle.transform);
        Assert.IsTrue(dial.UseProvisionalTestLevel, "El dial de S4-04 llega con su valor provisional encendido.");

        oxygen.Dial = dial;
        oxygen.Tick(1500f);   // 750 unidades consumidas a 0.5 u/s: medio tanque
        oxygen.SyncDial();

        Assert.IsFalse(dial.UseProvisionalTestLevel, "Con el oxígeno real el valor de prueba se apaga.");
        Assert.AreEqual(0.5f, dial.TargetFill, 1e-3f, "Y la aguja apunta al nivel real del sistema.");
        Assert.AreEqual(oxygen.Fill, dial.TargetFill, 1e-4f, "El dial es un espejo exacto del tanque.");

        Object.DestroyImmediate(dialObject);
    }

    [Test]
    public void WithoutADial_TheLevelStaysExposedAndNothingBreaks()
    {
        UseConfig(ConfigWithoutIncrements());
        oxygen.Dial = null;

        Assert.DoesNotThrow(() => oxygen.SyncDial(), "Sin dial el sistema sigue funcionando.");
        oxygen.Tick(600f);
        Assert.AreEqual(0.8f, oxygen.Fill, 1e-3f, "El valor queda expuesto para engancharlo cuando exista.");
    }
}
