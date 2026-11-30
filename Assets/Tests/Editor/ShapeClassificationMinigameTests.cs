// Assets/Tests/Editor/ShapeClassificationMinigameTests.cs
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Tarea 2 — Minijuego de clasificación de figuras del Sensor Frente (GDD 16.8.3, punto 3):
/// seis figuras (cuadrados y triángulos) repartidas en orden aleatorio que se envían de abajo hacia
/// arriba a su recuadro. Un recuadro equivocado descarta el progreso y reparte un orden nuevo.
/// El minijuego no depende del Sensor Derecho: se prueba sin pantalla ni cámara.
/// </summary>
public class ShapeClassificationMinigameTests
{
    private GameObject minigameGO;
    private ShapeClassificationMinigame minigame;
    private readonly List<float> solvedDistances = new List<float>();
    private int clicks;
    private int failures;
    private int restarts;

    [SetUp]
    public void SetUp()
    {
        solvedDistances.Clear();
        clicks = 0;
        failures = 0;
        restarts = 0;

        minigameGO = new GameObject("ShapeMinigame_Test");
        minigame = minigameGO.AddComponent<ShapeClassificationMinigame>();
        minigame.SetRandomSeed(12345);
        minigame.Solved += distance => solvedDistances.Add(distance);
        minigame.Clicked += () => clicks++;
        minigame.Failed += () => failures++;
        minigame.Restarted += () => restarts++;
    }

    [TearDown]
    public void TearDown()
    {
        if (minigameGO != null) Object.DestroyImmediate(minigameGO);
    }

    private static string OrderKey(IReadOnlyList<ShapeKind> order)
    {
        var key = new System.Text.StringBuilder();
        for (int i = 0; i < order.Count; i++)
        {
            key.Append(order[i] == ShapeKind.Square ? 'C' : 'T');
        }

        return key.ToString();
    }

    private ShapeKind Opposite(ShapeKind shape)
    {
        return shape == ShapeKind.Square ? ShapeKind.Triangle : ShapeKind.Square;
    }

    private void SendCorrectFigure()
    {
        Assert.AreEqual(ShapeSelectionOutcome.Correct, minigame.PressBox(minigame.CurrentShape));
    }

    // ── Orden de las figuras ───────────────────────────────────────────────

    [Test]
    public void Begin_GeneratesSixFigures_MixingSquaresAndTriangles()
    {
        minigame.Begin();

        Assert.IsTrue(minigame.IsActive);
        Assert.AreEqual(ShapeClassificationMinigame.FigureCount, minigame.ShapeOrder.Count);
        Assert.AreEqual(6, minigame.ShapeOrder.Count);
        Assert.Contains(ShapeKind.Square, new List<ShapeKind>(minigame.ShapeOrder), "Al menos una figura de cada forma");
        Assert.Contains(ShapeKind.Triangle, new List<ShapeKind>(minigame.ShapeOrder), "Al menos una figura de cada forma");
        Assert.AreEqual(0, minigame.CurrentIndex);
        Assert.AreEqual(1, minigame.AttemptsGenerated);
    }

    [Test]
    public void Begin_DoesNotRepeatThePreviousOrder()
    {
        minigame.Begin();
        string first = OrderKey(minigame.ShapeOrder);
        minigame.Abort();

        minigame.Begin();
        string second = OrderKey(minigame.ShapeOrder);

        Assert.AreNotEqual(first, second, "Cada intento reparte un orden nuevo");
        Assert.AreEqual(2, minigame.AttemptsGenerated);
    }

    [Test]
    public void SetRandomSeed_RepeatsTheSameOrder()
    {
        minigame.Begin();
        string first = OrderKey(minigame.ShapeOrder);

        var otherGO = new GameObject("ShapeMinigame_Other");
        try
        {
            var other = otherGO.AddComponent<ShapeClassificationMinigame>();
            other.SetRandomSeed(12345);
            other.Begin();

            Assert.AreEqual(first, OrderKey(other.ShapeOrder));
        }
        finally
        {
            Object.DestroyImmediate(otherGO);
        }
    }

    [Test]
    public void ShapeOfEachFigure_MatchesTheGeneratedOrder()
    {
        minigame.Begin();

        for (int i = 0; i < ShapeClassificationMinigame.FigureCount; i++)
        {
            Assert.AreEqual(minigame.ShapeOrder[i], minigame.GetShapeAt(i));
        }
    }

    // ── Envío correcto ─────────────────────────────────────────────────────

