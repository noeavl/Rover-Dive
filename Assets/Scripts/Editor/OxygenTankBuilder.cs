using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ensamblador del tanque de oxígeno de la pared trasera (S4-04). Reutiliza las piezas y el dial redondo del
/// tanque de energía (una sola lectura de estilo en la pared) pero lo erige VERTICAL, de pie sobre el piso:
/// así se reconoce por silueta frente al tanque de energía (acostado) y ocupa poco ancho, dejando sitio a la
/// manivela. El dial se empuja con un valor provisional de prueba (<see cref="OxygenGaugeDial"/>); el vínculo
/// al oxígeno real pertenece a S4-03. Sin colliders ni interactuables: es puramente informativo.
///
/// Convención del prefab: origen en el centro del cilindro, +Z hacia el asiento (el dial mira a +Z), pared en -Z.
/// </summary>
public static class OxygenTankBuilder
{
    public const string PrefabPath = "Assets/Prefabs/OxygenTank.prefab";
    public const string TankName = "OxygenTank";

    /// <summary>Largo de cada tramo lateral (arriba y abajo del instrumento).</summary>
    public const float SideSectionLength = 0.05f;

    /// <summary>Distancia del eje del tanque a la pared (hacia -Z del prefab).</summary>
    public const float WallOffset = 0.30f;

    /// <summary>Alto del instrumento central (m). Más bajo que el del tanque de energía: el piso real
    /// (terreno) queda 1 m bajo el asiento y el tanque debe caber entre él y la línea de visión.</summary>
    public const float InstrumentHeight = 0.50f;

    /// <summary>Estrechamiento del diámetro respecto al tanque de energía (dial más compacto que el cuerpo).</summary>
    public const float DiameterScale = 0.75f;

    public static Vector3 SeatOffset => Pared3Layout.OxygenSeatOffset;

    [MenuItem("Tools/Rover-Dive/Generate Oxygen Tank Prefab")]
    public static GameObject BuildOxygenTankPrefab()
    {
        if (!Directory.Exists("Assets/Prefabs"))
        {
            Directory.CreateDirectory("Assets/Prefabs");
            AssetDatabase.Refresh();
        }

        GameObject tank = BuildTankHierarchy();
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(tank, PrefabPath);
        Object.DestroyImmediate(tank);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[OxygenTankBuilder] Prefab del tanque de oxígeno generado en '{PrefabPath}'.");
        return saved;
    }

