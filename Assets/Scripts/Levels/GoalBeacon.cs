using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// El diamante de la meta (GDD 17.3, decisión P14), con la forma del ejemplo aprobado por el PM
/// (<c>diamante_3d_flotante.html</c>): un octaedro alargado en vertical con **cuatro** vértices de ecuador
/// en rombo (no un cuadrado alineado a los ejes), caras blancas planas, aristas negras y un halo blanco
/// tenue de sprite. Gira sobre su eje vertical y oscila para dar la impresión de estar suspendido.
/// <para>
/// Lo dibuja un shader con <c>ZTest Always</c>, así que se ve a través de las cuatro paredes de la cabina
/// sin cámara extra ni capas nuevas. Es un marcador **solo visual**: sin colliders, no se toca, no se
/// recoge, no se arrastra y no captura el cursor. Su ancla es el punto de la meta en el suelo; el diamante
/// flota <see cref="DefaultHoverHeight"/> metros encima y la oscilación no cambia la meta en el mapa.
/// </para>
/// <para>
/// La geometría (mesh, aristas y halo) se construye en ejecución: un mesh creado en el Editor no se
/// serializa al prefab, así que el prefab solo guarda el componente y sus tres materiales.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class GoalBeacon : MonoBehaviour
{
    /// <summary>Ancho (m) del ecuador: la distancia entre vértices opuestos del rombo.</summary>
    public const float DefaultWidth = 8f;

    /// <summary>Altura total (m): dos pirámides unidas por el ecuador, alargada como el ejemplo del PM.</summary>
    public const float DefaultHeight = 15.5f;

    /// <summary>Altura (m) del centro del diamante sobre el suelo de la meta.</summary>
    public const float DefaultHoverHeight = 10f;

    /// <summary>Giro continuo (grados por segundo) sobre el eje vertical: 0.55 rad/s del ejemplo.</summary>
    public const float DefaultSpinDegreesPerSecond = 31.5f;

    /// <summary>Amplitud (m) de la oscilación vertical.</summary>
    public const float DefaultBobAmplitude = 1f;

    /// <summary>Periodo (s) de la oscilación vertical: el del ejemplo (seno a 1.5 rad/s).</summary>
    public const float DefaultBobPeriod = 4.19f;

    /// <summary>Periodo (s) de la pulsación del halo (seno a 2 rad/s).</summary>
    public const float DefaultHaloPulsePeriod = 3.14f;

    /// <summary>Alfa mínimo del halo (0.45 − 0.12 del ejemplo).</summary>
    public const float DefaultHaloMinAlpha = 0.33f;

    /// <summary>Alfa máximo del halo (0.45 + 0.12 del ejemplo).</summary>
    public const float DefaultHaloMaxAlpha = 0.57f;

    /// <summary>Ancho del halo respecto al ancho del diamante (3.4 / 1.7 del ejemplo).</summary>
    public const float DefaultHaloWidthScale = 2f;

    /// <summary>Alto del halo respecto al alto del diamante (5.2 / 3.3 del ejemplo).</summary>
    public const float DefaultHaloHeightScale = 1.58f;

    /// <summary>Grosor (m) de las aristas negras.</summary>
    public const float EdgeWidth = 0.35f;

    private const string DiamondName = "Diamante";
    private const string HaloName = "Halo";
    private const int EquatorCount = 4;
    private const int HaloTextureSize = 128;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

    [SerializeField] private Material faceMaterial;
    [SerializeField] private Material edgeMaterial;
    [SerializeField] private Material haloMaterial;

    private Mesh faceMesh;
    private Mesh haloQuad;
    private Texture2D haloTexture;
    private Material faceInstance;
    private Material edgeInstance;
    private Material haloInstance;
    private Transform diamond;
    private Transform halo;
    private Renderer faceRenderer;
    private readonly List<LineRenderer> edges = new List<LineRenderer>();
    private readonly List<Renderer> haloRenderers = new List<Renderer>();
    private MaterialPropertyBlock block;

    private float elapsed;
    private float spinDegrees;
    private float bobOffset;
    private float haloAlpha = DefaultHaloMaxAlpha;
    private float visibility = 1f;

    /// <summary>Punto del suelo de la meta: ancla del diamante (el mismo punto del mapa en todo el nivel).</summary>
    public Vector3 AnchorWorld
    {
        get => transform.position;
        set => transform.position = value;
    }

    /// <summary>Ángulo (grados) acumulado del giro sobre el eje vertical.</summary>
    public float SpinDegrees => spinDegrees;

    /// <summary>Desplazamiento (m) vertical de la oscilación, relativo a la altura de flotación.</summary>
    public float BobOffset => bobOffset;

    /// <summary>Centro del diamante en el mundo.</summary>
    public Vector3 CenterWorld => transform.position + Vector3.up * (DefaultHoverHeight + bobOffset);

    /// <summary>Alfa efectiva del halo, ya multiplicada por la visibilidad.</summary>
    public float HaloAlpha => haloAlpha * visibility;

    /// <summary>Mesh del diamante (24 vértices de cara, 8 caras triangulares).</summary>
    public Mesh FaceMesh
    {
        get
        {
            EnsureBuilt();
            return faceMesh;
        }
    }

    /// <summary>Caja del diamante en su espacio local (8 × 15,5 × 8 m).</summary>
    public Bounds FaceBounds => FaceMesh.bounds;

    /// <summary>Caja envolvente del diamante ya transformada al mundo.</summary>
    public Bounds WorldBounds
    {
        get
        {
            EnsureBuilt();
            Bounds local = faceMesh.bounds;
            Vector3 center = diamond.position;
            Vector3 extents = Vector3.zero;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = local.center + new Vector3(
                    ((i & 1) == 0 ? -1f : 1f) * local.extents.x,
                    ((i & 2) == 0 ? -1f : 1f) * local.extents.y,
                    ((i & 4) == 0 ? -1f : 1f) * local.extents.z);
                Vector3 offset = diamond.TransformPoint(corner) - center;
                extents = Vector3.Max(extents, new Vector3(Mathf.Abs(offset.x), Mathf.Abs(offset.y), Mathf.Abs(offset.z)));
            }

            return new Bounds(center, extents * 2f);
        }
    }

    /// <summary>Renderer de las caras blancas.</summary>
    public Renderer FaceRenderer
    {
        get
        {
            EnsureBuilt();
            return faceRenderer;
        }
    }

    /// <summary>Las 12 aristas negras (4 del ecuador + 8 inclinadas).</summary>
    public IReadOnlyList<LineRenderer> Edges
    {
        get
        {
            EnsureBuilt();
            return edges;
        }
    }

    /// <summary>El halo: un sprite que mira a la cámara, como en el ejemplo del PM.</summary>
    public IReadOnlyList<Renderer> HaloRenderers
    {
        get
        {
            EnsureBuilt();
            return haloRenderers;
        }
    }

    /// <summary>Transform del halo, para orientarlo hacia la cámara.</summary>
    public Transform HaloTransform
    {
        get
        {
            EnsureBuilt();
            return halo;
        }
    }

    /// <summary>Crea un diamante con materiales explícitos (builder del nivel y pruebas).</summary>
    public static GoalBeacon Create(Transform parent, Vector3 anchorWorld, Material face, Material edge, Material halo)
    {
        var go = new GameObject("GoalBeacon");
        go.transform.SetParent(parent, false);
        GoalBeacon beacon = go.AddComponent<GoalBeacon>();
        beacon.ConfigureMaterials(face, edge, halo);
        beacon.transform.position = anchorWorld;
        beacon.EnsureBuilt();
        return beacon;
    }

    /// <summary>Crea un diamante con materiales transitorios tomados del shader del proyecto.</summary>
    public static GoalBeacon Create(Transform parent, Vector3 anchorWorld)
    {
        Material face = new Material(Shader.Find("RoverDive/GoalBeacon"));
        Material edge = new Material(Shader.Find("RoverDive/GoalBeacon"));
        Material halo = new Material(Shader.Find("RoverDive/GoalBeaconHalo"));
        return Create(parent, anchorWorld, face, edge, halo);
    }

    /// <summary>Fija los tres materiales (los guarda el prefab; los hijos los usan al construirse).</summary>
    public void ConfigureMaterials(Material face, Material edge, Material halo)
    {
        faceMaterial = face;
        edgeMaterial = edge;
        haloMaterial = halo;
        if (faceInstance != null && faceMaterial != null)
        {
            faceInstance.CopyPropertiesFromMaterial(faceMaterial);
        }

        if (edgeInstance != null && edgeMaterial != null)
        {
            edgeInstance.CopyPropertiesFromMaterial(edgeMaterial);
        }

        if (haloInstance != null && haloMaterial != null)
        {
            haloInstance.CopyPropertiesFromMaterial(haloMaterial);
        }
    }

    /// <summary>Construye mesh, aristas y halo la primera vez. Es idempotente.</summary>
    public void EnsureBuilt()
    {
        if (faceMesh != null)
        {
            return;
        }

        block ??= new MaterialPropertyBlock();
        faceMesh = BuildDiamondMesh(DefaultWidth, DefaultHeight);
        haloQuad = BuildQuadMesh();
        haloTexture = BuildHaloTexture();

        // Los tres materiales son instancias de ejecución con la cola fijada dentro del tramo
        // transparente: halo (3000) → caras (3001) → aristas (3002). Orden determinista sin tocar los
        // assets del proyecto ni caer en el tramo opaco, donde una pared taparía el marcador.
        haloInstance = haloMaterial != null ? new Material(haloMaterial) : null;
        if (haloInstance != null)
        {
            haloInstance.renderQueue = (int)RenderQueue.Transparent;
        }

        faceInstance = faceMaterial != null ? new Material(faceMaterial) : null;
        if (faceInstance != null)
        {
            faceInstance.renderQueue = (int)RenderQueue.Transparent + 1;
        }

        edgeInstance = edgeMaterial != null ? new Material(edgeMaterial) : null;
        if (edgeInstance != null)
        {
            edgeInstance.renderQueue = (int)RenderQueue.Transparent + 2;
        }

        var diamondGO = new GameObject(DiamondName);
        diamond = diamondGO.transform;
        diamond.SetParent(transform, false);

        diamondGO.AddComponent<MeshFilter>().sharedMesh = faceMesh;
        faceRenderer = diamondGO.AddComponent<MeshRenderer>();
        faceRenderer.sharedMaterial = faceInstance;
        faceRenderer.shadowCastingMode = ShadowCastingMode.Off;
        faceRenderer.receiveShadows = false;

        BuildEdges();
        BuildHalo();
        ApplyPose();
        ApplyVisuals();
    }

    /// <summary>Avanza la animación: giro, oscilación y pulso del halo. Tiempo real, sin escala.</summary>
    public void Tick(float deltaSeconds)
    {
        EnsureBuilt();
        if (deltaSeconds <= 0f)
        {
            return;
        }

        elapsed += deltaSeconds;
        spinDegrees = elapsed * DefaultSpinDegreesPerSecond;
        bobOffset = DefaultBobAmplitude * Mathf.Sin(2f * Mathf.PI * elapsed / DefaultBobPeriod);

        float pulse = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * elapsed / DefaultHaloPulsePeriod);
        haloAlpha = Mathf.Lerp(DefaultHaloMinAlpha, DefaultHaloMaxAlpha, pulse);

        ApplyPose();
        ApplyVisuals();
    }

    /// <summary>Opacidad global del marcador (0 = invisible, 1 = entero). No mueve el diamante.</summary>
    public void SetVisibility(float alpha01)
    {
        visibility = Mathf.Clamp01(alpha01);
        EnsureBuilt();
        ApplyVisuals();
    }

    /// <summary>Orienta el halo hacia la cámara (sprite del ejemplo del PM).</summary>
    public void FaceViewer(Camera camera)
    {
        EnsureBuilt();
        if (camera != null && halo != null)
        {
            halo.rotation = camera.transform.rotation;
        }
    }

    private void Update()
    {
        Tick(Time.unscaledDeltaTime);
    }

    private void LateUpdate()
    {
        FaceViewer(Camera.main);
    }

    private void ApplyPose()
    {
        if (diamond == null)
        {
            return;
        }

        diamond.localPosition = new Vector3(0f, DefaultHoverHeight + bobOffset, 0f);
        diamond.localRotation = Quaternion.Euler(0f, spinDegrees, 0f);
    }

    private void ApplyVisuals()
    {
        if (faceRenderer == null)
        {
            return;
        }

        block ??= new MaterialPropertyBlock();
        block.Clear();
        block.SetColor(ColorId, new Color(1f, 1f, 1f, visibility));
        faceRenderer.SetPropertyBlock(block);

        foreach (LineRenderer line in edges)
        {
            block.Clear();
            block.SetColor(ColorId, new Color(0f, 0f, 0f, visibility));
            line.SetPropertyBlock(block);
        }

        float haloAlphaNow = HaloAlpha;
        foreach (Renderer renderer in haloRenderers)
        {
            block.Clear();
            block.SetColor(ColorId, new Color(1f, 1f, 1f, haloAlphaNow));
            block.SetTexture(MainTexId, haloTexture);
            renderer.SetPropertyBlock(block);
        }
    }

    private void BuildEdges()
    {
        float radius = DefaultWidth * 0.5f;
        float top = DefaultHeight * 0.5f;
        Vector3 apexTop = new Vector3(0f, top, 0f);
        Vector3 apexBottom = new Vector3(0f, -top, 0f);
        Vector3[] equator = EquatorVertices(radius);

        for (int i = 0; i < EquatorCount; i++)
        {
            AddEdge(equator[i], equator[(i + 1) % EquatorCount]);
            AddEdge(apexTop, equator[i]);
            AddEdge(apexBottom, equator[i]);
        }
    }

    private void AddEdge(Vector3 from, Vector3 to)
    {
        var go = new GameObject($"Arista_{edges.Count}");
        go.transform.SetParent(diamond, false);
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.positionCount = 2;
        line.SetPosition(0, from);
        line.SetPosition(1, to);
        line.startWidth = EdgeWidth;
        line.endWidth = EdgeWidth;
        line.numCapVertices = 0;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sharedMaterial = edgeInstance;
        edges.Add(line);
    }

    private void BuildHalo()
    {
        var quad = new GameObject(HaloName);
        halo = quad.transform;
        halo.SetParent(diamond, false);
        halo.localPosition = Vector3.zero;
        halo.localScale = new Vector3(
            DefaultWidth * DefaultHaloWidthScale,
            DefaultHeight * DefaultHaloHeightScale,
            1f);

        quad.AddComponent<MeshFilter>().sharedMesh = haloQuad;
        MeshRenderer renderer = quad.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = haloInstance;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        haloRenderers.Add(renderer);
    }

    /// <summary>Los cuatro vértices del ecuador en rombo: ±X y ±Z, como el diamante del ejemplo.</summary>
    private static Vector3[] EquatorVertices(float radius)
    {
        return new[]
        {
            new Vector3(radius, 0f, 0f),
            new Vector3(0f, 0f, radius),
            new Vector3(-radius, 0f, 0f),
            new Vector3(0f, 0f, -radius)
        };
    }

    private static Mesh BuildDiamondMesh(float width, float height)
    {
        float radius = width * 0.5f;
        float top = height * 0.5f;
        Vector3[] equator = EquatorVertices(radius);
        var apexTop = new Vector3(0f, top, 0f);
        var apexBottom = new Vector3(0f, -top, 0f);

        var vertices = new Vector3[24];
        var triangles = new int[24];
        int v = 0;
        int t = 0;

        for (int i = 0; i < EquatorCount; i++)
        {
            Vector3 a = equator[i];
            Vector3 b = equator[(i + 1) % EquatorCount];

            // Cara superior y cara inferior sin compartir vértices: normales planas.
            vertices[v++] = apexTop;
            vertices[v++] = a;
            vertices[v++] = b;
            vertices[v++] = apexBottom;
            vertices[v++] = b;
            vertices[v++] = a;

            for (int k = 0; k < 6; k++)
            {
                triangles[t++] = v - 6 + k;
            }
        }

        var mesh = new Mesh { name = "MetaDiamante" };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Mesh BuildQuadMesh()
    {
        var mesh = new Mesh { name = "MetaHalo" };
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3(0.5f, -0.5f, 0f),
            new Vector3(0.5f, 0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f)
        };
        mesh.uv = new[]
        {
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
        };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Gradiente del halo del ejemplo del PM: 0,32 en el centro, 0,12 al 35 %, 0,03 al 70 % y 0 al borde.
    /// </summary>
    private static Texture2D BuildHaloTexture()
    {
        var texture = new Texture2D(HaloTextureSize, HaloTextureSize, TextureFormat.RGBA32, false)
        {
            name = "MetaHalo",
            wrapMode = TextureWrapMode.Clamp
        };

        var pixels = new Color[HaloTextureSize * HaloTextureSize];
        float half = (HaloTextureSize - 1) * 0.5f;
        for (int y = 0; y < HaloTextureSize; y++)
        {
            for (int x = 0; x < HaloTextureSize; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float radius = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * HaloTextureSize + x] = new Color(1f, 1f, 1f, AuraAlpha(radius));
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private static float AuraAlpha(float radius)
    {
        if (radius <= 0.35f)
        {
            return Mathf.Lerp(0.32f, 0.12f, radius / 0.35f);
        }

        if (radius <= 0.7f)
        {
            return Mathf.Lerp(0.12f, 0.03f, (radius - 0.35f) / 0.35f);
        }

        return Mathf.Lerp(0.03f, 0f, (radius - 0.7f) / 0.3f);
    }
}