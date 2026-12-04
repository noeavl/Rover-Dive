using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Resultado genérico de un escaneo de terreno (Sensor Izquierdo S3-06 / Sensor Trasero S3-08): por
/// cada dirección cubierta, el alcance de la cobertura, la distancia al borde del terreno firme
/// (NaN si no hay borde) y el relleno pintable (distancia del vehículo al límite pisable —el borde
/// del terreno, sea una caída, un hoyo o la cara de un obstáculo—, y 0 solo cuando no hay nada que
/// pintar). Los puntos se expresan en el plano del vehículo: x = derecha, y = adelante (metros).
/// </summary>
public sealed class TerrainEdgeScan
{
    private readonly float[] angles;
    private readonly float[] coverageRadii;
    private readonly float[] edgeDistances;
    private readonly float[] fillRadii;
    private readonly TerrainKind[] edgeKinds;
    private readonly float contiguousAngleStep;
    private readonly float innerRadius;
    private readonly List<KeyValuePair<Vector2, Vector2>> contour = new List<KeyValuePair<Vector2, Vector2>>();

    /// <summary>Segmentos de la única cota que se conserva: la de la orilla más cercana.</summary>
    private readonly List<KeyValuePair<Vector2, Vector2>> nearestContour = new List<KeyValuePair<Vector2, Vector2>>();

