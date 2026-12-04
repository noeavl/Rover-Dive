// Assets/Tests/Editor/LeverPedestalTests.cs
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Soporte de piso de las dos consolas de palanca: plato atornillado al piso, fuste con brida y plato de
/// asiento inclinado que toca el cuerpo de la consola. No mueve nada de lo que ya existía.
/// </summary>
public class LeverPedestalTests
{
    private GameObject vehicle;
    private GameObject gearConsole;
    private GameObject directionConsole;

    [SetUp]
    public void SetUp()
    {
        vehicle = new GameObject("Rover_Vehicle");

        GameObject seat = new GameObject("PlayerSeat");
        seat.transform.SetParent(vehicle.transform, false);
        seat.transform.localPosition = new Vector3(0f, 1f, 0f);

        gearConsole = GearLeverBuilder.BuildConsoleHierarchy();
        Place(gearConsole, "GearLeverConsole", new Vector3(0.32f, 0.68f, 1.15f), GearLeverBuilder.ConsoleRotation);

        directionConsole = DirectionLeverBuilder.BuildDirectionLeverHierarchy();
        Place(directionConsole, "DirectionLeverConsole", new Vector3(-0.32f, 0.68f, 1.15f),
            Quaternion.Euler(-15f, 0f, 0f));
    }

    [TearDown]
    public void TearDown()
    {
        if (gearConsole != null) Object.DestroyImmediate(gearConsole);
        if (directionConsole != null) Object.DestroyImmediate(directionConsole);
        if (vehicle != null) Object.DestroyImmediate(vehicle);
    }

    private void Place(GameObject console, string name, Vector3 localPosition, Quaternion localRotation)
    {
        console.name = name;
        console.transform.SetParent(vehicle.transform, false);
        console.transform.localPosition = localPosition;
        console.transform.localRotation = localRotation;
    }

    private Transform BuildGearPedestal()
    {
        return LeverPedestalBuilder.EnsurePedestal(
            vehicle.transform, gearConsole.transform, LeverPedestalBuilder.GearPedestalName);
    }

    private Transform BuildDirectionPedestal()
    {
        return LeverPedestalBuilder.EnsurePedestal(
            vehicle.transform, directionConsole.transform, LeverPedestalBuilder.DirectionPedestalName);
    }

    private static float FloorTopLocalY()
    {
        return 1f + CabinInteriorInfo.VisibleFloorY;
    }

    [Test]
    public void EnsurePedestal_HangsFromTheVehicle_NotFromTheTiltedConsole()
    {
        Transform pedestal = BuildGearPedestal();

        Assert.IsNotNull(pedestal, "la consola de marchas necesita su soporte al piso");
        Assert.AreEqual(vehicle.transform, pedestal.parent, "el soporte cuelga del vehículo, no de la consola inclinada");
        Assert.IsNull(gearConsole.transform.Find(LeverPedestalBuilder.GearPedestalName),
            "el soporte no puede ser hijo de la consola");
        Assert.AreEqual(0, pedestal.GetComponentsInChildren<Collider>().Length,
            "el soporte no debe bloquear la retícula");
    }

    [Test]
    public void Foot_RestsOnTheVisibleCabinFloor()
    {
        Transform pedestal = BuildGearPedestal();
        Transform foot = pedestal.Find("Pedestal_Foot");

        Assert.IsNotNull(foot, "falta el plato de piso");
        Assert.AreEqual(FloorTopLocalY(), LeverPedestalBuilder.FaceCenter(foot, false).y, 0.001f,
            "el plato debe apoyarse en el piso visible, sin aire debajo");
    }

