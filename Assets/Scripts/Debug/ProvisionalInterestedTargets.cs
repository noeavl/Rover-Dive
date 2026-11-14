using UnityEngine;

/// <summary>
/// Solo para pruebas (igual que <see cref="CabinTestRig"/> y <see cref="ProvisionalFrontObstacles"/>):
/// coloca dos «Interesados» provisionales junto al vehículo para verificar el efecto de Reacción del
/// Sensor Izquierdo (S3-07):
/// <list type="bullet">
/// <item><see cref="InsideDistance"/> m: dentro del Área de Atracción normal; recibe el +4 % siempre.</item>
/// <item><see cref="OutsideDistance"/> m: fuera del Área normal y dentro del Área expandida un 80 %;
/// solo recibe el +4 % mientras dura la expansión del escaneo.</item>
/// </list>
/// Se crean en el mundo (no acompañan al vehículo), a la izquierda, que es el lado que escanea este
/// sensor. Se puede borrar cuando existan los Interesados definitivos (S5).
/// </summary>
public static class ProvisionalInterestedTargets
{
    /// <summary>Distancia (m) al Interesado que está dentro del Área de Atracción normal.</summary>
    public const float InsideDistance = 12f;

    /// <summary>Distancia (m) al Interesado que solo entra con el Área expandida un 80 %.</summary>
    public const float OutsideDistance = 28f;

    /// <summary>Reacción inicial de cada Interesado provisional.</summary>
    public const int InitialReaction = 50;

    private static readonly Vector3 MarkerSize = new Vector3(0.8f, 1.8f, 0.8f);
    private static readonly Color InsideColor = new Color(0.9f, 0.25f, 0.3f);
    private static readonly Color OutsideColor = new Color(0.35f, 0.3f, 0.55f);

    /// <summary>
    /// Crea los dos Interesados de prueba junto a <paramref name="vehicle"/> y devuelve su raíz.
    /// </summary>
    public static GameObject Build(Transform vehicle)
    {
        if (vehicle == null)
        {
            return null;
        }

        var root = new GameObject("ProvisionalInterested");
        root.transform.position = vehicle.position;

        Create(root.transform, vehicle, "Interested_InsideArea", InsideDistance, InsideColor);
        Create(root.transform, vehicle, "Interested_OutsideArea", OutsideDistance, OutsideColor);

        return root;
    }

    private static ProvisionalInterested Create(
        Transform root,
        Transform vehicle,
        string name,
        float lateralDistance,
        Color color)
    {
        GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
        marker.name = name;
        marker.transform.localScale = MarkerSize;

        // A la izquierda del vehículo (−X local), apoyado sobre el suelo y sin seguirlo.
        marker.transform.position = vehicle.position
                                    - vehicle.right * lateralDistance
                                    + Vector3.up * (MarkerSize.y * 0.5f);
        marker.transform.rotation = vehicle.rotation;
        marker.transform.SetParent(root, true);

        // Sin collider: no debe estorbar al escáner del terreno ni a la física del vehículo.
        Collider collider = marker.GetComponent<Collider>();
        if (collider != null)
        {
            if (Application.isPlaying)
            {
                Object.Destroy(collider);
            }
            else
            {
                Object.DestroyImmediate(collider);
            }
        }

        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", color);
        marker.GetComponent<Renderer>().SetPropertyBlock(block);

        ProvisionalInterested interested = marker.AddComponent<ProvisionalInterested>();
        interested.Configure(InitialReaction);
        return interested;
    }
}
