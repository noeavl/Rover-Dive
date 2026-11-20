using UnityEngine;

/// <summary>
/// Marca, solo informativa, del punto del mapa donde el jugador descubre un sensor o una regla del terreno
/// (S4-06). No muestra nada en pantalla: el juego no tiene tutoriales intrusivos, el terreno enseña solo.
/// </summary>
public class LevelLessonMarker : MonoBehaviour
{
    [TextArea]
    [SerializeField] private string description;

    public string Description
    {
        get => description;
        set => description = value;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up, 1f);
    }
}
