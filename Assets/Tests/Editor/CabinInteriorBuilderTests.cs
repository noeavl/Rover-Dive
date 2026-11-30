using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S6-07: el builder ensambla una cabina cerrada (cuatro paredes, piso, techo y postes de esquina) con
/// colliders trigger solo en la estructura: la parte baja queda bajo el terreno y no debe empujar el
/// vehículo. Los triggers siguen cerrando la envolvente para los raycasts de la retícula.
/// </summary>
public class CabinInteriorBuilderTests
{
    private GameObject cabin;

    [TearDown]
    public void TearDown()
    {
        if (cabin != null)
        {
            Object.DestroyImmediate(cabin);
            cabin = null;
        }
    }

    [Test]
    public void BuildHierarchy_ClosesShellWithFourWallsFloorCeilingAndCorners()
    {
        cabin = CabinInteriorBuilder.BuildHierarchy();

        Assert.IsNotNull(cabin.transform.Find("Structure/Pared_Frente"));
        Assert.IsNotNull(cabin.transform.Find("Structure/Pared_Derecha"));
        Assert.IsNotNull(cabin.transform.Find("Structure/Pared_Atras"));
        Assert.IsNotNull(cabin.transform.Find("Structure/Pared_Izquierda"));
        Assert.IsNotNull(cabin.transform.Find("Structure/Piso_Cabina"));
        Assert.IsNotNull(cabin.transform.Find("Structure/Techo_Cabina"));
        Assert.AreEqual(8, cabin.transform.Find("Structure/Corners").childCount,
            "Cuatro postes y cuatro cartelas de esquina.");
    }

    [Test]
    public void BuildHierarchy_NoRayEscapesTheShell()
    {
        cabin = CabinInteriorBuilder.BuildHierarchy();
        // Arena lejana: evita que colliders ajenos de la escena interfieran con el raycast.
        cabin.transform.position = new Vector3(-1700f, 0f, -1700f);
        Physics.SyncTransforms();

        Vector3 origin = cabin.transform.position;
        for (int i = 0; i < 32; i++)
        {
            float yaw = i * 11.25f;
            float pitch = (i % 4 - 1.5f) * 20f;
            Vector3 dir = Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;
            Assert.IsTrue(Physics.Raycast(origin, dir, out RaycastHit hit, 20f),
                $"Rayo {i} escapó de la cabina.");
            Assert.IsTrue(hit.collider.transform.IsChildOf(cabin.transform),
                $"Rayo {i} golpeó algo fuera de la cabina: {hit.collider.name}");
        }
    }

    [Test]
    public void BuildHierarchy_PutsSolidCollidersOnlyOnTheStructure()
    {
        cabin = CabinInteriorBuilder.BuildHierarchy();
        Transform structure = cabin.transform.Find("Structure");
        Assert.IsNotNull(structure);

        Collider[] colliders = cabin.GetComponentsInChildren<Collider>(true);
        Assert.IsNotEmpty(colliders);
        foreach (Collider c in colliders)
        {
            Assert.IsTrue(c.transform.IsChildOf(structure),
                $"'{c.name}' no debe llevar collider: solo la estructura es sólida.");
        }
    }

