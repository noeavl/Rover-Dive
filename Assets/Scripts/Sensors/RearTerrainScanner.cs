using UnityEngine;

/// <summary>
/// Detección del Sensor Trasero (S3-08, GDD 16.8.3): abanico estrictamente trasero del vehículo,
/// desde 180° − semiángulo hasta 180° + semiángulo (0° = frente, 90° = derecha, 180° = atrás,
/// 270° = izquierda). El semiángulo se limita a 90° para que la cobertura nunca incluya el frente.
/// Por cada dirección sondea el suelo hacia abajo, de dentro hacia fuera de la cobertura; el primer
/// punto sin suelo o con un desnivel mayor que <see cref="dropThreshold"/> bajo la base del vehículo
/// marca el borde del terreno firme (refinado por bisección). Ignora los colliders del propio
/// vehículo y los triggers. La cobertura queda sin calibrar mientras el alcance o el semiángulo
/// sean 0: en ese estado no se sondea ni se inventa ninguna línea.
/// </summary>
public class RearTerrainScanner : MonoBehaviour
{
    private const int RefineIterations = 6;
    private const float RearAngle = 180f;

    [Tooltip("Alcance (m) del abanico trasero. Sin calibrar mientras sea 0.")]
    [SerializeField] private float coverageRange = 0f;

    [Tooltip("Mitad del abanico trasero (grados a cada lado del eje trasero). Sin calibrar mientras sea 0.")]
    [SerializeField, Range(0f, 90f)] private float coverageHalfAngle = 0f;

    [Tooltip("Distancia (m) desde el centro del vehículo a partir de la cual se sondea (fuera de la carrocería).")]
    [SerializeField] private float innerRadius = 2.2f;

    [Tooltip("Separación angular (grados) entre direcciones sondeadas.")]
    [SerializeField] private float angleStep = 5f;

    [Tooltip("Paso (m) del sondeo a lo largo de cada dirección.")]
    [SerializeField] private float radialStep = 0.5f;

    [Tooltip("Desnivel (m) bajo la base del vehículo a partir del cual el suelo deja de ser firme (barranco).")]
    [SerializeField] private float dropThreshold = 0.75f;

    [Tooltip("Altura (m) sobre la base del vehículo desde la que se sondea el suelo.")]
    [SerializeField] private float probeHeight = 3f;

    [Tooltip("Profundidad (m) bajo la base del vehículo que alcanza el sondeo.")]
    [SerializeField] private float probeDepth = 30f;

    [Tooltip("Capas que cuentan como suelo.")]
    [SerializeField] private LayerMask groundLayers = ~0;

    /// <summary>Alcance (m) del abanico trasero.</summary>
    public float CoverageRange => coverageRange;

    /// <summary>Mitad del abanico trasero (grados a cada lado del eje trasero).</summary>
    public float CoverageHalfAngle => coverageHalfAngle;

    /// <summary>True si la cobertura tiene alcance y semiángulo distintos de 0.</summary>
    public bool IsConfigured => coverageRange > 0f && coverageHalfAngle > 0f;

    /// <summary>
    /// Fija la cobertura del sensor: alcance en [0, ∞) y semiángulo en [0, 90] para que el abanico se
    /// quede estrictamente detrás del vehículo. El valor real queda pendiente de calibración.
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
    /// True si hay suelo firme en (<paramref name="localX"/>, <paramref name="localZ"/>) del vehículo:
    /// existe suelo y no está más de <see cref="dropThreshold"/> por debajo de la base del vehículo.
    /// </summary>
    public bool IsFirmGround(float localX, float localZ)
    {
        float baseY = transform.position.y;
        Vector3 origin = transform.TransformPoint(new Vector3(localX, 0f, localZ));
        origin.y = baseY + probeHeight;

        RaycastHit[] hits = Physics.RaycastAll(
            origin,
            Vector3.down,
            probeHeight + probeDepth,
            groundLayers,
            QueryTriggerInteraction.Ignore);

        float nearest = float.PositiveInfinity;
        float groundY = float.NegativeInfinity;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null || hit.collider.transform.IsChildOf(transform) || hit.distance >= nearest)
            {
                continue;
            }

            nearest = hit.distance;
            groundY = hit.point.y;
        }

        return !float.IsPositiveInfinity(nearest) && groundY >= baseY - dropThreshold;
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
        for (int i = 0; i < count; i++)
        {
            angles[i] = Mathf.Min(end, start + i * step);
            coverage[i] = CoverageRadius(angles[i]);
            edges[i] = FindEdge(angles[i], coverage[i]);
        }

        return new TerrainEdgeScan(angles, coverage, edges);
    }

    private float FindEdge(float angle, float maxRadius)
    {
        if (maxRadius < innerRadius)
        {
            return float.NaN;
        }

        float radians = angle * Mathf.Deg2Rad;
        var direction = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
        if (!IsFirm(direction, innerRadius))
        {
            return innerRadius;
        }

        float step = Mathf.Max(0.05f, radialStep);
        float lastFirm = innerRadius;
        while (lastFirm < maxRadius)
        {
            float next = Mathf.Min(maxRadius, lastFirm + step);
            if (!IsFirm(direction, next))
            {
                return Refine(direction, lastFirm, next);
            }

            lastFirm = next;
        }

        return float.NaN;
    }

    private float Refine(Vector2 direction, float firm, float notFirm)
    {
        for (int i = 0; i < RefineIterations; i++)
        {
            float middle = (firm + notFirm) * 0.5f;
            if (IsFirm(direction, middle))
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

    private bool IsFirm(Vector2 direction, float radius)
    {
        return IsFirmGround(direction.x * radius, direction.y * radius);
    }
}
