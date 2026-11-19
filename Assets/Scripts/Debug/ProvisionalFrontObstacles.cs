using UnityEngine;

/// <summary>
/// Solo para pruebas (igual que <see cref="CabinTestRig"/>): coloca frente al vehículo obstáculos
/// para verificar el Sensor Frente (S3-04). Las distancias se miden desde el frente del vehículo:
/// <list type="bullet">
/// <item>25 m: pórtico elevado sobre ambas orugas (no se detecta: el sensor solo ve a ras de suelo).</item>
/// <item>60 m: roca frente a la oruga izquierda.</item>
/// <item>130 m: roca frente a la oruga derecha.</item>
/// </list>
/// Se crean en el mundo (no acompañan al vehículo). Se puede borrar cuando exista el nivel definitivo.
/// </summary>
public static class ProvisionalFrontObstacles
{
    /// <summary>Distancia (m) al pórtico elevado.</summary>
    public const float ElevatedGantryDistance = 25f;

    /// <summary>Distancia (m) a la roca de la oruga izquierda.</summary>
    public const float LeftRockDistance = 60f;

    /// <summary>Distancia (m) a la roca de la oruga derecha.</summary>
    public const float RightRockDistance = 130f;

    private const float FallbackTrackOffset = 0.95f;
    private const float FallbackFrontOffset = 1.8f;
    private const float GantryHalfWidth = 1.9f;
    private const float GantryBarBottom = 1.15f;
    private const float GantryBarHeight = 0.3f;
    private static readonly Vector3 RockSize = new Vector3(1.1f, 0.9f, 1.0f);
    private static readonly Color RockColor = new Color(0.42f, 0.36f, 0.3f);
    private static readonly Color GantryColor = new Color(0.35f, 0.35f, 0.38f);

    /// <summary>Crea los obstáculos de prueba frente a <paramref name="vehicle"/> y devuelve su raíz.</summary>
    public static GameObject Build(Transform vehicle)
    {
        if (vehicle == null)
        {
            return null;
        }

        FrontTrackDetector detector = vehicle.GetComponentInParent<FrontTrackDetector>();
        Vector3 leftOrigin = detector != null
            ? detector.GetLocalOrigin(FrontTrack.Left)
            : new Vector3(-FallbackTrackOffset, 0f, FallbackFrontOffset);
        Vector3 rightOrigin = detector != null
            ? detector.GetLocalOrigin(FrontTrack.Right)
            : new Vector3(FallbackTrackOffset, 0f, FallbackFrontOffset);
        float front = leftOrigin.z;

        var root = new GameObject("TestFrontObstacles");
        root.transform.SetPositionAndRotation(vehicle.position, Quaternion.Euler(0f, vehicle.eulerAngles.y, 0f));

        // Pórtico elevado: postes fuera del ancho del vehículo y travesaño por encima de la hitbox del sensor.
        float gantryZ = front + ElevatedGantryDistance;
        CreateBlock(root.transform, "TestObstacle_ElevatedGantry_Bar",
            new Vector3(0f, GantryBarBottom + GantryBarHeight * 0.5f, gantryZ),
            new Vector3(GantryHalfWidth * 2f + 0.3f, GantryBarHeight, 0.3f), GantryColor);
        CreateBlock(root.transform, "TestObstacle_ElevatedGantry_PostL",
            new Vector3(-GantryHalfWidth, (GantryBarBottom + GantryBarHeight) * 0.5f, gantryZ),
            new Vector3(0.25f, GantryBarBottom + GantryBarHeight, 0.25f), GantryColor);
        CreateBlock(root.transform, "TestObstacle_ElevatedGantry_PostR",
            new Vector3(GantryHalfWidth, (GantryBarBottom + GantryBarHeight) * 0.5f, gantryZ),
            new Vector3(0.25f, GantryBarBottom + GantryBarHeight, 0.25f), GantryColor);

        // Rocas a ras de suelo, con la cara frontal a la distancia indicada. Son rocas obstructoras (S4-05):
        // detienen al vehículo y suenan el Impacto.
        CreateBlock(root.transform, "TestObstacle_RockLeft",
            new Vector3(leftOrigin.x, RockSize.y * 0.5f, front + LeftRockDistance + RockSize.z * 0.5f), RockSize, RockColor)
            .AddComponent<TerrainObstacle>();
        CreateBlock(root.transform, "TestObstacle_RockRight",
            new Vector3(rightOrigin.x, RockSize.y * 0.5f, front + RightRockDistance + RockSize.z * 0.5f), RockSize, RockColor)
            .AddComponent<TerrainObstacle>();

        return root;
    }

    private static GameObject CreateBlock(Transform parent, string name, Vector3 localPosition, Vector3 size, Color color)
    {
        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = name;
        block.transform.SetParent(parent, false);
        block.transform.localPosition = localPosition;
        block.transform.localScale = size;

        var properties = new MaterialPropertyBlock();
        properties.SetColor("_BaseColor", color);
        block.GetComponent<Renderer>().SetPropertyBlock(properties);
        return block;
    }
}
