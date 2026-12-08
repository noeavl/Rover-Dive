using UnityEngine;

/// <summary>
/// La abolladura que deja la Reacción 4 del monstruo en el mamparo derecho de la cabina (S5-04,
/// Escenario 6; GDD 16.6). Va en la raíz de la cabina (<c>PlayerSeat</c>).
/// <para>
/// <b>Es una deformación, no una calcomanía.</b> <see cref="Apply"/> cuelga sobre la cara interior de la
/// pared derecha un panel subdividido cuyos vértices se hunden hacia el interior de la cabina con una
/// caída gaussiana (<see cref="CabinDentMesh"/>): el jugador ve la chapa cedida hacia él, no una mancha
/// pintada. El hundimiento es moderado a propósito —W-08 del MoSCoW: el monstruo abolla y sacude, pero
/// «la lata nunca se rompe»—, así que nunca se abre un agujero ni se modela nada del otro lado.
/// </para>
/// <para>
/// <b>Permanece hasta que el nivel se reinicia</b> (Escenario 6) sin código de limpieza: reiniciar el
/// nivel y pasar de misión recargan la escena (S4-08), y con ella se va la cabina entera.
/// </para>
/// <para>
/// <b>Cómo encuentra el mamparo.</b> Las paredes de la cabina las construye hoy
/// <see cref="CabinTestRig"/> en tiempo de ejecución (<c>TestWall_0..3</c>, la 1 es «Derecha»), así que
/// no hay ninguna referencia que se pueda serializar en la escena. Se resuelve por geometría: de los
/// renderers de pared que cuelgan del asiento gana el que esté más hacia <c>seat.right</c> (el eje x del
/// vehículo, «derecha» según el GDD 16.1). Si no hay ninguno —pruebas EditMode sin cabina— la abolladura
/// se ancla al asiento a <see cref="wallStandoffMeters"/> metros, y el criterio de la HU se sigue
/// cumpliendo igual.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class CabinDent : MonoBehaviour
{
    /// <summary>Nombre del objeto que se crea sobre la pared.</summary>
    public const string DentName = "Abolladura";

    /// <summary>Distancia mínima (m) del asiento a algo que pueda contar como pared derecha.</summary>
    public const float MinimumWallDistanceMeters = 0.5f;

    [Header("Geometría de la abolladura")]
    [Tooltip("Ancho (m) del panel deformado.")]
    [SerializeField, Min(0.1f)] private float panelWidthMeters = 1.8f;

    [Tooltip("Alto (m) del panel deformado.")]
    [SerializeField, Min(0.1f)] private float panelHeightMeters = 1.4f;

    [Tooltip("Subdivisiones por lado. Más celdas, hundimiento más suave.")]
    [SerializeField, Range(4, 48)] private int cells = 20;

    [Tooltip("Radio (m) del hundimiento dentro del panel.")]
    [SerializeField, Min(0.05f)] private float dentRadiusMeters = 0.55f;

    [Tooltip("Profundidad (m) del hundimiento hacia el interior. Moderada: la lata no se rompe (W-08).")]
    [SerializeField, Min(0.01f)] private float dentDepthMeters = 0.15f;

    [Tooltip("Altura (m) del centro del golpe sobre el asiento.")]
    [SerializeField] private float dentHeightMeters = 0.35f;

    [Tooltip("Distancia (m) del asiento a la cara interior de la pared, si no se encuentra la pared.")]
    [SerializeField, Min(0.1f)] private float wallStandoffMeters = CabinInteriorInfo.RightWallInnerFace;

    [Tooltip("Separación (m) del panel respecto de la cara de la pared, para que no parpadeen entre sí.")]
    [SerializeField, Min(0f)] private float zFightOffsetMeters = 0.01f;

    private GameObject dent;

    /// <summary>True desde que el monstruo abolló la cabina. Vuelve a false al recargar la escena.</summary>
    public bool IsDented => dent != null;

    /// <summary>El panel deformado, o null mientras el mamparo esté intacto.</summary>
    public GameObject DentObject => dent;

    /// <summary>
    /// Abolla el mamparo derecho. Idempotente: insistir no acumula abolladuras ni hunde más la chapa,
    /// porque la Reacción 5 destruye el vehículo antes de que haga falta una segunda marca.
    /// Devuelve el panel creado (o el que ya existía).
    /// </summary>
    public GameObject Apply()
    {
        if (dent != null)
        {
            return dent;
        }

        Renderer wall = FindRightWall();
        Vector3 right = Flatten(transform.right);
        Vector3 up = transform.up;

        // Cara interior de la pared: desde el asiento, hacia la derecha, menos medio grosor.
        float standoff = wallStandoffMeters;
        if (wall != null)
        {
            Vector3 toWall = wall.transform.position - transform.position;
            standoff = Mathf.Max(0.1f, Vector3.Dot(toWall, right) - HalfThickness(wall, right));
        }

        dent = new GameObject(DentName);
        dent.transform.SetParent(transform, false);
        dent.transform.localScale = Vector3.one;
        dent.transform.position = transform.position
            + right * (standoff - zFightOffsetMeters)
            + up * dentHeightMeters;

        // El panel se construye en el plano XZ mirando a +Y (receta estándar de malla de Unity), así que
        // su +Y local debe apuntar hacia el asiento: la chapa cede hacia el jugador.
        dent.transform.rotation = Quaternion.LookRotation(up, -right);

        var filter = dent.AddComponent<MeshFilter>();
        filter.sharedMesh = CabinDentMesh.Build(
            panelWidthMeters, panelHeightMeters, cells, dentRadiusMeters, dentDepthMeters);

        var renderer = dent.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.sharedMaterial = CreateDentMaterial(wall);

        return dent;
    }

    /// <summary>
    /// Renderer de la pared derecha de la cabina: de los renderers de pared que cuelgan del asiento, el
    /// que más hacia <c>seat.right</c> esté. Null si todavía no hay cabina construida.
    /// </summary>
    public Renderer FindRightWall()
    {
        Vector3 right = Flatten(transform.right);
        Transform boundary = CabinInteriorInfo.Find(transform);
        if (boundary == null)
        {
            boundary = transform;
        }

        Renderer best = null;
        float bestProjection = MinimumWallDistanceMeters;

        foreach (Renderer candidate in GetComponentsInChildren<Renderer>(true))
        {
            if (!IsWallInHierarchy(candidate.transform, boundary))
            {
                continue;
            }

            float projection = Vector3.Dot(candidate.transform.position - transform.position, right);
            if (projection > bestProjection)
            {
                bestProjection = projection;
                best = candidate;
            }
        }

        return best;
    }

    /// <summary>True si el nombre corresponde a una pared de la cabina.</summary>
    public static bool IsWall(string objectName)
    {
        return !string.IsNullOrEmpty(objectName)
            && (objectName.Contains("Wall") || objectName.Contains("Pared"));
    }

    /// <summary>
    /// True si <paramref name="candidate"/> o alguno de sus ancestros se llama como una pared, sin pasar de
    /// <paramref name="boundary"/> (la raíz <c>CabinInterior</c>, o el asiento si no hay cabina). Los
    /// renderers del modelo cuelgan de grupos <c>Pared_*</c> y el GameObject del renderer se llama
    /// <c>Mesh</c>, así que hay que mirar la jerarquía y no solo el nombre propio; pero un objeto
    /// <c>Wall</c>/<c>Pared</c> ajeno a la cabina no debe confundirse con su estructura.
    /// </summary>
    private static bool IsWallInHierarchy(Transform candidate, Transform boundary)
    {
        // Fuera del subárbol de la cabina no hay estructura que valga: un "Wall"/"Pared" ajeno se
        // descarta aunque su propio nombre coincida.
        if (boundary != null && !candidate.IsChildOf(boundary))
        {
            return false;
        }

        for (Transform current = candidate; current != null; current = current.parent)
        {
            if (IsWall(current.name))
            {
                return true;
            }

            if (current == boundary)
            {
                break;
            }
        }

        return false;
    }

    /// <summary>Medio grosor de la pared en la dirección <paramref name="axis"/>.</summary>
    private static float HalfThickness(Renderer wall, Vector3 axis)
    {
        Vector3 extents = wall.bounds.extents;
        return Mathf.Abs(extents.x * axis.x) + Mathf.Abs(extents.y * axis.y) + Mathf.Abs(extents.z * axis.z);
    }

    /// <summary>
    /// Material del panel: el de la pared, más oscuro y más mate, para que la deformación se lea como
    /// chapa golpeada y no como un parche de otro color. Sin pared, un Lit oscuro.
    /// </summary>
    private static Material CreateDentMaterial(Renderer wall)
    {
        Material source = wall != null ? wall.sharedMaterial : null;
        Material material = source != null
            ? new Material(source)
            : UrpMaterials.CreateLit("M_Cabina_Abolladura", Color.white);
        if (material == null)
        {
            return null;
        }

        material.name = "M_Cabina_Abolladura";
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", material.GetColor("_BaseColor") * 0.45f);
        }

        if (material.HasProperty("_Color"))
        {
            material.SetColor("_Color", material.GetColor("_Color") * 0.45f);
        }

        if (material.HasProperty("_Smoothness"))
        {
            material.SetFloat("_Smoothness", 0.08f);
        }

        if (material.HasProperty("_Metallic"))
        {
            material.SetFloat("_Metallic", 0.35f);
        }

        return material;
    }

    private static Vector3 Flatten(Vector3 direction)
    {
        direction.y = 0f;
        float magnitude = direction.magnitude;
        return magnitude < 1e-4f ? Vector3.right : direction / magnitude;
    }
}

