using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Una hoja del manual del piloto: papel envejecido, título, cuerpo ajustado y número de página; en
/// las hojas interiores, además, la flecha ◀ del pie. El GameObject de la hoja es el <b>lomo</b>: está
/// en el borde superior y la hoja cuelga de él, de modo que girarlo sobre su X local voltea el papel
/// hacia atrás (0° = al frente, 180° = volteada).
/// </summary>
public sealed class PilotManualPage : MonoBehaviour
{
    private static readonly Color Ink = new Color(0.10f, 0.08f, 0.06f);
    private static readonly Color TitleInk = new Color(0.07f, 0.05f, 0.04f);

    // El grupo Content gira 180° en Y: su -Z local cae sobre el +Z de la hoja (la cara que ve el
    // jugador) y, sobre todo, el TextMesh queda legible (en este proyecto se lee desde su -Z, como
    // las etiquetas de las pantallas de sensor). El vuelo (0.6 mm) es menor que la separación entre
    // hojas (2 mm) para que el texto no se escape por delante del papel de la hoja anterior.
    private const float TextDepth = -0.0006f;

    // Recuadro interior del cuerpo: deja libres el título, la línea, el número y la flecha del pie.
    private const float BodyLeft = -0.10f;
    private const float BodyTop = -0.052f;
    private const float BodyMaxWidth = 0.195f;
    private const float BodyMaxHeight = 0.225f;

    // Recuadro del diagrama: el dibujo se encaja por aspecto dentro de este rectángulo (bandas libres),
    // nunca se estira ni se recorta. El centro deja libres el título y el número de página.
    private const float DiagramAreaHeight = 0.200f;
    private const float DiagramCenterY = BodyTop - 0.100f;
    private const float DiagramGlyphHeight = 0.0042f;
    private const float DiagramDepth = TextDepth - 0.0001f;
    private const float DiagramLabelDepth = TextDepth - 0.0002f;

    private GameObject content;

    // La huella es una calcomanía: un cuadro con la imagen (PNG con alfa) delante del papel. Va en la
    // esquina inferior derecha, por debajo del cuerpo de texto —las líneas de la hoja son cortas y
    // terminan antes— y asomando por el borde del papel, como estampada de prisa.
    private const string HandprintResource = "Manual/handprint";
    private const float HandprintWidth = 0.036f;
    private const float HandprintHeight = 0.0579f;
    private const float HandprintCenterX = 0.100f;
    private const float HandprintCenterY = -0.268f;
    private const float HandprintDepth = -0.0007f;

    public int Index { get; private set; }
    public PilotManualPageText Data { get; private set; }
    public TextMesh BodyText { get; private set; }
    public TextMesh TitleText { get; private set; }
    public TextMesh PageNumber { get; private set; }

    /// <summary>Dibujo del nivel (hojas de Nivel 1 y Nivel 2); <c>null</c> en las demás hojas.</summary>
    public Renderer Diagram { get; private set; }

    /// <summary>Rótulo «Inicio» del diagrama; <c>null</c> si la hoja no lleva diagrama.</summary>
    public TextMesh StartLabel { get; private set; }

    /// <summary>Rótulo «Meta» del diagrama; <c>null</c> si la hoja no lleva diagrama o el nivel no declara meta.</summary>
    public TextMesh GoalLabel { get; private set; }

    public Renderer Paper { get; private set; }
    public Renderer Handprint { get; private set; }
    public Collider HitCollider { get; private set; }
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
        sheet.transform.localScale = new Vector3(PilotManual.PageWidth, PilotManual.PageHeight, 0.0008f);
        Renderer sheetRenderer = sheet.GetComponent<Renderer>();
        sheetRenderer.sharedMaterial = paperMaterial;

        // Collider algo más grueso que el papel, pero menos que la separación entre hojas: el rayo del
        // clic solo alcanza la hoja abierta.
        var sheetCollider = sheet.GetComponent<BoxCollider>();
        sheetCollider.size = new Vector3(1f, 1f, 2f);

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

        if (data.Diagram != ManualDiagramLevel.None)
        {
            // Hoja de nivel: solo título (en itálica, como escrito a mano) y dibujo. Sin regla ni cuerpo:
            // el BodyText se crea vacío para que las pruebas de orientación sigan midiendo la hoja.
            page.TitleText.fontStyle = FontStyle.Italic;

            page.BodyText = CreateText(
                page.content.transform, "Body", new Vector3(BodyLeft, BodyTop, TextDepth),
                PilotManual.DefaultGlyphHeight, TextAlignment.Left, TextAnchor.UpperLeft, Ink);
            page.BodyText.text = string.Empty;

            page.BuildDiagram(data.Diagram);
            page.PageNumber = CreatePageNumber(page.content.transform, index, pageCount);
            return page;
        }

        CreateRule(page.content.transform, new Vector3(0f, -0.049f, -0.001f));

