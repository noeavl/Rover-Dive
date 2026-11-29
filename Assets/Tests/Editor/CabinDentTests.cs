// Assets/Tests/Editor/CabinDentTests.cs
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S5-04, Escenario 6 — «La abolladura es visible desde la cabina»: la Reacción 4 deja una deformación
/// del mamparo derecho, no una marca pintada, y permanece hasta que el nivel se reinicia. Se comprueba la
/// geometría del hundimiento (<see cref="CabinDentMesh"/>), que la marca caiga en la pared derecha y que
/// insistir no acumule abolladuras.
/// <para>
/// Regla 6 / W-08: el monstruo abolla y sacude, pero la lata nunca se rompe. Por eso el hundimiento se
/// comprueba acotado y con el borde del panel intacto: la chapa cede, no se abre.
/// </para>
/// </summary>
public class CabinDentTests
{
    /// <summary>Lejos de SampleScene y de las demás suites.</summary>
    private static readonly Vector3 Arena = new Vector3(-1700f, 0f, -1700f);

    private GameObject seat;
    private CabinDent dent;

    [SetUp]
    public void SetUp()
    {
        seat = new GameObject("PlayerSeat_S5-04_Test");
        seat.transform.position = Arena;
        dent = seat.AddComponent<CabinDent>();
    }

    [TearDown]
    public void TearDown()
    {
        if (seat != null)
        {
            Object.DestroyImmediate(seat);
        }
    }

