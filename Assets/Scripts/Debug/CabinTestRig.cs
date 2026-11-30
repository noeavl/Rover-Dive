using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Solo para pruebas: al iniciar crea un panel de color por pared, piso interior, techo,
/// interactuables con distintos ejes de drag (horizontal, vertical) en las paredes,
/// copiando el material del primer CabinInteractable de la escena, y una pantalla de sensor
/// provisional por pared (S3-03, <see cref="ProvisionalSensorScreens"/>).
/// Con un nivel instalado (S4-06, S4-07) no crea el monstruo ni los Interesados provisionales.
/// Cuando la cabina definitiva (S6-07, <see cref="CabinInteriorInfo"/>) está instalada bajo el asiento,
/// no monta la estructura de pruebas ni sus interactuables: solo conserva las pantallas de sensor y el
/// foco colgante. <see cref="BuildTestCabin"/> se mantiene intacto para las pruebas de edición.
/// Todos los elementos se emparentan de forma rígida a PlayerSeat para acompañar el movimiento del vehículo.
/// Se puede borrar cuando exista el modelo de cabina definitivo.
/// </summary>
public static class CabinTestRig
{
    private static readonly Color[] WallColors =
    {
        new Color(0.25f, 0.4f, 0.8f),  // Frente
        new Color(0.3f, 0.7f, 0.35f),  // Derecha
        new Color(0.8f, 0.3f, 0.3f),   // Atrás
        new Color(0.8f, 0.65f, 0.2f),  // Izquierda
    };

