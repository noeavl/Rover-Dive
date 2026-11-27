using UnityEngine;

/// <summary>Cuál de las 3 Reacciones del monstruo frente al vehículo está activa (GDD 16.6, S5-03).</summary>
public enum MonsterReactionLevel
{
    /// <summary>Ninguna: la Reacción hacia el vehículo no cae en ningún umbral.</summary>
    None,

    /// <summary>Reacción 1 «Roaming alrededor del vehículo» (10–30).</summary>
    Roaming,

    /// <summary>Reacción 2 «Interacción con el vehículo» (20–40).</summary>
    Interaction,

    /// <summary>Reacción 3 «Seguir al vehículo» (40–80).</summary>
    Following,

    /// <summary>Reacción 4 «Abollar cabina» (mayor a 80).</summary>
    DentCabin,

    /// <summary>Reacción 5 «Destruir vehículo» (mayor a 80 y con abolladura previa).</summary>
    DestroyVehicle
}

/// <summary>
/// Las decisiones de las Reacciones 1 a 5 del monstruo frente al vehículo (S5-03 y S5-04, GDD 16.6), en
/// funciones puras: a qué nivel corresponde una Reacción acumulada, cuánto dura cada una, la geometría del
/// «lado más cercano», de «detrás del vehículo» y de «delante o detrás», y la subida/bajada pasiva de
/// Reacción dentro/fuera del Área. Mismo
/// espíritu que <see cref="MonsterBrain"/> (S5-02): sin GameObjects, sin Rigidbody y sin tiempo real, para
/// que cada criterio se compruebe en EditMode. El paso físico de acercamiento reutiliza
/// <see cref="MonsterController.SpeedTowards"/>, no lo duplica.
/// </summary>
public static class MonsterVehicleReactionBrain
{
    /// <summary>Por debajo de esta distancia horizontal (m) no hay dirección que seguir.</summary>
    public const float MinimumPlanarDistance = 1e-3f;

    /// <summary>
    /// A qué Reacción corresponde <paramref name="reactionToVehicle"/>. Siempre se evalúa <b>de mayor a
    /// menor umbral</b> (Destruir → Abollar → Seguir → Interacción → Rondar), por dos motivos:
    /// <list type="bullet">
    /// <item>Rondar (10–30) e Interacción (20–40) se solapan en 20–30, y en ese solape debe ganar la
    /// conducta más intensa: a más Reacción acumulada, nunca una reacción más leve.</item>
    /// <item>Destruir y Abollar comparten el mismo umbral (mayor a 80) y las distingue
    /// <paramref name="cabinAlreadyDented"/>: sin abolladura previa, la Reacción 5 no se dispara aunque la
    /// Reacción supere 80 (Escenario 4, regla 4), y lo que sale es la Reacción 4.</item>
    /// </list>
    /// <see cref="MonsterReactionLevel.None"/> si no cae en ningún rango.
    /// </summary>
    public static MonsterReactionLevel SelectLevel(
        int reactionToVehicle, bool cabinAlreadyDented, MonsterReactionConfig config)
    {
        if (config == null)
        {
            return MonsterReactionLevel.None;
        }

        if (cabinAlreadyDented
            && InRange(reactionToVehicle, config.destroyMinReaction, config.destroyMaxReaction))
        {
            return MonsterReactionLevel.DestroyVehicle;
        }

        if (InRange(reactionToVehicle, config.dentMinReaction, config.dentMaxReaction))
        {
            return MonsterReactionLevel.DentCabin;
        }

        if (InRange(reactionToVehicle, config.followingMinReaction, config.followingMaxReaction))
        {
            return MonsterReactionLevel.Following;
        }

        if (InRange(reactionToVehicle, config.interactionMinReaction, config.interactionMaxReaction))
        {
            return MonsterReactionLevel.Interaction;
        }

        if (InRange(reactionToVehicle, config.roamingMinReaction, config.roamingMaxReaction))
        {
            return MonsterReactionLevel.Roaming;
        }

        return MonsterReactionLevel.None;
    }

    /// <summary>Duración (s) de la fase activa de <paramref name="level"/>; 0 para <see cref="MonsterReactionLevel.None"/>.</summary>
    public static float DurationSeconds(MonsterReactionLevel level, MonsterReactionConfig config)
    {
        if (config == null)
        {
            return 0f;
        }

        switch (level)
        {
            case MonsterReactionLevel.Roaming:
                return config.roamingDurationSeconds;
            case MonsterReactionLevel.Interaction:
                return config.interactionDurationSeconds;
            case MonsterReactionLevel.Following:
                return config.followingDurationSeconds;
            case MonsterReactionLevel.DentCabin:
                return config.dentDurationSeconds;
            case MonsterReactionLevel.DestroyVehicle:
                return config.destroyDurationSeconds;
            default:
                return 0f;
        }
    }

    /// <summary>
    /// Puntos planos de Reacción que se suman al terminar <paramref name="level"/>. 0 para Rondar (el GDD
    /// no le asigna ninguno) y 0 para Destruir: ahí la partida se acabó y no hay Reacción que acumular.
    /// </summary>
    public static int ReactionDelta(MonsterReactionLevel level, MonsterReactionConfig config)
    {
        if (config == null)
        {
            return 0;
        }

        switch (level)
        {
            case MonsterReactionLevel.Interaction:
                return config.interactionReactionDelta;
            case MonsterReactionLevel.Following:
                return config.followingReactionDelta;
            case MonsterReactionLevel.DentCabin:
                return config.dentReactionDelta;
            default:
                return 0;
        }
    }

