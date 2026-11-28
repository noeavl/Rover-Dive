using UnityEngine;

/// <summary>
/// Piezas de interfaz en texto blanco sobre negro (S5-14), dibujadas con IMGUI y manejadas solo con el
/// mouse: pasar por encima resalta, el clic elige. El teclado no navega ni selecciona.
/// </summary>
public static class MenuGui
{
    private static readonly Color Normal = Color.white;
    private static readonly Color Highlight = new Color(0.55f, 0.95f, 1f, 1f); // el mismo tono del contorno de la cabina
    private static readonly Color Dim = new Color(1f, 1f, 1f, 0.35f);
    private static bool draggingSlider;

    public static int FontSize(float fraction)
    {
        return Mathf.Max(10, Mathf.RoundToInt(Screen.height * fraction));
    }

    public static void Background()
    {
        Color old = GUI.color;
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = old;
    }

    public static void Label(Rect rect, string text, int fontSize, Color? color = null)
    {
        var style = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = fontSize,
            wordWrap = true
        };
        style.normal.textColor = color ?? Normal;
        GUI.Label(rect, text, style);
    }

    /// <summary>Entrada de texto: se resalta al pasar el mouse y devuelve true en el clic izquierdo.</summary>
    public static bool Button(Rect rect, string text, int fontSize, bool enabled = true)
    {
        Event e = Event.current;
        bool hover = enabled && rect.Contains(e.mousePosition);
        var style = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = fontSize,
            fontStyle = hover ? FontStyle.Bold : FontStyle.Normal
        };
        style.normal.textColor = !enabled ? Dim : hover ? Highlight : Normal;
        GUI.Label(rect, hover ? "› " + text + " ‹" : text, style);

        if (hover && e.type == EventType.MouseDown && e.button == 0)
        {
            e.Use();
            return true;
        }

        return false;
    }

    /// <summary>
    /// Opciones (GDD 18.3): control deslizante de sensibilidad del cursor de 1 a 10 y botón para volver.
    /// Es el único componente de opciones: arranque y pausa lo dibujan igual. Devuelve true al pulsar Volver.
    /// </summary>
    public static bool OptionsPanel(Rect area)
    {
        int font = FontSize(0.045f);
        float cx = area.center.x;
        float y = area.y;

        Label(new Rect(area.x, y, area.width, font * 2f), "Opciones", FontSize(0.07f));
        y += font * 3.5f;
        Label(new Rect(area.x, y, area.width, font * 1.8f),
            "Sensibilidad del cursor: " + SensitivitySettings.Value, font);
        y += font * 2f;

        float trackWidth = Mathf.Min(area.width, Screen.width * 0.4f);
        var track = new Rect(cx - trackWidth / 2f, y, trackWidth, font * 1.4f);
        DrawSlider(track);
        y += font * 3f;

        return Button(new Rect(area.x, y, area.width, font * 2f), "Volver", font);
    }

    private static void DrawSlider(Rect track)
    {
        Event e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0 && track.Contains(e.mousePosition))
        {
            draggingSlider = true;
        }

        if (draggingSlider && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag))
        {
            float t = Mathf.Clamp01((e.mousePosition.x - track.x) / track.width);
            SensitivitySettings.Value = Mathf.RoundToInt(Mathf.Lerp(SensitivitySettings.Min, SensitivitySettings.Max, t));
            e.Use();
        }

        if (e.type == EventType.MouseUp)
        {
            draggingSlider = false;
        }

        bool hover = track.Contains(e.mousePosition) || draggingSlider;
        Color old = GUI.color;
        GUI.color = Dim;
        GUI.DrawTexture(new Rect(track.x, track.center.y - 2f, track.width, 4f), Texture2D.whiteTexture);
        float frac = (SensitivitySettings.Value - SensitivitySettings.Min) /
                     (float)(SensitivitySettings.Max - SensitivitySettings.Min);
        GUI.color = hover ? Highlight : Normal;
        float knob = track.height * 0.8f;
        GUI.DrawTexture(new Rect(track.x + frac * track.width - knob / 2f, track.center.y - knob / 2f, knob, knob),
            Texture2D.whiteTexture);
        GUI.color = old;
    }
}