    [Test]
    public void Saddle_MeetsTheConsoleBaseWithoutGap()
    {
        Transform pedestal = BuildDirectionPedestal();
        Transform saddle = pedestal.Find("Pedestal_Saddle");
        Transform housing = directionConsole.transform.Find("Base_Housing");

        Assert.IsNotNull(saddle, "falta el plato de asiento");

        float baseBottomY = housing.localPosition.y - housing.localScale.y * 0.5f;
        Vector3 expectedTop = directionConsole.transform.TransformPoint(new Vector3(0f, baseBottomY, 0f));
        Vector3 saddleTop = LeverPedestalBuilder.FaceCenter(saddle, true);

        Assert.Less(Vector3.Distance(expectedTop, saddleTop), 0.002f,
            "la cara superior del plato debe coincidir con la cara inferior del cuerpo de la consola");
        Assert.Greater(Vector3.Dot(saddle.up, directionConsole.transform.up), 0.999f,
            "el plato de asiento se inclina como la consola; uno horizontal deja una cuña abierta");
    }

    [Test]
    public void Column_IsVertical_AndFillsFootToSaddle()
    {
        Transform pedestal = BuildGearPedestal();
        Transform column = pedestal.Find("Pedestal_Column");
        Transform saddle = pedestal.Find("Pedestal_Saddle");

        Assert.IsNotNull(column, "falta el fuste");
        Assert.Greater(Vector3.Dot(column.up, Vector3.up), 0.9999f, "el fuste va a plomo, no inclinado con la consola");

        float footTop = LeverPedestalBuilder.FaceCenter(pedestal.Find("Pedestal_Foot"), true).y;
        float columnBottom = LeverPedestalBuilder.FaceCenter(column, false).y;
        float columnTop = LeverPedestalBuilder.FaceCenter(column, true).y;

        Assert.Greater(columnBottom, footTop, "el fuste arranca por encima del plato de piso");
        Assert.Less(columnBottom - footTop, 0.045f, "la brida del pie tapa el arranque del fuste");
        Assert.GreaterOrEqual(columnTop, saddle.position.y,
            "el fuste entra en el plato de asiento para que no se vea una cuña entre los dos");
    }

    [Test]
    public void EnsurePedestal_IsIdempotent()
    {
        BuildGearPedestal();
        BuildGearPedestal();

        int count = vehicle.GetComponentsInChildren<Transform>()
            .Count(t => t.name == LeverPedestalBuilder.GearPedestalName);

        Assert.AreEqual(1, count, "sincronizar dos veces no debe duplicar el soporte");
    }

    [Test]
    public void Pedestals_DoNotMoveAnythingThatAlreadyExisted()
    {
        Vector3 gearPosition = gearConsole.transform.localPosition;
        Quaternion gearRotation = gearConsole.transform.localRotation;
        Vector3 directionPosition = directionConsole.transform.localPosition;
        Quaternion directionRotation = directionConsole.transform.localRotation;

        BuildGearPedestal();
        BuildDirectionPedestal();

        Assert.AreEqual(gearPosition, gearConsole.transform.localPosition, "la consola de marchas no se mueve");
        Assert.AreEqual(gearRotation, gearConsole.transform.localRotation, "la consola de marchas no se gira");
        Assert.AreEqual(directionPosition, directionConsole.transform.localPosition, "la consola de dirección no se mueve");
        Assert.AreEqual(directionRotation, directionConsole.transform.localRotation, "la consola de dirección no se gira");
        Assert.AreEqual(0.08f, gearConsole.transform.Find("Base_Housing").localScale.y,
            "no se reescala el cuerpo de la consola");
    }

    [Test]
    public void Pedestals_UseTheLeverMaterials_AndDoNotOverlapEachOther()
    {
        Transform gearPedestal = BuildGearPedestal();
        Transform directionPedestal = BuildDirectionPedestal();

        var materials = gearPedestal.GetComponentsInChildren<Renderer>()
            .Concat(directionPedestal.GetComponentsInChildren<Renderer>())
            .Select(r => r.sharedMaterial)
            .ToList();

        Assert.IsTrue(materials.All(m => m != null), "todas las piezas del soporte llevan material");
        CollectionAssert.IsSubsetOf(
            materials.Select(m => m.name).Distinct().ToList(),
            new[] { "M_Lever_Housing", "M_Lever_Bezel" });

        Bounds gearBounds = gearPedestal.Find("Pedestal_Foot").GetComponentInChildren<Renderer>().bounds;
        Bounds directionBounds = directionPedestal.Find("Pedestal_Foot").GetComponentInChildren<Renderer>().bounds;

        Assert.Less(directionBounds.max.x, gearBounds.min.x, "los dos platos de piso no se pisan");
    }

