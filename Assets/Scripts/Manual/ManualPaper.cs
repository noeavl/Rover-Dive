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

    /// <summary>Genera la textura del papel. Misma semilla, misma hoja.</summary>
    public static Texture2D CreateTexture(int seed)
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

    /// <summary>Material de papel: URP/Lit sin brillo ni metal, con la textura como color base.</summary>
    public static Material CreateMaterial(Texture2D texture)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        var material = new Material(shader)
        {
            name = "M_Paper_Aged_Manual"
        };
        if (texture != null)
        {
            material.SetTexture("_BaseMap", texture);
        }

        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Smoothness", 0.08f);
        material.SetFloat("_Metallic", 0f);

        // La cabina está casi a oscuras: sin emisión el papel se lee como una mancha negra y el texto
        // queda flotando en el aire. La emisión usa la propia textura como mapa, así el grano, las
        // manchas y el borde oscurecido se ven; con un color plano la hoja sería un rectángulo liso.
        if (texture != null)
        {
            material.SetTexture("_EmissionMap", texture);
        }

        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", new Color(0.75f, 0.72f, 0.62f));
        return material;
    }
}