using UnityEngine;

/// <summary>
/// Coordinador de los cuatro sensores base del vehículo (GDD 16.8.3).
/// Garantiza que todos los componentes existan en su GameObject y carga la configuración
/// independiente de cada sensor mediante <see cref="SensorConfigLoader"/>.
/// </summary>
public class VehicleSensorController : MonoBehaviour
{
    /// <summary>Sensor lateral izquierdo del vehículo.</summary>
    public LeftSensor LeftSensor { get; private set; }

    /// <summary>Sensor frontal direccional del vehículo.</summary>
    public FrontSensor FrontSensor { get; private set; }

    /// <summary>Sensor lateral derecho del vehículo.</summary>
    public RightSensor RightSensor { get; private set; }

    /// <summary>Sensor trasero de proximidad del vehículo.</summary>
    public RearSensor RearSensor { get; private set; }

    // Estado de ejecución, no dato de autoría: lo gobierna VehiclePowerController y nunca se serializa.
    private bool sensorsEnabled = true;

    /// <summary>
    /// Permite o suprime el funcionamiento de los cuatro sensores (S4-02). Con energía 0 el GDD 16.8.1
    /// los deshabilita por completo: <see cref="TickSensors"/> deja de avanzar los escaneos.
    /// Cancelar lo que estuviera en curso es responsabilidad de quien apaga, vía
    /// <see cref="CancelAllScans"/>.
    /// </summary>
    public bool SensorsEnabled
    {
        get => sensorsEnabled;
        set => sensorsEnabled = value;
    }

    /// <summary>
    /// Asegura que los cuatro componentes de sensor existan en este GameObject y los cachea.
    /// No carga configuración: eso ocurre en <see cref="Start"/> o en <see cref="Initialize"/>.
    /// </summary>
    private void Awake()
    {
        EnsureSensorComponents();
    }

    /// <summary>
    /// Carga la configuración estándar de <c>StreamingAssets</c> para los cuatro sensores.
    /// </summary>
    private void Start()
    {
        Initialize();
    }

    /// <summary>
    /// Avanza los escaneos activos con el tiempo de juego, de modo que un escaneo sigue
    /// corriendo aunque el jugador salga de la pantalla del sensor (S3-03, Escenario 4).
    /// </summary>
    private void Update()
    {
        TickSensors(Time.deltaTime);
    }

    /// <summary>
    /// Avanza <paramref name="deltaTime"/> segundos el escaneo activo de cada sensor.
    /// No hace nada con tiempos no positivos ni con sensores en reposo.
    /// </summary>
    public void TickSensors(float deltaTime)
    {
        if (deltaTime <= 0f || !sensorsEnabled)
        {
            return;
        }

        TickSensor(LeftSensor, deltaTime);
        TickSensor(FrontSensor, deltaTime);
        TickSensor(RightSensor, deltaTime);
        TickSensor(RearSensor, deltaTime);
    }

    private static void TickSensor(SensorBase sensor, float deltaTime)
    {
        if (sensor != null)
        {
            sensor.Tick(deltaTime);
        }
    }

    /// <summary>
    /// (Re)asigna los componentes de sensor e inicializa cada uno con su propia configuración,
    /// cargada de forma independiente desde <paramref name="configDirectory"/>.
    /// Es seguro invocarlo varias veces.
    /// </summary>
    /// <param name="configDirectory">
    /// Directorio alternativo de configuración; <c>null</c> usa la ruta estándar de StreamingAssets.
    /// </param>
    public void Initialize(string configDirectory = null)
    {
        EnsureSensorComponents();

        LeftSensor.Initialize(SensorConfigLoader.LoadConfig(LeftSensor.Type, configDirectory));
        FrontSensor.Initialize(SensorConfigLoader.LoadConfig(FrontSensor.Type, configDirectory));
        RightSensor.Initialize(SensorConfigLoader.LoadConfig(RightSensor.Type, configDirectory));
        RearSensor.Initialize(SensorConfigLoader.LoadConfig(RearSensor.Type, configDirectory));
    }

    /// <summary>
    /// Cancela el escaneo en curso de los cuatro sensores y los devuelve a reposo (S4-02: el apagado
    /// por energía 0 no deja ningún sensor a medias). Es seguro invocarlo con los sensores inactivos.
    /// </summary>
    public void CancelAllScans()
    {
        CancelScan(LeftSensor);
        CancelScan(FrontSensor);
        CancelScan(RightSensor);
        CancelScan(RearSensor);
    }

    private static void CancelScan(SensorBase sensor)
    {
        if (sensor != null)
        {
            sensor.CancelScan();
        }
    }

    /// <summary>
    /// Retorna el sensor correspondiente al tipo indicado, o <c>null</c> si el tipo no es válido.
    /// </summary>
    public SensorBase GetSensor(SensorType type)
    {
        switch (type)
        {
            case SensorType.Izquierdo:
                return LeftSensor;
            case SensorType.Frente:
                return FrontSensor;
            case SensorType.Derecho:
                return RightSensor;
            case SensorType.Trasero:
                return RearSensor;
            default:
                return null;
        }
    }

    /// <summary>
    /// Obtiene o agrega los cuatro componentes de sensor en este GameObject y los cachea.
    /// </summary>
    private void EnsureSensorComponents()
    {
        LeftSensor = GetOrAddSensor(LeftSensor);
        FrontSensor = GetOrAddSensor(FrontSensor);
        RightSensor = GetOrAddSensor(RightSensor);
        RearSensor = GetOrAddSensor(RearSensor);
    }

    /// <summary>
    /// Retorna el componente cacheado si sigue existiendo o, en su defecto, el del
    /// GameObject (agregándolo cuando no existe todavía).
    /// </summary>
    private T GetOrAddSensor<T>(T cached) where T : SensorBase
    {
        if (cached != null)
        {
            return cached;
        }

        T sensor = GetComponent<T>();
        if (sensor == null)
        {
            sensor = gameObject.AddComponent<T>();
        }

        return sensor;
    }
}