/// <summary>
/// La geometría de la abolladura, en funciones puras y sin GameObjects (mismo espíritu que
/// <see cref="MonsterVehicleReactionBrain"/>): una rejilla plana en el plano XZ, mirando a +Y, cuyos
/// vértices se levantan hacia +Y con una campana gaussiana. Como +Y del panel apunta hacia el asiento,
/// levantar la chapa hacia +Y es hundirla hacia el interior de la cabina.
/// </summary>
public static class CabinDentMesh
{
    /// <summary>A partir de este radio normalizado la campana se da por agotada y el borde queda plano.</summary>
    public const float FalloffCutoff = 1f;

    /// <summary>
    /// Desplazamiento (m) de un vértice a <paramref name="distance"/> metros del centro del golpe.
    /// Campana gaussiana recortada en <paramref name="radius"/>: en el centro vale
    /// <paramref name="depth"/> y en el borde del panel exactamente 0, para que la chapa empalme con la
    /// pared sin escalón.
    /// </summary>
    public static float Displacement(float distance, float radius, float depth)
    {
        if (radius <= 0f || depth <= 0f)
        {
            return 0f;
        }

        float normalized = distance / radius;
        if (normalized >= FalloffCutoff)
        {
            return 0f;
        }

        // Gaussiana normalizada para que valga 1 en el centro y 0 justo en el borde del radio.
        const float sharpness = 4.5f;
        float bell = Mathf.Exp(-sharpness * normalized * normalized);
        float edge = Mathf.Exp(-sharpness);
        return depth * (bell - edge) / (1f - edge);
    }

