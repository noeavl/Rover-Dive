using UnityEngine;

/// <summary>
/// Solo para pruebas: oscila el monstruo provisional a lo largo del eje -Z del mundo
/// (zona trasera del vehículo) para que el marcador azul del Sensor Trasero se vea en
/// movimiento durante el escaneo. Se puede eliminar cuando exista el monstruo definitivo.
/// </summary>
public class RearMonsterMover : MonoBehaviour
{
    [Tooltip("Centro de oscilación (posición inicial cuando Build lo crea).")]
    [SerializeField] private Vector3 center;

    [Tooltip("Amplitud de la oscilación (metros).")]
    [SerializeField] private float amplitude = 8f;

    [Tooltip("Velocidad (m/s) de la oscilación.")]
    [SerializeField] private float speed = 2f;

    [Tooltip("Fase inicial (radianes); permite desfasar varios monstruos.")]
    [SerializeField] private float phase;

    /// <summary>Centro de oscilación (posición inicial).</summary>
    public Vector3 Center
    {
        get => center;
        set => center = value;
    }

    /// <summary>Amplitud de la oscilación (metros).</summary>
    public float Amplitude
    {
        get => amplitude;
        set => amplitude = value;
    }

    /// <summary>Velocidad (m/s) de la oscilación.</summary>
    public float Speed
    {
        get => speed;
        set => speed = value;
    }

    /// <summary>Fase inicial (radianes).</summary>
    public float Phase
    {
        get => phase;
        set => phase = value;
    }

    private void Start()
    {
        if (center == Vector3.zero)
        {
            center = transform.position;
        }
    }

    private void Update()
    {
        float frequency = amplitude > 0f ? speed / amplitude : 0f;
        float offset = Mathf.Sin(Time.time * frequency + phase) * amplitude;
        transform.position = center + new Vector3(0f, 0f, -offset);
    }
}
