using UnityEngine;

/// <summary>
/// Una hoja del manual del piloto: papel envejecido, título, cuerpo ajustado y número de página; en
/// las hojas interiores, además, la flecha ◀ del pie. El GameObject de la hoja es el <b>lomo</b>: está
/// en el borde superior y la hoja cuelga de él, de modo que girarlo sobre su X local voltea el papel
/// hacia atrás (0° = al frente, 180° = volteada).
/// </summary>
public sealed class PilotManualPage : MonoBehaviour
{
    private static readonly Color Ink = new Color(0.20f, 0.15f, 0.10f);
    private static readonly Color TitleInk = new Color(0.13f, 0.10f, 0.07f);

    // El grupo Content gira 180° en Y: su -Z local cae sobre el +Z de la hoja (la cara que ve el
    // jugador) y, sobre todo, el TextMesh queda legible (en este proyecto se lee desde su -Z, como
    // las etiquetas de las pantallas de sensor).
    private const float TextDepth = -0.0012f;

    // Recuadro interior del cuerpo: deja libres el título, la línea, el número y la flecha del pie.
    private const float BodyLeft = -0.10f;
    private const float BodyTop = -0.058f;
    private const float BodyMaxWidth = 0.19f;
    private const float BodyMaxHeight = 0.185f;

    private GameObject content;

    public int Index { get; private set; }
    public PilotManualPageText Data { get; private set; }
    public TextMesh BodyText { get; private set; }
    public TextMesh TitleText { get; private set; }
    public Renderer Paper { get; private set; }
    public Collider HitCollider { get; private set; }
    public Collider BackArrowCollider { get; private set; }
    public float Angle { get; private set; }

    /// <summary>Altura real del glifo del cuerpo, en metros (no el <c>characterSize</c> de TextMesh).</summary>
    public float GlyphHeight =>
        BodyText == null ? 0f : BodyText.characterSize * PilotManual.FontSize / PilotManual.ReferenceFontSize;

    /// <summary>Crea una hoja colgada de su lomo, hija de <paramref name="parent"/> (la raíz del manual).</summary>
    public static PilotManualPage Create(
        Transform parent, int index, PilotManualPageText data, Material paperMaterial, int pageCount)
    {
        var root = new GameObject("Page_" + index);
        root.transform.SetParent(parent, false);
        root.transform.localPosition =
            new Vector3(0f, PilotManual.PageHeight * 0.5f, -PilotManual.PageSpacing * index);

        PilotManualPage page = root.AddComponent<PilotManualPage>();
        page.Index = index;
        page.Data = data;

        GameObject sheet = GameObject.CreatePrimitive(PrimitiveType.Cube);
        sheet.name = "Sheet";
        sheet.transform.SetParent(root.transform, false);
        sheet.transform.localPosition = new Vector3(0f, -PilotManual.PageHeight * 0.5f, 0f);
        sheet.transform.localScale = new Vector3(PilotManual.PageWidth, PilotManual.PageHeight, 0.0012f);
        Renderer sheetRenderer = sheet.GetComponent<Renderer>();
        sheetRenderer.sharedMaterial = paperMaterial;

        // Collider un poco más grueso que el papel para que el rayo del clic no lo atraviese entre hojas.
        var sheetCollider = sheet.GetComponent<BoxCollider>();
        sheetCollider.size = new Vector3(1f, 1f, 4f);

        page.Paper = sheetRenderer;
        page.HitCollider = sheetCollider;

        page.content = new GameObject("Content");
        page.content.transform.SetParent(root.transform, false);
        page.content.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        if (data.IsCover)
        {
            page.TitleText = CreateText(
                page.content.transform, "Title", new Vector3(0f, -0.095f, TextDepth),
                0.0105f, TextAlignment.Center, TextAnchor.MiddleCenter, TitleInk);
            page.TitleText.text = data.Title;

            page.BodyText = CreateText(
                page.content.transform, "Body", new Vector3(0f, -0.165f, TextDepth),
                0.0055f, TextAlignment.Center, TextAnchor.UpperCenter, Ink);
            page.BodyText.text = data.Body;
            return page;
        }

        page.TitleText = CreateText(
            page.content.transform, "Title", new Vector3(BodyLeft, -0.018f, TextDepth),
            0.0090f, TextAlignment.Left, TextAnchor.UpperLeft, TitleInk);
        page.TitleText.text = data.Title;

        CreateRule(page.content.transform, new Vector3(0f, -0.049f, -0.001f));

        page.BodyText = CreateText(
            page.content.transform, "Body", new Vector3(BodyLeft, BodyTop, TextDepth),
            PilotManual.DefaultGlyphHeight, TextAlignment.Left, TextAnchor.UpperLeft, Ink);
        page.BodyText.lineSpacing = PilotManual.BodyLineSpacing;
        page.BodyText.text = string.Join("\n", ManualText.Wrap(data.Body, PilotManual.MaxCharsPerLine));

        TextMesh number = CreateText(
            page.content.transform, "PageNumber",
            new Vector3(0f, -(PilotManual.PageHeight - 0.012f), TextDepth),
            0.0048f, TextAlignment.Center, TextAnchor.LowerCenter, Ink);
        number.text = (index + 1) + " / " + pageCount;

        page.CreateBackArrow();

        page.FitText();
        return page;
    }