    /// <summary>
    /// Malla del panel abollado: <paramref name="cells"/> × <paramref name="cells"/> celdas sobre un
    /// rectángulo de <paramref name="width"/> × <paramref name="height"/> centrado en el origen, con el
    /// hundimiento en el centro. Nunca devuelve null.
    /// </summary>
    public static Mesh Build(float width, float height, int cells, float radius, float depth)
    {
        int side = Mathf.Max(2, cells);
        int perRow = side + 1;
        float halfWidth = Mathf.Max(0.01f, width) * 0.5f;
        float halfHeight = Mathf.Max(0.01f, height) * 0.5f;

        var vertices = new Vector3[perRow * perRow];
        var uv = new Vector2[vertices.Length];
        for (int row = 0; row < perRow; row++)
        {
            float v = row / (float)side;
            float z = Mathf.Lerp(-halfHeight, halfHeight, v);
            for (int column = 0; column < perRow; column++)
            {
                float u = column / (float)side;
                float x = Mathf.Lerp(-halfWidth, halfWidth, u);
                int index = row * perRow + column;
                vertices[index] = new Vector3(x, Displacement(Mathf.Sqrt(x * x + z * z), radius, depth), z);
                uv[index] = new Vector2(u, v);
            }
        }

        var triangles = new int[side * side * 6];
        int t = 0;
        for (int row = 0; row < side; row++)
        {
            for (int column = 0; column < side; column++)
            {
                int corner = row * perRow + column;
                triangles[t++] = corner;
                triangles[t++] = corner + perRow;
                triangles[t++] = corner + 1;
                triangles[t++] = corner + 1;
                triangles[t++] = corner + perRow;
                triangles[t++] = corner + perRow + 1;
            }
        }

        var mesh = new Mesh { name = "Cabina_Abolladura" };
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
