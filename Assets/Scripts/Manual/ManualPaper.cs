using UnityEngine;

/// <summary>
/// Papel del manual del piloto: una textura envejecida generada por código (base beige, grano, borde
/// oscurecido, pliegues y manchas de café) y su material. Es determinista —la misma semilla da la
/// misma hoja— para que las pruebas puedan medirla y el juego no cambie de aspecto entre partidas.
/// </summary>
public static class ManualPaper
{
    public const int TextureWidth = 256;
    public const int TextureHeight = 320;

    private static readonly Color BaseColor = new Color(0.80f, 0.75f, 0.60f);
    private static readonly Color StainColor = new Color(0.62f, 0.48f, 0.30f);
    private static readonly Color BloodColor = new Color(0.40f, 0.05f, 0.04f);

    /// <summary>Genera la textura del papel. Misma semilla, misma hoja.</summary>
    /// <param name="withHandprint">
    /// Estampa una huella de mano sangrienta en la esquina inferior derecha (fuera del texto): la hoja
    /// de instrucciones queda «tocada» por el piloto anterior.
    /// </param>
    public static Texture2D CreateTexture(int seed, bool withHandprint = false)
    {
        var random = new System.Random(seed);
        var pixels = new Color32[TextureWidth * TextureHeight];

        for (int y = 0; y < TextureHeight; y++)
        {
            for (int x = 0; x < TextureWidth; x++)
            {
                float grain = (float)(random.NextDouble() - 0.5) * 0.06f;
                float r = BaseColor.r + grain;
                float g = BaseColor.g + grain;
                float b = BaseColor.b + grain * 0.6f;

                // Borde oscurecido: 14 px exteriores, hasta 0.58 del brillo en el filo.
                float edge = Mathf.Min(Mathf.Min(x, TextureWidth - 1 - x), Mathf.Min(y, TextureHeight - 1 - y));
                if (edge < 14f)
                {
                    float shade = Mathf.Lerp(0.58f, 1f, edge / 14f);
                    r *= shade;
                    g *= shade;
                    b *= shade;
                }

                // Dos pliegues verticales tenues.
                float foldA = Mathf.Abs(x - TextureWidth * 0.34f);
                float foldB = Mathf.Abs(x - TextureWidth * 0.71f);
                if (foldA < 2.5f || foldB < 2.5f)
                {
                    r *= 0.965f;
                    g *= 0.965f;
                    b *= 0.965f;
                }

                pixels[y * TextureWidth + x] = new Color(r, g, b, 1f);
            }
        }

        // Cuatro manchas de café hacia los márgenes (nunca en el centro, para que el texto se lea).
        int[] angles = { 45, 135, 225, 315 };
        foreach (int angle in angles)
        {
            float radians = angle * Mathf.Deg2Rad;
            float cx = TextureWidth * 0.5f + Mathf.Cos(radians) * TextureWidth * 0.34f;
            float cy = TextureHeight * 0.5f + Mathf.Sin(radians) * TextureHeight * 0.34f;
            float radius = 9f + (float)random.NextDouble() * 12f;
            float alpha = 0.10f + (float)random.NextDouble() * 0.08f;

            for (int y = 0; y < TextureHeight; y++)
            {
                for (int x = 0; x < TextureWidth; x++)
                {
                    float distance = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (distance > radius)
                    {
                        continue;
                    }

                    float falloff = 1f - distance / radius;
                    float blend = alpha * falloff;
                    int index = y * TextureWidth + x;
                    Color pixel = pixels[index];
                    pixels[index] = new Color(
                        Mathf.Lerp(pixel.r, StainColor.r, blend),
                        Mathf.Lerp(pixel.g, StainColor.g, blend),
                        Mathf.Lerp(pixel.b, StainColor.b, blend),
                        1f);
                }
            }
        }

        if (withHandprint)
        {
            PaintBloodyHandprint(pixels);
        }

        var texture = new Texture2D(TextureWidth, TextureHeight, TextureFormat.RGBA32, false)
        {
            name = "T_Paper_Aged_Manual",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    /// <summary>
    /// Huella de mano sangrienta pequeña, apoyada en la esquina inferior derecha y cortada por el borde
    /// del papel: queda por debajo de la última línea de texto (v ≤ 0.19 de la hoja). Son cápsulas con
    /// borde suave —palma, cuatro dedos, pulgar y un arrastre—, no una imagen importada.
    /// </summary>
    private static void PaintBloodyHandprint(Color32[] pixels)
    {
        var strokes = new (float x0, float y0, float x1, float y1, float radius, float strength)[]
        {
            (216f, 8f, 228f, 30f, 15f, 0.60f),    // palma
            (218f, 30f, 206f, 52f, 4.8f, 0.55f),  // dedos
            (225f, 31f, 219f, 54f, 4.4f, 0.55f),
            (232f, 30f, 232f, 52f, 4.0f, 0.55f),
            (238f, 28f, 244f, 48f, 3.6f, 0.50f),
            (211f, 18f, 197f, 32f, 5.0f, 0.50f),  // pulgar
            (222f, 2f, 246f, 8f, 8f, 0.20f),      // arrastre de la mano
        };

        foreach ((float x0, float y0, float x1, float y1, float radius, float strength) stroke in strokes)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(stroke.x0, stroke.x1) - stroke.radius - 2f));
            int maxX = Mathf.Min(TextureWidth - 1, Mathf.CeilToInt(Mathf.Max(stroke.x0, stroke.x1) + stroke.radius + 2f));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(stroke.y0, stroke.y1) - stroke.radius - 2f));
            int maxY = Mathf.Min(TextureHeight - 1, Mathf.CeilToInt(Mathf.Max(stroke.y0, stroke.y1) + stroke.radius + 2f));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float distance = DistanceToSegment(x + 0.5f, y + 0.5f, stroke.x0, stroke.y0, stroke.x1, stroke.y1);
                    float coverage = Mathf.Clamp01((stroke.radius + 1.5f - distance) / 3f);
                    if (coverage <= 0f)
                    {
                        continue;
                    }

                    float blend = coverage * stroke.strength;
                    int index = y * TextureWidth + x;
                    Color pixel = pixels[index];
                    pixels[index] = new Color(
                        Mathf.Lerp(pixel.r, BloodColor.r, blend),
                        Mathf.Lerp(pixel.g, BloodColor.g, blend),
                        Mathf.Lerp(pixel.b, BloodColor.b, blend),
                        1f);
                }
            }
        }
    }

    private static float DistanceToSegment(float px, float py, float ax, float ay, float bx, float by)
    {
        float dx = bx - ax;
        float dy = by - ay;
        float lengthSquared = dx * dx + dy * dy;
        float t = lengthSquared > 0f
            ? Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / lengthSquared)
            : 0f;
        float cx = ax + t * dx;
        float cy = ay + t * dy;
        return Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
    }

    /// <summary>
    /// Material de papel: URP/Unlit con la textura como color base.
    /// <para>
    /// Unlit a propósito: la cabina está casi a oscuras y con el shader Lit la hoja se dibujaba como una
    /// mancha negra (y su emisión no se aplicaba en este setup). Sin iluminación, el papel se ve con su
    /// propio color —beige, grano, manchas y borde— y la tinta oscura contrasta.
    /// </para>
    /// </summary>
    public static Material CreateMaterial(Texture2D texture)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        var material = new Material(shader)
        {
            name = "M_Paper_Aged_Manual"
        };

        if (texture != null)
        {
            material.SetTexture("_BaseMap", texture);
        }

        material.SetColor("_BaseColor", new Color(0.92f, 0.90f, 0.84f));
        return material;
    }
}