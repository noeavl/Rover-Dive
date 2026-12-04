// Assets/Scripts/Editor/LeverPedestalBuilder.cs
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Soporte de piso de las consolas de palancas (marchas y dirección).
/// <para>
/// Las consolas cuelgan de Rover_Vehicle a 0.68 m y su cuerpo (<c>Base_Housing</c>) termina en 0.62 m;
/// el piso visible de la cabina está en 0.02 m, así que quedaban 0.60 m en el aire. Este builder arma
/// bajo el vehículo —nunca bajo la consola inclinada— un plato de piso atornillado, un fuste de tubería
/// con brida y un plato de asiento inclinado como la consola.
/// </para>
/// <para>
/// No crea assets: reutiliza las piezas del kit que ya usa la cabina (<see cref="EnergyTankBuilder.KitBlock"/>,
/// <see cref="EnergyTankBuilder.KitDisc"/> y <see cref="EnergyTankBuilder.PipeSection"/>) y los materiales
/// <c>M_Lever_Housing</c> / <c>M_Lever_Bezel</c>, así que el soporte queda en la misma línea low-poly que
/// las palancas. No mueve, reescala ni reorienta piezas existentes y no añade colliders.
/// Idempotente: si el soporte ya está donde debe, no hace nada.
/// </para>
/// </summary>
public static class LeverPedestalBuilder
{
    public const string GearPedestalName = "Pedestal_GearLever";
    public const string DirectionPedestalName = "Pedestal_DirectionLever";

    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string MatHousingPath = "Assets/Materials/Lever/M_Lever_Housing.mat";
    private const string MatBezelPath = "Assets/Materials/Lever/M_Lever_Bezel.mat";

    /// <summary>Grosor del plato de piso: el mínimo que no dentellea la placa del kit.</summary>
    private const float FootThickness = 0.025f;

    /// <summary>Cuánto sobresale el plato de piso del contorno del cuerpo de la consola, por lado.</summary>
    private const float FootMargin = 0.06f;

    /// <summary>Diámetro del fuste de tubería.</summary>
    private const float ColumnDiameter = 0.13f;

    /// <summary>Diámetro y grosor de la brida que remata el fuste contra el plato de piso.</summary>
    private const float CollarDiameter = 0.19f;
    private const float CollarThickness = 0.035f;

    /// <summary>Grosor del plato de asiento bajo el cuerpo de la consola.</summary>
    private const float SaddleThickness = 0.026f;

    /// <summary>Recorte del plato de asiento por lado, para que no asome del cuerpo de la consola.</summary>
    private const float SaddleClearance = 0.02f;

    /// <summary>Diámetro y alto de las cabezas de brida que hacen de pernos del plato de piso.</summary>
    private const float BoltDiameter = 0.03f;
    private const float BoltHeight = 0.016f;

