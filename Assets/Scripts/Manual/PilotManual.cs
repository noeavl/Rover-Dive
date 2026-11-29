using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Manual de papel del piloto, colgado de la pared derecha de la cabina, debajo de la pantalla del
/// Sensor Derecho. Es un instrumento de la cabina (<see cref="ICabinFocusTarget"/>): la retícula lo
/// resalta, un clic acerca la vista a él, el cursor queda libre para hojearlo y la barra inferior de
/// salida lo cierra. Como es papel, se lee incluso con el vehículo apagado por energía 0.
///
/// Se pasa hoja con un clic sobre el papel (avanza) o sobre la flecha ◀ del pie (vuelve), con una
/// animación corta sobre el lomo superior. El contenido vive en <see cref="PilotManualContent"/>.
/// </summary>
[DisallowMultipleComponent]
public sealed class PilotManual : MonoBehaviour, ICabinFocusTarget
{
    public const int PageCount = 7;
    public const float PageWidth = 0.24f;
    public const float PageHeight = 0.30f;
    public const float PageSpacing = 0.0012f;
    public const float FocusDistance = 0.34f;
    public const float FocusTransition = 0.25f;
    public const float TurnDuration = 0.28f;
    public const float TiltDegrees = 10f;
    public const int MaxCharsPerLine = 26;
    public const int MaxLinesPerPage = 18;

    /// <summary>
    /// TextMesh escala el texto por <c>characterSize × fontSize / 16</c>; con una fuente grande el
    /// glifo sale nítido y el tamaño real se controla con <see cref="CharacterSizeFor"/>. Medido en la
    /// sonda de la HU: un glifo de 0.007 m deja una línea de ~0.0134 m con interlineado 1.05.
    /// </summary>
    public const int FontSize = 72;
    public const float ReferenceFontSize = 16f;
    public const float DefaultGlyphHeight = 0.0070f;
    public const float MinGlyphHeight = 0.0048f;
    public const float BodyLineSpacing = 1.05f;

    /// <summary>Posición del manual respecto al asiento: pared derecha (x), por debajo de la pantalla (y).</summary>
    public static readonly Vector3 SeatOffset = new Vector3(2.72f, -0.28f, 0f);

    private static readonly Color MetalColor = new Color(0.35f, 0.36f, 0.38f);

    private readonly PilotManualPage[] pages = new PilotManualPage[PageCount];

    private OutlineHighlighter outline;
    private int currentPage;
    private bool isFocused;
    private bool isHighlighted;

    private bool turning;
    private PilotManualPage turningPage;
    private float turnFrom;
    private float turnTo;
    private float turnProgress;
    private int pendingPageAfterTurn = -1;   // >= 0 solo cuando el hojeo cierra el ciclo (portada <-> última)

    /// <summary>Hoja abierta (0 = portada).</summary>
    public int CurrentPage => currentPage;

    /// <summary>Hoja abierta, con su texto y su papel.</summary>
    public PilotManualPage CurrentPageView => pages[currentPage];

    /// <summary>Las siete hojas, en orden.</summary>
    public PilotManualPage[] Pages => pages;

    /// <summary>True mientras una hoja está girando.</summary>
    public bool IsTurning => turning;

    /// <summary>Avance de la animación de volteo, de 0 a 1.</summary>
    public float TurnProgress => turnProgress;

    /// <summary>True si hay una hoja siguiente que abrir (la última vuelve a la portada).</summary>
    public bool CanTurnForward => !turning;

    /// <summary>True si hay una hoja anterior a la que volver (la portada va a la última).</summary>
    public bool CanTurnBackward => !turning;

    public bool IsFocused => isFocused;
    public bool IsHighlighted => isHighlighted;

    /// <summary>El papel no gasta energía ni depende de ella.</summary>
    public bool IsPowered => true;

    /// <summary>El manual se sigue leyendo con el vehículo apagado.</summary>
    public bool WorksWithoutPower => true;

    public Vector3 FocusPosition => transform.position + transform.forward * FocusDistance;
    public Quaternion FocusRotation => Quaternion.LookRotation(-transform.forward, transform.up);
    public float FocusTransitionDuration => FocusTransition;

    /// <summary>Hoja en la posición <paramref name="index"/>.</summary>
    public PilotManualPage PageAt(int index) => pages[Mathf.Clamp(index, 0, PageCount - 1)];

    /// <summary>Valor de <c>characterSize</c> que rinde un glifo de <paramref name="glyphHeight"/> metros.</summary>
    public static float CharacterSizeFor(float glyphHeight) => glyphHeight * ReferenceFontSize / FontSize;

