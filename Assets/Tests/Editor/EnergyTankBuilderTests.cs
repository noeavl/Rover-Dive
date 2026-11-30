using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// S3-11: el tanque de energía se ensambla solo con piezas de los kits instalados,
/// no estorba el apuntado y queda instalado en la pared trasera de SampleScene.
/// </summary>
public class EnergyTankBuilderTests
{
    private GameObject tank;

    [SetUp]
    public void SetUp()
    {
        tank = EnergyTankBuilder.BuildTankHierarchy();
    }

    [TearDown]
    public void TearDown()
    {
        if (tank != null) Object.DestroyImmediate(tank);
    }

    private static Bounds RenderBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    [Test]
    public void Tank_HasNoCollidersSoItNeverBlocksTheAimRaycast()
    {
        Assert.IsEmpty(tank.GetComponentsInChildren<Collider>(true));
    }

    [Test]
    public void Tank_IsNotInteractableSoItIsNeverHighlighted()
    {
        Assert.IsEmpty(tank.GetComponentsInChildren<CabinInteractable>(true));
    }

    private static bool IsFromPipesKit(Mesh mesh) =>
        AssetDatabase.GetAssetPath(mesh).StartsWith("Assets/Pipes/");

    private static bool IsFromInteriorsKit(Mesh mesh) =>
        AssetDatabase.GetAssetPath(mesh).StartsWith("Assets/Modular_SciFi_Pack");

    [Test]
    public void Tank_EveryMeshComesFromTheInstalledKits()
    {
        MeshFilter[] filters = tank.GetComponentsInChildren<MeshFilter>(true);
        Assert.IsNotEmpty(filters);

        foreach (MeshFilter mf in filters)
        {
            Assert.IsTrue(IsFromPipesKit(mf.sharedMesh) || IsFromInteriorsKit(mf.sharedMesh),
                $"'{mf.transform.parent.name}' usa una malla ajena a los kits: '{AssetDatabase.GetAssetPath(mf.sharedMesh)}'.");
        }
    }

    [Test]
    public void Tank_UsesPiecesFromBothKits()
    {
        bool pipes = false, interiors = false;
        foreach (MeshFilter mf in tank.GetComponentsInChildren<MeshFilter>(true))
        {
            pipes |= IsFromPipesKit(mf.sharedMesh);
            interiors |= IsFromInteriorsKit(mf.sharedMesh);
        }

        Assert.IsTrue(pipes, "Debe usar el set de tuberías industriales.");
        Assert.IsTrue(interiors, "Debe usar el kit de interiores modulares.");
    }

