using UnityEngine;

/// <summary>
/// Dibujo compartido del mapa topográfico del Sensor Izquierdo (S3-06) y del Sensor Trasero (S3-08):
/// pasa los puntos del terreno al plano del panel, coloca y recorta las barras del relleno y del
/// contorno del sector, arma el área que el sensor puede escanear y cuenta lo que quedó a la vista.
/// Solo dibuja: el rectángulo de recorte lo decide cada vista y se recibe como parámetro, porque el
/// Izquierdo lo deriva del escáner y la escala mientras el Trasero usa el rectángulo fijo del panel.
/// </summary>
public static class SensorMapView
{
    /// <summary>
    /// Punto del panel (m) que corresponde a un punto del terreno: el icono del vehículo desplazado
    /// por <paramref name="terrainPoint"/> a la escala del mapa.
    /// </summary>
    public static Vector2 MapPoint(Vector2 vehiclePosition, float scale, Vector2 terrainPoint)
    {
        return vehiclePosition + terrainPoint * scale;
    }

    /// <summary>Punto del panel (x, y) de <paramref name="terrainPoint"/> con la profundidad <paramref name="z"/>.</summary>
    public static Vector3 ToMap(Vector2 vehiclePosition, float scale, Vector2 terrainPoint, float z)
    {
        Vector2 point = MapPoint(vehiclePosition, scale, terrainPoint);
        return new Vector3(point.x, point.y, z);
    }

