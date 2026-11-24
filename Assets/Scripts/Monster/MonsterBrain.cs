using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Las decisiones del monstruo (S5-02, GDD 16.6), en funciones puras: la decisión 30/70, la selección
/// jerárquica del objetivo y el cálculo del punto donde termina el desplazamiento. No toca Unity más allá
/// de <see cref="Vector3"/> y <see cref="Mathf"/>: sin GameObjects, sin Rigidbody y sin tiempo, de modo
/// que cada criterio de aceptación se comprueba en EditMode sin levantar una escena.
/// <para>
/// Todas las tiradas de azar entran como parámetros en el rango 0–1. El orden en que las consume
/// <see cref="MonsterController"/> es parte del contrato y está documentado en
/// <see cref="PlanTurn"/>.
/// </para>
/// </summary>
public static class MonsterBrain
{
    /// <summary>Por debajo de esta distancia horizontal (m) no hay dirección que seguir hacia un objeto.</summary>
    public const float MinimumPlanarDistance = 1e-3f;

    /// <summary>
    /// Decisión 30/70 del GDD 16.6: true si el monstruo toma su comportamiento aleatorio.
    /// La comparación es estricta, así que con el 30 % del GDD una tirada de 0.2999 vaga y una de 0.30
    /// ejecuta la «Acción determinada». Con 0 % nunca vaga y con 100 % siempre, incluso con la tirada de
    /// 1.0 exacta que <see cref="UnityEngine.Random.value"/> puede devolver.
    /// </summary>
    public static bool ChoosesWander(float roll01, float wanderPercentage)
    {
        if (float.IsNaN(wanderPercentage) || wanderPercentage <= 0f)
        {
            return false;
        }

        if (wanderPercentage >= 100f)
        {
            return true;
        }

        // La comparación va en el dominio 0–1 y el umbral se fija en un float antes de comparar. Las dos
        // cosas importan justo en la frontera: multiplicar la tirada por 100 da 69.999999 para 0.7f, y
        // dejar la división como expresión permite evaluarla en doble precisión, donde 0.7f sí es menor
        // que 0.7. En los dos casos el monstruo vagaría con el 70 % configurado.
        float threshold = wanderPercentage / 100f;
        return Roll(roll01) < threshold;
    }

    /// <summary>
    /// Selección jerárquica del objetivo (GDD 16.6): el objeto con más Atracción tiene la probabilidad
    /// principal, el segundo la mitad, el tercero la mitad del segundo, y así sucesivamente
    /// (<paramref name="halvingFactor"/> por posición). Devuelve el índice en
    /// <paramref name="targets"/>, o -1 si no hay ningún objeto con Atracción en el mapa.
    /// <para>
    /// La ordenación es estable: dos objetos con la misma Cantidad de Atracción mantienen el orden en el
    /// que llegaron en la lista, así que la probabilidad de un empate no cambia entre llamadas.
    /// </para>
    /// </summary>
    public static int PickTargetIndex(IReadOnlyList<MonsterTargetSnapshot> targets, float halvingFactor, float roll01)
    {
        if (targets == null || targets.Count == 0)
        {
            return -1;
        }

        if (targets.Count == 1)
        {
            return 0;
        }

        int count = targets.Count;
        var order = new int[count];
        for (int i = 0; i < count; i++)
        {
            order[i] = i;
        }

        IReadOnlyList<MonsterTargetSnapshot> snapshot = targets;
        Array.Sort(order, (a, b) =>
        {
            int byAmount = snapshot[b].Amount.CompareTo(snapshot[a].Amount);
            return byAmount != 0 ? byAmount : a.CompareTo(b);
        });

        float factor = float.IsNaN(halvingFactor) ? 0.5f : Mathf.Clamp(halvingFactor, 0.01f, 1f);

        float weight = 1f;
        float total = 0f;
        for (int i = 0; i < count; i++)
        {
            total += weight;
            weight *= factor;
        }

        float threshold = Roll(roll01) * total;
        float accumulated = 0f;
        weight = 1f;
        for (int i = 0; i < count; i++)
        {
            accumulated += weight;
            if (accumulated > threshold)
            {
                return order[i];
            }

            weight *= factor;
        }

        // Solo se llega aquí con una tirada de 1.0 exacta.
        return order[count - 1];
    }

