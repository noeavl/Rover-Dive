using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Resultado genérico de un escaneo de terreno (Sensor Izquierdo S3-06 / Sensor Trasero S3-08): por
/// cada dirección cubierta, el alcance de la cobertura y la distancia al borde del terreno firme
/// (NaN si no hay borde dentro de la cobertura). Los puntos se expresan en el plano del vehículo:
/// x = derecha, y = adelante (metros).
/// </summary>
public sealed class TerrainEdgeScan
{
    private readonly float[] angles;
    private readonly float[] coverageRadii;
    private readonly float[] edgeDistances;
    private readonly List<KeyValuePair<Vector2, Vector2>> contour = new List<KeyValuePair<Vector2, Vector2>>();

    /// <summary>Segmentos de la única cota que se conserva: la de la orilla más cercana.</summary>
    private readonly List<KeyValuePair<Vector2, Vector2>> nearestContour = new List<KeyValuePair<Vector2, Vector2>>();

    public TerrainEdgeScan(float[] angles, float[] coverageRadii, float[] edgeDistances)
    {
        this.angles = angles;
        this.coverageRadii = coverageRadii;
        this.edgeDistances = edgeDistances;

        // Agrupa las muestras con borde en cadenas contiguas (una por cada caída/desnivel).
        var chains = new List<List<int>>();
        var chain = new List<int>();
        for (int i = 0; i < SampleCount; i++)
        {
            if (HasEdgeAt(i))
            {
                chain.Add(i);
                continue;
            }

            if (chain.Count > 0)
            {
                chains.Add(chain);
                chain = new List<int>();
            }
        }

        if (chain.Count > 0)
        {
            chains.Add(chain);
        }

        ContourChainCount = chains.Count;

        EdgeSampleCount = 0;
        for (int i = 0; i < SampleCount; i++)
        {
            if (HasEdgeAt(i))
            {
                EdgeSampleCount++;
            }
        }

        // Reparte los segmentos de cada cadena y conserva la cota de la orilla más cercana
        // (criterio S3-08/S4-10: "una sola línea en la orilla más cercana", fiel a la «única cota»
        // del GDD 16.8.3). Con una sola caída, nearestContour == contour.
        float nearestChainDistance = float.PositiveInfinity;
        foreach (List<int> samples in chains)
        {
            float chainMinDistance = float.PositiveInfinity;
            for (int k = 0; k < samples.Count; k++)
            {
                float distance = edgeDistances[samples[k]];
                if (distance < chainMinDistance)
                {
                    chainMinDistance = distance;
                }
            }

            for (int k = 0; k + 1 < samples.Count; k++)
            {
                var segment = new KeyValuePair<Vector2, Vector2>(
                    GetEdgePoint(samples[k]),
                    GetEdgePoint(samples[k + 1]));
                contour.Add(segment);
            }

            if (chainMinDistance < nearestChainDistance)
            {
                nearestChainDistance = chainMinDistance;
                nearestContour.Clear();
                for (int k = 0; k + 1 < samples.Count; k++)
                {
                    nearestContour.Add(new KeyValuePair<Vector2, Vector2>(
                        GetEdgePoint(samples[k]),
                        GetEdgePoint(samples[k + 1])));
                }
            }
        }
    }

    /// <summary>Cantidad de direcciones sondeadas.</summary>
    public int SampleCount => angles.Length;

    /// <summary>Cantidad de direcciones en las que se encontró el borde del terreno firme.</summary>
    public int EdgeSampleCount { get; }

    /// <summary>True si hay borde de terreno firme dentro de la cobertura.</summary>
    public bool HasEdge => EdgeSampleCount > 0;

    /// <summary>Tramos continuos de la línea de terreno firme.</summary>
    public int ContourChainCount { get; }

    /// <summary>Segmentos de la línea de terreno firme (puntos consecutivos con borde).</summary>
    public IReadOnlyList<KeyValuePair<Vector2, Vector2>> ContourSegments => contour;

    /// <summary>
    /// Segmentos de la única cota que se dibuja: la de la orilla más cercana. Con una sola caída en
    /// la cobertura es idéntica a <see cref="ContourSegments"/>; con dos caídas desconectadas solo
    /// conserva la cadena más próxima al vehículo (criterio S3-08: «una sola línea en la orilla más
    /// cercana», fiel a la «única cota» del GDD 16.8.3).
    /// </summary>
    public IReadOnlyList<KeyValuePair<Vector2, Vector2>> NearestContourSegments => nearestContour;

    /// <summary>Ángulo (grados desde el frente, en sentido horario) de la muestra <paramref name="index"/>.</summary>
    public float GetAngle(int index) => angles[index];

    /// <summary>Alcance (m) de la cobertura en la muestra <paramref name="index"/>.</summary>
    public float GetCoverageRadius(int index) => coverageRadii[index];

    /// <summary>Distancia (m) al borde del terreno firme, o NaN si no hay borde.</summary>
    public float GetEdgeDistance(int index) => edgeDistances[index];

    /// <summary>True si en la muestra <paramref name="index"/> se encontró borde.</summary>
    public bool HasEdgeAt(int index) => !float.IsNaN(edgeDistances[index]);