    /// <summary>
    /// Construye el manual (tablero, brazo a la pared, pinza y siete hojas) colgado del asiento.
    /// Devuelve el componente ya armado. Null si no hay asiento.
    /// </summary>
    public static PilotManual Create(Transform seat)
    {
        if (seat == null)
        {
            return null;
        }

        var root = new GameObject("PilotManual");
        root.transform.SetParent(seat, false);

        Vector3 forward = -seat.right;
        Quaternion rotation = Quaternion.LookRotation(forward, seat.up) * Quaternion.Euler(-TiltDegrees, 0f, 0f);
        root.transform.SetPositionAndRotation(seat.TransformPoint(SeatOffset), rotation);

        PilotManual manual = root.AddComponent<PilotManual>();
        manual.BuildModel();
        return manual;
    }

    /// <summary>Contorno de resaltado (lo enciende la retícula al apuntar el manual).</summary>
    public void SetHighlighted(bool highlighted)
    {
        isHighlighted = highlighted;
        if (outline != null)
        {
            outline.SetOutline(highlighted);
        }
    }

    /// <summary>La vista se acercó al manual: se apaga el contorno y se abre la hoja en la que iba.</summary>
    public void BeginFocus()
    {
        isFocused = true;
        SetHighlighted(false);
    }

    /// <summary>La vista se aleja del manual.</summary>
    public void EndFocus()
    {
        isFocused = false;
    }

    /// <summary>
    /// Avanza una hoja. En la última, la tapa cae sobre la pila y el manual vuelve a la portada, de
    /// modo que se puede hojear otra vez sin quedarse atorado al final.
    /// </summary>
    public bool TurnForward()
    {
        if (turning)
        {
            return false;
        }

        if (currentPage == PageCount - 1)
        {
            PilotManualPage cover = pages[0];
            cover.SetVisible(true);
            cover.SetAngle(180f);
            turningPage = cover;
            turnFrom = 180f;
            turnTo = 0f;
            pendingPageAfterTurn = 0;
        }
        else
        {
            int next = currentPage + 1;
            pages[next].SetVisible(true);
            pages[next].SetAngle(0f);

            turningPage = CurrentPageView;
            turningPage.SetAngle(0f);
            turnFrom = 0f;
            turnTo = 180f;
            pendingPageAfterTurn = -1;
        }

        turnProgress = 0f;
        turning = true;
        return true;
    }

    /// <summary>
    /// Vuelve a la hoja anterior. Desde la portada, la tapa se levanta y deja a la vista la última
    /// hoja: el ciclo de hojeo también cierra por ese lado.
    /// </summary>
    public bool TurnBackward()
    {
        if (turning)
        {
            return false;
        }

        if (currentPage == 0)
        {
            PilotManualPage last = pages[PageCount - 1];
            last.SetVisible(true);
            last.SetAngle(0f);
            turningPage = pages[0];
            turningPage.SetAngle(0f);
            turnFrom = 0f;
            turnTo = 180f;
            pendingPageAfterTurn = PageCount - 1;
        }
        else
        {
            PilotManualPage previous = pages[currentPage - 1];
            previous.SetVisible(true);
            previous.SetAngle(180f);
            turningPage = previous;
            turnFrom = 180f;
            turnTo = 0f;
            pendingPageAfterTurn = -1;
        }

        turnProgress = 0f;
        turning = true;
        return true;
    }

    /// <summary>
    /// Avanza la animación de volteo. La llama <see cref="Update"/> y, en las pruebas, el propio test.
    /// Al terminar asienta la hoja y mueve <see cref="CurrentPage"/>.
    /// </summary>
    public void Tick(float deltaSeconds)
    {
        if (!turning || turningPage == null)
        {
            return;
        }

        turnProgress = Mathf.Clamp01(turnProgress + Mathf.Max(0f, deltaSeconds) / TurnDuration);
        float eased = Mathf.SmoothStep(0f, 1f, turnProgress);
        turningPage.SetAngle(Mathf.Lerp(turnFrom, turnTo, eased));

        if (turnProgress < 1f)
        {
            return;
        }

        if (turnTo >= 180f)
        {
            turningPage.SetVisible(false);
        }
        else
        {
            turningPage.SetVisible(true);
            turningPage.SetAngle(0f);
        }

        if (pendingPageAfterTurn >= 0)
        {
            // Cierre del ciclo: al caer la tapa queda la portada; al levantarse, la última hoja.
            for (int i = 1; i < PageCount; i++)
            {
                pages[i].SetVisible(false);
                pages[i].SetAngle(180f);
            }

            if (pendingPageAfterTurn != 0)
            {
                pages[pendingPageAfterTurn].SetVisible(true);
                pages[pendingPageAfterTurn].SetAngle(0f);
            }

            currentPage = pendingPageAfterTurn;
            pendingPageAfterTurn = -1;
        }
        else
        {
            currentPage = turnTo >= 180f
                ? Mathf.Min(turningPage.Index + 1, PageCount - 1)
                : turningPage.Index;
        }

        turningPage = null;
        turning = false;
    }