    /// <summary>Dirección horizontal unitaria a partir de una tirada 0–1 recorrida como ángulo completo.</summary>
    public static Vector3 HorizontalDirection(float roll01)
    {
        float angle = Roll(roll01) * Mathf.PI * 2f;
        return new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
    }

    /// <summary>
    /// Distancia (m) a la que el monstruo quiere quedarse del objeto: un punto del «rango intermedio
    /// variable» del GDD 16.6, sorteado entre las dos fracciones del radio base del Área y nunca por
    /// debajo de la separación mínima absoluta, para que un Área pequeña no lo deje encima del objeto.
    /// Como la fracción se vuelve a sortear en cada turno, el monstruo se mueve dentro de la banda en
    /// vez de clavarse siempre en el mismo punto.
    /// </summary>
    public static float DesiredStandoff(in MonsterTargetSnapshot target, MonsterConfig config, float roll01)
    {
        float band = Mathf.Lerp(config.areaBandMinFraction, config.areaBandMaxFraction, Roll(roll01)) * target.BaseRadius;
        return Mathf.Max(band, config.minStandoffMeters);
    }

    /// <summary>
    /// Decide el turno completo (GDD 16.6). Consume las tiradas en este orden, que es parte del contrato:
    /// <paramref name="rollAction"/> (azar o acción determinada), <paramref name="rollTarget"/> (cuál
    /// objetivo), <paramref name="rollBand"/> (dónde dentro del rango intermedio) y
    /// <paramref name="rollAngle"/> / <paramref name="rollStep"/> (dirección y distancia al vagar, y
    /// dirección de salida si el monstruo estuviera exactamente encima del objetivo).
    /// <para>
    /// Si no hay ningún objeto con Atracción en el mapa, la «Acción determinada» degenera en
    /// comportamiento aleatorio: el monstruo se mueve igual, pero el plan lo declara como
    /// <see cref="MonsterTurnKind.Wander"/> sin objetivo.
    /// </para>
    /// </summary>
    public static MonsterTurnPlan PlanTurn(
        Vector3 from,
        IReadOnlyList<MonsterTargetSnapshot> targets,
        MonsterConfig config,
        Bounds mapBounds,
        float rollAction,
        float rollTarget,
        float rollBand,
        float rollAngle,
        float rollStep)
    {
        if (config == null)
        {
            return MonsterTurnPlan.Still(from, MonsterTurnKind.Wander, -1);
        }

        if (!ChoosesWander(rollAction, config.wanderPercentage))
        {
            int index = PickTargetIndex(targets, config.targetHalvingFactor, rollTarget);
            if (index >= 0)
            {
                return PlanDeterminedTurn(from, targets[index], index, config, mapBounds, rollBand, rollAngle);
            }
        }

        return PlanWanderTurn(from, config, mapBounds, rollAngle, rollStep);
    }

    /// <summary>
    /// «Acción determinada»: avanza hacia el objetivo hasta quedar en el rango intermedio de su Área
    /// (Escenarios 4 y 5). Si está demasiado dentro, retrocede hasta la banda en vez de quedarse encima
    /// del objeto.
    /// </summary>
    public static MonsterTurnPlan PlanDeterminedTurn(
        Vector3 from,
        in MonsterTargetSnapshot target,
        int targetIndex,
        MonsterConfig config,
        Bounds mapBounds,
        float rollBand,
        float rollAngle)
    {
        float standoff = DesiredStandoff(target, config, rollBand);

        Vector3 delta = from - target.Position;
        delta.y = 0f;
        float distance = delta.magnitude;

        // Exactamente encima del objeto: no hay dirección que seguir, sale por una cualquiera.
        Vector3 outward = distance < MinimumPlanarDistance
            ? HorizontalDirection(rollAngle)
            : delta / distance;

        float landingDistance = distance >= standoff
            ? Mathf.Max(standoff, distance - config.maxStepMeters)
            : Mathf.Min(standoff, distance + config.maxStepMeters);

        landingDistance = KeepOutOfTheAreaBorder(landingDistance, target, config);

        Vector3 landing = ClampInsideMap(target.Position + outward * landingDistance, mapBounds, config.edgeMarginMeters);
        landing.y = from.y;

        Vector3 travel = landing - from;
        travel.y = 0f;
        float travelled = travel.magnitude;
        if (travelled < MinimumPlanarDistance)
        {
            return MonsterTurnPlan.Still(from, MonsterTurnKind.Determined, targetIndex);
        }

        return new MonsterTurnPlan(MonsterTurnKind.Determined, targetIndex, from, travel / travelled, landing, travelled);
    }

