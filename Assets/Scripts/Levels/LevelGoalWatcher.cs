using UnityEngine;

/// <summary>
/// Vigía de llegada de un nivel (GDD 17.3): cada frame pregunta a su <see cref="LevelDefinition"/> si el
/// vehículo entró en el radio de 20 m de alguna meta. Lo instala <see cref="LevelSession"/> al cargar el
/// nivel, con el transform del vehículo; sin nivel o sin vehículo no hace nada.
/// <para>
/// No sustituye la caja de la meta: el sondeo del terreno, los sensores y el piloto de pruebas siguen
/// usando <see cref="LevelDefinition.IsInsideAnyGoal"/>. El vigía solo añade la llegada por radio.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public sealed class LevelGoalWatcher : MonoBehaviour
{
    private LevelDefinition level;
    private Transform vehicle;

    /// <summary>Nivel vigilado.</summary>
    public LevelDefinition Level => level;

    /// <summary>Vehículo cuyo avance se vigila.</summary>
    public Transform Vehicle => vehicle;

    /// <summary>
    /// Engancha (o reusa) el vigía en la raíz del nivel y lo apunta al vehículo. Sin nivel crea un objeto
    /// suelto, para que las pruebas de «sin nivel no hace nada» no dependan de una escena.
    /// </summary>
    public static LevelGoalWatcher Attach(LevelDefinition level, Transform vehicle)
    {
        LevelGoalWatcher watcher = level != null ? level.GetComponent<LevelGoalWatcher>() : null;
        if (watcher == null)
        {
            GameObject host = level != null ? level.gameObject : new GameObject("LevelGoalWatcher");
            watcher = host.GetComponent<LevelGoalWatcher>();
            if (watcher == null)
            {
                watcher = host.AddComponent<LevelGoalWatcher>();
            }
        }

        watcher.level = level;
        watcher.vehicle = vehicle;
        return watcher;
    }

    /// <summary>Comprueba la llegada una vez. Público para poder probarlo sin el bucle de juego.</summary>
    public void Poll()
    {
        if (level == null || vehicle == null)
        {
            return;
        }

        level.CheckGoalReached(vehicle.position);
    }

    private void Update()
    {
        Poll();
    }
}