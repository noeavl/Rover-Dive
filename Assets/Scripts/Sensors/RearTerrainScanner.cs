using UnityEngine;

/// <summary>
/// Detección del Sensor Trasero (S3-08, GDD 16.8.3): abanico estrictamente trasero del vehículo,
/// desde 180° − semiángulo hasta 180° + semiángulo (0° = frente, 90° = derecha, 180° = atrás,
/// 270° = izquierda). El semiángulo por defecto es 70°, ampliado para detectar objetos cercanos a
/// las esquinas traseras del rover además de los que están directamente detrás; se limita a 90°
/// para que la cobertura nunca incluya el frente ni el lateral exacto. La curva de distancias es la
/// del Sensor Izquierdo: base circular de <see cref="LateralRange"/> (50 m) en el hemisferio
/// frontal/lateral y elipse que se acorta hasta <see cref="RearRange"/> (16 m) en el cuadrante
/// trasero, de modo que justo atrás el alcance es la distancia corta y en el borde del abanico el
/// alcance es ≈0,70 × el lateral (35.13 m con 50/16). Por cada dirección sondea el suelo hacia
/// abajo, de dentro hacia fuera de la cobertura; el primer punto sin suelo o con un desnivel igual o
/// mayor que
/// <see cref="DropThreshold"/> bajo la base del vehículo marca el borde del terreno firme (refinado
/// por bisección). Qué es firme lo decide <see cref="TerrainGround"/> (S4-05), el mismo dato que usa
/// el filo físico del mundo. Ignora los colliders del propio vehículo y los triggers. El sondeo
/// sectorial vive en <see cref="TerrainSectorScan"/>, compartido con los demás sensores
/// topográficos.
/// <para>
/// Anclaje de la elipse 50/16: <see cref="TerrainSectorScan"/> ancla la curva al eje frontal del
/// vehículo, no al eje del sector; <c>centerAngle</c> solo recorta qué direcciones se cubren. Para
/// el Trasero (<c>centerAngle = 180°</c>, semiángulo 70°) la ventana [110°, 250°] cae entera en el
/// cuadrante trasero (<c>cos &lt; 0</c>), así que la curva pedida es exacta: r(180°) = 16 m y
/// r(110°) = r(250°) ≈ 35.13 m.
/// </para>
/// <para>
/// La cobertura queda sin calibrar mientras cualquiera de los dos alcances o el semiángulo sea 0: en
/// ese estado no se sondea ni se inventa ninguna línea.
/// </para>
/// </summary>
public class RearTerrainScanner : MonoBehaviour
{
    private const float RearAngle = 180f;

    [Tooltip("Alcance (m) de la base de la curva compartida (el borde del abanico no lo alcanza: ≈0,70 × este valor). Sin calibrar mientras sea 0.")]
    [SerializeField] private float lateralRange = 50f;

    [Tooltip("Alcance (m) hacia atrás de la curva compartida (distancia corta). Sin calibrar mientras sea 0.")]
    [SerializeField] private float rearRange = 16f;

    [Tooltip("Mitad del abanico trasero (grados a cada lado del eje trasero). Sin calibrar mientras sea 0.")]
    [SerializeField, Range(0f, 90f)] private float coverageHalfAngle = 70f;

    [Tooltip("Distancia (m) desde el centro del vehículo a partir de la cual se sondea (fuera de la carrocería).")]
    [SerializeField] private float innerRadius = 2.2f;

    [Tooltip("Separación angular (grados) entre direcciones sondeadas.")]
    [SerializeField] private float angleStep = 2.5f;

    [Tooltip("Paso (m) del sondeo a lo largo de cada dirección.")]
    [SerializeField] private float radialStep = 0.5f;

    [Tooltip("Capas que cuentan como suelo.")]
    [SerializeField] private LayerMask groundLayers = ~0;

    /// <summary>Alcance lateral (m) de la curva compartida con el Sensor Izquierdo.</summary>
    public float LateralRange => lateralRange;

    /// <summary>Alcance trasero (m) de la curva compartida con el Sensor Izquierdo (distancia corta).</summary>
    public float RearRange => rearRange;

