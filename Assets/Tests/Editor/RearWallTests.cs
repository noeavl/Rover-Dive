using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// S4-04: la pared trasera muestra el tanque de oxígeno (dial continuo con valor de prueba), la manivela
/// (agarrable, antihoraria) y el tanque de energía sin taparse entre sí.
/// </summary>
public class RearWallTests
{
    private GameObject oxygen;
    private GameObject crank;

    [SetUp]
    public void SetUp()
    {
        oxygen = OxygenTankBuilder.BuildTankHierarchy();
        crank = CrankBuilder.BuildCrankHierarchy();
    }

    [TearDown]
    public void TearDown()
    {
        if (oxygen != null) Object.DestroyImmediate(oxygen);
        if (crank != null) Object.DestroyImmediate(crank);
    }

    private static Bounds RenderBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    // ── Tanque de oxígeno ──

    [Test]
    public void Oxygen_IsAVerticalCylinderRecognisableBySilhouette()
    {
        Bounds body = RenderBounds(oxygen.transform.Find("Body").gameObject);
        Assert.Greater(body.size.y, body.size.x * 1.5f, "De pie: más alto que ancho.");
    }

    [Test]
    public void Oxygen_FitsBetweenTheGroundAndTheLineOfSight()
    {
        // El terreno queda 1 m bajo el asiento: el tanque no debe quedar enterrado ni pasar del nivel de los ojos.
        Bounds b = RenderBounds(oxygen);
        float bottom = OxygenTankBuilder.SeatOffset.y + b.min.y;
        float top = OxygenTankBuilder.SeatOffset.y + b.max.y;
        Assert.GreaterOrEqual(bottom, -1.0f, "No debe quedar bajo el terreno.");
        Assert.LessOrEqual(bottom, -0.95f, "Debe apoyarse en el terreno, sin flotar.");
        Assert.LessOrEqual(top, 0.5f, "No debe subir mucho sobre la línea de visión.");
    }

    [Test]
    public void Oxygen_HasNoCollidersAndIsNotInteractable()
    {
        Assert.IsEmpty(oxygen.GetComponentsInChildren<Collider>(true));
        Assert.IsEmpty(oxygen.GetComponentsInChildren<CabinInteractable>(true));
    }

    [Test]
    public void Oxygen_OnlyUsesMeshesFromTheInstalledKits()
    {
        foreach (MeshFilter mf in oxygen.GetComponentsInChildren<MeshFilter>())
        {
            string path = AssetDatabase.GetAssetPath(mf.sharedMesh);
            Assert.IsTrue(path.Contains("Pipes") || path.Contains("Modular_SciFi_Pack"),
                $"{mf.name} usa una malla ajena a los kits: '{path}'.");
        }
    }

    [Test]
    public void Oxygen_AllMaterialsRenderInUrp()
    {
        foreach (Renderer r in oxygen.GetComponentsInChildren<Renderer>())
            foreach (Material m in r.sharedMaterials)
                Assert.IsTrue(m.shader.name.StartsWith("Universal Render Pipeline"), $"{r.name}: {m.shader.name}");
    }

    [Test]
    public void Oxygen_DialSharesTheEnergyDialConvention()
    {
        OxygenGaugeDial dial = oxygen.GetComponentInChildren<OxygenGaugeDial>();
        Assert.IsNotNull(dial);
        Assert.IsNotNull(dial.Needle);
        Assert.AreEqual(-110f, dial.EmptyAngle);
        Assert.AreEqual(110f, dial.FullAngle);
        Assert.IsNotNull(oxygen.transform.Find("Dial/Mark_Empty"));
        Assert.IsNotNull(oxygen.transform.Find("Dial/Mark_Full"));
        Assert.IsTrue(dial.UseProvisionalTestLevel, "Con valor provisional de prueba hasta S4-03.");
    }