    /// <summary>Desplazamiento (m de terreno) en la dirección <paramref name="angle"/> (grados) a <paramref name="radius"/> m.</summary>
    public static Vector2 Polar(float angle, float radius)
    {
        float radians = angle * Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians)) * radius;
    }

    /// <summary>
    /// Coloca una barra entre dos puntos del panel: centro en el punto medio, girada hacia
    /// <paramref name="to"/> y escalada a lo largo hasta la distancia entre ambos extremos.
    /// </summary>
    public static void PlaceBar(Transform bar, Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        Vector2 middle = (from + to) * 0.5f;
        bar.localPosition = new Vector3(middle.x, middle.y, bar.localPosition.z);
        bar.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        Vector3 scale = bar.localScale;
        scale.x = Mathf.Max(0.001f, delta.magnitude);
        bar.localScale = scale;
    }

    /// <summary>Coloca una barra recortada al rectángulo del mapa. Oculta la barra si no cruza el rect.</summary>
    public static void PlaceBarClipped(Transform bar, Vector2 from, Vector2 to, Rect bounds)
    {
        if (bar == null)
        {
            return;
        }
        if (!TryClipToBounds(from, to, bounds, out Vector2 clippedFrom, out Vector2 clippedTo))
        {
            bar.gameObject.SetActive(false);
            return;
        }
        PlaceBar(bar, clippedFrom, clippedTo);
    }

    /// <summary>Recorta el segmento from→to al rectángulo <paramref name="bounds"/> (Liang-Barsky). False si no cruza.</summary>
    public static bool TryClipToBounds(Vector2 from, Vector2 to, Rect bounds, out Vector2 clippedFrom, out Vector2 clippedTo)
    {
        clippedFrom = from;
        clippedTo = to;
        float t0 = 0f, t1 = 1f;
        Vector2 delta = to - from;
        if (!ClipAxis(ref t0, ref t1, from.x, delta.x, bounds.xMin, bounds.xMax)) return false;
        if (!ClipAxis(ref t0, ref t1, from.y, delta.y, bounds.yMin, bounds.yMax)) return false;
        clippedFrom = from + delta * t0;
        clippedTo = from + delta * t1;
        return true;
    }

    /// <summary>Estrecha el intervalo paramétrico [t0, t1] a una dimensión del rectángulo (Liang-Barsky).</summary>
    private static bool ClipAxis(ref float t0, ref float t1, float p, float d, float min, float max)
    {
        if (Mathf.Abs(d) < 1e-6f)
        {
            return p >= min && p <= max;
        }
        float tA = (min - p) / d;
        float tB = (max - p) / d;
        if (tA > tB) { float tmp = tA; tA = tB; tB = tmp; }
        t0 = Mathf.Max(t0, tA);
        t1 = Mathf.Min(t1, tB);
        return t0 <= t1;
    }

    /// <summary>
    /// Rellena con barras el terreno transitable: desde el icono del vehículo hasta el límite firme de
    /// cada muestra (borde si lo hay, cobertura completa si no), recortado al rectángulo del mapa. Las
    /// muestras no transitables quedan sin relleno, distinguiéndose del terreno detectado como no
    /// transitable.
    /// </summary>
    public static void DrawFill(
        TerrainEdgeScan scan,
        Transform[] fillBars,
        Vector2 vehiclePosition,
        float scale,
        Rect bounds)
    {
        if (fillBars == null)
        {
            return;
        }

        int samples = scan != null ? scan.SampleCount : 0;
        Vector2 origin = MapPoint(vehiclePosition, scale, Vector2.zero);
        for (int i = 0; i < fillBars.Length; i++)
        {
            bool active = scan != null && i < samples && scan.IsTransitableAt(i);
            if (fillBars[i] == null)
            {
                continue;
            }

            fillBars[i].gameObject.SetActive(active);
            if (active)
            {
                float angle = scan.GetAngle(i);
                float radius = scan.GetFillRadius(i);
                Vector2 edge = Polar(angle, radius);
                PlaceBarClipped(fillBars[i], origin, MapPoint(vehiclePosition, scale, edge), bounds);
            }
        }
    }

    /// <summary>
    /// Dibuja el contorno del sector escaneado: segmentos entre los puntos consecutivos del borde de
    /// la cobertura (el abanico), recortados al rectángulo del mapa.
    /// </summary>
    public static void DrawSectorOutline(
        TerrainEdgeScan scan,
        Transform[] sectorOutline,
        Vector2 vehiclePosition,
        float scale,
        Rect bounds)
    {
        if (sectorOutline == null)
        {
            return;
        }

        int samples = scan != null ? scan.SampleCount : 0;
        int segments = samples > 0 ? samples - 1 : 0;
        for (int i = 0; i < sectorOutline.Length; i++)
        {
            bool active = scan != null && i < segments;
            if (sectorOutline[i] == null)
            {
                continue;
            }

            sectorOutline[i].gameObject.SetActive(active);
            if (active)
            {
                PlaceBarClipped(
                    sectorOutline[i],
                    MapPoint(vehiclePosition, scale, scan.GetCoveragePoint(i)),
                    MapPoint(vehiclePosition, scale, scan.GetCoveragePoint(i + 1)),
                    bounds);
            }
        }
    }

    /// <summary>
    /// Pinta el área que el sensor puede escanear: el abanico completo de la cobertura, desde el borde
    /// interior (<paramref name="innerRadius"/>) hasta el alcance de cada muestra sondeada, recortado
    /// al rectángulo del mapa. Devuelve las medidas de lo pintado sin tocar la visibilidad de la malla:
    /// cada vista decide cuándo se enciende o se apaga.
    /// </summary>
    public static SensorMapScanArea.Stats DrawScanArea(
        MeshFilter scanArea,
        TerrainEdgeScan scan,
        Vector2 vehiclePosition,
        float scale,
        float innerRadius,
        Rect bounds)
    {
        if (scanArea == null)
        {
            return new SensorMapScanArea.Stats();
        }

        return SensorMapScanArea.Build(
            scanArea.sharedMesh,
            scan,
            vehiclePosition,
            scale,
            innerRadius,
            bounds);
    }

    /// <summary>
    /// Alcance (m de terreno) que dibuja la barra de relleno de la muestra <paramref name="index"/>:
    /// distancia del icono del vehículo al extremo dibujado de la barra, o 0 si esa muestra no se ve.
    /// Delata un área de mapa demasiado pequeña: la barra sigue encendida pero pierde alcance. El
    /// escaneo llega por simetría con el resto del dibujo: el radio se mide sobre la barra ya colocada.
    /// </summary>
    public static float VisibleFillRadius(
        TerrainEdgeScan scan,
        Transform[] fillBars,
        Vector2 vehiclePosition,
        float scale,
        int index)
    {
        if (fillBars == null || index < 0 || index >= fillBars.Length)
        {
            return 0f;
        }

        Transform bar = fillBars[index];
        if (bar == null || !bar.gameObject.activeSelf)
        {
            return 0f;
        }

        // El radio se mide desde el icono del vehículo, no desde el borde del panel: así una barra
        // recortada contra el marco delata que perdió alcance.
        Vector2 origin = MapPoint(vehiclePosition, scale, Vector2.zero);
        Vector3 tip = bar.localPosition + bar.localRotation * new Vector3(bar.localScale.x * 0.5f, 0f, 0f);
        return Vector2.Distance(origin, new Vector2(tip.x, tip.y)) / scale;
    }

    /// <summary>True si alguna barra activa tiene el centro fuera del rectángulo del mapa.</summary>
    public static bool HasBarOutside(Transform[] bars, Rect bounds)
    {
        if (bars == null)
        {
            return false;
        }

        foreach (Transform bar in bars)
        {
            if (bar == null || !bar.gameObject.activeSelf)
            {
                continue;
            }
            // Tras el recorte, los extremos caen en el borde; basta comprobar que el centro está dentro.
            Vector3 p = bar.localPosition;
            if (p.x < bounds.xMin || p.x > bounds.xMax
                || p.y < bounds.yMin || p.y > bounds.yMax)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Cantidad de barras o puntos visibles del grupo.</summary>
    public static int CountActive(Transform[] items)
    {
        int count = 0;
        if (items == null)
        {
            return count;
        }

        foreach (Transform item in items)
        {
            if (item != null && item.gameObject.activeSelf)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>True si al menos un elemento del grupo está visible.</summary>
    public static bool AnyActive(Transform[] items)
    {
        if (items == null)
        {
            return false;
        }

        foreach (Transform item in items)
        {
            if (item != null && item.gameObject.activeSelf)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Enciende o apaga todo el grupo, ignorando las entradas vacías.</summary>
    public static void SetActive(Transform[] items, bool active)
    {
        if (items == null)
        {
            return;
        }

        foreach (Transform item in items)
        {
            if (item != null)
            {
                item.gameObject.SetActive(active);
            }
        }
    }
}
