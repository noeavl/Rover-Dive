using UnityEngine;

/// <summary>
/// Límite del terreno firme (cierre S6): decide si avanzar con una velocidad horizontal dada sacaría la
/// huella del vehículo del suelo que <see cref="TerrainGround"/> clasifica como firme.
/// <para>
/// Es una función pura, sin estado: la comparten el paso motriz (<see cref="VehicleMovementController"/>)
/// y el aviso de tope (<see cref="VehicleTerrainGuard"/>), de modo que el mundo y el aviso miran la misma
/// orilla. Solo el barranco (<see cref="TerrainKind.Cliff"/>) bloquea; las rocas
/// (<see cref="TerrainKind.Obstacle"/>) no, porque las resuelve la física, que ya detiene al vehículo
/// frente a ellas.
/// </para>
/// </summary>
public static class TerrainLimit
{
    /// <summary>Holgura (m) por delante de la huella con la que se sondea el borde del terreno firme.</summary>
    public const float DefaultEdgeMargin = 0.35f;

    // Encogimiento (m) de cada esquina hacia dentro de la huella: el sondeo no debe rozar el filo por el
    // propio grosor del colisionador.
    private const float CornerInset = 0.1f;

    /// <summary>
    /// True si avanzar con <paramref name="horizontalVelocity"/> sacaría la huella (<paramref name="footprint"/>)
    /// del vehículo del terreno firme. Sin huella o sin velocidad horizontal devuelve false: no hay borde que
    /// sacar. El giro se supone solo de yaw, así que la velocidad horizontal se lleva al espacio local del
    /// vehículo para decidir qué esquinas miran en el sentido del movimiento.
    /// </summary>
    /// <param name="vehicle">Transform del vehículo del que cuelgan las coordenadas locales del sondeo.</param>
    /// <param name="footprint">Colisionador del chasis del que sale el recuadro de esquinas.</param>
    /// <param name="horizontalVelocity">Velocidad horizontal (mundo) con la que el vehículo avanzaría.</param>
    /// <param name="groundLayers">Capas que cuentan como suelo.</param>
    /// <param name="edgeMargin">Holgura (m) por delante de la huella con la que se sondea el borde.</param>
    public static bool Blocks(
        Transform vehicle,
        BoxCollider footprint,
        Vector3 horizontalVelocity,
        LayerMask groundLayers,
        float edgeMargin = DefaultEdgeMargin)
    {
        if (vehicle == null || footprint == null)
        {
            return false;
        }

        // 1. Velocidad horizontal al espacio local del vehículo (el giro es solo yaw).
        Vector3 localVelocity = vehicle.InverseTransformDirection(horizontalVelocity);
        Vector2 direction = new Vector2(localVelocity.x, localVelocity.z);
        if (direction.sqrMagnitude < 1e-6f)
        {
            return false;
        }

        direction.Normalize();

        Vector2 center = new Vector2(footprint.center.x, footprint.center.z);
        float halfX = Mathf.Max(0f, footprint.size.x * 0.5f - CornerInset);
        float halfZ = Mathf.Max(0f, footprint.size.z * 0.5f - CornerInset);

        // 2. Para cada esquina del recuadro solo deciden las que miran en el sentido del movimiento.
        for (int signX = -1; signX <= 1; signX += 2)
        {
            for (int signZ = -1; signZ <= 1; signZ += 2)
            {
                Vector2 corner = new Vector2(signX * halfX, signZ * halfZ);
                if (Vector2.Dot(corner, direction) <= 0f)
                {
                    continue;
                }

                // 3. Punto sondeado = esquina + dir * edgeMargin.
                Vector2 probe = center + corner + direction * edgeMargin;

                // 4. El barranco bloquea; el obstáculo (roca) no: lo resuelve la física.
                if (TerrainGround.Classify(vehicle, probe.x, probe.y, groundLayers) == TerrainKind.Cliff)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
