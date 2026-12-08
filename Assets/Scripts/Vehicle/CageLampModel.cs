using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Construye por código una lámpara de techo para vehículo blindado: cúpula metálica pintada con una jaula de alambre
/// en la boca. La bombilla no se modela: solo se simula con las luces. Lleva reflector interior,
/// remaches, abrazadera, casquillo nervado de baquelita con alivio de tensión y argolla de colgar. Materiales URP Lit;
/// las piezas curvas se generan por revolución de un perfil y cada pieza se solapa con la vecina para que no flote nada.
/// Medidas en metros relativas al centro de la bombilla (positivo = arriba).
/// </summary>
public static class CageLampModel
{
    public const float HandleTop = 0.227f;
    private const int Segments = 40;

    private static Material metal, darkMetal, bakelite, paint, reflector;
    private static Texture2D grime;

    /// <summary>Monta la lámpara bajo <paramref name="root"/>, con el centro de la bombilla a <paramref name="rodLength"/> por debajo.</summary>
    public static void Build(Transform root, float rodLength)
    {
        EnsureMaterials();
        Vector3 c = Vector3.down * rodLength;

        // Cable hasta la argolla de colgar.
        Bar(root, "Cable", Vector3.zero, c + Vector3.up * HandleTop, 0.007f, darkMetal);

        // Argolla: círculo de 14 tramos en el plano XY, tocando el alivio de tensión por abajo.
        const float ringRadius = 0.018f;
        Vector3 ringCenter = c + Vector3.up * (HandleTop - ringRadius);
        Vector3 prevRing = ringCenter + new Vector3(0f, -ringRadius, 0f);
        for (int i = 1; i <= 14; i++)
        {
            float a = -Mathf.PI * 0.5f + Mathf.PI * 2f * i / 14f;
            Vector3 cur = ringCenter + new Vector3(Mathf.Cos(a) * ringRadius, Mathf.Sin(a) * ringRadius, 0f);
            Bar(root, "Argolla_" + i, prevRing, cur, 0.0035f, metal);
            prevRing = cur;
        }

        // Casquillo nervado de baquelita con alivio de tensión cónico; su base queda dentro de la cúpula.
        Piece(root, "Casquillo", Lathe(new[]
        {
            P(0.000f, 0.100f, true), P(0.040f, 0.100f, true), P(0.040f, 0.112f, true), P(0.034f, 0.115f, true),
            P(0.034f, 0.121f, true), P(0.038f, 0.124f, true), P(0.038f, 0.129f, true), P(0.034f, 0.132f, true),
            P(0.034f, 0.138f, true), P(0.038f, 0.141f, true), P(0.038f, 0.146f, true), P(0.034f, 0.149f, true),
            P(0.034f, 0.157f, false), P(0.026f, 0.169f, false), P(0.016f, 0.179f, false), P(0.011f, 0.191f, true),
            P(0.000f, 0.191f, true),
        }), bakelite, c);

        // Cúpula pintada que cubre casi toda la bombilla.
        Piece(root, "Cupula", Lathe(new[]
        {
            P(0.074f, -0.012f, true), P(0.080f, -0.010f, true), P(0.081f, 0.012f, false), P(0.079f, 0.035f, false),
            P(0.070f, 0.065f, false), P(0.054f, 0.090f, false), P(0.040f, 0.103f, false), P(0.034f, 0.108f, true),
            P(0.000f, 0.108f, true),
        }), paint, c);

        // Reflector interior, visible desde abajo.
        Piece(root, "Reflector", Lathe(new[]
        {
            P(0.030f, 0.100f, true), P(0.050f, 0.092f, false), P(0.064f, 0.070f, false), P(0.072f, 0.045f, false),
            P(0.074f, 0.015f, false), P(0.074f, -0.011f, true),
        }), reflector, c);

        // Borde de la cúpula y abrazadera.
        Piece(root, "Borde", Torus(0.0765f, 0.0055f), metal, c + Vector3.down * 0.011f);
        Piece(root, "Abrazadera", Torus(0.0705f, 0.004f), metal, c + Vector3.up * 0.062f);

        // Remaches alrededor de la cúpula.
        for (int i = 0; i < 14; i++)
        {
            float a = i * Mathf.PI * 2f / 14f;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Bar(root, "Remache_" + i, c + dir * 0.078f + Vector3.up * 0.022f, c + dir * 0.0835f + Vector3.up * 0.022f, 0.0045f, metal);
        }

        // Luz hacia abajo, como en una lámpara con pantalla, más un relleno suave para que la cabina no quede a oscuras.
        // Sin sombras para no marear ni tapar lo que hay en la cabina.
        var spotGO = new GameObject("Luz_Foco");
        spotGO.transform.SetParent(root, false);
        spotGO.transform.localPosition = c + Vector3.down * 0.02f;
        spotGO.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Light spot = spotGO.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.spotAngle = 120f;
        spot.innerSpotAngle = 70f;
        spot.color = new Color(0.74f, 0.62f, 0.26f); // amarillo apagado, tenue
        spot.intensity = 3.5f;
        spot.range = 10f;
        spot.shadows = LightShadows.None;
        spotGO.AddComponent<FlickeringLight>(); // parpadeo ocasional (S5-20)

        var fillGO = new GameObject("Luz_Relleno");
        fillGO.transform.SetParent(root, false);
        fillGO.transform.localPosition = c + Vector3.down * 0.03f;
        Light fill = fillGO.AddComponent<Light>();
        fill.type = LightType.Point;
        fill.color = new Color(0.70f, 0.58f, 0.24f);
        fill.intensity = 1.3f;
        fill.range = 7f;
        fill.shadows = LightShadows.None;
        fillGO.AddComponent<FlickeringLight>(); // parpadeo ocasional (S5-20)

        // Tapa inferior donde convergen las varillas de la jaula.
        Piece(root, "Tapa_Inferior", Lathe(new[]
        {
            P(0.000f, -0.082f, true), P(0.012f, -0.082f, true), P(0.018f, -0.076f, false), P(0.018f, -0.068f, true), P(0.000f, -0.068f, true),
        }), metal, c);

        // Jaula: 8 varillas del borde de la cúpula a la tapa inferior, con un aro, solo alrededor de la punta expuesta.
        const float topY = -0.012f, botY = -0.072f, topR = 0.074f, botR = 0.014f;
        const int wires = 8, steps = 6;
        for (int w = 0; w < wires; w++)
        {
            float ang = w * Mathf.PI * 2f / wires;
            Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            Vector3 prev = c + CagePoint(0f, topY, botY, topR, botR, dir);
            for (int i = 1; i <= steps; i++)
            {
                Vector3 cur = c + CagePoint(i / (float)steps, topY, botY, topR, botR, dir);
                Bar(root, "Jaula_" + w + "_" + i, prev, cur, 0.0035f, metal);
                prev = cur;
            }
        }
        Vector3 prevAro = c + CagePoint(0.5f, topY, botY, topR, botR, Vector3.right);
        for (int i = 1; i <= 24; i++)
        {
            float ang = Mathf.PI * 2f * i / 24f;
            Vector3 cur = c + CagePoint(0.5f, topY, botY, topR, botR, new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)));
            Bar(root, "Aro_" + i, prevAro, cur, 0.0032f, metal);
            prevAro = cur;
        }
    }

    // Punto de la jaula a la fracción s (0 = arriba, 1 = abajo), con un leve abombado hacia afuera.
    private static Vector3 CagePoint(float s, float topY, float botY, float topR, float botR, Vector3 dir)
    {
        float r = Mathf.Lerp(topR, botR, s) + 0.006f * Mathf.Sin(Mathf.PI * s);
        return dir * r + Vector3.up * Mathf.Lerp(topY, botY, s);
    }

    private static Mesh Torus(float radius, float tube)
    {
        const int steps = 10;
        var pts = new Vector3[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float t = Mathf.PI * 2f * i / steps;
            pts[i] = P(radius + Mathf.Cos(t) * tube, Mathf.Sin(t) * tube, false);
        }
        return Lathe(pts);
    }

    private static Vector3 P(float r, float y, bool hard) => new Vector3(r, y, hard ? 1f : 0f);

    private static GameObject Piece(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Quaternion? rot = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        if (rot.HasValue) go.transform.localRotation = rot.Value;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    private static void Bar(Transform parent, string name, Vector3 from, Vector3 to, float radius, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        DestroyObject(go.GetComponent<Collider>());
        Vector3 dir = to - from;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = (from + to) * 0.5f;
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
        go.transform.localScale = new Vector3(radius * 2f, dir.magnitude * 0.5f, radius * 2f);
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    /// <summary>
    /// Superficie de revolución de un perfil (x = radio, y = altura, z = 1 si la arista es dura).
    /// El perfil se recorre de modo que la normal exterior sea (dy, -dr).
    /// </summary>
    private static void DestroyObject(Object obj)
    {
        if (Application.isPlaying) Object.Destroy(obj);
        else Object.DestroyImmediate(obj);
    }

    private static Mesh Lathe(Vector3[] profile)
    {
        int count = profile.Length;
        var segNormal = new Vector2[count - 1];
        for (int i = 0; i < count - 1; i++)
        {
            Vector2 d = new Vector2(profile[i + 1].x - profile[i].x, profile[i + 1].y - profile[i].y);
            segNormal[i] = d.sqrMagnitude < 1e-10f ? Vector2.up : new Vector2(d.y, -d.x).normalized;
        }

        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        float length = 0f;

        for (int i = 0; i < count - 1; i++)
        {
            Vector3 a = profile[i], b = profile[i + 1];
            float segLen = new Vector2(b.x - a.x, b.y - a.y).magnitude;
            if (segLen < 1e-6f) continue;

            Vector2 na = segNormal[i], nb = segNormal[i];
            if (a.z < 0.5f && i > 0) na = (segNormal[i - 1] + segNormal[i]).normalized;
            if (b.z < 0.5f && i + 1 < count - 1) nb = (segNormal[i] + segNormal[i + 1]).normalized;

            int start = verts.Count;
            for (int row = 0; row < 2; row++)
            {
                Vector3 p = row == 0 ? a : b;
                Vector2 n = row == 0 ? na : nb;
                for (int k = 0; k <= Segments; k++)
                {
                    float phi = Mathf.PI * 2f * k / Segments;
                    float cos = Mathf.Cos(phi), sin = Mathf.Sin(phi);
                    verts.Add(new Vector3(p.x * cos, p.y, p.x * sin));
                    norms.Add(new Vector3(n.x * cos, n.y, n.x * sin));
                    uvs.Add(new Vector2((float)k / Segments, (length + (row == 0 ? 0f : segLen)) * 6f));
                }
            }
            length += segLen;

            int rowSize = Segments + 1;
            for (int k = 0; k < Segments; k++)
            {
                int v0 = start + k, v1 = start + rowSize + k, v2 = v0 + 1, v3 = v1 + 1;
                tris.Add(v0); tris.Add(v1); tris.Add(v3);
                tris.Add(v0); tris.Add(v3); tris.Add(v2);
            }
        }

        var mesh = new Mesh { name = "LanternLathe" };
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void EnsureMaterials()
    {
        if (metal != null) return;
        Shader lit = UrpMaterials.Lit;
        if (lit == null)
        {
            Debug.LogError("[CageLampModel] Falta el shader Lit de URP: el foco se queda sin materiales.");
            return;
        }

        const int size = 128;
        grime = new Texture2D(size, size, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat, name = "LampGrime" };
        var rng = new System.Random(7);
        float[] scratch = new float[size * size];
        for (int i = 0; i < 40; i++)
        {
            int x = rng.Next(size), y = rng.Next(size), len = 6 + rng.Next(22);
            bool horiz = rng.Next(2) == 0;
            for (int k = 0; k < len; k++)
                scratch[((y + (horiz ? 0 : k)) % size) * size + (x + (horiz ? k : 0)) % size] = 1f;
        }
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.07f, y * 0.07f) * 0.5f + Mathf.PerlinNoise(x * 0.3f, y * 0.3f) * 0.3f
                          + Mathf.PerlinNoise(x * 1.2f, y * 1.2f) * 0.2f;
                float v = Mathf.Lerp(0.3f, 1f, n) + scratch[y * size + x] * 0.25f;
                grime.SetPixel(x, y, new Color(v, v, v));
            }
        grime.Apply();

        // Acabados sucios y mate (estilo de la referencia de la cabina): poco metal, casi sin brillo.
        metal = Make(lit, new Color(0.50f, 0.49f, 0.45f), 0.35f, 0.2f, grime);
        darkMetal = Make(lit, new Color(0.13f, 0.12f, 0.11f), 0.25f, 0.15f, grime);
        bakelite = Make(lit, new Color(0.08f, 0.07f, 0.06f), 0.02f, 0.18f, grime);
        paint = Make(lit, new Color(0.25f, 0.27f, 0.19f), 0.1f, 0.12f, grime);
        reflector = Make(lit, new Color(0.70f, 0.66f, 0.56f), 0.1f, 0.15f, grime);
        reflector.SetFloat("_Cull", 0f);
    }

    private static Material Make(Shader shader, Color color, float metallic, float smoothness, Texture2D map)
    {
        var m = new Material(shader);
        m.SetColor("_BaseColor", color);
        m.SetColor("_Color", color);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smoothness);
        if (map != null)
        {
            m.SetTexture("_BaseMap", map);
            m.SetTexture("_MainTex", map);
        }
        return m;
    }
}