    [Test]
    public void SetupVehicleRootInScene_AddsPedestalsToBothConsoles()
    {
        // Escena desechable propia: el sincronizador busca objetos por toda la escena cargada, así que
        // no debe correr nunca sobre SampleScene.
        Scene working = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Assert.AreNotEqual("Assets/Scenes/SampleScene.unity", working.path,
            "el sincronizador debe correr en una escena vacía, no sobre la escena guardada");

        GameObject synced = null;
        GameObject gear = GearLeverBuilder.BuildConsoleHierarchy();
        try
        {
            synced = DirectionLeverBuilder.SetupVehicleRootInScene();

            Assert.IsNotNull(synced.transform.Find(LeverPedestalBuilder.GearPedestalName),
                "el sincronizador de escena debe dejar el soporte de la consola de marchas");
            Assert.IsNotNull(synced.transform.Find(LeverPedestalBuilder.DirectionPedestalName),
                "el sincronizador de escena debe dejar el soporte de la consola de dirección");
        }
        finally
        {
            var terrain = GameObject.Find("Ground_Terrain");
            if (terrain != null) Object.DestroyImmediate(terrain);
            if (synced != null) Object.DestroyImmediate(synced);
            if (gear != null) Object.DestroyImmediate(gear);
        }
    }

    [Test]
    public void SampleScene_HasPedestalsUnderBothConsoles()
    {
        VerifySavedSampleScenePedestals();
    }

    /// <summary>
    /// La comprobación de la escena no puede quedarse con SampleScene cargada: en esta clase hay pruebas
    /// que crean objetos en la escena activa y, si la activa es la guardada, se destruyen objetos reales.
    /// </summary>
    [Test]
    public void SceneCheck_LeavesTheCallerSceneLoaded()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        VerifySavedSampleScenePedestals();

        Assert.AreNotEqual("Assets/Scenes/SampleScene.unity", SceneManager.GetActiveScene().path,
            "la comprobación de la escena no puede dejar SampleScene como escena activa");
    }

    private static void VerifySavedSampleScenePedestals()
    {
        // La escena activa se devuelve como se encontró: el sincronizador y las pruebas de esta clase
        // crean objetos en la escena activa, y dejar SampleScene cargada los destruiría de verdad.
        string previousScene = SceneManager.GetActiveScene().path;
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

            GameObject sceneVehicle = GameObject.Find("Rover_Vehicle");
            Assert.IsNotNull(sceneVehicle, "SampleScene debe tener Rover_Vehicle");

            Transform gearPedestal = sceneVehicle.transform.Find(LeverPedestalBuilder.GearPedestalName);
            Transform directionPedestal = sceneVehicle.transform.Find(LeverPedestalBuilder.DirectionPedestalName);

            Assert.IsNotNull(gearPedestal, "la escena guardada debe tener el soporte de la consola de marchas");
            Assert.IsNotNull(directionPedestal, "la escena guardada debe tener el soporte de la consola de dirección");

            foreach (Transform pedestal in new[] { gearPedestal, directionPedestal })
            {
                Transform foot = pedestal.Find("Pedestal_Foot");
                Assert.IsNotNull(foot, pedestal.name + " debe tener su plato de piso");
                Assert.AreEqual(0.02f, LeverPedestalBuilder.FaceCenter(foot, false).y, 0.002f,
                    pedestal.name + " debe tocar el piso visible de la cabina");
            }

            Transform gear = sceneVehicle.transform.Find("GearLeverConsole");
            Assert.AreEqual(new Vector3(0.32f, 0.68f, 1.15f), gear.localPosition,
                "la consola conserva su desplazamiento dentro de la cabina");
        }
        finally
        {
            if (!string.IsNullOrEmpty(previousScene))
            {
                EditorSceneManager.OpenScene(previousScene, OpenSceneMode.Single);
            }
            else
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
    }
}