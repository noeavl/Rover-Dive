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

    [Test]
    public void EveryFloorCellHasGround_AndEveryVoidCellIsTransparent()
    {
        foreach (ManualDiagramLevel level in new[] { ManualDiagramLevel.Level1, ManualDiagramLevel.Level2 })
        {
            LevelLayout layout = ManualDiagram.LayoutFor(level);
            Texture2D tex = ManualDiagram.Create(level);

            for (int row = 0; row < layout.Height; row++)
            {
                for (int col = 0; col < layout.Width; col++)
                {
                    var cell = new Vector2Int(col, row);
                    string where = level + " " + col + "," + row;
                    if (layout.IsFloor(cell))
                    {
                        // El suelo por sí solo tiene alfa ~0.20; basta con superar 0.05 para saber que la
                        // celda está pintada (suelo o tinta), sin exigir tinta real como hace HasInk.
                        Assert.IsTrue(HasGroundOrInk(tex, cell), "celda de suelo sin dibujar en " + where);
                    }
                    else
                    {
                        Assert.IsTrue(IsTransparent(tex, cell), "el vacío se pintó en " + where);
                    }
                }
            }
        }
    }

    [Test]
    public void VoidCellsAdjacentToFloor_HaveOutlineOnTheSharedEdge()
    {
        foreach (ManualDiagramLevel level in new[] { ManualDiagramLevel.Level1, ManualDiagramLevel.Level2 })
        {
            LevelLayout layout = ManualDiagram.LayoutFor(level);
            Texture2D tex = ManualDiagram.Create(level);

            for (int row = 0; row < layout.Height; row++)
            {
                for (int col = 0; col < layout.Width; col++)
                {
                    var cell = new Vector2Int(col, row);
                    if (layout.IsFloor(cell))
                    {
                        continue;
                    }

                    foreach (Vector2Int dir in Directions)
                    {
                        Vector2Int neighbour = cell + dir;
                        if (!layout.InBounds(neighbour) || !layout.IsFloor(neighbour))
                        {
                            continue;
                        }

                        Vector2 midpoint = CellCentre(cell) + (Vector2)dir * (ManualDiagram.CellPixels * 0.5f);
                        Assert.IsTrue(HasInkNear(tex, midpoint),
                            "falta el contorno entre el vacío " + cell + " y el suelo " + neighbour +
                            " (" + level + ")");
                    }
                }
            }
        }
    }

    private static readonly Vector2Int[] Directions =
    {
        new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0)
    };

    private static Vector2 CellCentre(Vector2Int cell)
        => new Vector2((cell.x + 0.5f) * ManualDiagram.CellPixels, (cell.y + 0.5f) * ManualDiagram.CellPixels);

    private static Vector2Int CentrePixel(Texture2D tex, Vector2Int cell)
    {
        int x = Mathf.Clamp((cell.x * 2 + 1) * ManualDiagram.CellPixels / 2, 0, tex.width - 1);
        int y = Mathf.Clamp((cell.y * 2 + 1) * ManualDiagram.CellPixels / 2, 0, tex.height - 1);
        return new Vector2Int(x, y);
    }

    private static bool HasInk(Texture2D tex, Vector2Int cell)
    {
        Vector2Int p = CentrePixel(tex, cell);
        return tex.GetPixel(p.x, p.y).a > 0.5f;
    }

    private static bool HasGroundOrInk(Texture2D tex, Vector2Int cell)
    {
        Vector2Int p = CentrePixel(tex, cell);
        return tex.GetPixel(p.x, p.y).a > 0.05f;
    }

    private static bool IsTransparent(Texture2D tex, Vector2Int cell)
    {
        Vector2Int p = CentrePixel(tex, cell);
        return tex.GetPixel(p.x, p.y).a < 0.05f;
    }

    /// <summary>
    /// True si algún píxel del entorno 5×5 de <paramref name="midpoint"/> tiene tinta real (alfa &gt; 0.5).
    /// El contorno se traza sobre el píxel del borde de la celda de suelo (uno dentro del límite geométrico)
    /// y el jitter perpendicular lo mueve ±0.8 px, así que el muestreo amplio evita que la prueba sea inestable.
    /// </summary>
    private static bool HasInkNear(Texture2D tex, Vector2 midpoint)
    {
        int cx = Mathf.RoundToInt(midpoint.x);
        int cy = Mathf.RoundToInt(midpoint.y);
        for (int dy = -2; dy <= 2; dy++)
        {
            for (int dx = -2; dx <= 2; dx++)
            {
                int x = Mathf.Clamp(cx + dx, 0, tex.width - 1);
                int y = Mathf.Clamp(cy + dy, 0, tex.height - 1);
                if (tex.GetPixel(x, y).a > 0.5f)
                {
                    return true;
                }
            }
        }

        return false;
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