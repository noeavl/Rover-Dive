using UnityEngine;

/// <summary>
/// Alarma por choques repetidos contra la misma pared (S6-07, GDD § 12). Observa las colisiones del
/// vehículo y cuenta los impactos contra el mismo collider dentro de una ventana; al llegar al número
/// configurado suena la alarma del sistema. No cambia las reglas de la guardia de terreno ni el daño:
/// solo escucha la física y llama a <see cref="CabinAudioController.PlayAlarm"/>.
///
/// Los tres números (<see cref="hitsToWarn"/>, <see cref="burstWindowSeconds"/> y
/// <see cref="minWallNormalY"/>) son calibrables desde el Inspector del vehículo: el diseño no fija un
/// umbral para este aviso.
/// </summary>
[DisallowMultipleComponent]
public class WallCrashAlarmWatcher : MonoBehaviour
{
    [Tooltip("Choques contra el mismo collider que disparan la alarma (propuesta de producto: 3).")]
    [SerializeField, Min(1)] private int hitsToWarn = 3;

    [Tooltip("Segundos dentro de los cuales los choques cuentan como una misma ráfaga.")]
    [SerializeField, Min(0.1f)] private float burstWindowSeconds = 8f;

    [Tooltip("Componente vertical de la normal a partir del cual el contacto es suelo o rampa, no pared.")]
    [SerializeField, Range(0f, 1f)] private float minWallNormalY = 0.5f;

    private VehicleTerrainGuard guard;
    private Collider lastWall;
    private float lastHitTime = float.NegativeInfinity;

    /// <summary>Choques consecutivos contra la última pared (lectura para pruebas y calibración).</summary>
    public int Streak { get; private set; }

    private void Awake()
    {
        Bind(GetComponent<VehicleTerrainGuard>());
    }

    private void OnDisable()
    {
        Bind(null);
    }

    /// <summary>Engancha (o desengancha con null) el evento de destrucción de la guardia. Idempotente.</summary>
    public void Bind(VehicleTerrainGuard target)
    {
        if (guard != null)
        {
            guard.Destroyed -= OnVehicleDestroyed;
        }

        guard = target;

        if (guard != null)
        {
            guard.Destroyed += OnVehicleDestroyed;
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.contactCount == 0)
        {
            return;
        }

        RegisterHit(collision.collider, collision.GetContact(0).normal, Time.time);
    }

    /// <summary>
    /// Cuenta un choque. Solo cuentan los contactos de pared: colliders estáticos (sin
    /// <see cref="Rigidbody"/>, lo que excluye al monstruo) cuya normal sea casi horizontal (lo que
    /// excluye el suelo y las rampas). Devuelve true si este choque disparó la alarma.
    /// </summary>
    public bool RegisterHit(Collider other, Vector3 contactNormal, float now)
    {
        if (other == null || other.attachedRigidbody != null)
        {
            return false;
        }

        if (Mathf.Abs(contactNormal.normalized.y) >= minWallNormalY)
        {
            return false;
        }

        if (other != lastWall || now - lastHitTime > burstWindowSeconds)
        {
            Streak = 1;
        }
        else
        {
            Streak++;
        }

        lastWall = other;
        lastHitTime = now;

        if (Streak < hitsToWarn)
        {
            return false;
        }

        // Una alarma por ráfaga: la cuenta vuelve a cero y hacen falta tres choques más.
        Streak = 0;
        lastWall = null;

        CabinAudioController audio = CabinAudioController.Instance;
        if (audio != null)
        {
            audio.PlayAlarm();
        }

        return true;
    }

    private void OnVehicleDestroyed(VehicleTerrainGuard _)
    {
        CabinAudioController audio = CabinAudioController.Instance;
        if (audio != null)
        {
            audio.StopAlarm();
        }

        enabled = false;
    }
}