    /// <summary>Punto del límite de la cobertura en la muestra <paramref name="index"/>.</summary>
    public Vector2 GetCoveragePoint(int index) => Polar(angles[index], coverageRadii[index]);

    /// <summary>Punto del borde del terreno firme en la muestra <paramref name="index"/>.</summary>
    public Vector2 GetEdgePoint(int index) => Polar(angles[index], edgeDistances[index]);

    private static Vector2 Polar(float angle, float radius)
    {
        float radians = angle * Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians)) * radius;
    }
}

/// <summary>
/// Detección del Sensor Izquierdo (S3-06, GDD 16.8.3): cubre el suelo de los laterales a distancia
/// media y una distancia corta hacia atrás, con un recorte en «V» que excluye toda la parte delantera.
/// Por cada dirección cubierta sondea el suelo hacia abajo, desde fuera de la carrocería hacia afuera;
/// el primer punto sin suelo o con un desnivel mayor que <see cref="DropThreshold"/> bajo la base del
/// vehículo marca el borde del terreno firme (refinado por bisección). Ignora los colliders del propio
/// vehículo y los triggers.
/// </summary>
public class LateralTerrainScanner : MonoBehaviour
{
    private const int RefineIterations = 6;

    [Tooltip("Alcance (m) hacia los laterales (distancia media).")]
    [SerializeField] private float lateralRange = 25f;

    [Tooltip("Alcance (m) hacia atrás (distancia corta).")]
    [SerializeField] private float rearRange = 8f;

    [Tooltip("Mitad del recorte en «V» frontal (grados a cada lado del frente) que el sensor no cubre.")]
    [SerializeField, Range(0f, 89f)] private float frontExclusionHalfAngle = 45f;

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

    /// <summary>Alcance lateral (m).</summary>
    public float LateralRange => lateralRange;

    /// <summary>Alcance trasero (m).</summary>
    public float RearRange => rearRange;

    /// <summary>Mitad del recorte frontal (grados).</summary>
    public float FrontExclusionHalfAngle => frontExclusionHalfAngle;

    /// <summary>Desnivel (m) que cuenta como barranco.</summary>
    public float DropThreshold => dropThreshold;

    /// <summary>True si la dirección <paramref name="angle"/> (grados desde el frente, horario) está cubierta.</summary>
    public bool IsAngleCovered(float angle)
    {
        angle = Mathf.Repeat(angle, 360f);
        return angle >= frontExclusionHalfAngle - 1e-3f && angle <= 360f - frontExclusionHalfAngle + 1e-3f;
    }

    /// <summary>
    /// Alcance (m) de la cobertura en la dirección <paramref name="angle"/>: distancia media hacia los
    /// laterales y elipse que se acorta hasta la distancia trasera; 0 dentro del recorte frontal.
    /// </summary>
    public float CoverageRadius(float angle)
    {
        if (!IsAngleCovered(angle))
        {
            return 0f;
        }

        float radians = Mathf.Repeat(angle, 360f) * Mathf.Deg2Rad;
        float sin = Mathf.Sin(radians);
        float cos = Mathf.Cos(radians);
        if (cos >= 0f)
        {
            return lateralRange;
        }

        float x = sin / lateralRange;
        float z = cos / rearRange;
        return 1f / Mathf.Sqrt(x * x + z * z);
    }

    /// <summary>True si el punto (espacio local del vehículo) está dentro de la cobertura del sensor.</summary>
    public bool IsInCoverage(Vector3 localPoint)
    {
        var flat = new Vector2(localPoint.x, localPoint.z);
        float distance = flat.magnitude;
        if (distance < innerRadius)
        {
            return false;
        }

        float angle = Mathf.Atan2(flat.x, flat.y) * Mathf.Rad2Deg;
        return IsAngleCovered(angle) && distance <= CoverageRadius(angle);
    }

    /// <summary>
    /// True si hay suelo firme en (<paramref name="localX"/>, <paramref name="localZ"/>) del vehículo:
    /// existe suelo y no está más de <see cref="DropThreshold"/> por debajo de la base del vehículo.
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

    /// <summary>Sondea toda la cobertura y devuelve el borde del terreno firme en cada dirección.</summary>
    public TerrainEdgeScan Scan()
    {
        float start = frontExclusionHalfAngle;
        float end = 360f - frontExclusionHalfAngle;
        float step = Mathf.Max(0.5f, angleStep);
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

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.6f, 0.3f, 1f, 0.8f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Vector3 previous = Vector3.zero;
        bool hasPrevious = false;
        for (float angle = frontExclusionHalfAngle; angle <= 360f - frontExclusionHalfAngle + 1e-3f; angle += 5f)
        {
            float radius = CoverageRadius(angle);
            float radians = angle * Mathf.Deg2Rad;
            var point = new Vector3(Mathf.Sin(radians) * radius, 0.1f, Mathf.Cos(radians) * radius);
            if (hasPrevious)
            {
                Gizmos.DrawLine(previous, point);
            }
            else
            {
                Gizmos.DrawLine(new Vector3(0f, 0.1f, 0f), point);
            }

            previous = point;
            hasPrevious = true;
        }

        if (hasPrevious)
        {
            Gizmos.DrawLine(previous, new Vector3(0f, 0.1f, 0f));
        }
    }
}
