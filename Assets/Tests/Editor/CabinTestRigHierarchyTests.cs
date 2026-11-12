using NUnit.Framework;
using UnityEngine;

public class CabinTestRigHierarchyTests
{
    private GameObject seatGO;
    private GameObject cameraGO;

    [SetUp]
    public void SetUp()
    {
        seatGO = new GameObject("PlayerSeat");
        cameraGO = new GameObject("Main Camera");
        cameraGO.transform.SetParent(seatGO.transform, false);
        cameraGO.AddComponent<Camera>();
        cameraGO.AddComponent<CabinCameraLook>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(cameraGO);
        Object.DestroyImmediate(seatGO);
    }

    [Test]
    public void BuildTestCabin_ParentsAllWallsFloorAndCeilingToSeat()
    {
        CabinTestRig.BuildTestCabin(seatGO.transform, null);

        var wall0 = seatGO.transform.Find("TestWall_0");
        var wall1 = seatGO.transform.Find("TestWall_1");
        var wall2 = seatGO.transform.Find("TestWall_2");
        var wall3 = seatGO.transform.Find("TestWall_3");
        var floor = seatGO.transform.Find("TestCabin_Floor");
        var ceiling = seatGO.transform.Find("TestCabin_Ceiling");

        Assert.IsNotNull(wall0, "TestWall_0 must be child of PlayerSeat");
        Assert.IsNotNull(wall1, "TestWall_1 must be child of PlayerSeat");
        Assert.IsNotNull(wall2, "TestWall_2 must be child of PlayerSeat");
        Assert.IsNotNull(wall3, "TestWall_3 must be child of PlayerSeat");
        Assert.IsNotNull(floor, "TestCabin_Floor must be child of PlayerSeat");
        Assert.IsNotNull(ceiling, "TestCabin_Ceiling must be child of PlayerSeat");
    }

    [Test]
    public void BuildTestCabin_ParentsInteractablesToSeat()
    {
        CabinTestRig.BuildTestCabin(seatGO.transform, null);

        Assert.IsNotNull(seatGO.transform.Find("Horizontal_0"), "Horizontal_0 must be child of PlayerSeat");
        Assert.IsNotNull(seatGO.transform.Find("Horizontal_1"), "Horizontal_1 must be child of PlayerSeat");
        Assert.IsNotNull(seatGO.transform.Find("Vertical_1"), "Vertical_1 must be child of PlayerSeat");
        Assert.IsNotNull(seatGO.transform.Find("Horizontal_2"), "Horizontal_2 must be child of PlayerSeat");
        Assert.IsNotNull(seatGO.transform.Find("Vertical_2"), "Vertical_2 must be child of PlayerSeat");
        Assert.IsNotNull(seatGO.transform.Find("Horizontal_3"), "Horizontal_3 must be child of PlayerSeat");
        Assert.IsNotNull(seatGO.transform.Find("Vertical_3"), "Vertical_3 must be child of PlayerSeat");
    }

    [Test]
    public void BuildTestCabin_CreatesOneSensorScreenPerWall()
    {
        CabinTestRig.BuildTestCabin(seatGO.transform, null);

        foreach (SensorType type in ProvisionalSensorScreens.WallSensors)
        {
            Transform screen = seatGO.transform.Find("SensorScreen_" + type);
            Assert.IsNotNull(screen, "SensorScreen_" + type + " must be child of PlayerSeat");
            Assert.AreEqual(type, screen.GetComponent<SensorScreen>().SensorType);
        }
    }

    [Test]
    public void MovingSeat_MaintainsLocalPositionsOfAllCabinElements()
    {
        CabinTestRig.BuildTestCabin(seatGO.transform, null);

        var wall0 = seatGO.transform.Find("TestWall_0");
        Vector3 initialLocalPos = wall0.localPosition;
        Quaternion initialLocalRot = wall0.localRotation;

        seatGO.transform.position += new Vector3(10f, 0f, 25f);
        seatGO.transform.rotation = Quaternion.Euler(0f, 45f, 0f);

        Assert.AreEqual(initialLocalPos, wall0.localPosition);
        Assert.AreEqual(initialLocalRot, wall0.localRotation);
    }
}
