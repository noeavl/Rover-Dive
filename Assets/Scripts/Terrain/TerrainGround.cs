using UnityEngine;

/// <summary>Comportamiento base del suelo bajo un punto (S4-05).</summary>
public enum TerrainKind
{
    /// <summary>Sostiene al vehículo; incluye los desniveles por debajo del umbral.</summary>
    Firm,

    /// <summary>Sin suelo o con un desnivel igual o mayor al umbral: la caída destruye el vehículo.</summary>
    Cliff
}

/// <summary>
/// Único definidor de qué es terreno firme y qué es barranco (S4-05). Lo usan tanto el filo físico
/// (<see cref="VehicleTerrainGuard"/>) como la línea de los sensores (<see cref="LateralTerrainScanner"/>,
/// <see cref="RearTerrainScanner"/>), así que no puede haber dos orillas: el mismo punto da el mismo
/// resultado para el mundo y para la pantalla.
/// <para>
/// Un punto se sondea con un rayo vertical desde <see cref="TerrainRules.probeHeight"/> sobre la base del
/// vehículo hasta <see cref="TerrainRules.probeDepth"/> por debajo. Cuenta como suelo el primer collider
/// estático (o cinemático) que no sea parte del vehículo; los triggers y los cuerpos dinámicos (p. ej. el
/// foco colgante) no son terreno.
/// </para>
/// </summary>
public static class TerrainGround
{
    /// <summary>
    /// Clasifica el suelo en (<paramref name="localX"/>, <paramref name="localZ"/>) del vehículo con las
    /// reglas vigentes de <see cref="TerrainRulesLoader"/>.
    /// </summary>
    public static TerrainKind Classify(Transform vehicle, float localX, float localZ, LayerMask groundLayers)
    {
        return Classify(vehicle, localX, localZ, groundLayers, TerrainRulesLoader.Current);
    }

    /// <summary>Clasifica el suelo en (<paramref name="localX"/>, <paramref name="localZ"/>) del vehículo.</summary>
    public static TerrainKind Classify(
        Transform vehicle,
        float localX,
        float localZ,
        LayerMask groundLayers,
        TerrainRules rules)
    {
        if (vehicle == null)
        {
            return TerrainKind.Cliff;
        }

        rules ??= TerrainRules.CreateDefault();
        float baseY = vehicle.position.y;
        if (!TryGetGroundHeight(vehicle, localX, localZ, groundLayers, rules, out float groundY))
        {
            return TerrainKind.Cliff;
        }

        return rules.IsCliffDrop(baseY - groundY) ? TerrainKind.Cliff : TerrainKind.Firm;
    }

    /// <summary>True si el suelo en el punto local indicado es terreno firme (reglas vigentes).</summary>
    public static bool IsFirmGround(Transform vehicle, float localX, float localZ, LayerMask groundLayers)
    {
        return Classify(vehicle, localX, localZ, groundLayers) == TerrainKind.Firm;
    }

    /// <summary>True si el suelo en el punto local indicado es terreno firme con <paramref name="rules"/>.</summary>
    public static bool IsFirmGround(
        Transform vehicle,
        float localX,
        float localZ,
        LayerMask groundLayers,
        TerrainRules rules)
    {
        return Classify(vehicle, localX, localZ, groundLayers, rules) == TerrainKind.Firm;
    }

    /// <summary>
    /// Altura del suelo en el punto local indicado, o false si no hay suelo dentro del alcance del sondeo.
    /// </summary>
    public static bool TryGetGroundHeight(
        Transform vehicle,
        float localX,
        float localZ,
        LayerMask groundLayers,
        TerrainRules rules,
        out float groundY)
    {
        groundY = float.NegativeInfinity;
        if (vehicle == null)
        {
            return false;
        }

        rules ??= TerrainRules.CreateDefault();
        float baseY = vehicle.position.y;
        Vector3 origin = vehicle.TransformPoint(new Vector3(localX, 0f, localZ));
        origin.y = baseY + rules.probeHeight;

        RaycastHit[] hits = Physics.RaycastAll(
            origin,
            Vector3.down,
            rules.probeHeight + rules.probeDepth,
            groundLayers,
            QueryTriggerInteraction.Ignore);

        float nearest = float.PositiveInfinity;
        foreach (RaycastHit hit in hits)
        {
            if (hit.distance >= nearest || !IsTerrainCollider(hit.collider, vehicle))
            {
                continue;
            }

            nearest = hit.distance;
            groundY = hit.point.y;
        }

        return !float.IsPositiveInfinity(nearest);
    }

    /// <summary>
    /// True si <paramref name="collider"/> puede sostener al vehículo: no es parte del vehículo ni un
    /// trigger, y no pertenece a un cuerpo dinámico (el terreno y las rocas son estáticos).
    /// </summary>
    public static bool IsTerrainCollider(Collider collider, Transform vehicle)
    {
        if (collider == null || collider.isTrigger)
        {
            return false;
        }

        if (vehicle != null && collider.transform.IsChildOf(vehicle))
        {
            return false;
        }

        Rigidbody body = collider.attachedRigidbody;
        return body == null || body.isKinematic;
    }
}
