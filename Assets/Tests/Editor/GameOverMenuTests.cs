// Assets/Tests/Editor/GameOverMenuTests.cs
using NUnit.Framework;

/// <summary>
/// S5-04, Escenario 5 — «Aparece la pantalla de Game Over con la causa «Aplastamiento», desde donde el
/// jugador elige Reintentar (vuelve al inicio del nivel con estado inicial) o Menu». Aquí se prueba la
/// lógica: qué dice la pantalla y a dónde manda cada entrada. El dibujo IMGUI vive en
/// <c>GameOverMenuHost</c> y no se prueba, igual que el del arranque y el de la pausa.
/// </summary>
public class GameOverMenuTests
{
    [Test]
    public void TheScreenOffersExactlyRetryAndMenuInThatOrder()
    {
        Assert.AreEqual(2, GameOverMenu.Entries.Length);
        Assert.AreEqual(GameOverEntry.Retry, GameOverMenu.Entries[0]);
        Assert.AreEqual(GameOverEntry.Menu, GameOverMenu.Entries[1]);
        Assert.AreEqual("Reintentar", GameOverMenu.EntryLabel(GameOverEntry.Retry));
        Assert.AreEqual("Menu", GameOverMenu.EntryLabel(GameOverEntry.Menu));
    }

    [Test]
    public void BeingCrushedByTheMonsterReadsAsAplastamiento()
    {
        Assert.AreEqual(
            "Aplastamiento", GameOverMenu.CauseLabel(VehicleDestructionCause.Aplastamiento),
            "La causa de la Reacción 5 es la que pide la HU, literal");
        Assert.AreEqual("Asfixia", GameOverMenu.CauseLabel(VehicleDestructionCause.Asfixia));
    }

    [Test]
    public void TheScreenShowsTheCauseOfThisAttempt()
    {
        var menu = new GameOverMenu(VehicleDestructionCause.Aplastamiento, () => { }, () => { });

        Assert.AreEqual(VehicleDestructionCause.Aplastamiento, menu.Cause);
        Assert.AreEqual("Aplastamiento", menu.CauseText);
    }

    [Test]
    public void RetryGoesBackToTheLevelAndMenuLeavesTheAttempt()
    {
        int retries = 0;
        int menus = 0;
        var menu = new GameOverMenu(VehicleDestructionCause.Aplastamiento, () => retries++, () => menus++);

        menu.Select(GameOverEntry.Retry);
        Assert.AreEqual(1, retries);
        Assert.AreEqual(0, menus);

        menu.Select(GameOverEntry.Menu);
        Assert.AreEqual(1, retries);
        Assert.AreEqual(1, menus);
    }

    [Test]
    public void AScreenWithoutActionsDoesNotBlowUp()
    {
        var menu = new GameOverMenu(VehicleDestructionCause.Aplastamiento, null, null);

        Assert.DoesNotThrow(() => menu.Select(GameOverEntry.Retry));
        Assert.DoesNotThrow(() => menu.Select(GameOverEntry.Menu));
    }
}
