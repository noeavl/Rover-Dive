using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Área que el sensor puede escanear, pintada como una sola malla sobre el mapa del Sensor Izquierdo
/// (S3-06) y del Trasero (S3-08): el abanico completo alrededor del icono del vehículo, desde la
/// carrocería (radio interior) hasta el alcance de la cobertura en cada dirección sondeada. Es la
/// mancha verde del mapa, la que deja ver de un vistazo hasta dónde llega el sensor; los rayos siguen
/// marcando el terreno transitable y el contorno el borde del sector.
/// <para>
/// Con un barrido de varias ventanas (el Izquierdo mira los dos laterales) la malla se corta en el
/// salto angular: no se tiende ningún triángulo entre la última muestra de una ventana y la primera de
/// la siguiente, así que el hueco del frente y el del abanico trasero quedan sin pintar en vez de
/// quedar tapados por una cuña que cruzaría el mapa.
/// </para>
/// </summary>
public static class SensorMapScanArea
{
    /// <summary>Z (local del mapa) del área: por detrás de rayos, puntos, icono y contornos.</summary>
    public const float AreaDepth = 0f;

    /// <summary>Medidas del área pintada, para verificar que cubre todo el abanico.</summary>
    public struct Stats
    {
        /// <summary>Muestras sondeadas usadas para armar el área.</summary>
        public int SampleCount;

        /// <summary>Alcance máximo pintado (m de terreno): el borde exterior del abanico.</summary>
        public float MaxRadius;

        /// <summary>Alcance mínimo pintado (m): el borde interior, pegado a la carrocería.</summary>
        public float MinRadius;

        /// <summary>Amplitud angular pintada (grados): del primer al último borde radial sondeado.</summary>
        public float AngularSpan;
    }

    /// <summary>
    /// Rehace <paramref name="mesh"/> con el área del escaneo en el plano del mapa y devuelve sus
    /// medidas. Los vértices se recortan al rectángulo del mapa para que el área nunca se salga del
    /// display. Una sola malla por escaneo: se limpia y se vuelve a armar.
    /// </summary>
    public static Stats Build(
        Mesh mesh,
        TerrainEdgeScan scan,
        Vector2 vehiclePosition,
        float mapScale,
        float innerRadius,
        Rect clipBounds)
    {
        var stats = new Stats();
        if (mesh == null)
        {
            return stats;
        }

        mesh.Clear();

        int samples = scan != null ? scan.SampleCount : 0;
        if (samples == 0 || mapScale <= 0f)
        {
            return stats;
        }

        int rings = samples * 2;              // dos vértices por muestra: borde interior y borde exterior.
        var vertices = new Vector3[rings];
        var normals = new Vector3[rings];
        var triangles = new List<int>((samples - 1) * 6);

        float maxRadius = 0f;
        for (int i = 0; i < samples; i++)
        {
            float angle = scan.GetAngle(i);
            float coverage = scan.GetCoverageRadius(i);
            float outer = Mathf.Max(innerRadius, coverage);

            vertices[i * 2] = ClampToBounds(PanelPoint(vehiclePosition, mapScale, angle, innerRadius), clipBounds);
            vertices[i * 2 + 1] = ClampToBounds(PanelPoint(vehiclePosition, mapScale, angle, outer), clipBounds);
            normals[i * 2] = Vector3.back;    // El panel mira al jugador por su −Z.
            normals[i * 2 + 1] = Vector3.back;

            maxRadius = Mathf.Max(maxRadius, coverage);
        }

        // Una banda de triángulos por par de muestras contiguas; en el salto entre ventanas no se
        // tiende nada, así el área no une las dos mitades con una cuña que cruce el mapa.
        for (int i = 0; i + 1 < samples; i++)
        {
            if (!scan.IsContiguousWith(i, i + 1))
            {
                continue;
            }

            int vertex = i * 2;
            triangles.Add(vertex);
            triangles.Add(vertex + 1);
            triangles.Add(vertex + 3);
            triangles.Add(vertex);
            triangles.Add(vertex + 3);
            triangles.Add(vertex + 2);
        }

        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateBounds();

        stats.SampleCount = samples;
        stats.MinRadius = innerRadius;
        stats.MaxRadius = maxRadius;
        stats.AngularSpan = MaxContiguousSpan(scan);
        return stats;
    }

    /// <summary>
    /// Amplitud angular (grados) de la ventana más ancha pintada: el mayor arco seguido de muestras
    /// contiguas. Con un barrido de dos ventanas (el Izquierdo) mide una ventana, no el salto entre
    /// ambas —de 110° a 250°—, que no está cubierto.
    /// </summary>
    private static float MaxContiguousSpan(TerrainEdgeScan scan)
    {
        int samples = scan.SampleCount;
        float span = 0f;
        int runStart = 0;
        for (int i = 0; i < samples; i++)
        {
            bool closesRun = i + 1 >= samples || !scan.IsContiguousWith(i, i + 1);
            if (!closesRun)
            {
                continue;
            }

            span = Mathf.Max(span, Mathf.Abs(scan.GetAngle(i) - scan.GetAngle(runStart)));
            runStart = i + 1;
        }

        return span;
    }

    /// <summary>Punto del panel (m) a <paramref name="radius"/> metros de terreno en la dirección <paramref name="angle"/>.</summary>
    private static Vector2 PanelPoint(Vector2 vehiclePosition, float mapScale, float angle, float radius)
    {
        float radians = angle * Mathf.Deg2Rad;
        return vehiclePosition + new Vector2(Mathf.Sin(radians), Mathf.Cos(radians)) * (radius * mapScale);
    }

    private static Vector3 ClampToBounds(Vector2 point, Rect bounds)
    {
        return new Vector3(
            Mathf.Clamp(point.x, bounds.xMin, bounds.xMax),
            Mathf.Clamp(point.y, bounds.yMin, bounds.yMax),
            AreaDepth);
    }
}