    public TerrainEdgeScan(float[] angles, float[] coverageRadii, float[] edgeDistances, float innerRadius = 0f, TerrainKind[] edgeKinds = null, float contiguousAngleStep = 0f)
    {
        this.angles = angles;
        this.coverageRadii = coverageRadii;
        this.edgeDistances = edgeDistances;
        this.edgeKinds = edgeKinds;
        this.contiguousAngleStep = contiguousAngleStep;
        this.innerRadius = innerRadius;

        // Agrupa las muestras con borde en cadenas contiguas (una por cada caída/desnivel). Una cadena
        // nunca cruza un salto mayor que el paso angular: el Izquierdo barre dos ventanas laterales y
        // el hueco entre ellas (de 110° a 250°) no une sus dos mitades.
        var chains = new List<List<int>>();
        var chain = new List<int>();
        for (int i = 0; i < SampleCount; i++)
        {
            if (HasEdgeAt(i))
            {
                if (chain.Count > 0 && !IsContiguousWith(chain[chain.Count - 1], i))
                {
                    chains.Add(chain);
                    chain = new List<int>();
                }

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

        // Relleno transitable por muestra: distancia del vehículo al límite del terreno transitable.
        // - Sin cobertura (coverageRadii[i] <= 0) → 0 (no transitable).
        // - Primer punto ya no firme (edgeDistances[i] <= innerRadius) → 0 (no transitable).
        // - Con borde, sea caída u obstáculo → min(borde, cobertura): el terreno hasta el borde se
        //   puede pisar, así que el relleno avanza hasta él y se detiene ahí, en los tres sensores
        //   por igual. Que el borde lo provoque una roca o una pared se consulta aparte con
        //   IsObstacleAt.
        // - Sin borde (NaN) → toda la cobertura es transitable y el rayo llega al límite del área.
        fillRadii = new float[SampleCount];
        FillSampleCount = 0;
        for (int i = 0; i < SampleCount; i++)
        {
            float coverage = coverageRadii[i];
            float edge = edgeDistances[i];
            bool hasEdge = !float.IsNaN(edge);
            bool firstPointFirm = !hasEdge || edge > innerRadius;
            bool transitable = coverage > 0f && firstPointFirm;
            float fill = !transitable ? 0f : (hasEdge ? Mathf.Min(edge, coverage) : coverage);
            fillRadii[i] = fill;
            if (fill > 0f)
            {
                FillSampleCount++;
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
                if (!IsContiguousWith(samples[k], samples[k + 1]))
                {
                    continue;
                }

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
                    if (!IsContiguousWith(samples[k], samples[k + 1]))
                    {
                        continue;
                    }

                    nearestContour.Add(new KeyValuePair<Vector2, Vector2>(
                        GetEdgePoint(samples[k]),
                        GetEdgePoint(samples[k + 1])));
                }
            }
        }
    }

    /// <summary>Cantidad de direcciones sondeadas.</summary>
    public int SampleCount => angles.Length;

    /// <summary>Radio interior (m) del barrido: por dentro no hay cobertura.</summary>
    public float InnerRadius => innerRadius;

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

    /// <summary>Clase del terreno en el borde de la muestra <paramref name="index"/> (Firm/Cliff/Obstacle).</summary>
    public TerrainKind GetEdgeKind(int index) => edgeKinds != null && index < edgeKinds.Length ? edgeKinds[index] : TerrainKind.Firm;

    /// <summary>True si el borde de la muestra <paramref name="index"/> es un obstáculo físico (roca/pared).</summary>
    public bool IsObstacleAt(int index) => GetEdgeKind(index) == TerrainKind.Obstacle;

    /// <summary>True si en la muestra <paramref name="index"/> se encontró borde.</summary>
    public bool HasEdgeAt(int index) => !float.IsNaN(edgeDistances[index]);

    /// <summary>Cantidad de muestras con relleno que pintar (&gt; 0).</summary>
    public int FillSampleCount { get; }

    /// <summary>
    /// True si las muestras <paramref name="first"/> y <paramref name="second"/> son vecinas en el
    /// barrido: su salto angular no supera el paso con el que se sondearon. Es lo que distingue un par
    /// consecutivo dentro de una ventana del salto entre ventanas (el Izquierdo barre la derecha
    /// 30°–110° y la izquierda 250°–330° en un solo escaneo), para que ningún dibujo una las mitades
    /// con una cuerda que cruce el mapa. Un escaneo sin paso registrado considera contiguas todas sus
    /// muestras consecutivas.
    /// </summary>
    public bool IsContiguousWith(int first, int second)
    {
        if (first < 0 || second < 0 || first >= SampleCount || second >= SampleCount)
        {
            return false;
        }

        if (contiguousAngleStep <= 0f)
        {
            return true;
        }

        return Mathf.Abs(Mathf.DeltaAngle(angles[first], angles[second])) <= contiguousAngleStep + 1e-3f;
    }

    /// <summary>
    /// True si el punto (plano local del vehículo) cae dentro de la cobertura del barrido: fuera del radio
    /// interior, en un ángulo cubierto por una muestra o por el tramo contiguo entre dos muestras, y a una
    /// distancia no mayor que el alcance interpolado de ese tramo. Los huecos entre ventanas no se rellenan.
    /// </summary>
    public bool IsInCoverage(Vector2 localPoint, float innerRadius)
    {
        float distance = localPoint.magnitude;
        if (distance < innerRadius)
        {
            return false;
        }

        float angle = Mathf.Atan2(localPoint.x, localPoint.y) * Mathf.Rad2Deg;

        for (int i = 0; i < SampleCount; i++)
        {
            if (Mathf.Abs(Mathf.DeltaAngle(angles[i], angle)) <= 1e-3f)
            {
                return distance <= coverageRadii[i];
            }
        }

        for (int i = 0; i + 1 < SampleCount; i++)
        {
            if (!IsContiguousWith(i, i + 1))
            {
                continue;
            }

            float a0 = angles[i];
            float a1 = angles[i + 1];
            // El ángulo del punto viene de Atan2 (−180..180) y las muestras pueden pasar de 180°
            // (Izquierdo 250–330, Trasero 110–250). Se compara con el arco firmado más corto entre
            // las dos muestras, no con un min/max crudo, para no perder el tramo que cruza ±180°.
            float span = Mathf.DeltaAngle(a0, a1);
            float toPoint = Mathf.DeltaAngle(a0, angle);
            if (span >= 0f)
            {
                if (toPoint < -1e-3f || toPoint > span + 1e-3f)
                {
                    continue;
                }
            }
            else if (toPoint > 1e-3f || toPoint < span - 1e-3f)
            {
                continue;
            }

            float t = Mathf.Abs(span) < 1e-6f ? 0f : toPoint / span;
            float radius = Mathf.Lerp(coverageRadii[i], coverageRadii[i + 1], t);
            return distance <= radius;
        }

        return false;
    }

    /// <summary>
    /// Distancia (m) del vehículo al límite pisable en la muestra <paramref name="index"/>: 0 si no
    /// hay nada que pintar (sin cobertura o primer punto ya bloqueado), <c>min(borde, cobertura)</c>
    /// si hay borde —caída, hoyo o cara de obstáculo—, o la cobertura completa si no hay borde.
    /// </summary>
    public float GetFillRadius(int index) => fillRadii[index];

    /// <summary>True si la muestra <paramref name="index"/> tiene relleno pintable (&gt; 0). Ojo con el
    /// nombre: con el contrato vigente una dirección puede tener relleno y aun así estar bloqueada por
    /// una roca o una pared; que el borde sea un obstáculo se consulta con <see cref="IsObstacleAt"/>.</summary>
    public bool IsTransitableAt(int index) => fillRadii[index] > 0f;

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
/// Detección del Sensor Izquierdo (S3-06, GDD 16.8.3): cubre solo los laterales, en dos ventanas
/// complementarias del mismo círculo —derecha 30°–110° e izquierda 250°–330°, 80° cada una—, con el
/// frente (±30°) y el abanico trasero (110°–250°) fuera: esas zonas las miran el Frente y el Trasero.
/// El alcance es redondo, 50 m en toda ventana, igual que en los otros dos sensores topográficos; lo
/// único que cambia entre los tres es la zona que escanean. Por cada dirección cubierta sondea el
/// suelo hacia abajo, desde fuera de la carrocería hacia afuera; el primer punto sin suelo o con un
/// desnivel igual o mayor que <see cref="DropThreshold"/> bajo la base del vehículo marca el borde del
/// terreno firme (refinado por bisección). Qué es firme lo decide <see cref="TerrainGround"/> (S4-05),
/// el mismo dato que usa el filo físico del mundo. Ignora los colliders del propio vehículo y los
/// triggers. El sondeo sectorial vive en <see cref="TerrainSectorScan"/>, compartido con los demás
/// sensores topográficos.
/// <para>
/// El barrido es uno solo: <see cref="Scan"/> devuelve un único <see cref="TerrainEdgeScan"/> con las
/// 34 muestras concatenadas (primero la ventana derecha, luego la izquierda). El salto angular de 140°
/// entre las dos mitades queda registrado en el escaneo (<see cref="TerrainEdgeScan.IsContiguousWith"/>)
/// para que el contorno, el área escaneable y las cotas corten el trazado y no dibujen una cuerda de
/// 110° a 250° que cruzaría el mapa.
/// </para>
/// </summary>
public class LateralTerrainScanner : MonoBehaviour
{
    [Tooltip("Alcance (m) de la cobertura; el mismo a los lados que hacia atrás: la cobertura es redonda.")]
    [SerializeField] private float lateralRange = 50f;

    [Tooltip("Alcance (m) trasero de la curva compartida. Igual al lateral (50 m): el alcance es redondo en toda ventana.")]
    [SerializeField] private float rearRange = 50f;

    [Tooltip("Mitad del recorte en «V» frontal (grados a cada lado del frente) que el sensor no cubre.")]
    [SerializeField, Range(0f, 89f)] private float frontExclusionHalfAngle = 30f;

    [Tooltip("Mitad del abanico trasero (grados a cada lado de atrás) que cubre el Sensor Trasero y el Izquierdo deja sin escanear.")]
    [SerializeField, Range(0f, 89f)] private float rearExclusionHalfAngle = 70f;

    [Tooltip("Distancia (m) desde el centro del vehículo a partir de la cual se sondea (fuera de la carrocería).")]
    [SerializeField] private float innerRadius = 2.2f;

    [Tooltip("Separación angular (grados) entre direcciones sondeadas.")]
    [SerializeField] private float angleStep = 5f;

    [Tooltip("Paso (m) del sondeo a lo largo de cada dirección.")]
    [SerializeField] private float radialStep = 0.5f;

    [Tooltip("Capas que cuentan como suelo.")]
    [SerializeField] private LayerMask groundLayers = ~0;

    /// <summary>Alcance lateral (m).</summary>
    public float LateralRange => lateralRange;

    /// <summary>Alcance trasero (m) de la curva compartida; por defecto igual al lateral, así que la cobertura es un círculo de 50 m.</summary>
    public float RearRange => rearRange;

    /// <summary>Distancia (m) desde el centro del vehículo a partir de la cual se sondea (borde interior del abanico).</summary>
    public float InnerRadius => innerRadius;

    /// <summary>Mitad del recorte frontal (grados).</summary>
    public float FrontExclusionHalfAngle => frontExclusionHalfAngle;

    /// <summary>Mitad del abanico trasero que el sensor no mira (grados a cada lado de atrás).</summary>
    public float RearExclusionHalfAngle => rearExclusionHalfAngle;

    /// <summary>
    /// Mitad del ancho (grados) de cada ventana lateral: lo que queda del semicírculo lateral entre el
    /// recorte frontal y el abanico trasero (con 30° y 70° por defecto, 40° → ventanas de 80°).
    /// </summary>
    public float SideWindowHalfAngle => Mathf.Max(0f, (180f - frontExclusionHalfAngle - rearExclusionHalfAngle) * 0.5f);

    /// <summary>
    /// Centro (grados) de la ventana lateral derecha: el punto medio entre el borde del recorte frontal
    /// (30°) y el del abanico trasero (110°), que con los valores por defecto es 70°.
    /// </summary>
    public float RightWindowCenterAngle => (frontExclusionHalfAngle + (180f - rearExclusionHalfAngle)) * 0.5f;

    /// <summary>Centro (grados) de la ventana lateral izquierda: el espejo de la derecha (290° por defecto).</summary>
    public float LeftWindowCenterAngle => 360f - RightWindowCenterAngle;

    /// <summary>Cantidad de ventanas laterales que barre el sensor (izquierda y derecha).</summary>
    public int WindowCount => 2;

    /// <summary>Desnivel (m) que cuenta como barranco: el umbral compartido con el terreno (S4-05).</summary>
    public float DropThreshold => TerrainRulesLoader.Current.cliffDropThreshold;

    /// <summary>True si la dirección <paramref name="angle"/> (grados desde el frente, horario) cae en alguna de las dos ventanas laterales.</summary>
    public bool IsAngleCovered(float angle)
    {
        float half = SideWindowHalfAngle;
        return TerrainSectorScan.IsAngleCovered(angle, RightWindowCenterAngle, half)
            || TerrainSectorScan.IsAngleCovered(angle, LeftWindowCenterAngle, half);
    }

    /// <summary>
    /// Alcance (m) de la cobertura en la dirección <paramref name="angle"/>: 50 m redondos (la curva
    /// compartida con los dos alcances iguales degenera en circunferencia) dentro de cualquiera de las
    /// dos ventanas laterales; 0 en el frente, en el abanico trasero y fuera del sensor.
    /// </summary>
    public float CoverageRadius(float angle)
    {
        float half = SideWindowHalfAngle;
        float right = TerrainSectorScan.CoverageRadius(angle, RightWindowCenterAngle, half, lateralRange, rearRange);
        if (right > 0f)
        {
            return right;
        }

        return TerrainSectorScan.CoverageRadius(angle, LeftWindowCenterAngle, half, lateralRange, rearRange);
    }

    /// <summary>
    /// True si el punto (espacio local del vehículo) está dentro de la cobertura: fuera del radio
    /// interior y dentro del alcance de alguna de las dos ventanas laterales.
    /// </summary>
    public bool IsInCoverage(Vector3 localPoint)
    {
        var flat = new Vector2(localPoint.x, localPoint.z);
        float distance = flat.magnitude;
        if (distance < innerRadius)
        {
            return false;
        }

        float angle = Mathf.Atan2(flat.x, flat.y) * Mathf.Rad2Deg;
        return distance <= CoverageRadius(angle);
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
    /// Sondea las dos ventanas laterales en un solo barrido y devuelve el borde del terreno firme en
    /// cada dirección: 17 muestras de la ventana derecha (30°–110°) seguidas de las 17 de la izquierda
    /// (250°–330°), con el paso angular registrado para cortar el dibujo en el salto entre mitades.
    /// </summary>
    public TerrainEdgeScan Scan()
    {
        return TerrainSectorScan.ScanWindows(
            transform,
            BuildCoverageWindows(),
            lateralRange,
            rearRange,
            innerRadius,
            angleStep,
            radialStep,
            groundLayers);
    }

    /// <summary>Ventanas laterales del barrido: primero la derecha y luego la izquierda.</summary>
    private SectorWindow[] BuildCoverageWindows()
    {
        float half = SideWindowHalfAngle;
        return new[]
        {
            new SectorWindow(RightWindowCenterAngle, half),
            new SectorWindow(LeftWindowCenterAngle, half)
        };
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.6f, 0.3f, 1f, 0.8f);
        Gizmos.matrix = transform.localToWorldMatrix;
        foreach (SectorWindow window in BuildCoverageWindows())
        {
            Vector3 previous = Vector3.zero;
            bool hasPrevious = false;
            for (float angle = window.StartAngle; angle <= window.EndAngle + 1e-3f; angle += 5f)
            {
                float radius = CoverageRadius(angle);
                float radians = angle * Mathf.Deg2Rad;
                var point = new Vector3(Mathf.Sin(radians) * radius, 0.1f, Mathf.Cos(radians) * radius);
                Gizmos.DrawLine(hasPrevious ? previous : new Vector3(0f, 0.1f, 0f), point);
                previous = point;
                hasPrevious = true;
            }

            if (hasPrevious)
            {
                Gizmos.DrawLine(previous, new Vector3(0f, 0.1f, 0f));
            }
        }
    }
}