    /// <summary>
    /// Garantiza el soporte de <paramref name="console"/> bajo <paramref name="vehicleRoot"/>.
    /// Devuelve el soporte existente si ya está en su sitio; si la consola se movió, lo reconstruye.
    /// </summary>
    public static Transform EnsurePedestal(Transform vehicleRoot, Transform console, string pedestalName)
    {
        if (vehicleRoot == null || console == null)
        {
            return null;
        }

        Transform baseHousing = console.Find("Base_Housing");
        if (baseHousing == null)
        {
            // Consola sin cuerpo: no hay cara inferior sobre la que apoyar nada.
            return null;
        }

        float floorY = ResolveFloorTopLocalY(vehicleRoot);
        float baseBottomY = baseHousing.localPosition.y - baseHousing.localScale.y * 0.5f;
        Vector3 baseBottomInConsole = new Vector3(0f, baseBottomY, 0f);
        Vector3 saddleTop = vehicleRoot.InverseTransformPoint(console.TransformPoint(baseBottomInConsole));
        Quaternion consoleInVehicle = Quaternion.Inverse(vehicleRoot.rotation) * console.rotation;

        Transform existing = vehicleRoot.Find(pedestalName);
        if (existing != null)
        {
            Transform existingSaddle = existing.Find("Pedestal_Saddle");
            bool inPlace = existingSaddle != null
                && Vector3.Distance(FaceCenter(existingSaddle, true),
                                    console.TransformPoint(baseBottomInConsole)) < 0.005f;
            if (inPlace)
            {
                return existing;
            }

            UnityEngine.Object.DestroyImmediate(existing.gameObject);
        }

        Material housing = AssetDatabase.LoadAssetAtPath<Material>(MatHousingPath);
        Material bezel = AssetDatabase.LoadAssetAtPath<Material>(MatBezelPath);

        Vector3 footprint = baseHousing.localScale;
        float footTopY = floorY + FootThickness;

        Transform pedestal = EnergyTankBuilder.Group(vehicleRoot, pedestalName, Vector3.zero, Quaternion.identity);

        // 1. Plato de piso: se apoya en el piso visible y sobresale del cuerpo de la consola.
        Vector3 footSize = new Vector3(footprint.x + FootMargin * 2f, FootThickness, footprint.z + FootMargin * 2f);
        Vector3 footCenter = new Vector3(saddleTop.x, floorY + FootThickness * 0.5f, saddleTop.z);
        EnergyTankBuilder.Piece(pedestal, "Pedestal_Foot", EnergyTankBuilder.KitBlock, footCenter,
            Quaternion.identity, footSize, bezel);

        // Pernos de anclaje: cuatro cabezas de brida en las esquinas del plato.
        float boltX = footSize.x * 0.5f - 0.035f;
        float boltZ = footSize.z * 0.5f - 0.035f;
        int boltIndex = 0;
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                EnergyTankBuilder.Piece(pedestal, "Pedestal_Bolt_" + boltIndex, EnergyTankBuilder.KitDisc,
                    new Vector3(saddleTop.x + sx * boltX, footTopY + BoltHeight * 0.5f, saddleTop.z + sz * boltZ),
                    Quaternion.identity, new Vector3(BoltDiameter, BoltHeight, BoltDiameter), housing);
                boltIndex++;
            }
        }

        // 2. Brida inferior: remata el fuste contra el plato, como el collar del husillo de la manivela.
        EnergyTankBuilder.Piece(pedestal, "Pedestal_Collar", EnergyTankBuilder.KitDisc,
            new Vector3(saddleTop.x, footTopY + CollarThickness * 0.5f, saddleTop.z), Quaternion.identity,
            new Vector3(CollarDiameter, CollarThickness, CollarDiameter), bezel);

        // 3. Fuste vertical: del plato de piso a la cara inferior del cuerpo. La cara inferior está
        //    inclinada 15°, así que el fuste sube a plomo y remata dentro del plato de asiento.
        float columnBottomY = footTopY + CollarThickness;
        float columnHeight = Mathf.Max(0.05f, saddleTop.y - columnBottomY);
        EnergyTankBuilder.Piece(pedestal, "Pedestal_Column", EnergyTankBuilder.PipeSection,
            new Vector3(saddleTop.x, columnBottomY + columnHeight * 0.5f, saddleTop.z), Quaternion.identity,
            new Vector3(ColumnDiameter, columnHeight, ColumnDiameter), housing);

        // 4. Plato de asiento: mismo giro que la consola; su cara superior coincide con la cara inferior
        //    del cuerpo, de modo que no queda rendija entre consola y soporte.
        Vector3 saddleUp = consoleInVehicle * Vector3.up;
        Vector3 saddleCenter = saddleTop - saddleUp * (SaddleThickness * 0.5f);
        EnergyTankBuilder.Piece(pedestal, "Pedestal_Saddle", EnergyTankBuilder.KitBlock, saddleCenter,
            consoleInVehicle,
            new Vector3(footprint.x - SaddleClearance * 2f, SaddleThickness, footprint.z - SaddleClearance * 2f),
            housing);

        return pedestal;
    }

    /// <summary>
    /// Centro de la cara superior (o inferior) de una pieza de kit, en coordenadas de mundo.
    /// <para>
    /// <see cref="EnergyTankBuilder.Piece"/> deja la malla escalada y centrada dentro de un holder, así que
    /// las caras se leen del <see cref="MeshFilter"/>, no de la escala del transform.
    /// </para>
    /// </summary>
    public static Vector3 FaceCenter(Transform piece, bool top)
    {
        if (piece == null)
        {
            return Vector3.zero;
        }

        MeshFilter filter = piece.GetComponentInChildren<MeshFilter>();
        if (filter == null || filter.sharedMesh == null)
        {
            return piece.position;
        }

        Bounds bounds = filter.sharedMesh.bounds;
        Vector3 local = new Vector3(bounds.center.x, top ? bounds.max.y : bounds.min.y, bounds.center.z);
        return filter.transform.TransformPoint(local);
    }

    /// <summary>
    /// Cara superior del piso visible de la cabina, en el espacio local de <paramref name="vehicleRoot"/>.
    /// El asiento está a <c>y = 1</c> y el piso visible a <see cref="CabinInteriorInfo.VisibleFloorY"/>.
    /// </summary>
    public static float ResolveFloorTopLocalY(Transform vehicleRoot)
    {
        Transform seat = vehicleRoot != null ? vehicleRoot.Find("PlayerSeat") : null;
        if (seat == null)
        {
            return CabinInteriorInfo.VisibleFloorY + 1f;
        }

        return seat.localPosition.y + CabinInteriorInfo.VisibleFloorY;
    }

    /// <summary>Corre el soporte en SampleScene y guarda la escena. Idempotente.</summary>
    [MenuItem("Tools/Rover-Dive/Ensure Lever Pedestals in SampleScene")]
    public static void InstallInSampleScene()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        GameObject vehicle = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "Rover_Vehicle")
            {
                vehicle = root;
                break;
            }
        }

        if (vehicle == null)
        {
            Debug.LogError("[LeverPedestalBuilder] No se encontró Rover_Vehicle en SampleScene.");
            return;
        }

        EnsurePedestal(vehicle.transform, vehicle.transform.Find("GearLeverConsole"), GearPedestalName);
        EnsurePedestal(vehicle.transform, vehicle.transform.Find("DirectionLeverConsole"), DirectionPedestalName);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[LeverPedestalBuilder] Soportes de piso asegurados en SampleScene.");
    }
}