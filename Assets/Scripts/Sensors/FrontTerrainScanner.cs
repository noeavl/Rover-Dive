using UnityEngine;

/// <summary>
/// Detección del Sensor Frente (S3-04/S3-05, GDD 16.8.3): cono estrictamente frontal del vehículo,
/// desde −semiángulo hasta +semiángulo alrededor del eje frontal (0° = frente, 90° = derecha,
/// 180° = atrás, 270° = izquierda). El semiángulo por defecto es 30°; se limita a 90° para que la
/// cobertura nunca invada los laterales exactos ni la parte trasera. Por cada dirección sondea el
/// suelo hacia abajo, de fuera de la carrocería hacia afuera del cono; el primer punto sin suelo o
/// con un desnivel igual o mayor que <see cref="DropThreshold"/> bajo la base del vehículo marca el
/// borde del terreno firme (refinado por bisección). Qué es firme lo decide <see cref="TerrainGround"/>
/// (S4-05), el mismo dato que usa el filo físico del mundo. Ignora los colliders del propio vehículo
/// y los triggers; el sondeo sectorial compartido vive en <see cref="TerrainSectorScan"/>.
/// <para>
/// Anclaje de la elipse 50/16: <see cref="TerrainSectorScan"/> ancla la curva al eje frontal del
/// vehículo, no al eje del sector. Con <c>centerAngle = 0°</c> y un semiángulo de hasta 30°, toda la
/// ventana cae en el hemisferio frontal (<c>cos ≥ 0</c>), así que el radio efectivo dentro del cono
/// es siempre <see cref="LateralRange"/> (50 m) y <see cref="RearRange"/> no interviene en la
/// cobertura. El campo y la sobrecarga de tres argumentos se conservan por fidelidad a la curva
/// compartida de los sensores y para futuras calibraciones del frente.
/// </para>
/// <para>
/// La cobertura queda sin calibrar mientras el alcance o el semiángulo sean 0: en ese estado no se
/// sondea ni se inventa ninguna línea. La rejilla de <see cref="Scan"/> empieza en
/// <c>−coverageHalfAngle</c> (con el valor por defecto, −30°: ángulo negativo intencional, sin
/// normalizar a [0, 360)) y avanza hasta <c>+coverageHalfAngle</c>.
/// </para>
/// </summary>
public class FrontTerrainScanner : MonoBehaviour
{
    private const float FrontAngle = 0f;

    [Tooltip("Alcance (m) del cono frontal. Sin calibrar mientras sea 0.")]
    [SerializeField] private float lateralRange = 50f;

    [Tooltip("Alcance (m) hacia atrás (distancia corta de la curva compartida). No interviene en el cono frontal.")]
    [SerializeField] private float rearRange = 16f;

    [Tooltip("Mitad del cono frontal (grados a cada lado del frente). Sin calibrar mientras sea 0.")]
    [SerializeField, Range(0f, 90f)] private float coverageHalfAngle = 30f;

    [Tooltip("Distancia (m) desde el centro del vehículo a partir de la cual se sondea (fuera de la carrocería).")]
    [SerializeField] private float innerRadius = 2.2f;

    [Tooltip("Separación angular (grados) entre direcciones sondeadas.")]
    [SerializeField] private float angleStep = 2.5f;

    [Tooltip("Paso (m) del sondeo a lo largo de cada dirección.")]
    [SerializeField] private float radialStep = 0.5f;

    [Tooltip("Capas que cuentan como suelo.")]
    [SerializeField] private LayerMask groundLayers = ~0;

    /// <summary>Alcance (m) del cono frontal.</summary>
    public float LateralRange => lateralRange;

    /// <summary>Alcance (m) hacia atrás de la curva compartida; fuera de la cobertura frontal.</summary>
    public float RearRange => rearRange;

    /// <summary>Mitad del cono frontal (grados a cada lado del frente).</summary>
    public float CoverageHalfAngle => coverageHalfAngle;

    /// <summary>Distancia (m) desde el centro del vehículo a partir de la cual se sondea (borde interior del cono).</summary>
    public float InnerRadius => innerRadius;

