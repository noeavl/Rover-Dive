using NUnit.Framework;

/// <summary>HU B — El cierre del nivel 1: dos botones sobre el final interno, sin texto de nivel completado.</summary>
public class LevelCompleteMenuTests
{
    [Test]
    public void TheScreenHasExactlyTwoEntries_InTheOrderOfTheDesign()
    {
        CollectionAssert.AreEqual(
            new[] { LevelCompleteEntry.SiguienteNivel, LevelCompleteEntry.Menu },
            LevelCompleteMenu.Entries);
        Assert.AreEqual("Siguiente nivel", LevelCompleteMenu.EntryLabel(LevelCompleteEntry.SiguienteNivel));
        Assert.AreEqual("Menu", LevelCompleteMenu.EntryLabel(LevelCompleteEntry.Menu));
    }

    [Test]
    public void EachEntryCallsOnlyItsOwnExit()
    {
        int next = 0;
        int menu = 0;
        var screen = new LevelCompleteMenu(1, () => next++, () => menu++);

        screen.Select(LevelCompleteEntry.SiguienteNivel);
        Assert.AreEqual(1, next);
        Assert.AreEqual(0, menu);

        screen.Select(LevelCompleteEntry.Menu);
        Assert.AreEqual(1, next);
        Assert.AreEqual(1, menu);
    }
}