    [Test]
    public void Oxygen_ProvisionalLevelStaysInRangeAndMovesContinuously()
    {
        float previous = OxygenGaugeDial.ProvisionalLevel(0f, 24f);
        Assert.AreEqual(1f, previous, 1e-4f);
        float min = 1f, max = 0f;
        for (float t = 0.1f; t <= 48f; t += 0.1f)
        {
            float level = OxygenGaugeDial.ProvisionalLevel(t, 24f);
            Assert.That(level, Is.InRange(0f, 1f));
            Assert.Less(Mathf.Abs(level - previous), 0.03f, "Sin saltos entre muestras.");
            min = Mathf.Min(min, level);
            max = Mathf.Max(max, level);
            previous = level;
        }
        Assert.Less(min, 0.01f, "Debe llegar a vacío.");
        Assert.Greater(max, 0.99f, "Debe volver a lleno.");
    }

    [Test]
    public void Oxygen_NeedleFollowsTheLevelSmoothlyWithoutJumping()
    {
        OxygenGaugeDial dial = oxygen.GetComponentInChildren<OxygenGaugeDial>();
        dial.UseProvisionalTestLevel = false;
        dial.SetLevel(1f);
        dial.SnapToTarget();
        Assert.AreEqual(1f, dial.DisplayedFill, 1e-4f);

        dial.SetLevel(0f);
        dial.Tick(0.02f);
        Assert.Greater(dial.DisplayedFill, 0.9f, "Un solo paso no debe saltar de lleno a vacío.");
        for (int i = 0; i < 400; i++) dial.Tick(0.02f);
        Assert.AreEqual(0f, dial.DisplayedFill, 0.01f);
        Assert.AreEqual(Quaternion.Euler(0f, 0f, 110f).eulerAngles.z, dial.Needle.localEulerAngles.z, 1.5f,
            "Vacío: aguja en la marca izquierda (-110° horarios).");
    }

    // ── Manivela ──

    [Test]
    public void Crank_IsHighlightableAndDoesNotMoveWhenDragged()
    {
        Assert.IsNotNull(crank.GetComponent<Collider>(), "La mira necesita un collider para apuntarla.");
        CabinInteractable interactable = crank.GetComponent<CabinInteractable>();
        Assert.IsNotNull(interactable);
        Assert.IsFalse(interactable.UsesPlanarDrag);
        Assert.AreEqual(0f, interactable.CurrentOffset);
    }

    [Test]
    public void Crank_HasOnlyTheOneColliderAndItWrapsTheWheel()
    {
        Collider[] colliders = crank.GetComponentsInChildren<Collider>(true);
        Assert.AreEqual(1, colliders.Length);
        Assert.IsTrue(colliders[0].isTrigger, "No debe alterar la física del vehículo (masa / centro de masa).");
        Bounds wheel = RenderBounds(crank.transform.Find("Face/" + CrankBuilder.WheelName).gameObject);
        Bounds c = colliders[0].bounds;
        Assert.IsTrue(c.Contains(wheel.min) && c.Contains(wheel.max), "El collider debe envolver la rueda completa.");
    }

    [Test]
    public void Crank_HasAWheelPivotWithRimSpokesHubAndAHandle()
    {
        Transform wheel = crank.transform.Find("Face/" + CrankBuilder.WheelName);
        Assert.IsNotNull(wheel, "S4-01 gira el pivote 'Wheel' sobre Z.");
        Assert.IsNotNull(wheel.Find("Hub"));
        Assert.IsNotNull(wheel.Find("Handle_Grip"));
        Assert.IsNotNull(wheel.Find("Spoke_0"));
        Assert.IsNotNull(wheel.Find("Rim_0"));
    }

    [Test]
    public void Crank_OnlyUsesMeshesFromTheInstalledKits()
    {
        foreach (MeshFilter mf in crank.GetComponentsInChildren<MeshFilter>())
        {
            string path = AssetDatabase.GetAssetPath(mf.sharedMesh);
            Assert.IsTrue(path.Contains("Pipes") || path.Contains("Modular_SciFi_Pack"),
                $"{mf.name} usa una malla ajena a los kits: '{path}'.");
        }
    }

