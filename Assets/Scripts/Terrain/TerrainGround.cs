using UnityEngine;

/// <summary>Comportamiento base del suelo bajo un punto (S4-05).</summary>
public enum TerrainKind
{
    /// <summary>Sostiene al vehículo; incluye los desniveles por debajo del umbral.</summary>
    Firm,

    /// <summary>Sin suelo o con un desnivel igual o mayor al umbral: la caída destruye el vehículo.</summary>
    Cliff,

    /// <summary>Obstáculo físico (roca/pared) sobre el suelo: no transitable aunque haya suelo firme debajo.</summary>
    Obstacle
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
    /// Clasifica el suelo en el punto local indicado distinguiendo obstáculos físicos (rocas/paredes)
    /// de terreno firme y barranco. Un obstáculo es un collider estático/cinemático que no es suelo
    /// (normal no-up) o lleva <see cref="TerrainObstacle"/>; su presencia en la columna del sondeo lo
    /// hace no transitable aunque haya suelo firme debajo.
    /// </summary>
    public static TerrainKind ClassifyDetailed(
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

        rules ??= TerrainRulesLoader.Current;
        float baseY = vehicle.position.y;

        Vector3 origin = vehicle.TransformPoint(new Vector3(localX, 0f, localZ));
        origin.y = baseY + rules.probeHeight;

        // Un rayo que arranca DENTRO de un collider no lo reporta. Los peñascos del Nivel 2 miden 4.5 m de
        // alto y probeHeight es 3.0, así que el origen del sondeo cae dentro de la roca: sin esta comprobación
        // la piedra quedaba invisible y se clasificaba como suelo firme (el camino se veía libre).
        if (IsInsideObstacle(origin, groundLayers, vehicle))
        {
            return TerrainKind.Obstacle;
        }

        RaycastHit[] hits = Physics.RaycastAll(
            origin,
            Vector3.down,
            rules.probeHeight + rules.probeDepth,
            groundLayers,
            QueryTriggerInteraction.Ignore);

        // El suelo es el hit estático/cinemático más bajo con normal hacia arriba; cualquier hit por
        // encima (incluida una viga horizontal elevada o una roca) es un obstáculo.
        float groundY = float.PositiveInfinity;
        Collider groundCollider = null;
        float obstacleY = float.NegativeInfinity;
        Collider obstacleCollider = null;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null || hit.collider.isTrigger)
            {
                continue;
            }
            if (vehicle != null && hit.collider.transform.IsChildOf(vehicle))
            {
                continue;
            }
            bool isGround = IsTerrainCollider(hit.collider, vehicle)
                && Vector3.Dot(hit.collider.transform.up, Vector3.up) >= 0.7f
                && !TerrainObstacle.IsObstacle(hit.collider);
            if (isGround && hit.point.y < groundY)
            {
                groundY = hit.point.y;
                groundCollider = hit.collider;
            }
            else if (hit.point.y > obstacleY)
            {
                // Cualquier hit que no sea el suelo más bajo (roca, viga, pared) es obstáculo.
                obstacleY = hit.point.y;
                obstacleCollider = hit.collider;
            }
        }

        if (groundCollider == null)
        {
            return TerrainKind.Cliff;
        }

        if (rules.IsCliffDrop(baseY - groundY))
        {
            return TerrainKind.Cliff;
        }

        // Un collider por encima del suelo (roca/pared/viga elevada) es obstáculo, aunque tenga
        // normal hacia arriba: lo que está sobre el suelo no es suelo.
        if (obstacleCollider != null && obstacleY > groundY + 0.05f)
        {
            return TerrainKind.Obstacle;
        }

        return TerrainKind.Firm;
    }

    private static readonly Collider[] OverlapHits = new Collider[8];

    /// <summary>True si <paramref name="point"/> cae dentro de una roca obstructora (no de suelo).</summary>
    private static bool IsInsideObstacle(Vector3 point, LayerMask groundLayers, Transform vehicle)
    {
        int count = Physics.OverlapSphereNonAlloc(
            point, 0.05f, OverlapHits, groundLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider collider = OverlapHits[i];
            if (collider == null || (vehicle != null && collider.transform.IsChildOf(vehicle)))
            {
                continue;
            }

            if (TerrainObstacle.IsObstacle(collider))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True si el suelo en el punto local indicado es un obstáculo físico (roca/pared).</summary>
    public static bool IsObstacle(Transform vehicle, float localX, float localZ, LayerMask groundLayers)
    {
        return ClassifyDetailed(vehicle, localX, localZ, groundLayers, null) == TerrainKind.Obstacle;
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
