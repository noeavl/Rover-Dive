using UnityEngine;

/// <summary>
/// S5-19 — Puente provisional entre la cercanía del monstruo y la respiración asfixiante de la cabina.
/// <para>
/// <b>Es lógica provisional, no la interferencia real.</b> La HU asume que el juego ya avisa cuándo el
/// monstruo interfiere o está cerca de la cabina, pero ese aviso no existe todavía: las Reacciones 1–5
/// (S5-03/S5-04) aún no se implementan y <see cref="MonsterController"/> no implementa
/// <see cref="IEnemyReaction"/>. Este componente deriva la cercanía de forma <b>solo lectura</b> —la
/// distancia horizontal monstruo↔vehículo— y llama a <see cref="CabinAudioController.SetInterference"/>.
/// No cambia cuándo ni cómo se mueve el monstruo (Regla 4).
/// </para>
/// <para>
/// Cuando llegue el aviso definitivo de interferencia, este watcher se borra y el audio se engancha al
/// evento real sin tocar <see cref="CabinAudioController"/>.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class MonsterInterferenceWatcher : MonoBehaviour
{
    /// <summary>Radio (m) de calibración por defecto: el monstruo se considera encima de la cabina a 8 m o menos.</summary>
    public const float DefaultRadius = 8f;

    // PROVISIONAL (S5-19): el radio es un valor de calibración, no sale del GDD (Sección 12 no da
    // distancia); 8 m es la calibración del PM. Cuando llegue el aviso real de interferencia
    // (S5-03/S5-04), BORRAR este watcher y enganchar el audio a ese evento: si no, el juego tendría dos
    // definiciones de «cerca» compitiendo.
    [Tooltip("Radio (m) alrededor del vehículo dentro del cual el monstruo cuenta como «cerca de la cabina».")]
    [SerializeField] private float interferenceRadius = DefaultRadius;

    [Tooltip("Monstruo a vigilar. Vacío: se busca en la escena al evaluar.")]
    [SerializeField] private MonsterController monster;

    [Tooltip("Vehículo del jugador. Vacío: se busca en la escena al evaluar.")]
    [SerializeField] private VehicleMovementController vehicle;

    /// <summary>Radio (m) de cercanía. El borde exacto cuenta como «cerca».</summary>
    public float InterferenceRadius
    {
        get => interferenceRadius;
        set => interferenceRadius = Mathf.Max(0f, value);
    }

    /// <summary>Monstruo a vigilar (inyectable para pruebas).</summary>
    public MonsterController Monster
    {
        get => monster;
        set => monster = value;
    }

    /// <summary>Vehículo del jugador (inyectable para pruebas).</summary>
    public VehicleMovementController Vehicle
    {
        get => vehicle;
        set => vehicle = value;
    }

    private void Update()
    {
        Evaluate();
    }

    /// <summary>
    /// Compara la distancia monstruo↔vehículo con el radio y enciende o apaga la estática. Si falta el
    /// monstruo o el vehículo (nivel tutorial, escena de pruebas) apaga la estática y no lanza: el juego
    /// sigue funcionando sin audio de interferencia.
    /// </summary>
    public void Evaluate()
    {
        CabinAudioController audio = CabinAudioController.Instance;

        MonsterController currentMonster = ResolveMonster();
        VehicleMovementController currentVehicle = ResolveVehicle();

        if (currentMonster == null || currentVehicle == null)
        {
            audio?.SetInterference(false);
            audio?.SetAmbientTension(0f);   // sin monstruo no hay tensión: el ambiente vuelve a la calma
            return;
        }

        bool near = IsWithinCabin(
            currentMonster.CurrentPosition,
            currentVehicle.transform.position,
            interferenceRadius);

        audio?.SetInterference(near);

        // S5-10 (Escenario 6): el ambiente respira con la cercanía. 0 en el borde del radio y 1 encima
        // del vehículo; la interpolación la hace el controlador, aquí solo se da el objetivo.
        float distance = Vector3.Distance(
            new Vector3(currentMonster.CurrentPosition.x, 0f, currentMonster.CurrentPosition.z),
            new Vector3(currentVehicle.transform.position.x, 0f, currentVehicle.transform.position.z));
        float tension = interferenceRadius > 0f ? 1f - Mathf.Clamp01(distance / interferenceRadius) : 0f;
        audio?.SetAmbientTension(tension);
    }

    /// <summary>
    /// True si <paramref name="monster"/> está dentro de <paramref name="radius"/> de
    /// <paramref name="vehicle"/> (horizontal). El borde exacto cuenta como dentro, igual que el resto
    /// de comparaciones de área del proyecto.
    /// </summary>
    public static bool IsWithinCabin(Vector3 monster, Vector3 vehicle, float radius)
    {
        float dx = monster.x - vehicle.x;
        float dz = monster.z - vehicle.z;
        float squared = dx * dx + dz * dz;
        return squared <= radius * radius;
    }

    private MonsterController ResolveMonster()
    {
        if (monster == null)
        {
            monster = FindFirstObjectByType<MonsterController>();
        }
        return monster;
    }

    private VehicleMovementController ResolveVehicle()
    {
        if (vehicle == null)
        {
            vehicle = FindFirstObjectByType<VehicleMovementController>();
        }
        return vehicle;
    }
}