    /// <summary>
    /// Comportamiento aleatorio (Escenario 6): una distancia del rango configurado en una dirección libre,
    /// sin objetivo. Si la dirección sorteada saliera del mapa, se refleja contra el borde en vez de
    /// recortarse, que dejaría al monstruo parado contra la pared invisible sin desplazarse.
    /// </summary>
    public static MonsterTurnPlan PlanWanderTurn(
        Vector3 from,
        MonsterConfig config,
        Bounds mapBounds,
        float rollAngle,
        float rollStep)
    {
        float distance = Mathf.Min(
            Mathf.Lerp(config.wanderStepMinMeters, config.wanderStepMaxMeters, Roll(rollStep)),
            config.maxStepMeters);

        Vector3 direction = HorizontalDirection(rollAngle);
        Vector3 origin = ClampInsideMap(from, mapBounds, config.edgeMarginMeters);
        origin.y = from.y;

        if (HasPlayableArea(mapBounds, config.edgeMarginMeters))
        {
            Bounds playable = Inset(mapBounds, config.edgeMarginMeters);
            Vector3 raw = origin + direction * distance;
            if (raw.x < playable.min.x || raw.x > playable.max.x)
            {
                direction.x = -direction.x;
            }

            if (raw.z < playable.min.z || raw.z > playable.max.z)
            {
                direction.z = -direction.z;
            }
        }

        Vector3 landing = ClampInsideMap(origin + direction * distance, mapBounds, config.edgeMarginMeters);
        landing.y = from.y;

        Vector3 travel = landing - from;
        travel.y = 0f;
        float travelled = travel.magnitude;
        if (travelled < MinimumPlanarDistance)
        {
            return MonsterTurnPlan.Still(from, MonsterTurnKind.Wander, -1);
        }

        return new MonsterTurnPlan(MonsterTurnKind.Wander, -1, from, travel / travelled, landing, travelled);
    }

    /// <summary>
    /// Recorta un punto a los límites del mapa en x/z, dejando <paramref name="margin"/> metros de aire
    /// contra el borde. Con unos límites sin área (los que trae un monstruo sin nivel instalado) no
    /// recorta nada.
    /// </summary>
    public static Vector3 ClampInsideMap(Vector3 point, Bounds mapBounds, float margin)
    {
        if (!HasPlayableArea(mapBounds, margin))
        {
            return point;
        }

        Bounds playable = Inset(mapBounds, margin);
        return new Vector3(
            Mathf.Clamp(point.x, playable.min.x, playable.max.x),
            point.y,
            Mathf.Clamp(point.z, playable.min.z, playable.max.z));
    }

    /// <summary>True si <paramref name="mapBounds"/> deja una superficie jugable tras aplicar el margen.</summary>
    public static bool HasPlayableArea(Bounds mapBounds, float margin)
    {
        return mapBounds.size.x > 2f * margin && mapBounds.size.z > 2f * margin;
    }

    /// <summary>
    /// Un turno nunca puede terminar pegado al borde del Área (Escenario 5): si el tope de paso dejaría al
    /// monstruo entre el rango intermedio y el borde, el paso se alarga hasta la banda. El tope de paso es
    /// un criterio de ritmo; el rango intermedio es un criterio de aceptación, y manda él. El mismo
    /// razonamiento aplica por dentro: nunca por debajo de la separación mínima.
    /// </summary>
    private static float KeepOutOfTheAreaBorder(float landingDistance, in MonsterTargetSnapshot target, MonsterConfig config)
    {
        float bandOuter = config.areaBandMaxFraction * target.BaseRadius;
        if (landingDistance > bandOuter && landingDistance <= target.BaseRadius)
        {
            landingDistance = bandOuter;
        }

        return Mathf.Max(landingDistance, config.minStandoffMeters);
    }

    private static Bounds Inset(Bounds bounds, float margin)
    {
        var inset = new Bounds(bounds.center, bounds.size);
        inset.Expand(new Vector3(-2f * margin, 0f, -2f * margin));
        return inset;
    }

    /// <summary>Tirada saneada: NaN cuenta como 0 y todo queda en 0–1.</summary>
    private static float Roll(float roll01)
    {
        return float.IsNaN(roll01) ? 0f : Mathf.Clamp01(roll01);
    }
}