    [Test]
    public void CorrectSequence_SolvesWithZeroDistance_AndClicksOncePerFigure()
    {
        minigame.Begin();

        for (int i = 0; i < ShapeClassificationMinigame.FigureCount - 1; i++)
        {
            SendCorrectFigure();
            Assert.AreEqual(i + 1, minigame.CurrentIndex);
            Assert.IsTrue(minigame.IsActive, "El intento sigue abierto hasta enviar la última figura");
        }

        Assert.AreEqual(ShapeSelectionOutcome.Solved, minigame.PressBox(minigame.CurrentShape));

        CollectionAssert.AreEqual(new[] { 0f }, solvedDistances, "El Frente resuelve con distancia 0");
        Assert.AreEqual(ShapeClassificationMinigame.FigureCount, clicks);
        Assert.AreEqual(0, failures);
        Assert.IsFalse(minigame.IsActive);
        Assert.AreEqual(ShapeClassificationMinigame.FigureCount, minigame.CurrentIndex);
    }

    [Test]
    public void AfterSolving_FurtherPressesAreIgnored()
    {
        minigame.Begin();
        for (int i = 0; i < ShapeClassificationMinigame.FigureCount; i++)
        {
            minigame.PressBox(minigame.CurrentShape);
        }

        Assert.AreEqual(ShapeSelectionOutcome.Ignored, minigame.PressBox(ShapeKind.Square));
        CollectionAssert.AreEqual(new[] { 0f }, solvedDistances, "Un clic repetido no produce un segundo resultado");
        Assert.AreEqual(ShapeClassificationMinigame.FigureCount, clicks);
    }

    // ── Recuadro equivocado ────────────────────────────────────────────────

    [Test]
    public void WrongBox_EmitsFailedAndRestarted_ResetsTheProgress_AndDealsANewOrder()
    {
        minigame.Begin();
        string previous = OrderKey(minigame.ShapeOrder);

        SendCorrectFigure();
        SendCorrectFigure();
        Assert.AreEqual(2, minigame.CurrentIndex);

        ShapeSelectionOutcome outcome = minigame.PressBox(Opposite(minigame.CurrentShape));

        Assert.AreEqual(ShapeSelectionOutcome.Failed, outcome);
        Assert.AreEqual(1, failures);
        Assert.AreEqual(1, restarts, "Tras el fallo el minijuego vuelve a empezar con otro orden");
        Assert.AreEqual(0, minigame.CurrentIndex, "El progreso se descarta");
        Assert.IsTrue(minigame.IsActive, "El intento sigue abierto para reintentar");
        Assert.AreNotEqual(previous, OrderKey(minigame.ShapeOrder), "Se reparte un orden nuevo");
        Assert.AreEqual(2, minigame.AttemptsGenerated);
        Assert.AreEqual(3, clicks, "El clic equivocado también cuenta como pulsación");
        Assert.IsEmpty(solvedDistances);
    }

    [Test]
    public void AfterAFailure_TheNewOrderCanBeSolved()
    {
        minigame.Begin();
        minigame.PressBox(Opposite(minigame.CurrentShape));

        for (int i = 0; i < ShapeClassificationMinigame.FigureCount; i++)
        {
            minigame.PressBox(minigame.CurrentShape);
        }

        CollectionAssert.AreEqual(new[] { 0f }, solvedDistances);
    }

    // ── Intento y abandono ─────────────────────────────────────────────────

    [Test]
    public void PressWithoutAnAttempt_IsIgnored()
    {
        Assert.AreEqual(ShapeSelectionOutcome.Ignored, minigame.PressBox(ShapeKind.Square));
        Assert.AreEqual(0, clicks);
        Assert.IsEmpty(solvedDistances);
    }

    [Test]
    public void Abort_DeactivatesTheAttemptWithoutSolving()
    {
        minigame.Begin();
        SendCorrectFigure();

        minigame.Abort();

        Assert.IsFalse(minigame.IsActive);
        Assert.AreEqual(0, minigame.CurrentIndex, "Abandonar no deja progreso");
        Assert.IsEmpty(solvedDistances);
        Assert.AreEqual(ShapeSelectionOutcome.Ignored, minigame.PressBox(minigame.CurrentShape));
        Assert.AreEqual(1, clicks, "El clic tras abandonar no cuenta");
    }

    // ── Recuadros de destino ───────────────────────────────────────────────

    [Test]
    public void Boxes_AreSquaresOnTheLeft_AndTrianglesOnTheRight()
    {
        Assert.AreEqual(ShapeClassificationMinigame.BoxCount, minigame.Boxes.Length);
        Assert.AreEqual(ShapeKind.Square, minigame.Boxes[0].Kind, "«Cuadrados» a la izquierda");
        Assert.AreEqual(ShapeKind.Triangle, minigame.Boxes[1].Kind, "«Triángulos» a la derecha");
        Assert.AreSame(minigame.Boxes[1], minigame.GetBox(ShapeKind.Triangle));
        Assert.AreSame(minigame.Boxes[0], minigame.GetBox(ShapeKind.Square));
    }
}