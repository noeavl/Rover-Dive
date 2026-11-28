using UnityEngine;

/// <summary>
/// Contrato de un <b>objeto con Atracción</b> (emisor, GDD 16.3), congelado en S5-01. Lo cumplen el
/// vehículo y La Roca a través de <see cref="AttractionBody"/>; el monstruo y La Roca (S5-02…S5-06) se
/// construyen sobre él y no sobre una implementación concreta. Si una HU posterior necesita un dato nuevo,
/// se agrega aquí y se propaga (decisión del PM).
/// <para>Reglas que garantiza toda implementación (valores en <see cref="AttractionSystemConfig"/>):</para>
/// <list type="bullet">
/// <item>La cantidad vive en 1–100 y cada objeto tiene su propio máximo.</item>
/// <item>Autorregulación: se acerca a su máximo 1 unidad cada 2 s, tanto si está por debajo como por
/// encima (sobrepaso por un efecto o un sensor), y también cuando el máximo cambia en marcha.</item>
/// <item>Drenaje: con uno o más Interesados dentro del Área baja 1 unidad cada 2 s hasta 1; al salir el
/// último se recupera con la regla de autorregulación.</item>
/// <item>El Área tiene geometría propia y sus cambios son instantáneos.</item>
/// <item>No define colisiones ni derrota (P15/P16, GDD 1.1 §16.9 y §17.2).</item>
/// </list>
/// </summary>
public interface IAttractionEmitter
{
    /// <summary>Posición del emisor en el mundo (centro de su Área).</summary>
    Vector3 Position { get; }

    /// <summary>Cantidad de Atracción actual (1–100).</summary>
    int CurrentAmount { get; }

    /// <summary>Máximo propio vigente hacia el que se autorregula la cantidad.</summary>
    int CurrentMax { get; }

    /// <summary>Máximo propio base (sin la variación de turno de La Roca).</summary>
    int BaseMax { get; }

    /// <summary>Radio vigente (m) del Área de Atracción, con las modificaciones activas.</summary>
    float CurrentRadius { get; }

    /// <summary>True mientras al menos un Interesado está dentro del Área y la cantidad se drena hacia 1.</summary>
    bool IsDrained { get; }

    /// <summary>True si <paramref name="worldPoint"/> está dentro del Área de Atracción.</summary>
    bool IsInsideArea(Vector3 worldPoint);

    /// <summary>
    /// Cambia el máximo propio base (p. ej. la Marcha del vehículo: 2 = 30, 3 = 72). La cantidad actual no
    /// salta: se acerca al nuevo máximo con la regla gradual de autorregulación.
    /// </summary>
    void SetMax(int newBaseMax);

    /// <summary>
    /// Suma una vez a la cantidad el porcentaje indicado de la cantidad actual (redondeado). Puede pasar del
    /// máximo propio pero nunca de 100. Devuelve los puntos realmente aplicados.
    /// </summary>
    int AddAttractionPercentage(float percentage);

    /// <summary>Agranda el Área de forma instantánea en el porcentaje indicado durante <paramref name="duration"/> s.</summary>
    void ModifyArea(float percentage, float duration);
}

/// <summary>
/// Contrato de un <b>objeto Interesado</b> (receptor, GDD 16.3 y 16.4), congelado en S5-01. Lo cumple
/// <see cref="InterestedBody"/>; el monstruo es Interesado.
/// <list type="bullet">
/// <item>Atiende una sola Área a la vez; si hay varias activas elige una al azar, y vuelve a elegir al
/// azar entre las activas cada vez que entra en contacto con un Área nueva.</item>
/// <item>Lleva una Reacción separada (0–200) por cada objeto con Atracción.</item>
/// <item>Fuera del Área de un objeto, su Reacción hacia él decae a 1/4 de la velocidad del drenaje de
/// Atracción. La subida de Reacción es conducta de cada Interesado (monstruo) o de los sensores.</item>
/// </list>
/// </summary>
public interface IInterested
{
    /// <summary>Posición del Interesado en el mundo.</summary>
    Vector3 Position { get; }

    /// <summary>Área a la que presta atención ahora; <c>null</c> si no está dentro de ninguna.</summary>
    IAttractionEmitter AttendedEmitter { get; }

    /// <summary>Reacción acumulada hacia <paramref name="emitter"/> (0–200).</summary>
    float GetReaction(IAttractionEmitter emitter);

    /// <summary>
    /// Suma (o resta, si es negativo) <paramref name="amount"/> puntos a la Reacción hacia
    /// <paramref name="emitter"/>, recortada a 0–200. Devuelve el cambio realmente aplicado.
    /// </summary>
    float AddReaction(IAttractionEmitter emitter, float amount);

    /// <summary>
    /// Suma una vez el porcentaje indicado de la Reacción actual hacia <paramref name="emitter"/>
    /// (redondeado, la regla de los sensores). Devuelve los puntos aplicados.
    /// </summary>
    int AddReactionPercentage(IAttractionEmitter emitter, float percentage);
}
