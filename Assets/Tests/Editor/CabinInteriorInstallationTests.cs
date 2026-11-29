using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// S6-07: SampleScene queda con la cabina definitiva instalada bajo PlayerSeat y sin la estructura
/// provisional de <see cref="CabinTestRig"/> (paredes, piso y techo de pruebas).
/// </summary>
public class CabinInteriorInstallationTests
{
    [Test]
    public void SampleScene_HasInstalledCabinAndNoTestShell()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        var seat = GameObject.Find("PlayerSeat");
        Assert.IsNotNull(seat.transform.Find(CabinInteriorInfo.RootName));
        Assert.IsNull(seat.transform.Find("TestWall_0"));
        Assert.IsNull(seat.transform.Find("TestCabin_Floor"));
    }
}