    /// <summary>Las 4 paredes de la cabina, a la anchura real del habitáculo (<see cref="CabinInteriorInfo.HalfWidth"/>).</summary>
    private void BuildWalls()
    {
        Vector3[] forwards = { seat.transform.forward, seat.transform.right, -seat.transform.forward, -seat.transform.right };
        for (int i = 0; i < forwards.Length; i++)
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "TestWall_" + i;
            Object.DestroyImmediate(wall.GetComponent<Collider>());
            wall.transform.position = seat.transform.position + forwards[i] * CabinInteriorInfo.HalfWidth;
            wall.transform.rotation = Quaternion.LookRotation(forwards[i], seat.transform.up);
            wall.transform.localScale = new Vector3(6f, 4f, 0.05f);
            wall.transform.SetParent(seat.transform, true);
        }
    }

    // ------------------------------------------------- La geometría: es un hundimiento, no una calcomanía

    [Test]
    public void TheDentedPanelSinksAtTheCentreAndStaysFlushAtTheEdge()
    {
        Mesh mesh = CabinDentMesh.Build(1.8f, 1.4f, 20, 0.55f, 0.15f);

        try
        {
            Vector3[] vertices = mesh.vertices;
            float deepest = 0f;
            float atTheEdge = 0f;

            foreach (Vector3 vertex in vertices)
            {
                deepest = Mathf.Max(deepest, vertex.y);
                if (Mathf.Abs(vertex.x) > 0.89f || Mathf.Abs(vertex.z) > 0.69f)
                {
                    atTheEdge = Mathf.Max(atTheEdge, Mathf.Abs(vertex.y));
                }
            }

            Assert.AreEqual(0.15f, deepest, 1e-3f, "El centro del golpe debe hundirse la profundidad pedida");
            Assert.AreEqual(0f, atTheEdge, 1e-4f, "El borde del panel empalma con la pared, sin escalón");
            Assert.AreEqual(21 * 21, vertices.Length, "La rejilla debe estar subdividida para que el hundimiento sea suave");
            Assert.AreEqual(20 * 20 * 6, mesh.triangles.Length);
        }
        finally
        {
            Object.DestroyImmediate(mesh);
        }
    }

    [Test]
    public void TheDisplacementFallsOffFromTheCentreToTheRim()
    {
        float previous = CabinDentMesh.Displacement(0f, 0.5f, 0.15f);
        Assert.AreEqual(0.15f, previous, 1e-4f);

        for (float distance = 0.05f; distance <= 0.5f; distance += 0.05f)
        {
            float current = CabinDentMesh.Displacement(distance, 0.5f, 0.15f);
            Assert.Less(current, previous, $"A {distance} m del centro la chapa debe estar menos hundida");
            previous = current;
        }

        Assert.AreEqual(
            0f, CabinDentMesh.Displacement(0.5f, 0.5f, 0.15f), 1e-4f, "En el radio el hundimiento se agota");
        Assert.AreEqual(0f, CabinDentMesh.Displacement(2f, 0.5f, 0.15f), 1e-4f, "Fuera del radio, chapa plana");
    }

    [Test]
    public void ADentWithoutRadiusOrDepthDeformsNothing()
    {
        Assert.AreEqual(0f, CabinDentMesh.Displacement(0f, 0f, 0.15f));
        Assert.AreEqual(0f, CabinDentMesh.Displacement(0f, 0.5f, 0f));
    }

    // --------------------------------------------------------- Escenario 6: la marca cae en el mamparo

    [Test]
    public void TheDentLandsOnTheRightHandBulkhead()
    {
        BuildWalls();

        GameObject mark = dent.Apply();

        Assert.IsNotNull(mark, "La Reacción 4 debe dejar una marca");
        Vector3 fromSeat = mark.transform.position - seat.transform.position;
        float toTheRight = Vector3.Dot(fromSeat, seat.transform.right);

        Assert.Greater(toTheRight, 1.5f, "La abolladura va en la pared derecha del vehículo (GDD 16.6)");
        Assert.Less(
            Mathf.Abs(Vector3.Dot(fromSeat, seat.transform.forward)), 0.5f,
            "No debe caer en la pared de frente ni en la de atrás");
    }

    [Test]
    public void TheDentFacesThePlayerSoItIsVisibleFromInsideTheCabin()
    {
        BuildWalls();

        GameObject mark = dent.Apply();

        // El panel se hunde hacia su +Y local; ese eje debe apuntar al asiento, no hacia afuera.
        float towardsTheSeat = Vector3.Dot(mark.transform.up, -seat.transform.right);
        Assert.Greater(towardsTheSeat, 0.9f, "La chapa debe ceder hacia el interior, donde está el jugador");
    }

    [Test]
    public void DentingTwiceLeavesASingleDent()
    {
        BuildWalls();

        GameObject first = dent.Apply();
        GameObject second = dent.Apply();

        Assert.AreSame(first, second, "Insistir no debe acumular abolladuras");
        Assert.AreEqual(
            1, CountDents(), "Solo puede haber una abolladura: la Reacción 5 llega antes que una segunda");
    }

    [Test]
    public void TheCabinStartsIntactAndStaysDentedAfterwards()
    {
        BuildWalls();

        Assert.IsFalse(dent.IsDented, "Al empezar el nivel el mamparo está intacto");

        dent.Apply();

        Assert.IsTrue(dent.IsDented, "La abolladura permanece tras el golpe (Escenario 6)");
        Assert.IsNotNull(dent.DentObject);
    }

    [Test]
    public void WithoutACabinBuiltYetTheDentStillHappens()
    {
        // Las paredes las construye CabinTestRig en tiempo de ejecución: la Reacción 4 no puede quedarse
        // sin efecto solo porque la cabina todavía no esté armada.
        GameObject mark = dent.Apply();

        Assert.IsNotNull(mark);
        Assert.IsTrue(dent.IsDented);
        Assert.Greater(
            Vector3.Dot(mark.transform.position - seat.transform.position, seat.transform.right), 1f,
            "Aun sin pared, la marca va a la derecha del asiento");
    }

    [Test]
    public void OnlyWallsCountAsBulkheads()
    {
        Assert.IsTrue(CabinDent.IsWall("TestWall_1"));
        Assert.IsTrue(CabinDent.IsWall("Pared_Derecha"));
        Assert.IsFalse(CabinDent.IsWall("GearLeverConsole"));
        Assert.IsFalse(CabinDent.IsWall(null));
    }

    private int CountDents()
    {
        int found = 0;
        foreach (Transform child in seat.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == CabinDent.DentName)
            {
                found++;
            }
        }

        return found;
    }
}