    [Test]
    public void Crank_HasNoYellowArrows()
    {
        Assert.IsNull(crank.transform.Find("Face/CounterClockwiseArrows"),
            "La manivela ya no lleva chevrones amarillos: el giro se entiende por la rueda.");
    }

    [Test]
    public void Prefabs_CrankAndSeesawHaveNoYellowArrows()
    {
        GameObject crankPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Crank.prefab");
        Assert.IsNotNull(crankPrefab, "Crank.prefab debe existir");
        Assert.IsNull(crankPrefab.transform.Find("Face/CounterClockwiseArrows"),
            "Crank.prefab ya no debe contener CounterClockwiseArrows");

        GameObject seesawPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/SeesawLever.prefab");
        Assert.IsNotNull(seesawPrefab, "SeesawLever.prefab debe existir");
        Assert.IsNull(seesawPrefab.transform.Find("Face/Chevron_Down"),
            "SeesawLever.prefab ya no debe contener Chevron_Down");
        Assert.IsNull(seesawPrefab.transform.Find("Face/Chevron_Down_Low"),
            "SeesawLever.prefab ya no debe contener Chevron_Down_Low");
    }

    [Test]
    public void Crank_GripIsDistinctFromTheRimAndTheWholeStaysCompact()
    {
        Transform wheel = crank.transform.Find("Face/" + CrankBuilder.WheelName);
        Renderer grip = wheel.Find("Handle_Grip").GetComponentInChildren<Renderer>();
        Renderer rim = wheel.Find("Rim_0").GetComponentInChildren<Renderer>();
        Assert.AreNotEqual(rim.sharedMaterial, grip.sharedMaterial, "La empuñadura se distingue del aro.");
        Bounds all = RenderBounds(crank);
        Assert.LessOrEqual(all.size.x, 0.9f);
        Assert.LessOrEqual(all.size.y, 0.9f);
    }

    // ── Pared completa ──

    [Test]
    public void RearWallLayout_FitsTheNarrowWallAndKeepsTheCrankClear()
    {
        // La pared trasera se compone con los offsets de Pared3Layout (S6-07). Se construye en una
        // arena lejana para no depender de la escena (que se reinstala en la tarea de instalación) y
        // validar el reparto real dentro del ancho estrecho (±1.8 m).
        GameObject seat = new GameObject("PlayerSeat_S6-07_RearWall");
        seat.transform.position = new Vector3(-1700f, 0f, -1700f);
        GameObject energy = EnergyTankBuilder.BuildTankHierarchy();
        GameObject oxygen = OxygenTankBuilder.BuildTankHierarchy();
        GameObject crank = CrankBuilder.BuildCrankHierarchy();
        try
        {
            energy.transform.position = seat.transform.position + Pared3Layout.EnergySeatOffset;
            oxygen.transform.position = seat.transform.position + Pared3Layout.OxygenSeatOffset;
            crank.transform.position = seat.transform.position + Pared3Layout.CrankSeatOffset;

            Bounds e = RenderBounds(energy);
            Bounds o = RenderBounds(oxygen);
            Bounds c = RenderBounds(crank);

            // Todo dentro de la pared estrecha (±1.8 m).
            foreach (Bounds b in new[] { e, o, c })
            {
                Assert.GreaterOrEqual(b.min.x - seat.transform.position.x, -CabinInteriorInfo.HalfWidth);
                Assert.LessOrEqual(b.max.x - seat.transform.position.x, CabinInteriorInfo.HalfWidth);
            }

            // Reparto correcto: el tanque de energía a la izquierda del observador (-X) y el de oxígeno
            // a la derecha (+X). El tanque de energía (3.27 m) ocupa casi todo el ancho del habitáculo,
            // por lo que su envolvente queda por detrás del oxígeno; el modelo se adapta a los instrumentos.
            Assert.Less(e.center.x, o.center.x,
                "El tanque de energía debe quedar a la izquierda del de oxígeno.");

            // La manivela (única pieza interactuable) no se solapa con ningún tanque y queda a su alcance.
            Assert.IsFalse(e.Intersects(c), "La manivela no toca el tanque de energía.");
            Assert.IsFalse(o.Intersects(c), "La manivela no toca el tanque de oxígeno.");

            // La pieza interactuable es la única con collider en la pared.
            Assert.IsEmpty(energy.GetComponentsInChildren<Collider>(true));
            Assert.IsEmpty(oxygen.GetComponentsInChildren<Collider>(true));
            Assert.AreEqual(1, crank.GetComponentsInChildren<Collider>(true).Length);
            Assert.IsNotNull(crank.GetComponent<CabinInteractable>());
            Assert.IsNotNull(oxygen.GetComponentInChildren<OxygenGaugeDial>(true));
        }
        finally
        {
            Object.DestroyImmediate(energy);
            Object.DestroyImmediate(oxygen);
            Object.DestroyImmediate(crank);
            Object.DestroyImmediate(seat);
        }
    }

