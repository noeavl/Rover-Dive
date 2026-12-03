// Assets/Tests/Editor/DebugMenuHostTests.cs
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Host del menú de debug: cuándo puede abrirse, qué congela y cómo suspende el vuelo libre
/// mientras está visible.
/// </summary>
public class DebugMenuHostTests
{
    [Test]
    public void CanOpen_OnlyWhilePlayingOrIdle_AndWithoutOtherMenus()
    {
        Assert.IsTrue(DebugMenuHost.CanOpen(GameFlowPhase.Playing, false, false));
        Assert.IsTrue(DebugMenuHost.CanOpen(GameFlowPhase.Idle, false, false));
        Assert.IsFalse(DebugMenuHost.CanOpen(GameFlowPhase.Playing, true, false));
        Assert.IsFalse(DebugMenuHost.CanOpen(GameFlowPhase.Playing, false, true));
        foreach (GameFlowPhase p in new[]
                 {
                     GameFlowPhase.Celebrating, GameFlowPhase.CrashPerceiving, GameFlowPhase.Defeated,
                     GameFlowPhase.LevelCleared, GameFlowPhase.FadingOut, GameFlowPhase.Loading,
                     GameFlowPhase.FadingIn, GameFlowPhase.Finished
                 })
        {
            Assert.IsFalse(DebugMenuHost.CanOpen(p, false, false), p.ToString());
        }
    }

    [Test]
    public void OpenAndClose_FreezeAndRestoreTheGame()
    {
        var go = new GameObject("DebugMenuHost_Test");
        var host = go.AddComponent<DebugMenuHost>();
        try
        {
            host.Open();
            Assert.IsTrue(host.IsOpen);
            Assert.AreEqual(0f, Time.timeScale, "el menú congela la partida");

            host.Close();
            Assert.IsFalse(host.IsOpen);
            Assert.AreEqual(1f, Time.timeScale, "cerrar devuelve el tiempo al juego");
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void Open_DisablesTheNoClipComponentWhileVisible()
    {
        var vehicle = new GameObject("Vehicle_NoClip_HostTest");
        vehicle.transform.position = new Vector3(0f, 5f, 0f);
        var hostGo = new GameObject("DebugMenuHost_NoClip_Test");
        try
        {
            vehicle.AddComponent<Rigidbody>();
            vehicle.AddComponent<BoxCollider>();
            var noClip = vehicle.AddComponent<VehicleNoClipController>();
            var host = hostGo.AddComponent<DebugMenuHost>();

            noClip.EnterNoClip();
            Assert.IsTrue(noClip.IsActive, "precondición: el vuelo libre está activo");

            host.Open();
            Assert.IsFalse(noClip.enabled, "el menú suspende el controlador de vuelo mientras está visible");

            host.Close();
            Assert.IsTrue(noClip.enabled, "cerrar reactiva el controlador de vuelo");
            Assert.IsTrue(noClip.IsActive, "el modo de vuelo sigue vigente tras cerrar el menú");
        }
        finally
        {
            Object.DestroyImmediate(hostGo);
            Object.DestroyImmediate(vehicle);
        }
    }
}
