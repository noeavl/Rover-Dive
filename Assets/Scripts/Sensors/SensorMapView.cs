using UnityEngine;

/// <summary>
/// Dibujo compartido del mapa topográfico de los tres sensores (Frente S3-04, Izquierdo S3-06 y Trasero
/// S3-08): pasa los puntos del terreno al plano del panel, coloca y recorta las barras del relleno y del
/// contorno del sector, arma el área que el sensor puede escanear y cuenta lo que quedó a la vista.
/// También construye y coloca en ejecución los dos marcadores de la pantalla: el triángulo blanco de la
/// meta y el punto azul del monstruo, que se ve en su posición real dentro de la cobertura y pegado al
/// borde del mapa cuando queda fuera. Solo dibuja: el rectángulo de recorte lo decide cada vista y se
/// recibe como parámetro, porque el Izquierdo lo deriva del escáner y la escala mientras el Frente y el
/// Trasero usan el rectángulo fijo del panel.
/// </summary>
public static class SensorMapView
{
    /// <summary>Nombre del marcador triangular de la meta dentro del mapa.</summary>
    public const string GoalMarkerName = "GoalCompass";

    /// <summary>Ancho (m de pantalla) de la base del triángulo blanco de la meta.</summary>
    public const float GoalMarkerWidth = 0.03f;

    /// <summary>Alto (m de pantalla) del triángulo blanco de la meta.</summary>
    public const float GoalMarkerHeight = 0.04f;

    /// <summary>
    /// Radio (m de pantalla) del círculo que contiene el triángulo: la separación mínima que se deja
    /// entre su centro y el borde del mapa para que ninguna esquina del marcador se salga.
    /// </summary>
    public static float GoalMarkerRadius => 0.5f * Mathf.Sqrt(GoalMarkerWidth * GoalMarkerWidth + GoalMarkerHeight * GoalMarkerHeight);

    /// <summary>Profundidad local del marcador de la meta dentro del mapa. Positiva: el mapa vive por delante
    /// del display y el marcador tiene que quedar por delante de las barras, no detrás del display.</summary>
    public const float GoalMarkerDepth = -0.006f;

    /// <summary>Nombre del punto azul del monstruo dentro del mapa (el mismo en los tres sensores).</summary>
    public const string MonsterMarkerName = "MonsterMarker";

    /// <summary>Diámetro (m de pantalla) del punto azul del monstruo: el mismo que ya usa el Trasero.</summary>
    public const float MonsterMarkerDiameter = 0.02f;

    /// <summary>
    /// Radio (m de pantalla) del punto del monstruo: la separación mínima que se deja entre su centro y
    /// el borde del mapa cuando el monstruo queda fuera de la cobertura.
    /// </summary>
    public static float MonsterMarkerRadius => 0.5f * MonsterMarkerDiameter;

    /// <summary>Profundidad local (m) del punto del monstruo: por delante del triángulo de la meta y del display.</summary>
    public const float MonsterMarkerDepth = -0.008f;

    /// <summary>Azul del punto del monstruo, el color con el que ya lo dibujaba el Sensor Trasero.</summary>
    public static readonly Color MonsterMarkerColor = new Color(0.2f, 0.55f, 1f);

    /// <summary>Segmentos del contorno del punto del monstruo (abanico de triángulos).</summary>
    private const int MonsterMarkerSegments = 24;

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
    /// la cobertura (el abanico), recortados al rectángulo del mapa. Los pares que caen a un salto de
    /// ángulo mayor que el paso —el Izquierdo barre dos ventanas laterales— quedan sin trazo: el
    /// contorno se corta entre las mitades en vez de tender una cuerda de 110° a 250° por el mapa.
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
            bool active = scan != null && i < segments && scan.IsContiguousWith(i, i + 1);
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
    /// Amarillo del contorno del borde contra el que chocó el rayo (S6-11): el mismo para los tres
    /// mapas topográficos. Verde es el abanico de cobertura (lo que el sensor alcanza); amarillo es el
    /// punto donde el rayo chocó. Donde el rayo llegó al alcance sin chocar, no hay amarillo.
    /// </summary>
    public static readonly Color ContourColor = new Color(1f, 0.8f, 0.2f);

