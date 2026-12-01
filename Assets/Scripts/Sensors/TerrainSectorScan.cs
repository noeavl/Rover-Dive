using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ventana angular de cobertura de un sensor topográfico: centro y semiángulo (grados desde el
/// frente, en sentido horario). Un sensor puede cubrir varias ventanas separadas —el Izquierdo
/// escanea los dos laterales— y el sondeo las recorre en orden, una tras otra, dejando entre ellas
/// un salto angular mayor que el paso que los dibujos usan para no unir las mitades.
/// </summary>
public readonly struct SectorWindow
{
    public SectorWindow(float centerAngle, float halfAngle)
    {
        CenterAngle = centerAngle;
        HalfAngle = halfAngle;
    }

    /// <summary>Ángulo central de la ventana (grados desde el frente, horario).</summary>
    public float CenterAngle { get; }

    /// <summary>Mitad del ancho angular de la ventana (grados).</summary>
    public float HalfAngle { get; }

    /// <summary>Primera dirección barrida (grados, sin normalizar).</summary>
    public float StartAngle => CenterAngle - HalfAngle;

    /// <summary>Última dirección barrida (grados, sin normalizar).</summary>
    public float EndAngle => CenterAngle + HalfAngle;
}

/// <summary>
/// Sondeo sectorial del terreno compartido por los sensores topográficos (Sensor Izquierdo S3-06 y,
/// más adelante, los sensores Frente y Trasero). Define la cobertura de un sector por su ángulo
/// central y su semiángulo, y sondea el suelo hacia abajo en cada dirección cubierta: el primer
/// punto sin suelo o con un desnivel igual o mayor que el umbral de barranco bajo la base del
/// vehículo marca el borde del terreno firme (refinado por bisección). Qué es firme lo decide
/// <see cref="TerrainGround"/> (S4-05), el mismo dato que usa el filo físico del mundo; las reglas
/// vigentes se leen de <see cref="TerrainRulesLoader.Current"/>.
/// <para>
/// Ángulos en grados desde el frente, en sentido horario (0° = frente, 90° = derecha, 180° = atrás,
/// 270° = izquierda). El alcance es circular (<paramref name="lateralRange"/>) en el hemisferio
/// frontal/lateral y una elipse que se acorta hasta <paramref name="rearRange"/> en el cuadrante
/// trasero, igual que el mapa del Sensor Izquierdo.
/// </para>
/// </summary>
public static class TerrainSectorScan
{
    private const int RefineIterations = 6;

    /// <summary>
    /// True si la dirección <paramref name="angle"/> (grados desde el frente, horario) cae dentro
    /// del sector centrado en <paramref name="centerAngle"/> con semiángulo <paramref name="halfAngle"/>.
    /// </summary>
    public static bool IsAngleCovered(float angle, float centerAngle, float halfAngle)
    {
        float delta = Mathf.Abs(Mathf.DeltaAngle(Mathf.Repeat(angle, 360f), centerAngle));
        return delta <= halfAngle + 1e-3f;
    }

    /// <summary>
    /// Alcance (m) de la cobertura en la dirección <paramref name="angle"/>: base circular
    /// (<paramref name="lateralRange"/>) en el hemisferio frontal/lateral y elipse que se acorta
    /// hasta la distancia trasera (<paramref name="rearRange"/>) en el cuadrante trasero; 0 fuera
    /// del sector.
    /// <para>
    /// Advertencia: la elipse 50/16 está anclada al eje frontal del vehículo (hemisferio frontal
    /// circular y cuadrante trasero elíptico según <c>cos(angle)</c>), no al eje del sector.
    /// <paramref name="centerAngle"/> solo recorta qué direcciones se cubren; no rota la elipse. Un
    /// sensor centrado en 0° con <paramref name="lateralRange"/> distinto de
    /// <paramref name="rearRange"/> heredaría la elipse del cuadrante trasero si su ventana llegara
    /// a direcciones con <c>cos &lt; 0</c>.
    /// </para>
    /// </summary>
    public static float CoverageRadius(
        float angle,
        float centerAngle,
        float halfAngle,
        float lateralRange,
        float rearRange)
    {
        if (!IsAngleCovered(angle, centerAngle, halfAngle))
        {
            return 0f;
        }

        float radians = Mathf.Repeat(angle, 360f) * Mathf.Deg2Rad;
        float sin = Mathf.Sin(radians);
        float cos = Mathf.Cos(radians);
        if (cos >= 0f)
        {
            // Hemisferio frontal/lateral: base perfectamente circular.
            return lateralRange;
        }

        // Cuadrante trasero: elipse que se acorta hasta la distancia corta.
        float x = sin / lateralRange;
        float z = cos / rearRange;
        return 1f / Mathf.Sqrt(x * x + z * z);
    }

    /// <summary>
    /// True si el punto (espacio local del vehículo) está dentro del sector: fuera del radio
    /// interior, cubierto por el ángulo y dentro del alcance de su dirección.
    /// </summary>
    public static bool IsInCoverage(
        Vector3 localPoint,
        float innerRadius,
        float centerAngle,
        float halfAngle,
        float lateralRange,
        float rearRange)
    {
        var flat = new Vector2(localPoint.x, localPoint.z);
        float distance = flat.magnitude;
        if (distance < innerRadius)
        {
            return false;
        }

        float angle = Mathf.Atan2(flat.x, flat.y) * Mathf.Rad2Deg;
        return IsAngleCovered(angle, centerAngle, halfAngle)
            && distance <= CoverageRadius(angle, centerAngle, halfAngle, lateralRange, rearRange);
    }

    /// <summary>
    /// Sondea todo el sector y devuelve el borde del terreno firme en cada dirección. El sondeo usa
    /// <paramref name="origin"/> (el transform del escáner) para clasificar el suelo.
    /// <para>
    /// Precondición del marco angular: la rejilla va de <c>centerAngle - halfAngle</c> a
    /// <c>centerAngle + halfAngle</c> sin normalizar, así que un sector que cruza 0° (ventana fuera
    /// de [0, 360)) produce ángulos negativos (p. ej. −30°). Es intencional: se conserva el orden de
    /// barrido y tanto la trigonometría (<see cref="Mathf.Sin"/>/<see cref="Mathf.Cos"/> aceptan
    /// ángulos negativos) como <see cref="Mathf.DeltaAngle"/> de los consumidores lo admiten. Los
    /// ángulos no se normalizan a [0, 360).
    /// </para>
    /// </summary>
    public static TerrainEdgeScan Scan(
        Transform origin,
        float centerAngle,
        float halfAngle,
        float lateralRange,
        float rearRange,
        float innerRadius,
        float angleStep,
        float radialStep,
        LayerMask groundLayers)
    {
        return ScanWindows(
            origin,
            new[] { new SectorWindow(centerAngle, halfAngle) },
            lateralRange,
            rearRange,
            innerRadius,
            angleStep,
            radialStep,
            groundLayers);
    }

    /// <summary>
    /// Sondea varias ventanas angulares en un solo barrido y devuelve un único <see cref="TerrainEdgeScan"/>
    /// con sus muestras concatenadas en el orden de <paramref name="windows"/> (el Izquierdo: primero la
    /// ventana derecha y luego la izquierda). El paso angular queda registrado en el escaneo para que
    /// los consumidores sepan dónde hay un salto entre ventanas y no unan las mitades al dibujar.
    /// </summary>
    public static TerrainEdgeScan ScanWindows(
        Transform origin,
        IReadOnlyList<SectorWindow> windows,
        float lateralRange,
        float rearRange,
        float innerRadius,
        float angleStep,
        float radialStep,
        LayerMask groundLayers)
    {
        float step = Mathf.Max(0.5f, angleStep);
        int windowCount = windows != null ? windows.Count : 0;
        var counts = new int[windowCount];
        int total = 0;
        for (int w = 0; w < windowCount; w++)
        {
            counts[w] = WindowSampleCount(windows[w], step);
            total += counts[w];
        }

        var angles = new float[total];
        var coverage = new float[total];
        var edges = new float[total];
        var kinds = new TerrainKind[total];
        int index = 0;
        for (int w = 0; w < windowCount; w++)
        {
            SectorWindow window = windows[w];
            for (int i = 0; i < counts[w]; i++)
            {
                angles[index] = Mathf.Min(window.EndAngle, window.StartAngle + i * step);
                coverage[index] = CoverageRadius(angles[index], window.CenterAngle, window.HalfAngle, lateralRange, rearRange);
                edges[index] = FindEdge(origin, angles[index], coverage[index], innerRadius, radialStep, groundLayers);
                kinds[index] = ClassifyAt(origin, angles[index], edges[index], groundLayers);
                index++;
            }
        }

        return new TerrainEdgeScan(angles, coverage, edges, innerRadius, kinds, step);
    }

    /// <summary>
    /// Cantidad de direcciones de una ventana con el paso dado, contando los dos bordes. Una ventana
    /// vacía o invertida no aporta muestras.
    /// </summary>
    private static int WindowSampleCount(SectorWindow window, float step)
    {
        float span = window.EndAngle - window.StartAngle;
        if (span < 0f)
        {
            return 0;
        }

        return Mathf.FloorToInt(span / step + 1e-4f) + 1;
    }

    private static float FindEdge(
        Transform origin,
        float angle,
        float maxRadius,
        float innerRadius,
        float radialStep,
        LayerMask groundLayers)
    {
        if (maxRadius < innerRadius)
        {
            return float.NaN;
        }

        float radians = angle * Mathf.Deg2Rad;
        var direction = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
        if (!IsFirmDetailed(origin, direction, innerRadius, groundLayers))
        {
            return innerRadius;
        }

        float step = Mathf.Max(0.05f, radialStep);
        float lastFirm = innerRadius;
        while (lastFirm < maxRadius)
        {
            float next = Mathf.Min(maxRadius, lastFirm + step);
            if (!IsFirmDetailed(origin, direction, next, groundLayers))
            {
                return Refine(origin, direction, lastFirm, next, groundLayers);
            }

            lastFirm = next;
        }

        return float.NaN;
    }

    private static TerrainKind ClassifyAt(
        Transform origin,
        float angle,
        float edgeDistance,
        LayerMask groundLayers)
    {
        if (float.IsNaN(edgeDistance))
        {
            return TerrainKind.Firm;
        }
        float radians = angle * Mathf.Deg2Rad;
        var direction = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
        // Clasifica justo más allá del borde (donde el terreno deja de ser firme).
        float probe = edgeDistance + 0.1f;
        return TerrainGround.ClassifyDetailed(origin, direction.x * probe, direction.y * probe, groundLayers, null);
    }

    private static bool IsFirmDetailed(
        Transform origin,
        Vector2 direction,
        float radius,
        LayerMask groundLayers)
    {
        return TerrainGround.ClassifyDetailed(origin, direction.x * radius, direction.y * radius, groundLayers, null) == TerrainKind.Firm;
    }

    private static float Refine(
        Transform origin,
        Vector2 direction,
        float firm,
        float notFirm,
        LayerMask groundLayers)
    {
        for (int i = 0; i < RefineIterations; i++)
        {
            float middle = (firm + notFirm) * 0.5f;
            if (IsFirmDetailed(origin, direction, middle, groundLayers))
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
