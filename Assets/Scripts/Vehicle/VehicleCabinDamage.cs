using UnityEngine;

/// <summary>
/// Lo que el monstruo le puede hacer al vehículo (S5-04, GDD 16.6). Va en <c>Rover_Vehicle</c> y es la
/// <b>única</b> superficie que <see cref="MonsterVehicleReactionController"/> toca: el monstruo decide
/// cuándo golpea, no cómo se ve ni cómo suena.
/// <list type="bullet">
/// <item><see cref="DentFromRight"/> — Reacción 4 «Abollar cabina»: marca visible en el mamparo
/// (<see cref="CabinDent"/>), sacudida física del interior (<see cref="CabinShake"/>) y el golpe que ya
/// existe en la cabina (<see cref="CabinAudioController.PlayImpact"/>).</item>
/// <item><see cref="Crush"/> — Reacción 5 «Destruir vehículo»: destrucción total por
/// <see cref="VehicleTerrainGuard.Destroy"/> con causa
/// <see cref="VehicleDestructionCause.Aplastamiento"/>. El guardia ya se encarga del fin del control,
/// del estruendo y de avisar al flujo de niveles, así que aquí no se duplica nada.</item>
/// </list>
/// <para>
/// <b>El audio es el que ya había.</b> Los sonidos propios del monstruo y de la cabina son de S5-10; esta
/// HU reutiliza los clips de Impacto y Estruendo de <see cref="CabinAudioController"/> para no inventar
/// mezcla nueva ni assets que luego haya que tirar.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class VehicleCabinDamage : MonoBehaviour
{
    [Header("Golpe de la Reacción 4")]
    [Tooltip("Duración (s) de la sacudida del interior al abollar la cabina.")]
    [SerializeField, Min(0f)] private float dentShakeSeconds = CabinShake.DefaultDurationSeconds;

    [Tooltip("Amplitud (m) de la sacudida del interior al abollar la cabina.")]
    [SerializeField, Min(0f)] private float dentShakeMeters = CabinShake.DefaultMagnitudeMeters;

    [Header("Referencias (vacías: se buscan en el vehículo)")]
    [SerializeField] private CabinDent cabinDent;
    [SerializeField] private CabinShake cabinShake;
    [SerializeField] private VehicleTerrainGuard terrainGuard;

    /// <summary>True desde que el monstruo abolló la cabina (requisito de la Reacción 5).</summary>
    public bool IsDented => Dent != null && Dent.IsDented;

    /// <summary>True desde que el vehículo quedó destruido, por la causa que sea.</summary>
    public bool IsDestroyed => Guard != null && Guard.IsDestroyed;

    /// <summary>La abolladura del mamparo; se resuelve en el vehículo la primera vez que hace falta.</summary>
    public CabinDent Dent
    {
        get => cabinDent != null ? cabinDent : (cabinDent = GetComponentInChildren<CabinDent>(true));
        set => cabinDent = value;
    }

    /// <summary>La sacudida del interior; se resuelve en el vehículo la primera vez que hace falta.</summary>
    public CabinShake Shake
    {
        get => cabinShake != null ? cabinShake : (cabinShake = GetComponentInChildren<CabinShake>(true));
        set => cabinShake = value;
    }

    /// <summary>El guardia que sabe destruir el vehículo; se resuelve en el vehículo al necesitarlo.</summary>
    public VehicleTerrainGuard Guard
    {
        get => terrainGuard != null ? terrainGuard : (terrainGuard = GetComponent<VehicleTerrainGuard>());
        set => terrainGuard = value;
    }

    private void Awake()
    {
        ResolveDependencies();
    }

    /// <summary>Busca en el vehículo las piezas que no estén cableadas a mano. No pasa nada si faltan.</summary>
    public void ResolveDependencies()
    {
        if (cabinDent == null)
        {
            cabinDent = GetComponentInChildren<CabinDent>(true);
        }

        if (cabinShake == null)
        {
            cabinShake = GetComponentInChildren<CabinShake>(true);
        }

        if (terrainGuard == null)
        {
            terrainGuard = GetComponent<VehicleTerrainGuard>();
        }
    }

    /// <summary>
    /// Reacción 4 «Abollar cabina» (Escenarios 1, 6 y 7): el golpe por la derecha deja la marca en el
    /// mamparo, sacude el interior y suena. Devuelve true si la abolladura es nueva. Con el vehículo ya
    /// destruido no hace nada: no hay cabina que abollar.
    /// </summary>
    public bool DentFromRight()
    {
        if (IsDestroyed)
        {
            return false;
        }

        bool wasDented = IsDented;

        CabinDent dent = Dent;
        if (dent != null)
        {
            dent.Apply();
        }

        CabinShake shake = Shake;
        if (shake != null)
        {
            shake.Shake(dentShakeSeconds, dentShakeMeters);
        }

        if (CabinAudioController.Instance != null)
        {
            CabinAudioController.Instance.PlayImpact();
        }

        return !wasDented;
    }

    /// <summary>
    /// Reacción 5 «Destruir vehículo» (Escenarios 3 y 5): destrucción total por aplastamiento. Devuelve
    /// true si este fue el golpe que terminó el intento.
    /// </summary>
    public bool Crush()
    {
        VehicleTerrainGuard guard = Guard;
        if (guard == null || guard.IsDestroyed)
        {
            return false;
        }

        guard.Destroy(VehicleDestructionCause.Aplastamiento);
        return true;
    }
}