    [Test]
    public void OxygenDial_IsHitBeforeTheEnergyTank_NoOcclusion()
    {
        // El tanque de oxígeno debe quedar por delante (más cerca del asiento) que el de energía, de
        // modo que su dial nunca quede ocluido por el ancho tanque de energía (3.27 m).
        GameObject seat = new GameObject("PlayerSeat_S6-07_OxyOcclusion");
        seat.transform.position = new Vector3(-1700f, 0f, -1700f);
        GameObject energy = EnergyTankBuilder.BuildTankHierarchy();
        GameObject oxygen = OxygenTankBuilder.BuildTankHierarchy();
        try
        {
            energy.transform.position = seat.transform.position + Pared3Layout.EnergySeatOffset;
            oxygen.transform.position = seat.transform.position + Pared3Layout.OxygenSeatOffset;

            // Los tanques son informativos (sin collider); se añaden mallas de colisión temporales para
            // que el raycast siga la geometría real (un AABB del tanque de energía lo haría ocluir falsamente).
            AddTempMeshColliders(energy);
            AddTempMeshColliders(oxygen);
            Physics.SyncTransforms();

            Transform dial = oxygen.GetComponentInChildren<OxygenGaugeDial>(true).transform;
            Vector3 eye = seat.transform.position;
            Vector3 target = dial.position;
            Assert.IsTrue(Physics.Raycast(eye, (target - eye).normalized, out RaycastHit hit, 3f),
                "El rayo desde el asiento debe alcanzar el dial del oxígeno.");
            Assert.IsTrue(IsWithin(hit.collider.transform, oxygen.transform),
                "El dial del oxígeno no debe quedar ocluido por el tanque de energía.");
            Assert.IsFalse(IsWithin(hit.collider.transform, energy.transform),
                "El tanque de energía no debe interponerse delante del oxígeno.");
        }
        finally
        {
            Object.DestroyImmediate(energy);
            Object.DestroyImmediate(oxygen);
            Object.DestroyImmediate(seat);
        }
    }

    private static bool IsWithin(Transform target, Transform root) =>
        target == root || target.IsChildOf(root);

    private static void AddTempMeshColliders(GameObject go)
    {
        foreach (MeshFilter filter in go.GetComponentsInChildren<MeshFilter>(true))
        {
            var meshCollider = filter.gameObject.AddComponent<MeshCollider>();
            meshCollider.sharedMesh = filter.sharedMesh;
        }
    }

    [Test]
    public void SampleScene_CrankIsWithinReticleReachAndNothingBlocksTheAim()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        CabinCameraLook look = Object.FindFirstObjectByType<CabinCameraLook>();
        Assert.IsNotNull(look);
        float reach = new SerializedObject(look).FindProperty("maxInteractDistance").floatValue;

