using UnityEngine;

/// <summary>
/// Solo para pruebas (igual que <see cref="CabinTestRig"/> y <see cref="ProvisionalInterestedTargets"/>):
/// crea un monstruo provisional detrás del vehículo para ver el marcador azul de la pantalla del
/// Sensor Trasero (S3-08). Es una esfera azul sin collider, sin IA y sin efectos; se adelanta el
/// target de S3-09 para poder comprobar el efecto descrito en el GDD. Se puede borrar cuando exista
/// el monstruo definitivo.
/// </summary>
public static class ProvisionalRearMonster
{
    /// <summary>Distancia (m) detrás del vehículo.</summary>
    public const float Distance = 25f;

    /// <summary>Altura (m) del centro del monstruo sobre la posición del vehículo.</summary>
    public const float Height = 1f;

    /// <summary>Diámetro (m) de la esfera provisional.</summary>
    public const float Diameter = 1.5f;

    private static readonly Color MonsterColor = new Color(0.2f, 0.55f, 1f);

    /// <summary>
    /// Crea el monstruo provisional detrás de <paramref name="vehicle"/> y devuelve su GameObject.
    /// Queda en el mundo (no acompaña al vehículo), como los Interesados provisionales, y lleva
    /// <see cref="RearSensorMonster"/> para que la pantalla del Sensor Trasero lo encuentre.
    /// </summary>
    public static GameObject Build(Transform vehicle)
    {
        if (vehicle == null)
        {
            return null;
        }

        GameObject monster = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        monster.name = "Monster_S3-08_Provisional";
        monster.transform.position = vehicle.position - vehicle.forward * Distance + Vector3.up * Height;
        monster.transform.localScale = Vector3.one * Diameter;

        // Sin collider: no debe estorbar al escáner del terreno ni a la física del vehículo.
        Collider collider = monster.GetComponent<Collider>();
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

        Renderer renderer = monster.GetComponent<Renderer>();
        Material material = renderer.sharedMaterial != null
            ? new Material(renderer.sharedMaterial)
            : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.name = "M_ProvisionalRearMonster";
        material.SetColor("_BaseColor", MonsterColor);
        material.SetColor("_Color", MonsterColor);
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", MonsterColor * 0.6f);
        renderer.sharedMaterial = material;

        monster.AddComponent<RearSensorMonster>();

        var mover = monster.AddComponent<RearMonsterMover>();
        mover.Center = monster.transform.position;
        mover.Amplitude = 8f;
        mover.Speed = 2f;

        return monster;
    }
}