    /// <summary>Reduce la letra del cuerpo hasta que el bloque cabe en el recuadro interior de la hoja.</summary>
    public void FitText()
    {
        if (BodyText == null || Data.IsCover)
        {
            return;
        }

        BodyText.characterSize = PilotManual.CharacterSizeFor(PilotManual.DefaultGlyphHeight);
        ForceRebuild(BodyText);

        var renderer = BodyText.GetComponent<MeshRenderer>();
        if (renderer == null)
        {
            return;
        }

        // TextMesh no lleva MeshFilter: se mide por el renderer, pasado a espacio local (el manual está
        // inclinado y el AABB del mundo sale algo mayor que la hoja).
        Bounds world = renderer.bounds;
        Vector3 a = BodyText.transform.InverseTransformPoint(world.min);
        Vector3 b = BodyText.transform.InverseTransformPoint(world.max);
        float width = Mathf.Abs(b.x - a.x);
        float height = Mathf.Abs(b.y - a.y);

        float fit = Mathf.Min(1f, Mathf.Min(
            BodyMaxWidth / Mathf.Max(width, 1e-4f),
            BodyMaxHeight / Mathf.Max(height, 1e-4f)));
        float glyph = Mathf.Max(PilotManual.DefaultGlyphHeight * fit, PilotManual.MinGlyphHeight);
        BodyText.characterSize = PilotManual.CharacterSizeFor(glyph);
        ForceRebuild(BodyText);
    }

    /// <summary>Gira la hoja sobre su lomo: 0° al frente, 180° volteada. Pasado el canto, el texto se oculta.</summary>
    public void SetAngle(float degrees)
    {
        Angle = Mathf.Clamp(degrees, 0f, 180f);
        transform.localRotation = Quaternion.Euler(-Angle, 0f, 0f);

        if (content != null)
        {
            content.SetActive(Angle <= 90f);
        }
    }

    /// <summary>Activa o desactiva la hoja entera (las volteadas quedan fuera de la pila).</summary>
    public void SetVisible(bool visible)
    {
        gameObject.SetActive(visible);
    }

    private void CreateBackArrow()
    {
        var arrow = new GameObject("Arrow_Back");
        arrow.transform.SetParent(content.transform, false);
        arrow.transform.localPosition = new Vector3(BodyLeft, -(PilotManual.PageHeight - 0.028f), 0f);

        var arrowCollider = arrow.AddComponent<BoxCollider>();
        arrowCollider.size = new Vector3(0.08f, 0.05f, 0.008f);
        arrowCollider.center = new Vector3(0.04f, 0f, 0f);
        BackArrowCollider = arrowCollider;

        // Chevron «<» con dos trazos inclinados, como las marcas ✓/X de las pantallas: la fuente
        // interna no garantiza el glifo ◀ y un hueco no se vería. Zona amplia: es la única vuelta atrás.
        CreateStroke(arrow.transform, "Stroke_Upper", new Vector3(0.026f, 0.009f, TextDepth), 0.032f, 35f);
        CreateStroke(arrow.transform, "Stroke_Lower", new Vector3(0.026f, -0.009f, TextDepth), 0.032f, -35f);
    }

    private static void CreateStroke(Transform parent, string name, Vector3 localPosition, float length, float angle)
    {
        GameObject stroke = GameObject.CreatePrimitive(PrimitiveType.Cube);
        stroke.name = name;
        RemoveCollider(stroke);
        stroke.transform.SetParent(parent, false);
        stroke.transform.localPosition = localPosition;
        stroke.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        stroke.transform.localScale = new Vector3(length, 0.0035f, 0.001f);

        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
        {
            name = "M_Manual_Ink"
        };
        material.SetColor("_BaseColor", TitleInk);
        material.SetFloat("_Smoothness", 0.05f);
        stroke.GetComponent<Renderer>().sharedMaterial = material;
    }

    private static void CreateRule(Transform parent, Vector3 localPosition)
    {
        GameObject rule = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rule.name = "Rule";
        RemoveCollider(rule);
        rule.transform.SetParent(parent, false);
        rule.transform.localPosition = localPosition;
        rule.transform.localScale = new Vector3(PilotManual.PageWidth - 0.04f, 0.0015f, 0.001f);

        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
        {
            name = "M_Manual_Ink"
        };
        material.SetColor("_BaseColor", TitleInk);
        material.SetFloat("_Smoothness", 0.05f);
        rule.GetComponent<Renderer>().sharedMaterial = material;
    }

    /// <summary>
    /// TextMesh no expone un «reconstruir»: reasignar el texto fuerza a regenerar el mesh con el
    /// <c>characterSize</c> nuevo, que es lo que leen la medición y las pruebas.
    /// </summary>
    private static void ForceRebuild(TextMesh text)
    {
        string value = text.text;
        text.text = string.Empty;
        text.text = value;
    }

    private static TextMesh CreateText(
        Transform parent, string name, Vector3 localPosition, float glyphHeight,
        TextAlignment alignment, TextAnchor anchor, Color color)
    {
        var textObject = new GameObject(name);
        textObject.transform.SetParent(parent, false);
        textObject.transform.localPosition = localPosition;

        var text = textObject.AddComponent<TextMesh>();
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font != null)
        {
            text.font = font;
            textObject.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        text.fontSize = PilotManual.FontSize;
        text.characterSize = PilotManual.CharacterSizeFor(glyphHeight);
        text.anchor = anchor;
        text.alignment = alignment;
        text.lineSpacing = PilotManual.BodyLineSpacing;
        text.color = color;
        return text;
    }

    private static void RemoveCollider(GameObject go)
    {
        Collider collider = go.GetComponent<Collider>();
        if (collider == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Object.Destroy(collider);
        }
        else
        {
            Object.DestroyImmediate(collider);
        }
    }
}