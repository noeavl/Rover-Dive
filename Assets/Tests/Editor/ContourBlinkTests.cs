// Assets/Tests/Editor/ContourBlinkTests.cs
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S3-07 — El parpadeo de la línea del contorno, extraído a un ayudante compartido
/// (<see cref="SensorMapView.ContourBlink"/>) que las tres vistas usan por composición. Se comprueba
/// el comportamiento del Izquierdo sin el Izquierdo: arranca apagado, dura 0.1 s, el primer trazado de
/// un escaneo no parpadea, un paso largo lo consume completo y la línea se apaga entera (nunca por
/// índice), volviendo tal como estaba.
/// </summary>
public class ContourBlinkTests
{
    /// <summary>Máscara mixta a propósito: distingue «apaga la línea entera» de «apaga por índice».</summary>
    private static readonly bool[] DrawnMask = { true, false, true, true };

    private GameObject[] bars;
    private Transform[] barTransforms;

    [SetUp]
    public void SetUp()
    {
        bars = new GameObject[DrawnMask.Length];
        barTransforms = new Transform[DrawnMask.Length];
        for (int i = 0; i < DrawnMask.Length; i++)
        {
            bars[i] = new GameObject("ContourBar_" + i);
            barTransforms[i] = bars[i].transform;
        }
    }

    [TearDown]
    public void TearDown()
    {
        if (bars == null)
        {
            return;
        }

        foreach (GameObject bar in bars)
        {
            if (bar != null)
            {
                Object.DestroyImmediate(bar);
            }
        }
    }

    [Test]
    public void ContourBlink_StartsOff()
    {
        var blink = new SensorMapView.ContourBlink();

        Assert.IsFalse(blink.IsBlinking, "El parpadeo arranca apagado");
    }

    [Test]
    public void ContourBlink_LastsOneTenthOfASecond()
    {
        Assert.AreEqual(0.1f, SensorMapView.ContourBlink.Duration, 1e-6f, "La duración es la del Izquierdo");

        var blink = new SensorMapView.ContourBlink();
        blink.OnScanDrawn(true);
        Assert.IsTrue(blink.IsBlinking, "Una actualización del escaneo arranca el parpadeo");

        blink.Tick(0.05f);
        Assert.IsTrue(blink.IsBlinking, "A mitad de camino la línea sigue apagada");

        blink.Tick(0.05f);
        Assert.IsFalse(blink.IsBlinking, "A los 0.1 s la línea vuelve");
    }

    [Test]
    public void ContourBlink_FirstTraceDoesNotBlink()
    {
        var blink = new SensorMapView.ContourBlink();

        blink.OnScanDrawn(false);

        Assert.IsFalse(blink.IsBlinking, "El primer trazado de un escaneo aparece directo, sin parpadeo");
    }

    [Test]
    public void ContourBlink_LongFrame_IsConsumedCompletely()
    {
        var blink = new SensorMapView.ContourBlink();
        blink.OnScanDrawn(true);
        Assert.IsTrue(blink.IsBlinking);

        // Un cuadro de 0.3 s > 0.1 s consume el parpadeo completo, no lo deja a medias.
        blink.Tick(0.3f);

        Assert.IsFalse(blink.IsBlinking, "El parpadeo es independiente del framerate");
    }

    [Test]
    public void ContourBlink_IgnoresNonPositiveDelta()
    {
        var blink = new SensorMapView.ContourBlink();
        blink.OnScanDrawn(true);

        blink.Tick(0f);
        blink.Tick(-1f);

        Assert.IsTrue(blink.IsBlinking, "Un paso no positivo no avanza el parpadeo");
    }

    [Test]
    public void ContourBlink_Clear_TerminatesAnyPendingBlink()
    {
        var blink = new SensorMapView.ContourBlink();
        blink.OnScanDrawn(true);

        blink.Clear();

        Assert.IsFalse(blink.IsBlinking, "Al acabar el escaneo no queda ningún parpadeo pendiente");
    }

    [Test]
    public void ContourBlink_KeepsASeparationFloorBetweenFlashes()
    {
        var blink = new SensorMapView.ContourBlink();
        blink.OnScanDrawn(true);
        Assert.IsTrue(blink.IsBlinking, "La primera actualización destella de inmediato");

        // A los 0.15 s ya terminó el destello (0.1 s) pero todavía no pasó el piso (0.4 s): una
        // actualización aquí no debe rearmarlo.
        blink.Tick(0.15f);
        Assert.IsFalse(blink.IsBlinking);
        blink.OnScanDrawn(true);
        Assert.IsFalse(blink.IsBlinking, "El piso de separación evita destellos pegados");

        // Pasado el piso (0.15 + 0.25 = 0.4 s desde el primer destello), la siguiente sí destella.
        blink.Tick(0.25f);
        blink.OnScanDrawn(true);
        Assert.IsTrue(blink.IsBlinking, "Pasado el piso, la siguiente actualización destella");
    }

    [Test]
    public void ContourBlink_ApplyVisibility_TurnsTheWholeLineOffAndRestoresIt()
    {
        var blink = new SensorMapView.ContourBlink();

        // Sin parpadeo la visibilidad es la máscara dibujada: no se apaga ni se enciende por índice.
        blink.ApplyVisibility(barTransforms, DrawnMask);
        AssertMatchesMask("La línea respeta lo que dibujó la última actualización");

        // El parpadeo apaga la línea entera, sin importar el índice…
        blink.OnScanDrawn(true);
        blink.ApplyVisibility(barTransforms, DrawnMask);
        Assert.AreEqual(0, ActiveCount(), "El parpadeo apaga la línea entera");

        // …y la vuelve a encender tal como estaba.
        blink.Tick(0.3f);
        blink.ApplyVisibility(barTransforms, DrawnMask);
        AssertMatchesMask("La línea vuelve tal como estaba");
    }

    private void AssertMatchesMask(string message)
    {
        for (int i = 0; i < DrawnMask.Length; i++)
        {
            Assert.AreEqual(DrawnMask[i], bars[i].activeSelf, message + " (índice " + i + ")");
        }
    }

    private int ActiveCount()
    {
        int count = 0;
        foreach (GameObject bar in bars)
        {
            if (bar.activeSelf)
            {
                count++;
            }
        }

        return count;
    }
}
