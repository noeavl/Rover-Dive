using UnityEngine;

/// <summary>
/// Constantes de layout del interior de la cabina (S6-07). Son el contrato compartido que consumen el
/// builder del prefab, la colocación de pantallas, la abolladura y el instalador de escena: un único
/// origen de verdad para que la estructura cerrada, estrecha y desgastada conserve la altura actual.
/// <para>
/// Medidas en metros, en el espacio local de <c>PlayerSeat</c>: <c>+Y</c> arriba, <c>+Z</c> al frente,
/// <c>+X</c> a la derecha. El modelo cuelga de <c>PlayerSeat/CabinInterior</c>.
/// </para>
/// </summary>
public static class CabinInteriorInfo
{
    /// <summary>Nombre de la raíz del modelo bajo el asiento del jugador.</summary>
    public const string RootName = "CabinInterior";

    /// <summary>Altura local del piso interior respecto al asiento (se conserva la cota actual).</summary>
    public const float FloorY = -2f;

    /// <summary>
    /// Cara superior local del piso visible. El asiento está a y=1 m y el terreno del mapa termina en
    /// y=0, así que este piso queda 2 cm por encima del terreno (mundo ~0.02) y lo tapa. El piso
    /// estructural <see cref="FloorY"/> queda debajo como bajo piso.
    /// </summary>
    public const float VisibleFloorY = -0.98f;

    /// <summary>Altura local del techo interior respecto al asiento (4 m piso-techo).</summary>
    public const float CeilingY = 2f;

    /// <summary>Mitad del ancho interior: el habitáculo mide 3.6 m de lado a lado.</summary>
    public const float HalfWidth = 1.8f;

    /// <summary>Plano frontal interior (más alejado del asiento hacia el frente).</summary>
    public const float FrontZ = 2.1f;

    /// <summary>Plano trasero interior (más alejado del asiento hacia atrás).</summary>
    public const float RearZ = -2.1f;

    /// <summary>Espesor de los paneles de pared, piso y techo.</summary>
    public const float WallThickness = 0.08f;

    /// <summary>
    /// Cara interior de la pared derecha, donde cae la abolladura del monstruo. Es la cota del modelo real
    /// (<c>Pared_Derecha</c>): el paño se centra en <see cref="HalfWidth"/> + medio <see cref="WallThickness"/>
    /// y su cara interior queda a <see cref="HalfWidth"/> (1.80 m), no a <c>HalfWidth - WallThickness/2</c>.
    /// Este valor es el respaldo cuando no se puede resolver la pared por jerarquía; el nominal del colisionador
    /// no tiene por qué coincidir.
    /// </summary>
    public const float RightWallInnerFace = 1.80f;

    /// <summary>Anclaje local del foco colgante respecto al asiento (se conserva la pose actual).</summary>
    public static readonly Vector3 LampAnchorLocal = new Vector3(0f, 1.95f, 0.9f);

    /// <summary>
    /// Devuelve la raíz <see cref="RootName"/> entre los hijos directos de <paramref name="seat"/>,
    /// o <c>null</c> si el asiento es nulo o no tiene cabina instalada.
    /// </summary>
    public static Transform Find(Transform seat)
    {
        if (seat == null)
        {
            return null;
        }

        for (int i = 0; i < seat.childCount; i++)
        {
            Transform child = seat.GetChild(i);
            if (child.name == RootName)
            {
                return child;
            }
        }

        return null;
    }

    /// <summary>Indica si el asiento tiene una cabina instalada. Se apoya en <see cref="Find"/>.</summary>
    public static bool Exists(Transform seat) => Find(seat) != null;
}