    /// <summary>
    /// Multiplicador de la subida pasiva de Reacción mientras <paramref name="level"/> está activa: 1.5×
    /// durante Seguir (Escenario 3), 1× en cualquier otro caso.
    /// </summary>
    public static float ReactionRiseMultiplier(MonsterReactionLevel level, MonsterReactionConfig config)
    {
        if (config != null && level == MonsterReactionLevel.Following)
        {
            return config.followingReactionRiseMultiplier;
        }

        return 1f;
    }

    /// <summary>
    /// A qué lado del vehículo está el monstruo ahora mismo: +1 a la derecha (<paramref name="vehicleRight"/>),
    /// -1 a la izquierda. Exactamente encima del vehículo cuenta como derecha, para tener una salida
    /// determinista.
    /// </summary>
    public static int NearestSideSign(Vector3 monsterPosition, Vector3 vehiclePosition, Vector3 vehicleRight)
    {
        Vector3 delta = monsterPosition - vehiclePosition;
        delta.y = 0f;
        return Vector3.Dot(delta, vehicleRight) < 0f ? -1 : 1;
    }

    /// <summary>Punto al lado del vehículo (Reacciones 1 y 2), a <paramref name="standoff"/> metros.</summary>
    public static Vector3 SidePoint(Vector3 vehiclePosition, Vector3 vehicleRight, int sideSign, float standoff)
    {
        Vector3 right = Flatten(vehicleRight);
        return vehiclePosition + right * (Mathf.Sign(sideSign) * standoff);
    }

    /// <summary>Punto detrás del vehículo (Reacción 3), a <paramref name="distance"/> metros.</summary>
    public static Vector3 BehindPoint(Vector3 vehiclePosition, Vector3 vehicleForward, float distance)
    {
        Vector3 forward = Flatten(vehicleForward);
        return vehiclePosition - forward * distance;
    }

    /// <summary>
    /// En qué extremo del vehículo está el monstruo ahora mismo: +1 delante (<paramref name="vehicleForward"/>),
    /// -1 detrás. Exactamente encima cuenta como delante, para tener una salida determinista. Es la elección
    /// de «la parte trasera o delantera» de la Reacción 5 (GDD 16.6): la que ya tenga más a mano.
    /// </summary>
    public static int NearestAxialSign(Vector3 monsterPosition, Vector3 vehiclePosition, Vector3 vehicleForward)
    {
        Vector3 delta = monsterPosition - vehiclePosition;
        delta.y = 0f;
        return Vector3.Dot(delta, vehicleForward) < 0f ? -1 : 1;
    }

    /// <summary>
    /// Punto delante (<paramref name="axialSign"/> = +1) o detrás (-1) del vehículo, a
    /// <paramref name="distance"/> metros. Es donde se coloca la Reacción 5 antes de destruirlo.
    /// </summary>
    public static Vector3 AxialPoint(
        Vector3 vehiclePosition, Vector3 vehicleForward, int axialSign, float distance)
    {
        Vector3 forward = Flatten(vehicleForward);
        return vehiclePosition + forward * (Mathf.Sign(axialSign) * distance);
    }

    /// <summary>True si la distancia horizontal entre ambos puntos cabe dentro de <paramref name="areaRadius"/>.</summary>
    public static bool IsInsideArea(Vector3 position, Vector3 vehiclePosition, float areaRadius)
    {
        if (areaRadius <= 0f)
        {
            return false;
        }

        Vector3 delta = position - vehiclePosition;
        delta.y = 0f;
        return delta.sqrMagnitude <= areaRadius * areaRadius;
    }

    /// <summary>
    /// Avanza un «acumulador» en punto flotante de la Reacción hacia el vehículo (GDD 16.4/16.6: sube
    /// dentro del Área, decae 1/4 de esa velocidad fuera). Si el valor entero vigente de
    /// <see cref="ProvisionalInterested.CurrentReaction"/> no coincide con el acumulador redondeado, algo
    /// externo lo cambió (un sensor, o el propio delta plano de esta HU) entre dos ticks: el acumulador se
    /// re-basa en ese valor fresco antes de seguir sumando, para que la subida/bajada pasiva nunca pise un
    /// incremento ajeno.
    /// </summary>
    public static float AdvancePassiveReaction(
        float accumulator,
        int liveCurrentReaction,
        bool insideArea,
        float riseMultiplier,
        MonsterReactionConfig config,
        float deltaTime)
    {
        if (config == null || deltaTime <= 0f)
        {
            return liveCurrentReaction;
        }

        if (Mathf.RoundToInt(accumulator) != liveCurrentReaction)
        {
            accumulator = liveCurrentReaction;
        }

        float rate = insideArea
            ? config.passiveRisePerSecond * Mathf.Max(0f, riseMultiplier)
            : -config.passiveDecayPerSecond;

        return Mathf.Max(0f, accumulator + rate * deltaTime);
    }

    private static Vector3 Flatten(Vector3 direction)
    {
        direction.y = 0f;
        float magnitude = direction.magnitude;
        return magnitude < MinimumPlanarDistance ? Vector3.right : direction / magnitude;
    }

    private static bool InRange(int value, int min, int max)
    {
        return value >= min && value <= max;
    }
}
