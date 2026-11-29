using UnityEngine;

/// <summary>
/// Detección del Sensor Trasero (S3-08, GDD 16.8.3): abanico estrictamente trasero del vehículo,
/// desde 180° − semiángulo hasta 180° + semiángulo (0° = frente, 90° = derecha, 180° = atrás,
/// 270° = izquierda). El semiángulo por defecto es 70°, ampliado para detectar objetos cercanos a
/// las esquinas traseras del rover además de los que están directamente detrás; se limita a 90°
/// para que la cobertura nunca incluya el frente ni el lateral exacto. Por cada dirección sondea el
/// suelo hacia abajo, de dentro hacia fuera de la cobertura; el primer punto sin suelo o con un
/// desnivel igual o mayor que <see cref="DropThreshold"/> bajo la base del vehículo marca el borde
/// del terreno firme (refinado por bisección). Qué es firme lo decide <see cref="TerrainGround"/>
/// (S4-05), el mismo dato que usa el filo físico del mundo. Ignora los colliders del propio
/// vehículo y los triggers. La cobertura queda sin calibrar mientras el alcance o el semiángulo
/// sean 0: en ese estado no se sondea ni se inventa ninguna línea.
/// </summary>
public class RearTerrainScanner : MonoBehaviour
{
    private const int RefineIterations = 6;
    private const float RearAngle = 180f;

    [Tooltip("Alcance (m) del abanico trasero. Sin calibrar mientras sea 0.")]
    [SerializeField] private float coverageRange = 125f;

    [Tooltip("Mitad del abanico trasero (grados a cada lado del eje trasero). Sin calibrar mientras sea 0.")]
    [SerializeField, Range(0f, 90f)] private float coverageHalfAngle = 70f;

    [Tooltip("Distancia (m) desde el centro del vehículo a partir de la cual se sondea (fuera de la carrocería).")]
    [SerializeField] private float innerRadius = 2.2f;

    [Tooltip("Separación angular (grados) entre direcciones sondeadas.")]
    [SerializeField] private float angleStep = 5f;

    [Tooltip("Paso (m) del sondeo a lo largo de cada dirección.")]
    [SerializeField] private float radialStep = 0.5f;

    [Tooltip("Capas que cuentan como suelo.")]
    [SerializeField] private LayerMask groundLayers = ~0;

    /// <summary>Alcance (m) del abanico trasero.</summary>
    public float CoverageRange => coverageRange;

    /// <summary>Mitad del abanico trasero (grados a cada lado del eje trasero).</summary>
    public float CoverageHalfAngle => coverageHalfAngle;

    /// <summary>Distancia (m) desde el centro del vehículo a partir de la cual se sondea (borde interior del abanico).</summary>
    public float InnerRadius => innerRadius;

    /// <summary>Desnivel (m) que cuenta como barranco: el umbral compartido con el terreno (S4-05).</summary>
    public float DropThreshold => TerrainRulesLoader.Current.cliffDropThreshold;

    /// <summary>True si la cobertura tiene alcance y semiángulo distintos de 0.</summary>
    public bool IsConfigured => coverageRange > 0f && coverageHalfAngle > 0f;

    /// <summary>
    /// Fija la cobertura del sensor: alcance en [0, ∞) y semiángulo en [0, 90] para que el abanico se
    /// quede estrictamente detrás del vehículo (cubriendo las esquinas traseras sin incluir el frente
    /// ni el lateral exacto). El valor real queda pendiente de calibración.
    /// </summary>
    public void ConfigureCoverage(float range, float halfAngle)
    {
        coverageRange = Mathf.Max(0f, range);
        coverageHalfAngle = Mathf.Clamp(halfAngle, 0f, 90f);
    }

    /// <summary>
    /// True si la dirección <paramref name="angle"/> (grados desde el frente, sentido horario) cae en
    /// el abanico trasero configurado.
    /// </summary>
    public bool IsAngleCovered(float angle)
    {
        float delta = Mathf.Abs(Mathf.DeltaAngle(Mathf.Repeat(angle, 360f), RearAngle));
        return delta <= coverageHalfAngle + 1e-3f;
    }

