// Assets/Tests/Editor/RightSensorMinigameTests.cs
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Sensor Derecho: juego de memoria 3×3 con cinco colores. La secuencia empieza en 3, crece de uno en
/// uno hasta 7 y se resuelve al repetir la de 7.
/// </summary>
public class RightSensorMinigameTests
{
    private GameObject screenGO;
    private RightSensorMinigame minigame;
    private int solvedCount;
    private int failedCount;

    [SetUp]
    public void SetUp()
    {
        Time.timeScale = 1f;
        screenGO = new GameObject("RightMinigame_Test");
        minigame = screenGO.AddComponent<RightSensorMinigame>();
        minigame.SetRandomSeed(1234);
        minigame.Solved += _ => solvedCount++;
        minigame.Failed += () => failedCount++;
        solvedCount = 0;
        failedCount = 0;
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        if (screenGO != null) Object.DestroyImmediate(screenGO);
    }

    private void AdvanceToInput()
    {
        int guard = 0;
        while (minigame.IsShowingSequence && guard++ < 1000)
        {
            minigame.Tick(0.05f);
        }

        Assert.IsTrue(minigame.IsInputOpen, "La secuencia termina y se abre el turno del jugador");
    }

    [Test]
    public void Begin_ShowsAThreeStepSequenceOfValidPads()
    {
        minigame.Begin();

        Assert.IsTrue(minigame.IsActive);
        Assert.AreEqual(RightSensorMinigame.StartingLength, minigame.SequenceLength);
        Assert.IsTrue(minigame.IsShowingSequence);
        Assert.IsFalse(minigame.IsInputOpen);
        Assert.AreEqual(1, minigame.AttemptsGenerated);
        foreach (int pad in minigame.Sequence)
        {
            Assert.That(pad, Is.InRange(0, RightSensorMinigame.PadCount - 1));
        }
    }

    [Test]
    public void Pads_CoverTheFiveColours()
    {
        var colours = Enumerable.Range(0, RightSensorMinigame.PadCount)
            .Select(RightSensorMinigame.ColorOf)
            .Distinct()
            .ToArray();

        Assert.AreEqual(5, colours.Length);
        CollectionAssert.AreEquivalent(
            new[]
            {
                MemoryPadColor.Azul, MemoryPadColor.Rojo, MemoryPadColor.Amarillo,
                MemoryPadColor.Verde, MemoryPadColor.Rosa
            },
            colours);
    }

    [Test]
    public void PadPositions_FormAThreeByThreeGridCentredOnThePanel()
    {
        Assert.AreEqual(new Vector2(-0.1f, 0.1f), minigame.GetPadPosition(0));
        Assert.AreEqual(new Vector2(0f, 0f), minigame.GetPadPosition(4));
        Assert.AreEqual(new Vector2(0.1f, -0.1f), minigame.GetPadPosition(8));
    }

    [Test]
    public void WrongPad_FailsOnce_AndStopsTheAttempt()
    {
        minigame.Begin();
        AdvanceToInput();

        int wrong = (minigame.Sequence[0] + 4) % RightSensorMinigame.PadCount;
        MemoryPadOutcome outcome = minigame.SelectPad(wrong);

        Assert.AreEqual(MemoryPadOutcome.Failed, outcome);
        Assert.IsFalse(minigame.IsActive);
        Assert.AreEqual(1, failedCount);
        Assert.AreEqual(0, solvedCount);
        Assert.AreEqual(MemoryPadOutcome.Ignored, minigame.SelectPad(minigame.Sequence[0]),
            "Un intento terminado no acepta más toques");
        Assert.AreEqual(1, failedCount);
    }

    [Test]
    public void TouchesDuringTheSequence_AreIgnored()
    {
        minigame.Begin();

        Assert.AreEqual(MemoryPadOutcome.Ignored, minigame.SelectPad(0));
        Assert.AreEqual(0, failedCount, "Tocar mientras se muestra la secuencia no es un fallo");
        Assert.IsTrue(minigame.IsActive);
    }

    [Test]
    public void PausedGame_DoesNotScorePadTouches()
    {
        minigame.Begin();
        AdvanceToInput();
        int pad = minigame.Sequence[0];

        Time.timeScale = 0f;

        Assert.AreEqual(MemoryPadOutcome.Ignored, minigame.SelectPad(pad),
            "Con el juego congelado (pausa o menú) los clics no cuentan como pads");
        Assert.IsTrue(minigame.IsActive);
        Assert.AreEqual(0, failedCount);

        Time.timeScale = 1f;
        Assert.AreEqual(MemoryPadOutcome.Correct, minigame.SelectPad(pad));
    }

    [Test]
    public void RepeatingEveryRound_GrowsTheSequenceByOne_AndSolvesAtSeven()
    {
        minigame.Begin();
        int rounds = 0;

        while (minigame.IsActive && rounds < 20)
        {
            rounds++;
            Assert.AreEqual(RightSensorMinigame.StartingLength + rounds - 1, minigame.SequenceLength);
            AdvanceToInput();

            var expected = minigame.Sequence.ToArray();
            foreach (int pad in expected)
            {
                MemoryPadOutcome outcome = minigame.SelectPad(pad);
                Assert.AreNotEqual(MemoryPadOutcome.Failed, outcome, "La secuencia correcta nunca falla");
            }
        }

        Assert.AreEqual(5, rounds, "El minijuego dura cinco rondas: 3, 4, 5, 6 y 7");
        Assert.AreEqual(1, solvedCount, "Repetir la secuencia de 7 resuelve una sola vez");
        Assert.AreEqual(0, failedCount);
        Assert.IsFalse(minigame.IsActive);
    }

    [Test]
    public void Abort_LeavesNoActiveAttemptAndNoEvent()
    {
        minigame.Begin();
        Assert.IsTrue(minigame.IsActive);

        minigame.Abort();

        Assert.IsFalse(minigame.IsActive);
        Assert.AreEqual(1, minigame.AttemptsGenerated);
        Assert.AreEqual(0, solvedCount);
        Assert.AreEqual(0, failedCount);
    }
}