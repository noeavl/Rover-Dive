using UnityEngine;

/// <summary>
/// Sensor Derecho (scanner electromagnético pasivo, GDD 16.8.3). Mantiene el escaneo pasivo de 9 s con
/// una única actualización informativa y añade el ciclo de la pantalla: tras resolver el minijuego de
/// memoria enseña el mapa completo 6 s y queda 90 s sin señal; tras fallar, 15 s sin señal.
/// </summary>
public class RightSensor : SensorBase
{
    /// <summary>Segundos que el mapa completo permanece visible tras resolver.</summary>
    public const float MapRevealDuration = 6f;

    /// <summary>Segundos sin señal después de un intento fallido.</summary>
    public const float FailureRechargeDuration = 15f;

    /// <summary>Segundos sin señal después de resolver (cuenta desde el acierto).</summary>
    public const float RechargeDuration = 90f;

    private float rechargeRemaining;
    private float revealRemaining;
    private bool updateTriggered;

    /// <inheritdoc/>
    public override SensorType Type => SensorType.Derecho;

    /// <inheritdoc/>
    public override bool CanStartMinigame => !IsScanActive && rechargeRemaining <= 0f;

    /// <inheritdoc/>
    public override bool StartsMinigameOnFocus => false;

    /// <inheritdoc/>
    public override bool ShowsScanCountdown => false;

    /// <summary>True mientras el sensor está sin señal por recarga.</summary>
    public bool IsRecharging => rechargeRemaining > 0f;

    /// <summary>Segundos que le quedan a la recarga actual.</summary>
    public float RechargeRemaining => rechargeRemaining;

    /// <summary>True durante los 6 s en que la pantalla enseña el mapa completo.</summary>
    public bool IsRevealingMap => revealRemaining > 0f;

    /// <summary>Segundos que le quedan a la vista del mapa.</summary>
    public float MapRevealRemaining => revealRemaining;

    /// <inheritdoc/>
    public override void Initialize(SensorConfig config = null)
    {
        base.Initialize(config);
        ResetTimers();
    }

    /// <summary>
    /// Inicia el escaneo pasivo, enseña el mapa 6 s y arranca la recarga de 90 s.
    /// Devuelve false sin efectos secundarios si ya hay un escaneo activo.
    /// </summary>
    public override bool NotifyMinigameCompleted(float frontDistance = 0f)
    {
        bool started = base.NotifyMinigameCompleted(frontDistance);
        if (started)
        {
            updateTriggered = false;
            revealRemaining = MapRevealDuration;
            rechargeRemaining = RechargeDuration;
        }

        return started;
    }

    /// <summary>Fallo del minijuego: 15 s sin señal y se corta cualquier revelado pendiente.</summary>
    public override void NotifyMinigameFailed()
    {
        if (IsScanActive)
        {
            return;
        }

        revealRemaining = 0f;
        rechargeRemaining = FailureRechargeDuration;
    }

    /// <summary>
    /// Avanza el escaneo activo y, además, los temporizadores de la pantalla. Los temporizadores corren
    /// aunque no haya escaneo activo, porque la recarga sigue con la pantalla enfocada o no.
    /// </summary>
    public override void Tick(float deltaTime)
    {
        base.Tick(deltaTime);

        if (deltaTime <= 0f)
        {
            return;
        }

        revealRemaining = Mathf.Max(0f, revealRemaining - deltaTime);
        rechargeRemaining = Mathf.Max(0f, rechargeRemaining - deltaTime);

        if (IsScanActive && !updateTriggered)
        {
            updateTriggered = true;
            TriggerInformationUpdate();
        }
    }

    /// <inheritdoc/>
    public override void CancelScan()
    {
        base.CancelScan();
        ResetTimers();
    }

    /// <inheritdoc/>
    public override void ResetSensor()
    {
        base.ResetSensor();
        ResetTimers();
    }

    private void ResetTimers()
    {
        rechargeRemaining = 0f;
        revealRemaining = 0f;
        updateTriggered = false;
    }
}