    /// <summary>
    /// Dibuja el contorno del borde contra el que chocó cada rayo: un segmento por par de muestras
    /// consecutivas que tienen borde en <b>ambos</b> extremos y son vecinas en el barrido, unidas por
    /// el punto real del choque (<see cref="TerrainEdgeScan.GetEdgePoint"/>), recortado al rectángulo
    /// del mapa. Donde el rayo llegó al alcance sin chocar no hay barra. Es el mismo patrón que
    /// <see cref="DrawSectorOutline"/>, pero sobre el borde del terreno firme en vez del borde de la
    /// cobertura: el contorno se corta en el salto entre las dos ventanas laterales del Izquierdo.
    /// </summary>
    public static void DrawEdgeContour(
        TerrainEdgeScan scan,
        Transform[] contourBars,
        Vector2 vehiclePosition,
        float scale,
        Rect bounds)
    {
        if (contourBars == null)
        {
            return;
        }

        int samples = scan != null ? scan.SampleCount : 0;
        int segments = samples > 0 ? samples - 1 : 0;
        for (int i = 0; i < contourBars.Length; i++)
        {
            bool active = scan != null
                && i < segments
                && scan.HasEdgeAt(i)
                && scan.HasEdgeAt(i + 1)
                && scan.IsContiguousWith(i, i + 1);
            if (contourBars[i] == null)
            {
                continue;
            }

            contourBars[i].gameObject.SetActive(active);
            if (active)
            {
                PlaceBarClipped(
                    contourBars[i],
                    MapPoint(vehiclePosition, scale, scan.GetEdgePoint(i)),
                    MapPoint(vehiclePosition, scale, scan.GetEdgePoint(i + 1)),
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

    /// <summary>
    /// Máscara de qué elementos del grupo quedaron visibles en el último dibujo (true = visible):
    /// sirve para que el parpadeo de la línea del Izquierdo multiplique la visibilidad por lo que
    /// dibujó la última actualización en vez de apagar por índice. Devuelve una máscara vacía si el
    /// grupo es null.
    /// </summary>
    public static bool[] ActiveMask(Transform[] items)
    {
        if (items == null)
        {
            return new bool[0];
        }

        var mask = new bool[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            mask[i] = items[i] != null && items[i].gameObject.activeSelf;
        }

        return mask;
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

    /// <summary>
    /// Material del primer elemento visible del mapa (contorno del sector, marcas o relleno), para
    /// copiar de ahí las propiedades del material del marcador de la meta. Vacío = no hay fuente.
    /// </summary>
    public static Material FirstMapMaterial(Transform[] bars, Transform[] marks = null, Transform[] fill = null)
    {
        Transform[][] groups = { bars, marks, fill };
        foreach (Transform[] group in groups)
        {
            if (group == null)
            {
                continue;
            }

            foreach (Transform item in group)
            {
                if (item == null)
                {
                    continue;
                }

                Renderer renderer = item.GetComponent<Renderer>();
                if (renderer != null && renderer.sharedMaterial != null)
                {
                    return renderer.sharedMaterial;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Construye en ejecución el triángulo blanco de la meta como hijo de <paramref name="mapRoot"/>:
    /// una malla de tres vértices (punta en +Y, base abajo) y un <see cref="MeshRenderer"/> con un
    /// material blanco copiado del que usan las barras del propio mapa, así que no hace falta ningún
    /// asset nuevo ni tocar el prefab. Si el marcador ya existe, lo reutiliza.
    /// </summary>
    public static Transform EnsureGoalMarker(Transform mapRoot, Material source)
    {
        if (mapRoot == null)
        {
            return null;
        }

        Transform existing = mapRoot.Find(GoalMarkerName);
        if (existing != null)
        {
            return existing;
        }

        var marker = new GameObject(GoalMarkerName);
        marker.transform.SetParent(mapRoot, false);
        marker.transform.localPosition = new Vector3(0f, 0f, GoalMarkerDepth);
        marker.transform.localRotation = Quaternion.identity;
        marker.transform.localScale = Vector3.one;

        var mesh = new Mesh { name = "GoalCompassMesh" };
        mesh.vertices = new[]
        {
            new Vector3(0f, GoalMarkerHeight * 0.5f, 0f),
            new Vector3(-GoalMarkerWidth * 0.5f, -GoalMarkerHeight * 0.5f, 0f),
            new Vector3(GoalMarkerWidth * 0.5f, -GoalMarkerHeight * 0.5f, 0f)
        };
        // Orden invertido a propósito: el mapa vive con su +z hacia la pared, así que la cara que ve el
        // jugador es la −z. Con el orden directo el triángulo quedaba de espaldas y la cámara lo cullaba.
        mesh.triangles = new[] { 0, 2, 1 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var filter = marker.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;

        var renderer = marker.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = CreateMarkerMaterial(source, "M_SensorMap_GoalCompass", Color.white, 1.5f);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        marker.SetActive(false);
        return marker.transform;
    }

    /// <summary>
    /// Construye en ejecución el punto azul del monstruo como hijo de <paramref name="mapRoot"/>: un
    /// disco de <see cref="MonsterMarkerDiameter"/> con un <see cref="MeshRenderer"/> de material azul
    /// copiado del que usan las barras del propio mapa, así que los tres sensores lo dibujan igual sin
    /// asset nuevo ni cambios en los prefabs. Si el marcador ya existe (el Trasero lo trae serializado),
    /// lo reutiliza.
    /// </summary>
    public static Transform EnsureMonsterMarker(Transform mapRoot, Material source)
    {
        if (mapRoot == null)
        {
            return null;
        }

        Transform existing = mapRoot.Find(MonsterMarkerName);
        if (existing != null)
        {
            return existing;
        }

        var marker = new GameObject(MonsterMarkerName);
        marker.transform.SetParent(mapRoot, false);
        marker.transform.localPosition = new Vector3(0f, 0f, MonsterMarkerDepth);
        marker.transform.localRotation = Quaternion.identity;
        marker.transform.localScale = Vector3.one;

        // Disco en el plano del panel: un vértice central y un anillo; el abanico cierra el contorno.
        var vertices = new Vector3[MonsterMarkerSegments + 1];
        vertices[0] = Vector3.zero;
        for (int i = 0; i < MonsterMarkerSegments; i++)
        {
            float radians = i * Mathf.PI * 2f / MonsterMarkerSegments;
            vertices[i + 1] = new Vector3(Mathf.Cos(radians), Mathf.Sin(radians), 0f) * MonsterMarkerRadius;
        }

        var triangles = new int[MonsterMarkerSegments * 3];
        for (int i = 0; i < MonsterMarkerSegments; i++)
        {
            int next = (i + 1) % MonsterMarkerSegments;
            // Mismo criterio que el triángulo: la cara visible del mapa es la −z, así que el abanico va
            // en orden invertido para no quedar de espaldas a la cámara.
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = next + 1;
            triangles[i * 3 + 2] = i + 1;
        }

        var mesh = new Mesh { name = "MonsterMarkerMesh" };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var filter = marker.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;

        var renderer = marker.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = CreateMarkerMaterial(source, "M_SensorMap_MonsterMarker", MonsterMarkerColor, 1.5f);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        marker.SetActive(false);
        return marker.transform;
    }

    /// <summary>
    /// Copia el material de las barras del mapa, lo tiñe del color del marcador y lo deja opaco. Se
    /// copia en vez de usar el original para no teñir las barras, y se fuerza el modo opaco de URP por
    /// si la fuente venía del relleno translúcido.
    /// </summary>
    private static Material CreateMarkerMaterial(Material source, string name, Color color, float emission)
    {
        Material material = source != null
            ? new Material(source)
            : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.name = name;

        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * emission);
        }

        if (material.HasProperty("_Surface"))
        {
            material.SetFloat("_Surface", 0f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
            material.SetFloat("_ZWrite", 1f);
            material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = -1;
        }

        return material;
    }

    /// <summary>
    /// Coloca el triángulo de la meta pegado al borde del rectángulo del mapa y girado para apuntar
    /// hacia ella: la dirección se toma del icono del vehículo al punto del mapa donde cae la meta, y
    /// el marcador se corre hacia dentro lo justo para que todo el triángulo quede dentro del panel.
    /// Lo oculta si no hay dirección (la meta cae sobre el vehículo) o si el rectángulo no la admite.
    /// Devuelve true si quedó visible.
    /// </summary>
    public static bool PlaceGoalMarker(Transform marker, Vector2 vehiclePosition, Vector2 goalPoint, Rect bounds)
    {
        if (marker == null)
        {
            return false;
        }

        Vector2 delta = goalPoint - vehiclePosition;
        float distance = delta.magnitude;
        if (distance < 1e-5f)
        {
            marker.gameObject.SetActive(false);
            return false;
        }

        Vector2 direction = delta / distance;
        Vector2 origin = new Vector2(
            Mathf.Clamp(vehiclePosition.x, bounds.xMin, bounds.xMax),
            Mathf.Clamp(vehiclePosition.y, bounds.yMin, bounds.yMax));
        float reach = bounds.width + bounds.height;
        if (!TryClipToBounds(origin, origin + direction * reach, bounds, out _, out Vector2 edge))
        {
            marker.gameObject.SetActive(false);
            return false;
        }

        // El borde está a `inset` de distancia; el marcador se retira hacia el interior para que su
        // punta quede justo sobre el borde y el resto del triángulo dentro del mapa.
        float inset = GoalMarkerRadius;
        Vector2 position = (edge - direction * inset);
        position = new Vector2(
            ClampWithMargin(position.x, bounds.xMin, bounds.xMax, inset),
            ClampWithMargin(position.y, bounds.yMin, bounds.yMax, inset));

        marker.localPosition = new Vector3(position.x, position.y, marker.localPosition.z);
        marker.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
        marker.gameObject.SetActive(true);
        return true;
    }

    /// <summary>
    /// Coloca el punto azul del monstruo: en su <b>posición real</b> del mapa cuando
    /// <paramref name="insideCoverage"/> es true y, cuando el monstruo queda fuera del área escaneada,
    /// <b>pegado al borde</b> del rectángulo en su dirección —la misma regla que la brújula de la meta—
    /// para que se vea siempre. En ambos casos el punto se corre hacia dentro lo justo para que el disco
    /// completo quede dentro del panel. Lo oculta si el monstruo cae sobre el vehículo (no hay
    /// dirección que dibujar). Devuelve true si quedó visible.
    /// </summary>
    public static bool PlaceMonsterMarker(
        Transform marker,
        Vector2 vehiclePosition,
        Vector2 monsterPoint,
        Rect bounds,
        bool insideCoverage)
    {
        if (marker == null)
        {
            return false;
        }

        Vector2 position;
        if (insideCoverage)
        {
            // Dentro del área escaneada: el punto se marca donde el monstruo está de verdad. Si la
            // cobertura llega más allá que el rectángulo del mapa, se recorta al borde para que el
            // punto no se salga de la pantalla.
            position = monsterPoint;
        }
        else
        {
            Vector2 delta = monsterPoint - vehiclePosition;
            float distance = delta.magnitude;
            if (distance < 1e-5f)
            {
                marker.gameObject.SetActive(false);
                return false;
            }

            Vector2 direction = delta / distance;
            Vector2 origin = new Vector2(
                Mathf.Clamp(vehiclePosition.x, bounds.xMin, bounds.xMax),
                Mathf.Clamp(vehiclePosition.y, bounds.yMin, bounds.yMax));
            float reach = bounds.width + bounds.height;
            if (!TryClipToBounds(origin, origin + direction * reach, bounds, out _, out Vector2 edge))
            {
                marker.gameObject.SetActive(false);
                return false;
            }

            position = edge - direction * MonsterMarkerRadius;
        }

        position = new Vector2(
            ClampWithMargin(position.x, bounds.xMin, bounds.xMax, MonsterMarkerRadius),
            ClampWithMargin(position.y, bounds.yMin, bounds.yMax, MonsterMarkerRadius));

        marker.localPosition = new Vector3(position.x, position.y, marker.localPosition.z);
        marker.gameObject.SetActive(true);
        return true;
    }

    /// <summary>
    /// Limita <paramref name="value"/> al intervalo [min + margin, max − margin]; si el intervalo no
    /// existe (rectángulo más pequeño que el margen) deja el centro del rectángulo.
    /// </summary>
    private static float ClampWithMargin(float value, float min, float max, float margin)
    {
        float innerMin = min + margin;
        float innerMax = max - margin;
        if (innerMin > innerMax)
        {
            return (min + max) * 0.5f;
        }

        return Mathf.Clamp(value, innerMin, innerMax);
    }

    /// <summary>
    /// Parpadeo de la línea del contorno del mapa topográfico (S3-07), compartido por las tres vistas
    /// (Frente, Izquierdo y Trasero) por composición: cada vista guarda uno y lo avanza con su reloj.
    /// En cada actualización informativa del escaneo la línea se apaga <see cref="Duration"/> s y
    /// vuelve tal como estaba; el primer trazado de un escaneo aparece directo, sin parpadeo. Apaga la
    /// línea entera —nunca por índice— y es independiente del framerate: un paso largo consume el
    /// parpadeo completo. Los destellos guardan la <see cref="Separation"/> mínima (R-S6), así que un
    /// escaneo con muchas actualizaciones seguidas —el Trasero emite 40 por segundo— parpadea a un
    /// ritmo perceptible en vez de quedarse con la línea apagada sin parar.
    /// </summary>
    public struct ContourBlink
    {
        /// <summary>Duración (s) del parpadeo en cada actualización informativa del escaneo (S3-07).</summary>
        public const float Duration = 0.1f;

        /// <summary>
        /// Separación mínima (s) entre el arranque de un destello y el siguiente (R-S6). Sin ella, cada
        /// actualización del Trasero (una cada 0.025 s) rearmaría el parpadeo de <see cref="Duration"/>
        /// antes de que termine y la línea del borde quedaría invisible durante todo el escaneo.
        /// </summary>
        public const float Separation = 0.4f;

        private float remaining;
        private float untilNextFlash;

        /// <summary>True mientras la línea de contorno está apagada por el parpadeo.</summary>
        public bool IsBlinking => remaining > 0f;

        /// <summary>
        /// Pide un destello ahora. Solo ocurre si no hay uno en curso y ya pasó la <see cref="Separation"/>
        /// desde el destello anterior (R-S6), así que el piso lo limita a ~2.5 destellos por segundo.
        /// Es la puerta que usa el Frente para parpadear por cuadro mientras su línea está a la vista
        /// (R-S8: su escaneo no emite actualizaciones informativas).
        /// </summary>
        public void RequestFlash()
        {
            if (remaining > 0f || untilNextFlash > 0f)
            {
                return;
            }

            remaining = Duration;
            untilNextFlash = Separation;
        }

        /// <summary>
        /// Notifica un trazado del contorno. El primer trazado de un escaneo aparece directo, sin
        /// parpadeo (S3-07): solo parpadean las actualizaciones informativas
        /// (<paramref name="isInformationUpdate"/>), que piden un destello (<see cref="RequestFlash"/>).
        /// Lo siguen llamando el Izquierdo y el Trasero; el Frente pide el destello por su cuenta cada
        /// cuadro (R-S8).
        /// </summary>
        public void OnScanDrawn(bool isInformationUpdate)
        {
            if (isInformationUpdate)
            {
                RequestFlash();
            }
        }

        /// <summary>
        /// Termina cualquier parpadeo pendiente: al acabar el escaneo o perder el foco la línea no
        /// queda apagada y el siguiente escaneo arranca limpio (con el piso listo para destellar de
        /// inmediato en su primera actualización).
        /// </summary>
        public void Clear()
        {
            remaining = 0f;
            untilNextFlash = 0f;
        }

        /// <summary>
        /// Avanza el parpadeo <paramref name="deltaTime"/> segundos. Independiente del framerate: un
        /// paso más largo que la <see cref="Duration"/> consume el parpadeo completo en vez de dejar la
        /// línea apagada. El piso de separación (<see cref="Separation"/>) también avanza con el reloj.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            remaining = Mathf.Max(0f, remaining - deltaTime);
            untilNextFlash = Mathf.Max(0f, untilNextFlash - deltaTime);
        }

        /// <summary>
        /// Aplica la visibilidad efectiva al grupo del contorno: enciende cada barra que dibujó la
        /// última actualización (la máscara) y apaga la línea entera mientras parpadea, nunca por
        /// índice. Se aplica cada cuadro, porque el parpadeo cambia sin que cambie el escaneo.
        /// </summary>
        public void ApplyVisibility(Transform[] bars, bool[] drawnMask)
        {
            if (bars == null)
            {
                return;
            }

            bool lineVisible = !IsBlinking;
            for (int i = 0; i < bars.Length; i++)
            {
                if (bars[i] == null)
                {
                    continue;
                }

                bool drawn = drawnMask != null && i < drawnMask.Length && drawnMask[i];
                bars[i].gameObject.SetActive(lineVisible && drawn);
            }
        }
    }
}