    [Test]
    public void Tank_BodyAndMountFinishesAreLowResMatteAndUnfiltered()
    {
        int checkedMaterials = 0;
        foreach (string group in new[] { "Body", "Mounts", "Connections" })
        {
            foreach (Renderer r in tank.transform.Find(group).GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material m in r.sharedMaterials)
                {
                    checkedMaterials++;
                    string where = $"'{m.name}' en '{r.transform.parent.name}'";
                    Assert.IsNull(m.GetTexture("_BumpMap"), where + " no debe llevar mapa de relieve.");
                    Assert.LessOrEqual(m.GetFloat("_Smoothness"), 0.2f, where + " debe ser mate.");
                    Assert.AreEqual(0f, m.GetFloat("_SpecularHighlights"), where + " no debe tener brillos.");

                    Texture map = m.GetTexture("_BaseMap");
                    if (map == null) continue;
                    Assert.LessOrEqual(map.width, EnergyTankBuilder.RetroTextureSize, where + " debe usar textura de baja resolución.");
                    Assert.AreEqual(FilterMode.Point, map.filterMode, where + " debe verse pixelado, sin filtrado.");
                }
            }
        }
        Assert.Greater(checkedMaterials, 10);
    }

    [Test]
    public void Tank_PipePiecesNeverUseTheirFullDetailMesh()
    {
        foreach (MeshFilter mf in tank.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh mesh = mf.sharedMesh;
            if (!IsFromPipesKit(mesh)) continue;

            int most = 0;
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(mesh)))
            {
                if (o is Mesh other) most = Mathf.Max(most, other.triangles.Length);
            }
            Assert.Less(mesh.triangles.Length, most, $"'{mesh.name}' es la versión de máximo detalle de su pieza.");
        }
    }

    [Test]
    public void Tank_BodyAndPipesUseADarkMutedPaletteInsteadOfOrangeAndYellow()
    {
        int coloured = 0;
        foreach (string group in new[] { "Body", "Mounts", "Connections" })
        {
            foreach (Renderer r in tank.transform.Find(group).GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material m in r.sharedMaterials)
                {
                    Color c = m.GetColor("_BaseColor");
                    Color.RGBToHSV(c, out _, out float saturation, out float value);
                    if (saturation < 0.12f) continue; // aceros y plásticos neutros

                    coloured++;
                    Assert.LessOrEqual(value, 0.4f, $"'{m.name}' debe ser un tono oscuro.");
                    Assert.LessOrEqual(saturation, 0.7f, $"'{m.name}' debe ser un tono apagado.");
                }
            }
        }
        Assert.Greater(coloured, 0, "El cuerpo debe conservar un color propio, no solo gris.");
    }

    [Test]
    public void Tank_AllMaterialsRenderInUrp()
    {
        foreach (Renderer r in tank.GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material m in r.sharedMaterials)
            {
                Assert.IsNotNull(m, $"'{r.name}' tiene un material vacío.");
                StringAssert.StartsWith("Universal Render Pipeline", m.shader.name,
                    $"'{r.name}' usa '{m.shader.name}', que se vería rosa en URP.");
            }
        }
    }

    [Test]
    public void Tank_BodyIsAHorizontalCylinderAlongTheWall()
    {
        Transform body = tank.transform.Find("Body");
        Assert.IsNotNull(body, "Debe existir el grupo 'Body'.");

        Bounds b = RenderBounds(body.gameObject);
        Assert.Greater(b.size.x, b.size.y * 2f, "El cuerpo debe ser claramente más largo que alto.");
        Assert.AreEqual(b.size.y, b.size.z, b.size.y * 0.25f, "La sección debe ser aproximadamente circular.");
    }

    [Test]
    public void Tank_StaysInTheLowerBandAndCloseToTheWall()
    {
        Bounds b = RenderBounds(tank);

        Assert.LessOrEqual(b.size.y, 1.8f, "No debe invadir la mitad alta de la pared (4 m de alto).");
        Assert.LessOrEqual(b.size.z, 1.3f, "No debe sobresalir demasiado hacia el asiento.");
        Assert.LessOrEqual(b.size.x, 4.5f, "Debe dejar libres los extremos de la pared.");
    }

    [Test]
    public void Tank_IsHungFromTheWallAndNeverReachesTheCabinFloor()
    {
        Transform mounts = tank.transform.Find("Mounts");
        Assert.IsNotNull(mounts, "Debe existir el grupo de sujeción 'Mounts'.");

        Bounds all = RenderBounds(tank);
        Bounds body = RenderBounds(tank.transform.Find("Body").gameObject);
        Bounds mount = RenderBounds(mounts.gameObject);

        // El piso de la cabina queda a 2 m bajo el asiento: 1.38 m bajo el eje del tanque.
        float floorY = -(2f + EnergyTankBuilder.SeatOffset.y);
        Assert.Greater(all.min.y, floorY + 0.4f, "El tanque cuelga de la pared: nada baja hasta el piso.");

        Assert.AreEqual(-EnergyTankBuilder.WallOffset, mount.min.z, 0.02f, "La sujeción debe llegar hasta la pared.");
        Assert.Less(mount.min.y, body.min.y, "La ménsula debe pasar por debajo del cilindro.");
        Assert.Greater(mount.max.y, body.max.y - 0.05f, "La abrazadera debe rodear el cilindro por arriba.");
    }

    [Test]
    public void Tank_NothingGoesThroughTheWall()
    {
        Bounds all = RenderBounds(tank);
        Assert.GreaterOrEqual(all.min.z, -EnergyTankBuilder.WallOffset - 0.02f);
    }

    [Test]
    public void SeatOffset_PlacesTankAxisExactlyWallOffsetFromTheRearWall()
    {
        // Cabina estrecha (S6-07): la cara interior de la pared trasera está a 2.1 m del asiento
        // (CabinInteriorInfo.RearZ); el eje del tanque cuelga a WallOffset de ella.
        float wallInnerFace = -CabinInteriorInfo.RearZ;
        Assert.AreEqual(wallInnerFace, -EnergyTankBuilder.SeatOffset.z + EnergyTankBuilder.WallOffset, 1e-3f);
    }

    [Test]
    public void SeatOffset_KeepsTheTankInsideTheNarrowWall()
    {
        // El tanque mide 3.27 m de ancho; el reparto lo desplaza lo mínimo para que su envolvente
        // quede dentro de los ±1.8 m de la pared estrecha (el modelo se adapta a los instrumentos).
        // BuildTankHierarchy crea el tanque en el origen, así que sus bounds ya son relativos al eje.
        Bounds b = RenderBounds(tank);
        float minX = b.min.x + EnergyTankBuilder.SeatOffset.x;
        float maxX = b.max.x + EnergyTankBuilder.SeatOffset.x;
        Assert.GreaterOrEqual(minX, -CabinInteriorInfo.HalfWidth, "El tanque no debe salir por el lado izquierdo.");
        Assert.LessOrEqual(maxX, CabinInteriorInfo.HalfWidth, "El tanque no debe salir por el lado derecho.");
    }

    [Test]
    public void Tank_DialHasNeedleWiredAndFacingTheCabin()
    {
        EnergyGaugeDial dial = tank.GetComponentInChildren<EnergyGaugeDial>(true);
        Assert.IsNotNull(dial, "Debe existir el dial de energía.");
        Assert.IsNotNull(dial.Needle, "El dial debe tener su aguja enlazada.");
        Assert.IsTrue(dial.Needle.IsChildOf(dial.transform));
        Assert.IsNotEmpty(dial.Needle.GetComponentsInChildren<Renderer>(true), "La aguja debe ser visible.");

        // El dial se observa desde +Z del tanque (hacia el asiento): su eje Z apunta hacia la pared.
        Assert.Less(Vector3.Dot(dial.transform.forward, tank.transform.forward), -0.95f);

        // La aguja queda por delante de todo el cuerpo: nada la tapa.
        Bounds body = RenderBounds(tank.transform.Find("Body").gameObject);
        Bounds needle = RenderBounds(dial.Needle.gameObject);
        Assert.Greater(needle.max.z, body.max.z);
    }

    [Test]
    public void Tank_DialHasEmptyMarkOnTheLeftAndFullMarkOnTheRight()
    {
        EnergyGaugeDial dial = tank.GetComponentInChildren<EnergyGaugeDial>(true);
        Transform empty = dial.transform.Find("Mark_Empty");
        Transform full = dial.transform.Find("Mark_Full");
        Assert.IsNotNull(empty, "Falta la marca de vacío.");
        Assert.IsNotNull(full, "Falta la marca de lleno.");

        Assert.Less(empty.localPosition.x, 0f);
        Assert.Greater(full.localPosition.x, 0f);
        Assert.AreNotEqual(empty.GetComponentInChildren<Renderer>().sharedMaterial,
            full.GetComponentInChildren<Renderer>().sharedMaterial,
            "Lleno y vacío deben distinguirse por acabado.");
    }

    [Test]
    public void SampleScene_HasTankOnRearWallWiredToVehicleEnergy()
    {
        string previousScene = SceneManager.GetActiveScene().path;
        try
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
            GameObject vehicle = GameObject.Find("Rover_Vehicle");
            Assert.IsNotNull(vehicle);

            Transform sceneTank = vehicle.transform.Find("EnergyTank");
            Assert.IsNotNull(sceneTank, "EnergyTank debe ser hijo de Rover_Vehicle.");

            Transform seat = vehicle.transform.Find("PlayerSeat");
            Vector3 fromSeat = sceneTank.localPosition - seat.localPosition;
            Assert.Less(fromSeat.z, -1.5f, "Debe estar en la pared trasera (180°).");
            Assert.Less(fromSeat.y, -0.5f, "Debe quedar por debajo de la línea de visión.");
            Assert.LessOrEqual(Mathf.Abs(fromSeat.x), CabinInteriorInfo.HalfWidth,
                "El eje del tanque debe quedar dentro del ancho de la pared estrecha (±1.8 m).");
            Assert.LessOrEqual(Mathf.Abs(EnergyTankBuilder.SeatOffset.x - fromSeat.x), 0.01f,
                "El tanque de la escena debe quedar en el desplazamiento lateral de SeatOffset (S6-07).");
            Assert.Greater(Vector3.Dot(sceneTank.forward, vehicle.transform.forward), 0.95f, "El dial mira hacia el asiento.");

            EnergyGaugeDial dial = sceneTank.GetComponentInChildren<EnergyGaugeDial>(true);
            Assert.IsNotNull(dial);
            Assert.AreSame(Object.FindFirstObjectByType<VehicleEnergyController>(), dial.EnergyController,
                "El dial debe leer la energía del vehículo de la escena.");
            Assert.IsEmpty(sceneTank.GetComponentsInChildren<Collider>(true));
        }
        finally
        {
            if (!string.IsNullOrEmpty(previousScene))
            {
                EditorSceneManager.OpenScene(previousScene, OpenSceneMode.Single);
            }
            else
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
    }
}