        page.BodyText = CreateText(
            page.content.transform, "Body", new Vector3(BodyLeft, BodyTop, TextDepth),
            PilotManual.DefaultGlyphHeight, TextAlignment.Left, TextAnchor.UpperLeft, Ink);
        page.BodyText.lineSpacing = PilotManual.BodyLineSpacing;
        page.BodyText.text = string.Join("\n", ManualText.Wrap(data.Body, PilotManual.MaxCharsPerLine));

        page.PageNumber = CreatePageNumber(page.content.transform, index, pageCount);

        if (index == PilotManualContent.HandprintPageIndex)
        {
            page.Handprint = CreateHandprint(page.content.transform);
        }

        page.FitText();
        return page;
    }

    /// <summary>
    /// Pinta el dibujo del nivel: un <c>Quad</c> sin collider (el clic tiene que llegar al papel) con la
    /// textura de <see cref="ManualDiagram"/>, encajado por aspecto dentro del recuadro interior, y los
    /// rótulos «Inicio» y «Meta» en la celda que declara el <see cref="LevelLayout"/>.
    /// </summary>
    private void BuildDiagram(ManualDiagramLevel level)
    {
        LevelLayout layout = ManualDiagram.LayoutFor(level);
        Texture texture = ManualDiagram.Create(level);
        float aspect = texture.width / (float)texture.height;

        float width = BodyMaxWidth;
        float height = width / aspect;
        if (height > DiagramAreaHeight)
        {
            height = DiagramAreaHeight;
            width = DiagramAreaHeight * aspect;
        }

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Diagram";
        RemoveCollider(quad);
        quad.transform.SetParent(content.transform, false);
        quad.transform.localPosition = new Vector3(0f, DiagramCenterY, DiagramDepth);
        quad.transform.localScale = new Vector3(width, height, 1f);

        var material = new Material(Shader.Find("Sprites/Default"))
        {
            name = "M_Manual_Diagram_" + level
        };
        material.mainTexture = texture;

        var renderer = quad.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        Diagram = renderer;

        StartLabel = CreateDiagramLabel(
            "StartLabel", "Inicio", layout.Start, layout, width, height);
        if (layout.Goal.HasValue)
        {
            GoalLabel = CreateDiagramLabel(
                "GoalLabel", "Meta", layout.Goal.Value, layout, width, height);
        }
    }

    /// <summary>Rótulo del diagrama en la celda indicada, con la misma correspondencia celda→local del dibujo.</summary>
    private TextMesh CreateDiagramLabel(
        string name, string text, Vector2Int cell, LevelLayout layout, float width, float height)
    {
        float u = (cell.x + 0.5f) / layout.Width;
        float v = (cell.y + 0.5f) / layout.Height;
        var label = CreateText(
            content.transform, name,
            new Vector3((u - 0.5f) * width, DiagramCenterY + (v - 0.5f) * height, DiagramLabelDepth),
            DiagramGlyphHeight, TextAlignment.Center, TextAnchor.MiddleCenter, Ink);
        label.text = text;
        return label;
    }

    /// <summary>Número de página al pie: «3 / 4». No forma parte del dibujo de la hoja.</summary>
    private static TextMesh CreatePageNumber(Transform parent, int index, int pageCount)
    {
        TextMesh number = CreateText(
            parent, "PageNumber",
            new Vector3(0f, -(PilotManual.PageHeight - 0.012f), TextDepth),
            0.0048f, TextAlignment.Center, TextAnchor.LowerCenter, Ink);
        number.text = (index + 1) + " / " + pageCount;
        return number;
    }

    /// <summary>
    /// La mancha de una mano sangrienta en la esquina de la hoja: la foto recortada de
    /// <c>Resources/Manual/handprint</c>, dibujada en un cuadro que asoma por el borde del papel.
    /// Devuelve <c>null</c> si la imagen no está (el manual se construye igual, sin la mancha).
    /// </summary>
    private static Renderer CreateHandprint(Transform parent)
    {
        var print = Resources.Load<Texture2D>(HandprintResource);
        if (print == null)
        {
            return null;
        }

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Handprint";
        quad.transform.SetParent(parent, false);
        quad.transform.localPosition = new Vector3(HandprintCenterX, HandprintCenterY, HandprintDepth);
        quad.transform.localScale = new Vector3(HandprintWidth, HandprintHeight, 1f);

        // Sin collider: el clic tiene que llegar al papel, que es el único control del manual.
        Collider collider = quad.GetComponent<Collider>();
        if (collider != null)
        {
            if (Application.isPlaying)
            {
                Destroy(collider);
            }
            else
            {
                DestroyImmediate(collider);
            }
        }

        var renderer = quad.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = CreateHandprintMaterial(print);
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }

    /// <summary>
    /// Material de la huella: sprites sin iluminación (respeta el alfa del PNG) con la sangre
    /// apagada —la foto es rojo brillante y sobre papel viejo se ve como tinta seca.
    /// </summary>
    private static Material CreateHandprintMaterial(Texture2D print)
    {
        var material = new Material(Shader.Find("Sprites/Default"));
        material.mainTexture = print;
        material.color = new Color(0.58f, 0.44f, 0.42f, 0.92f);
        return material;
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