    [Test]
    public void BuildHierarchy_CornerRaysHitTheCabin()
    {
        cabin = CabinInteriorBuilder.BuildHierarchy();
        cabin.transform.position = new Vector3(-1700f, 0f, -1700f);
        Physics.SyncTransforms();
        Vector3 origin = cabin.transform.position;

        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                // Centro real de la ranura: el paño lateral termina en ±1.79 y el poste empieza en ±1.95.
                float gapX = sx * (CabinInteriorInfo.HalfWidth + 0.04f);
                float gapZ = sz * (CabinInteriorInfo.FrontZ - 0.23f);
                float yaw = Mathf.Atan2(gapX, gapZ) * Mathf.Rad2Deg;
                float gapDistance = new Vector3(gapX, 0f, gapZ).magnitude;
                for (int p = -1; p <= 1; p++)
                {
                    Vector3 dir = Quaternion.Euler(p * 20f, yaw, 0f) * Vector3.forward;
                    Assert.IsTrue(Physics.Raycast(origin, dir, out RaycastHit hit, 20f),
                        $"Rayo de ranura ({sx},{sz},pitch {p * 20f}) escapó de la cabina.");
                    Assert.IsTrue(hit.collider.transform.IsChildOf(cabin.transform),
                        $"Rayo de ranura ({sx},{sz},pitch {p * 20f}) golpeó algo fuera: {hit.collider.name}");
                    Assert.LessOrEqual(hit.distance, gapDistance + 0.05f,
                        $"Rayo de ranura ({sx},{sz},pitch {p * 20f}) no cerró en el plano de la esquina: golpeó {hit.collider.name} a {hit.distance:F2} m (ranura a {gapDistance:F2} m).");
                }
            }
        }
    }

    [Test]
    public void BuildHierarchy_VisibleFloorHidesTerrain()
    {
        cabin = CabinInteriorBuilder.BuildHierarchy();
        Vector3 arena = new Vector3(-1700f, 0f, -1700f);
        cabin.transform.position = arena + Vector3.up * 1.0f; // asiento a y=1

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "Terrain_Test";
        ground.transform.position = arena + Vector3.down * 0.5f;
        ground.transform.localScale = new Vector3(10f, 1f, 10f);
        try
        {
            Physics.SyncTransforms();
            Assert.IsTrue(Physics.Raycast(cabin.transform.position, Vector3.down, out RaycastHit hit, 10f),
                "El rayo debe golpear el piso visible.");
            Assert.AreEqual("Piso_Visible", hit.collider.transform.name,
                "El piso visible debe tapar el terreno exterior.");
        }
        finally
        {
            Object.DestroyImmediate(ground);
        }
    }

    [Test]
    public void BuildHierarchy_LocksTheFloorCeilingAndWallHeightContract()
    {
        cabin = CabinInteriorBuilder.BuildHierarchy();

        BoxCollider floor = cabin.transform.Find("Structure/Piso_Cabina").GetComponent<BoxCollider>();
        BoxCollider ceiling = cabin.transform.Find("Structure/Techo_Cabina").GetComponent<BoxCollider>();
        Assert.AreEqual(CabinInteriorInfo.FloorY, floor.transform.localPosition.y + floor.size.y * 0.5f, 1e-4f,
            "La cara superior del piso debe quedar en FloorY (-2.0).");
        Assert.AreEqual(CabinInteriorInfo.CeilingY, ceiling.transform.localPosition.y - ceiling.size.y * 0.5f, 1e-4f,
            "La cara inferior del techo debe quedar en CeilingY (+2.0).");

        foreach (string wall in new[] { "Pared_Frente", "Pared_Derecha", "Pared_Atras", "Pared_Izquierda" })
        {
            BoxCollider box = cabin.transform.Find("Structure/" + wall).GetComponent<BoxCollider>();
            Assert.AreEqual(CabinInteriorInfo.CeilingY - CabinInteriorInfo.FloorY, box.size.y, 1e-4f,
                $"{wall} debe medir 4.0 m de alto para no dejar rendija.");
        }
    }

    [Test]
    public void BuildHierarchy_StructureCollidersAreTriggersAndDoNotPushTheVehicle()
    {
        cabin = CabinInteriorBuilder.BuildHierarchy();

        BoxCollider floor = cabin.transform.Find("Structure/Piso_Cabina").GetComponent<BoxCollider>();
        BoxCollider ceiling = cabin.transform.Find("Structure/Techo_Cabina").GetComponent<BoxCollider>();
        BoxCollider wall = cabin.transform.Find("Structure/Pared_Frente").GetComponent<BoxCollider>();
        BoxCollider post = cabin.transform.Find("Structure/Corners/Frente_Derecha").GetComponent<BoxCollider>();

        Assert.IsNotNull(floor, "El piso debe conservar su collider para cerrar la envolvente.");
        Assert.IsTrue(floor.isTrigger, "El piso interior queda bajo el terreno: no debe empujar el vehículo.");
        Assert.IsTrue(ceiling.isTrigger, "El techo no debe empujar el vehículo.");
        Assert.IsTrue(wall.isTrigger, "Las paredes se entierran parcialmente: no deben empujar el vehículo.");
        Assert.IsTrue(post.isTrigger, "Los postes se entierran parcialmente: no deben empujar el vehículo.");
    }

    [Test]
    public void BuildCabinPrefab_SavesThePrefabAtTheContractPath()
    {
        GameObject prefab = CabinInteriorBuilder.BuildCabinPrefab();
        Assert.IsNotNull(prefab);
        Assert.AreEqual(CabinInteriorBuilder.PrefabPath, AssetDatabase.GetAssetPath(prefab));
        Assert.IsNotNull(prefab.transform.Find("Structure/Pared_Frente"));
    }
}