    /// <summary>Construye la jerarquía completa del tanque de oxígeno sin guardarla como prefab.</summary>
    public static GameObject BuildTankHierarchy()
    {
        Material steel = EnergyTankBuilder.FinishOf(EnergyTankBuilder.PipeSection, 0);
        Material trim = EnergyTankBuilder.GetOrCreateFlatMaterial("M_Oxygen_Trim", new Color(0.13f, 0.30f, 0.34f), 0f, 0.15f, Color.black);

        GameObject tank = new GameObject(TankName);
        Transform body = EnergyTankBuilder.Group(tank.transform, "Body", Vector3.zero, Quaternion.identity);

        // Los tramos van de pie: el eje Y de la tubería ya es el vertical del tanque.
        Vector3 instrumentSource = EnergyTankBuilder.SourceSize(EnergyTankBuilder.PipeInstrument);
        float widthScale = EnergyTankBuilder.BodyScale * DiameterScale;
        Vector3 instrumentSize = new Vector3(instrumentSource.x * widthScale, InstrumentHeight, instrumentSource.z * widthScale);
        Vector3 sectionSize = EnergyTankBuilder.SourceSize(EnergyTankBuilder.PipeSection);
        Vector3 sideSize = new Vector3(sectionSize.x * widthScale, SideSectionLength, sectionSize.z * widthScale);

        float centerHalf = instrumentSize.y * 0.5f;
        float sideY = centerHalf + SideSectionLength * 0.5f;
        float endY = centerHalf + SideSectionLength;
        float radius = sideSize.x * 0.5f;

        EnergyTankBuilder.Piece(body, "Section_Center_Instrument", EnergyTankBuilder.PipeInstrument, Vector3.zero, Quaternion.identity, instrumentSize, null);
        EnergyTankBuilder.Piece(body, "Section_Top", EnergyTankBuilder.PipeSection, new Vector3(0f, sideY, 0f), Quaternion.identity, sideSize, null);
        EnergyTankBuilder.Piece(body, "Section_Bottom", EnergyTankBuilder.PipeSection, new Vector3(0f, -sideY, 0f), Quaternion.identity, sideSize, null);

        // Tapas escalonadas en azul petróleo (el color distingue este tanque del de energía).
        const float capThickness = 0.06f;
        Vector3 capSize = new Vector3(radius * 1.72f, capThickness, radius * 1.72f);
        Vector3 hubSize = new Vector3(radius * 0.95f, capThickness, radius * 0.95f);
        EnergyTankBuilder.Piece(body, "Cap_Top", EnergyTankBuilder.KitDisc, new Vector3(0f, endY + capThickness * 0.4f, 0f), Quaternion.identity, capSize, trim);
        EnergyTankBuilder.Piece(body, "Cap_Bottom", EnergyTankBuilder.KitDisc, new Vector3(0f, -endY - capThickness * 0.4f, 0f), Quaternion.identity, capSize, trim);
        EnergyTankBuilder.Piece(body, "CapHub_Top", EnergyTankBuilder.KitDisc, new Vector3(0f, endY + capThickness * 1.2f, 0f), Quaternion.identity, hubSize, trim);
        EnergyTankBuilder.Piece(body, "CapHub_Bottom", EnergyTankBuilder.KitDisc, new Vector3(0f, -endY - capThickness * 1.2f, 0f), Quaternion.identity, hubSize, trim);

        // ── Sujeción: pie sobre el piso y, en cada extremo del instrumento, un zuncho unido a la pared
        //    por un brazo con su placa atornillada ──
        Transform mounts = EnergyTankBuilder.Group(tank.transform, "Mounts", Vector3.zero, Quaternion.identity);
        float footY = -endY - capThickness * 1.7f - 0.03f;
        float footDepth = radius * 1.9f + WallOffset * 0.35f;
        EnergyTankBuilder.Piece(mounts, "Foot", EnergyTankBuilder.KitBlock, new Vector3(0f, footY, -WallOffset * 0.175f),
            Quaternion.identity, new Vector3(radius * 1.9f, 0.06f, footDepth), steel);

        for (int side = -1; side <= 1; side += 2)
        {
            float y = side * sideY;
            string suffix = side < 0 ? "_Bottom" : "_Top";
            EnergyTankBuilder.Piece(mounts, "Strap" + suffix, EnergyTankBuilder.PipeSection, new Vector3(0f, y, 0f), Quaternion.identity,
                new Vector3(sideSize.x * 1.06f, 0.09f, sideSize.z * 1.06f), trim);
            EnergyTankBuilder.Piece(mounts, "Arm" + suffix, EnergyTankBuilder.KitBlock, new Vector3(0f, y, -(radius + WallOffset) * 0.5f),
                Quaternion.identity, new Vector3(0.12f, 0.06f, WallOffset - radius + 0.06f), steel);
            EnergyTankBuilder.Piece(mounts, "WallPlate" + suffix, EnergyTankBuilder.KitBlock, new Vector3(0f, y, -WallOffset + 0.02f),
                Quaternion.identity, new Vector3(0.26f, 0.26f, 0.04f), steel);
        }

        // ── Conexión: codo en la parte alta que lleva la tubería hacia la pared ──
        Transform connections = EnergyTankBuilder.Group(tank.transform, "Connections", Vector3.zero, Quaternion.identity);
        Vector3 elbowSize = EnergyTankBuilder.SourceSize(EnergyTankBuilder.PipeElbow);
        float capOuter = endY + capThickness * 1.7f;
        // Malla del codo: entrada a -Z y salida a +Y; girado -90° sobre X la entrada mira al tanque (abajo)
        // y la salida a la pared (-Z), a ras de ella.
        EnergyTankBuilder.Piece(connections, "Elbow_Top", EnergyTankBuilder.PipeElbow,
            new Vector3(0f, capOuter + 0.195f, -WallOffset + 0.199f), Quaternion.Euler(-90f, 0f, 0f), elbowSize, null);

        Transform dial = EnergyTankBuilder.BuildDial(tank.transform, instrumentSize.z, out Transform needle);

        OxygenGaugeDial gauge = dial.gameObject.AddComponent<OxygenGaugeDial>();
        gauge.Configure(needle);
        gauge.SetLevel(1f);
        gauge.SnapToTarget();
        return tank;
    }

    /// <summary>Instala (o reinstala) el tanque de oxígeno como hijo de Rover_Vehicle, en la pared trasera.</summary>
    public static GameObject InstallInScene(Scene scene)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) ?? BuildOxygenTankPrefab();
        return Pared3Layout.InstallPrefab(scene, prefab, TankName, SeatOffset);
    }
}
