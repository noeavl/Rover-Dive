using UnityEngine;

/// <summary>Qué eligió hacer el monstruo en un «Turno» (GDD 16.6, decisión 30/70).</summary>
public enum MonsterTurnKind
{
    /// <summary>Comportamiento aleatorio: se desplaza en una dirección libre, sin objetivo.</summary>
    Wander,

    /// <summary>«Acción determinada»: avanza hacia el objeto con Atracción elegido.</summary>
    Determined
}

/// <summary>
/// Instantánea de un objeto con Atracción tomada en el momento de decidir el turno (S5-02). El monstruo
/// planifica sobre valores, no sobre <see cref="AttractionBody"/>, por dos razones: la decisión queda
/// comprobable sin crear GameObjects, y S5-07 podrá sumar al vehículo y a los puntos de atracción
/// naturales del escenario a la lista de objetivos sin tocar el planificador.
/// </summary>
public readonly struct MonsterTargetSnapshot
{
    public MonsterTargetSnapshot(Vector3 position, int amount, float baseRadius, float currentRadius, object identity = null)
    {
        Position = position;
        Amount = amount;
        BaseRadius = baseRadius;
        CurrentRadius = currentRadius;
        Identity = identity;
    }

    /// <summary>Posición del objeto en el mundo.</summary>
    public Vector3 Position { get; }

    /// <summary>Cantidad de Atracción actual (1–100): la clave de la jerarquía del GDD 16.6.</summary>
    public int Amount { get; }

    /// <summary>
    /// Radio (m) estable del Área, el de su configuración. El rango intermedio se mide sobre este y no
    /// sobre <see cref="CurrentRadius"/>: los sensores inflan el Área temporalmente (hasta un +100 %), y
    /// una banda calculada sobre el radio inflado caería fuera del Área real en cuanto el efecto expira.
    /// </summary>
    public float BaseRadius { get; }

    /// <summary>Radio (m) vigente del Área, con los modificadores activos de los sensores.</summary>
    public float CurrentRadius { get; }

    /// <summary>
    /// Identidad opcional del objeto (S5-03): la usa <see cref="MonsterController.CollectTargets"/> para
    /// filtrar los targets que <see cref="MonsterController.ExcludeFromNextDeterminedTurn"/> haya vedado
    /// para el próximo turno. <c>null</c> por defecto: no participa en la exclusión. Hoy el vehículo no
    /// produce ningún <see cref="MonsterTargetSnapshot"/> (no es <see cref="AttractionBody"/>, eso es
    /// S5-07); este campo deja el enganche listo para cuando lo sea.
    /// </summary>
    public object Identity { get; }

    /// <summary>Instantánea de un <see cref="AttractionBody"/> vivo de la escena.</summary>
    public static MonsterTargetSnapshot From(AttractionBody body)
    {
        float current = body.CurrentRadius;
        float baseRadius = body.Config != null ? body.Config.areaRadius : current;
        return new MonsterTargetSnapshot(body.transform.position, body.CurrentAmount, baseRadius, current, body.gameObject);
    }
}

/// <summary>
/// Lo que el monstruo decidió hacer en un turno (S5-02): si vaga o persigue, a qué objetivo y, sobre todo,
/// <see cref="LandingPoint"/>, el punto donde terminará el desplazamiento.
/// <para>
/// El plan se calcula una sola vez al abrir el turno y no se recalcula mientras dura: el monstruo
/// <b>no persigue un objetivo en movimiento</b> ni corrige su rumbo. No hay pathfinding ni dirección
/// continua (GDD 1.1 §17.2, regla 8 de la HU); va en línea recta al punto que eligió y, si el objetivo se
/// movió, lo tendrá en cuenta en el turno siguiente.
/// </para>
/// </summary>
public readonly struct MonsterTurnPlan
{
    public MonsterTurnPlan(MonsterTurnKind kind, int targetIndex, Vector3 origin, Vector3 direction, Vector3 landingPoint, float distance)
    {
        Kind = kind;
        TargetIndex = targetIndex;
        Origin = origin;
        Direction = direction;
        LandingPoint = landingPoint;
        Distance = distance;
    }

    /// <summary>Azar o «Acción determinada».</summary>
    public MonsterTurnKind Kind { get; }

    /// <summary>Índice del objetivo en la lista con la que se planificó, o -1 al vagar.</summary>
    public int TargetIndex { get; }

    /// <summary>Posición desde la que se planificó.</summary>
    public Vector3 Origin { get; }

    /// <summary>Dirección horizontal normalizada del desplazamiento; <see cref="Vector3.zero"/> si no hay que moverse.</summary>
    public Vector3 Direction { get; }

    /// <summary>Punto donde termina el desplazamiento, ya dentro de los límites del mapa.</summary>
    public Vector3 LandingPoint { get; }

    /// <summary>Distancia horizontal (m) de <see cref="Origin"/> a <see cref="LandingPoint"/>.</summary>
    public float Distance { get; }

    /// <summary>True si el turno mueve al monstruo.</summary>
    public bool HasMovement => Distance > 0f;

    /// <summary>Plan vacío: no mover nada.</summary>
    public static MonsterTurnPlan Still(Vector3 origin, MonsterTurnKind kind, int targetIndex)
    {
        return new MonsterTurnPlan(kind, targetIndex, origin, Vector3.zero, origin, 0f);
    }
}