    /// <summary>Alcance (m) de la cobertura en la dirección <paramref name="angle"/>; 0 fuera del abanico.</summary>
    public float CoverageRadius(float angle)
    {
        if (!IsConfigured)
        {
            return 0f;
        }

        return IsAngleCovered(angle) ? coverageRange : 0f;
    }

    /// <summary>True si el punto (espacio local del vehículo) está dentro de la cobertura trasera.</summary>
    public bool IsInCoverage(Vector3 localPoint)
    {
        if (!IsConfigured)
        {
            return false;
        }

        var flat = new Vector2(localPoint.x, localPoint.z);
        float distance = flat.magnitude;
        if (distance < innerRadius || distance > coverageRange)
        {
            return false;
        }

        float angle = Mathf.Atan2(flat.x, flat.y) * Mathf.Rad2Deg;
        return IsAngleCovered(angle);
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

    /// <summary>Sondea toda la cobertura trasera y devuelve el borde del terreno firme en cada dirección.</summary>
    public TerrainEdgeScan Scan()
    {
        if (!IsConfigured)
        {
            return new TerrainEdgeScan(new float[0], new float[0], new float[0]);
        }

        float start = RearAngle - coverageHalfAngle;
        float end = RearAngle + coverageHalfAngle;
        float step = Mathf.Max(2f, angleStep);
        int count = Mathf.FloorToInt((end - start) / step + 1e-4f) + 1;

        var angles = new float[count];
        var coverage = new float[count];
        var edges = new float[count];
        var kinds = new TerrainKind[count];
        for (int i = 0; i < count; i++)
        {
            angles[i] = Mathf.Min(end, start + i * step);
            coverage[i] = CoverageRadius(angles[i]);
            edges[i] = FindEdge(angles[i], coverage[i]);
            kinds[i] = ClassifyAt(angles[i], edges[i]);
        }

        return new TerrainEdgeScan(angles, coverage, edges, innerRadius, kinds);
    }

    private float FindEdge(float angle, float maxRadius)
    {
        if (maxRadius < innerRadius)
        {
            return float.NaN;
        }

        float radians = angle * Mathf.Deg2Rad;
        var direction = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
        if (!IsFirmDetailed(direction, innerRadius))
        {
            return innerRadius;
        }

        float step = Mathf.Max(0.05f, radialStep);
        float lastFirm = innerRadius;
        while (lastFirm < maxRadius)
        {
            float next = Mathf.Min(maxRadius, lastFirm + step);
            if (!IsFirmDetailed(direction, next))
            {
                return Refine(direction, lastFirm, next);
            }

            lastFirm = next;
        }

        return float.NaN;
    }

    private TerrainKind ClassifyAt(float angle, float edgeDistance)
    {
        if (float.IsNaN(edgeDistance))
        {
            return TerrainKind.Firm;
        }
        float radians = angle * Mathf.Deg2Rad;
        var direction = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
        // Clasifica justo más allá del borde (donde el terreno deja de ser firme).
        float probe = edgeDistance + 0.1f;
        return TerrainGround.ClassifyDetailed(transform, direction.x * probe, direction.y * probe, groundLayers, null);
    }

    private bool IsFirmDetailed(Vector2 direction, float radius)
    {
        return TerrainGround.ClassifyDetailed(transform, direction.x * radius, direction.y * radius, groundLayers, null) == TerrainKind.Firm;
    }

    private float Refine(Vector2 direction, float firm, float notFirm)
    {
        for (int i = 0; i < RefineIterations; i++)
        {
            float middle = (firm + notFirm) * 0.5f;
            if (IsFirmDetailed(direction, middle))
            {
                firm = middle;
            }
            else
            {
                notFirm = middle;
            }
        }

        return (firm + notFirm) * 0.5f;
    }
}
