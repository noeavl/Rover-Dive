// Assets/Tests/Editor/ManualDiagramTests.cs
using NUnit.Framework;
using UnityEngine;

public class ManualDiagramTests
{
    [Test]
    public void Level1_HasTheTutorialSize_AndDrawsGroundVoidAndMarkers()
    {
        LevelLayout layout = Mision1TutorialLayout.Create();
        Texture2D tex = ManualDiagram.Create(ManualDiagramLevel.Level1);

        Assert.AreEqual(layout.Width * ManualDiagram.CellPixels, tex.width);
        Assert.AreEqual(layout.Height * ManualDiagram.CellPixels, tex.height);
        Assert.IsTrue(HasInk(tex, layout.Start), "falta el círculo de inicio");
        Assert.IsTrue(HasInk(tex, layout.Goal.Value), "falta el rombo de meta");
        Assert.IsFalse(HasInk(tex, FirstVoid(layout)), "el vacío se pintó como suelo");
    }

    [Test]
    public void Level2_IsTallerThanWide_AndMatchesThePlanicie()
    {
        LevelLayout layout = Mision2PlanoLayout.Create();
        Texture2D tex = ManualDiagram.Create(ManualDiagramLevel.Level2);

        Assert.AreEqual(layout.Width * ManualDiagram.CellPixels, tex.width);
        Assert.AreEqual(layout.Height * ManualDiagram.CellPixels, tex.height);
        Assert.Greater(tex.height, tex.width, "el Nivel 2 es un plano alto");
        Assert.IsTrue(HasInk(tex, layout.Start));
        Assert.IsTrue(HasInk(tex, layout.Goal.Value));
    }

    [Test]
    public void Rocks_AreDrawnOnTheirCells()
    {
        LevelLayout layout = Mision2PlanoLayout.Create();
        Texture2D tex = ManualDiagram.Create(ManualDiagramLevel.Level2);

        foreach (LevelRock rock in layout.Rocks)
        {
            Assert.IsTrue(HasInk(tex, new Vector2Int(rock.col, rock.row)),
                "roca " + rock.kind + " sin dibujar en " + rock.col + "," + rock.row);
        }
    }

    private static bool HasInk(Texture2D tex, Vector2Int cell)
    {
        int x = Mathf.Clamp((cell.x * 2 + 1) * ManualDiagram.CellPixels / 2, 0, tex.width - 1);
        int y = Mathf.Clamp((cell.y * 2 + 1) * ManualDiagram.CellPixels / 2, 0, tex.height - 1);
        return tex.GetPixel(x, y).a > 0.1f;
    }

    private static Vector2Int FirstVoid(LevelLayout layout)
    {
        for (int r = 0; r < layout.Height; r++)
        {
            for (int c = 0; c < layout.Width; c++)
            {
                if (!layout.IsFloor(new Vector2Int(c, r)))
                {
                    return new Vector2Int(c, r);
                }
            }
        }

        Assert.Fail("el nivel no tiene vacío");
        return default;
    }
}