    // Escena (handle) ya construida: el reinicio de nivel y el paso de misión (S4-08) recargan la escena y
    // la cabina de pruebas debe volver a construirse una vez por carga.
    private static int builtSceneHandle = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        builtSceneHandle = -1;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single)
            Build();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Build()
    {
        int sceneHandle = SceneManager.GetActiveScene().handle;
        if (sceneHandle == builtSceneHandle)
            return;
        builtSceneHandle = sceneHandle;

        // Primero el nivel (S4-06): el vehículo debe estar ya en el inicio cuando se cuelgan el foco y
        // los elementos de prueba.
        LevelSession.EnsureInstalled();

        CabinCameraLook look = Object.FindFirstObjectByType<CabinCameraLook>();
        CabinInteractable template = Object.FindFirstObjectByType<CabinInteractable>();
        if (look == null || template == null)
            return;

        Transform seat = look.transform.parent != null ? look.transform.parent : look.transform;
        Renderer rend = template.GetComponent<Renderer>();
        if (rend == null)
            rend = template.GetComponentInChildren<Renderer>();
        Material interactMat = rend != null ? rend.sharedMaterial : null;

        if (CabinInteriorInfo.Exists(seat))
        {
            // Cabina definitiva instalada (S6-07): el modelo cerrado ya aporta paredes, piso, techo y
            // montajes, así que no se monta la estructura de pruebas ni sus interactuables. Se conservan
            // las pantallas de sensor provisionales (S3-03), el manual del piloto y el foco colgante (S2-04).
            ProvisionalSensorScreens.Build(seat, seat.GetComponentInParent<VehicleSensorController>());
            PilotManual.Create(seat);

            Rigidbody cabinBody = seat.GetComponentInParent<Rigidbody>();
            if (cabinBody != null)
                HangingLamp.CreatePlaceholder(cabinBody,
                    seat.TransformPoint(CabinInteriorInfo.LampAnchorLocal), 1.55f);
        }
        else
        {
            BuildTestCabin(seat, interactMat);
        }

        // Monstruo e Interesados provisionales solo en el suelo de pruebas: el tutorial (S4-06) no admite
        // amenazas y el nivel 2 (S4-07) recibe al monstruo definitivo en S5.
        if (!LevelSession.SpawnsProvisionalThreats)
            return;

        // Interesados de prueba para ver el efecto de Reacción del Sensor Izquierdo (S3-07).
        // Van en el mundo, no en la cabina: no deben acompañar al vehículo.
        Transform vehicle = seat.GetComponentInParent<Rigidbody>() != null
            ? seat.GetComponentInParent<Rigidbody>().transform
            : seat;
        ProvisionalInterestedTargets.Build(vehicle);

        // Monstruo provisional detrás del vehículo (25 m) para ver el marcador azul del Sensor
        // Trasero (S3-08). Sin IA, sin collider y sin efectos: se adelanta el target de S3-09.
        ProvisionalRearMonster.Build(vehicle);
    }

    /// <summary>
    /// Construye una cabina de pruebas compuesta por 4 paredes, piso interior, techo
    /// y elementos interactuables en cada pared, emparentando todo de forma sólida a <paramref name="seat"/>.
    /// </summary>
    /// <param name="seat">Transform raíz del asiento o cabina al que se anclan rígidamente todos los elementos.</param>
    /// <param name="interactMat">Material opcional para los objetos interactuables de prueba.</param>
    public static void BuildTestCabin(Transform seat, Material interactMat)
    {
        if (seat == null)
            return;

        Vector3 origin = seat.position;
        Vector3 up = seat.up;
        Vector3[] forward = { seat.forward, seat.right, -seat.forward, -seat.right };

        for (int i = 0; i < 4; i++)
        {
            Vector3 f = forward[i];
            Vector3 right = Vector3.Cross(up, f);

            // Panel de fondo para distinguir cada pared a simple vista.
            GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = "TestWall_" + i;
            DestroyCollider(panel);
            panel.transform.position = origin + f * 3.5f;
            panel.transform.rotation = Quaternion.LookRotation(f, up);
            panel.transform.localScale = new Vector3(6f, 4f, 0.05f);
            panel.transform.SetParent(seat, true);

            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", WallColors[i] * 0.6f);
            panel.GetComponent<Renderer>().SetPropertyBlock(block);

            // Frente ya tiene su interactuable vertical; el resto recibe horizontal y/o vertical.
            if (i != 0)
            {
                Spawn(seat, interactMat, origin + f * 2f - right * 0.8f, right, "Horizontal_" + i);
                Spawn(seat, interactMat, origin + f * 2f + right * 0.8f, up, "Vertical_" + i);
            }
            else
            {
                Spawn(seat, interactMat, origin + f * 2f + right * 0.8f, right, "Horizontal_" + i);
            }
        }

        // Pantallas provisionales de los sensores (S3-03), una por pared según el GDD 16.8.4.
        ProvisionalSensorScreens.Build(seat, seat.GetComponentInParent<VehicleSensorController>());

        // Manual del piloto (HU del 29/11/2026): papel viejo en la pared derecha, debajo del Sensor Derecho.
        PilotManual.Create(seat);

        // Piso interior para evitar la sensación de vacío o caída al mirar hacia abajo en la cabina.
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "TestCabin_Floor";
        DestroyCollider(floor);
        floor.transform.position = origin - up * 2f;
        floor.transform.rotation = seat.rotation;
        floor.transform.localScale = new Vector3(7f, 0.05f, 7f);
        floor.transform.SetParent(seat, true);

        var floorBlock = new MaterialPropertyBlock();
        floorBlock.SetColor("_BaseColor", new Color(0.18f, 0.18f, 0.2f));
        floor.GetComponent<Renderer>().SetPropertyBlock(floorBlock);

        // Techo interior para cerrar visualmente la caja de la cabina.
        GameObject ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ceiling.name = "TestCabin_Ceiling";
        DestroyCollider(ceiling);
        ceiling.transform.position = origin + up * 2f;
        ceiling.transform.rotation = seat.rotation;
        ceiling.transform.localScale = new Vector3(7f, 0.05f, 7f);
        ceiling.transform.SetParent(seat, true);

        var ceilingBlock = new MaterialPropertyBlock();
        ceilingBlock.SetColor("_BaseColor", new Color(0.22f, 0.22f, 0.25f));
        ceiling.GetComponent<Renderer>().SetPropertyBlock(ceilingBlock);

        // Foco colgante con física (S2-04), colgado del techo y vinculado al Rigidbody del vehículo.
        Rigidbody vehicleBody = seat.GetComponentInParent<Rigidbody>();
        if (vehicleBody != null)
            HangingLamp.CreatePlaceholder(vehicleBody, origin + seat.forward * 0.9f + up * 1.95f, 1.55f);
    }

    private static void Spawn(Transform seat, Material mat, Vector3 position, Vector3 axis, string name)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.position = position;
        go.transform.localScale = Vector3.one * 0.3f;
        if (mat != null)
            go.GetComponent<Renderer>().sharedMaterial = mat;
        go.transform.SetParent(seat, true);

        Vector3 localAxis = seat != null ? seat.InverseTransformDirection(axis) : axis;
        CabinInteractable interactable = go.AddComponent<CabinInteractable>();
        interactable.ConfigureDrag(localAxis, -0.3f, 0.3f);

        if (name.StartsWith("Horizontal"))
        {
            LeverSnapper snapper = go.AddComponent<LeverSnapper>();
            snapper.ConfigureNotches(new float[] { -0.15f, -0.05f, 0.05f, 0.15f });
        }
    }

    private static void DestroyCollider(GameObject go)
    {
        if (go == null) return;
        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            if (Application.isPlaying)
                Object.Destroy(col);
            else
                Object.DestroyImmediate(col);
        }
    }
}