    /// <summary>Alcance (m) efectivo de la cobertura frontal.</summary>
    public float CoverageRange => lateralRange;

    /// <summary>Desnivel (m) que cuenta como barranco: el umbral compartido con el terreno (S4-05).</summary>
    public float DropThreshold => TerrainRulesLoader.Current.cliffDropThreshold;

    /// <summary>
    /// True si la cobertura frontal tiene alcance y semiángulo distintos de 0. El alcance trasero
    /// no interviene en el cono frontal (ver el anclaje de la elipse), así que un <c>rearRange</c>
    /// en 0 no descalibra el sensor.
    /// </summary>
    public bool IsConfigured => lateralRange > 0f && coverageHalfAngle > 0f;

    /// <summary>
    /// Fija la cobertura del sensor con un alcance circular: ambos rangos toman el mismo valor y el
    /// semiángulo se limita a [0, 90] para que el cono quede estrictamente en el frente. El valor
    /// real queda pendiente de calibración.
    /// </summary>
    public void ConfigureCoverage(float range, float halfAngle)
    {
        float clamped = Mathf.Max(0f, range);
        lateralRange = clamped;
        rearRange = clamped;
        coverageHalfAngle = Mathf.Clamp(halfAngle, 0f, 90f);
    }

    /// <summary>
    /// Fija la cobertura del sensor: rangos en [0, ∞) y semiángulo en [0, 90] para que el cono se
    /// quede en el frente del vehículo sin incluir los laterales exactos ni la parte trasera. El
    /// valor real queda pendiente de calibración.
    /// </summary>
    public void ConfigureCoverage(float lateralRange, float rearRange, float halfAngle)
    {
        this.lateralRange = Mathf.Max(0f, lateralRange);
        this.rearRange = Mathf.Max(0f, rearRange);
        coverageHalfAngle = Mathf.Clamp(halfAngle, 0f, 90f);
    }

    /// <summary>
    /// True si la dirección <paramref name="angle"/> (grados desde el frente, sentido horario) cae en
    /// el cono frontal configurado.
    /// </summary>
    public bool IsAngleCovered(float angle)
    {
        return TerrainSectorScan.IsAngleCovered(angle, FrontAngle, coverageHalfAngle);
    }

    /// <summary>
    /// Alcance (m) de la cobertura en la dirección <paramref name="angle"/>; 0 fuera del cono. Al
    /// estar toda la ventana en el hemisferio frontal, el radio es <see cref="LateralRange"/>.
    /// </summary>
    public float CoverageRadius(float angle)
    {
        return TerrainSectorScan.CoverageRadius(angle, FrontAngle, coverageHalfAngle, lateralRange, rearRange);
    }

    /// <summary>True si el punto (espacio local del vehículo) está dentro de la cobertura frontal.</summary>
    public bool IsInCoverage(Vector3 localPoint)
    {
        return TerrainSectorScan.IsInCoverage(
            localPoint,
            innerRadius,
            FrontAngle,
            coverageHalfAngle,
            lateralRange,
            rearRange);
    }

    /// <summary>
    /// True si hay suelo firme en (<paramref name="localX"/>, <paramref name="localZ"/>) del vehículo.
    /// Delega en el único definidor del terreno (<see cref="TerrainGround"/>, S4-05): existe suelo y su
    /// desnivel bajo la base del vehículo es menor que el umbral de barranco compartido.
    /// </summary>
    public bool IsFirmGround(float localX, float localZ)
    {
        return TerrainGround.IsFirmGround(transform, localX, localZ, groundLayers);
    }

    /// <summary>
    /// Sondea toda la cobertura frontal y devuelve el borde del terreno firme en cada dirección.
    /// Sin cobertura configurada devuelve un escaneo vacío (no una muestra falsa en 0°).
    /// </summary>
    public TerrainEdgeScan Scan()
    {
        if (!IsConfigured)
        {
            return new TerrainEdgeScan(new float[0], new float[0], new float[0]);
        }

        return TerrainSectorScan.Scan(
            transform,
            FrontAngle,
            coverageHalfAngle,
            lateralRange,
            rearRange,
            innerRadius,
            angleStep,
            radialStep,
            groundLayers);
    }
}