    /// <summary>
    /// Clic en pantalla sobre el manual abierto. Devuelve true si consumió el clic (pasó hoja o volvió);
    /// false si el clic cayó fuera del papel (por ejemplo, sobre la barra inferior de salida).
    /// </summary>
    public bool ClickAt(Vector2 screenPoint)
    {
        Camera cam = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
        if (cam == null)
        {
            return false;
        }

        return ClickAtRay(cam.ScreenPointToRay(screenPoint));
    }

    /// <summary>Igual que <see cref="ClickAt"/>, con un rayo ya construido (pruebas y llamadas internas).</summary>
    public bool ClickAtRay(Ray ray)
    {
        if (!isFocused || turning)
        {
            return false;
        }

        RaycastHit[] hits = Physics.RaycastAll(ray, 6f, ~0, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        PilotManualPage current = CurrentPageView;
        foreach (RaycastHit hit in hits)
        {
            PilotManualPage page = hit.collider.GetComponentInParent<PilotManualPage>();
            if (page == null || page != current)
            {
                continue;
            }

            if (hit.collider == page.BackArrowCollider)
            {
                return TurnBackward();
            }

            return TurnForward();
        }

        return false;
    }

    private void Update()
    {
        if (turning)
        {
            Tick(Time.deltaTime);
        }

        if (!isFocused || turning)
        {
            return;
        }

        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
        {
            return;
        }

        ClickAt(mouse.position.ReadValue());
    }

    private void BuildModel()
    {
        Material metal = CreateMetal();
        Material paper = ManualPaper.CreateMaterial(ManualPaper.CreateTexture(1977));

        Renderer board = CreatePart(transform, "Board", new Vector3(0f, 0f, -0.010f),
            new Vector3(0.30f, 0.38f, 0.012f), metal, keepCollider: true);

        // Brazo hasta la pared (el tablero queda rehundido respecto de la pantalla del sensor).
        // El +Z local apunta al asiento, así que el brazo va en -Z, hacia la pared.
        CreatePart(transform, "Bracket", new Vector3(0f, 0f, -0.381f),
            new Vector3(0.03f, 0.03f, 0.75f), metal);
        CreatePart(transform, "WallPlate", new Vector3(0f, 0f, -0.762f),
            new Vector3(0.10f, 0.10f, 0.02f), metal);

        Renderer clip = CreatePart(transform, "Clip", new Vector3(0f, 0.166f, 0.004f),
            new Vector3(0.09f, 0.032f, 0.008f), metal);

        Vector3[] screwPositions =
        {
            new Vector3(-0.125f, 0.165f, 0.002f),
            new Vector3(0.125f, 0.165f, 0.002f),
            new Vector3(-0.125f, -0.165f, 0.002f),
            new Vector3(0.125f, -0.165f, 0.002f),
        };
        foreach (Vector3 position in screwPositions)
        {
            CreatePart(transform, "Screw", position, new Vector3(0.012f, 0.012f, 0.006f), metal);
        }

        for (int i = 0; i < PageCount; i++)
        {
            PilotManualPageText data = i < PilotManualContent.Pages.Length
                ? PilotManualContent.Pages[i]
                : new PilotManualPageText("HOJA " + (i + 1), string.Empty, false);
            pages[i] = PilotManualPage.Create(transform, i, data, paper, PageCount);
        }

        outline = gameObject.AddComponent<OutlineHighlighter>();
        outline.Configure(new[] { board, clip, pages[0].Paper });
    }

    private static Material CreateMetal()
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
        {
            name = "M_Manual_Metal"
        };
        material.SetColor("_BaseColor", MetalColor);
        material.SetFloat("_Metallic", 0.8f);
        material.SetFloat("_Smoothness", 0.55f);
        return material;
    }

    private static Renderer CreatePart(
        Transform parent, string name, Vector3 localPosition, Vector3 localScale, Material material,
        bool keepCollider = false)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        if (!keepCollider)
        {
            Collider collider = part.GetComponent<Collider>();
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
        }

        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localRotation = Quaternion.identity;
        part.transform.localScale = localScale;

        Renderer renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        return renderer;
    }
}