        Collider crankCollider = GameObject.Find("Rover_Vehicle").transform.Find("Crank").GetComponent<Collider>();
        Physics.SyncTransforms();
        Vector3 eye = look.transform.position;
        Vector3 target = crankCollider.bounds.center;
        Assert.Less(Vector3.Distance(eye, crankCollider.ClosestPoint(eye)), reach - 0.1f,
            "La rueda debe quedar dentro del alcance de la retícula para poder resaltarse.");

        Assert.IsTrue(Physics.Raycast(eye, (target - eye).normalized, out RaycastHit hit, reach),
            "La mira debe acertar algo al apuntar a la manivela.");
        Assert.AreSame(crankCollider, hit.collider, "Ninguna otra pieza debe interponerse en el apuntado.");
    }

    [Test]
    public void SampleScene_FromAnyInspectionAngleAtLeastTwoResourcesAreVisible()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        CabinCameraLook look = Object.FindFirstObjectByType<CabinCameraLook>();
        Camera cam = look.GetComponent<Camera>();
        Assert.IsNotNull(cam);
        var so = new SerializedObject(look);
        float maxYaw = so.FindProperty("maxLocalYaw").floatValue;
        float maxPitch = so.FindProperty("maxLocalPitch").floatValue;

        Transform vehicle = GameObject.Find("Rover_Vehicle").transform;
        Bounds[] resources =
        {
            RenderBounds(vehicle.Find("EnergyTank").gameObject),
            RenderBounds(vehicle.Find("OxygenTank").gameObject),
            RenderBounds(vehicle.Find("Crank").gameObject),
        };

        cam.aspect = 16f / 9f;
        Quaternion parent = look.transform.parent != null ? look.transform.parent.rotation : Quaternion.identity;
        for (float yaw = -maxYaw; yaw <= maxYaw + 0.01f; yaw += maxYaw / 2f)
        {
            for (float pitch = -maxPitch; pitch <= maxPitch + 0.01f; pitch += maxPitch)
            {
                look.transform.rotation = parent * Quaternion.Euler(pitch, 180f + yaw, 0f);
                int visible = 0;
                foreach (Bounds b in resources)
                {
                    Vector3 v = cam.WorldToViewportPoint(b.center);
                    if (v.z <= 0f)
                        continue;

                    // Un recurso cuenta como "a la vista" si su envolvente proyectada se solapa con el
                    // área visible (0.05..0.95), no solo si su centro cae dentro: la cabina estrecha
                    // (S6-07) acerca los mandos y su centro puede quedar en el borde con el cuerpo aún
                    // visible. Se aproxima el rectángulo proyectado con los semiejes X e Y de la envolvente.
                    Vector3 ex = cam.WorldToViewportPoint(b.center + new Vector3(b.extents.x, 0f, 0f));
                    Vector3 ey = cam.WorldToViewportPoint(b.center + new Vector3(0f, b.extents.y, 0f));
                    float rx = Mathf.Abs(ex.x - v.x);
                    float ry = Mathf.Abs(ey.y - v.y);
                    if (v.x + rx > 0.05f && v.x - rx < 0.95f && v.y + ry > 0.05f && v.y - ry < 0.95f)
                        visible++;
                }
                Assert.GreaterOrEqual(visible, 2, $"Yaw {yaw:0}°, pitch {pitch:0}°: solo {visible} recursos a la vista.");
            }
        }
    }

    [Test]
    public void SampleScene_RearWallKeepsTheEnergyTankWiredToVehicleEnergy()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        EnergyGaugeDial dial = GameObject.Find("Rover_Vehicle").transform.Find("EnergyTank").GetComponentInChildren<EnergyGaugeDial>(true);
        Assert.IsNotNull(dial.EnergyController, "Esta HU solo cambia presencia: el dial de energía sigue enlazado.");
    }
}