    /// <summary>Alcance (m) del abanico trasero: la base lateral de la curva.</summary>
    public float CoverageRange => lateralRange;

    /// <summary>Mitad del abanico trasero (grados a cada lado del eje trasero).</summary>
    public float CoverageHalfAngle => coverageHalfAngle;

    /// <summary>Distancia (m) desde el centro del vehículo a partir de la cual se sondea (borde interior del abanico).</summary>
    public float InnerRadius => innerRadius;

    /// <summary>Desnivel (m) que cuenta como barranco: el umbral compartido con el terreno (S4-05).</summary>
    public float DropThreshold => TerrainRulesLoader.Current.cliffDropThreshold;

    /// <summary>
    /// True si la cobertura tiene alcance lateral, alcance trasero y semiángulo distintos de 0 (la
    /// curva necesita ambos extremos para describirse).
    /// </summary>
    public bool IsConfigured => lateralRange > 0f && rearRange > 0f && coverageHalfAngle > 0f;

    /// <summary>
    /// Fija la cobertura del sensor con un alcance circular: ambos rangos de la curva toman el mismo
    /// valor y el semiángulo se limita a [0, 90] para que el abanico se quede estrictamente detrás
    /// del vehículo (cubriendo las esquinas traseras sin incluir el frente ni el lateral exacto).
    /// Sobrecarga de compatibilidad para los llamadores existentes.
    /// </summary>
    public void ConfigureCoverage(float range, float halfAngle)
    {
        float clamped = Mathf.Max(0f, range);
        lateralRange = clamped;
        rearRange = clamped;
        coverageHalfAngle = Mathf.Clamp(halfAngle, 0f, 90f);
    }

    /// <summary>
    /// Fija la cobertura del sensor con la curva compartida: alcance lateral y alcance trasero en
    /// [0, ∞) y semiángulo en [0, 90] para que el abanico se quede estrictamente detrás del vehículo.
    /// </summary>
    public void ConfigureCoverage(float lateralRange, float rearRange, float halfAngle)
    {
        this.lateralRange = Mathf.Max(0f, lateralRange);
        this.rearRange = Mathf.Max(0f, rearRange);
        coverageHalfAngle = Mathf.Clamp(halfAngle, 0f, 90f);
    }

    /// <summary>
    /// True si la dirección <paramref name="angle"/> (grados desde el frente, sentido horario) cae en
    /// el abanico trasero configurado.
    /// </summary>
    public bool IsAngleCovered(float angle)
    {
        return TerrainSectorScan.IsAngleCovered(angle, RearAngle, coverageHalfAngle);
    }

    /// <summary>
    /// Alcance (m) de la cobertura en la dirección <paramref name="angle"/>: distancia corta
    /// (<see cref="RearRange"/>) justo atrás y la elipse que crece hacia el borde del abanico; 0 fuera
    /// del abanico.
    /// </summary>
    public float CoverageRadius(float angle)
    {
        if (!IsConfigured)
        {
            return 0f;
        }

        return TerrainSectorScan.CoverageRadius(angle, RearAngle, coverageHalfAngle, lateralRange, rearRange);
    }

    /// <summary>True si el punto (espacio local del vehículo) está dentro de la cobertura trasera.</summary>
    public bool IsInCoverage(Vector3 localPoint)
    {
        if (!IsConfigured)
        {
            return false;
        }

        return TerrainSectorScan.IsInCoverage(
            localPoint,
            innerRadius,
            RearAngle,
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
    /// Sondea toda la cobertura trasera y devuelve el borde del terreno firme en cada dirección. Sin
    /// cobertura configurada devuelve un escaneo vacío (no una muestra falsa). Conserva el paso
    /// angular mínimo de 2° del Trasero (el valor por defecto es 2,5°).
    /// </summary>
    public TerrainEdgeScan Scan()
    {
        if (!IsConfigured)
        {
            return new TerrainEdgeScan(new float[0], new float[0], new float[0]);
        }

        return TerrainSectorScan.Scan(
            transform,
            RearAngle,
            coverageHalfAngle,
            lateralRange,
            rearRange,
            innerRadius,
            Mathf.Max(2f, angleStep),
            radialStep,
            groundLayers);
    }
}
