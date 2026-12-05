using UnityEngine;

/// <summary>
/// Pantalla del Sensor Derecho (descartado): muestra "SIN SEÑAL" con estática y sonido
/// cuando el jugador la enfoca. No es operable ni escaneable. Sin foco, queda en negro
/// y en silencio.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class NoSignalScreenView : MonoBehaviour
{
    [SerializeField] private SensorScreen screen;
    [SerializeField] private TextMesh label;
    [SerializeField] private Renderer displayRenderer;
    [SerializeField] private AudioClip staticClip;

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private MaterialPropertyBlock block;
    private AudioSource staticSource;
    private bool wasFocused;
    private RightSensor rightSensor;
    private bool rightResolved;

    private SensorScreen Screen => screen != null ? screen : (screen = GetComponentInParent<SensorScreen>());

    /// <summary>
    /// True si la pantalla del Derecho está mostrando la cuadrícula o el mapa: en ese caso la estática
    /// y el cartel se callan para no tapar el contenido.
    /// </summary>
    private bool ShowsContent()
    {
        if (!rightResolved)
        {
            rightResolved = true;
            SensorScreen owner = Screen;
            rightSensor = owner != null ? owner.Sensor as RightSensor : null;
        }

        if (rightSensor == null)
        {
            return false;
        }

        // El botón JUGAR también es contenido: el cartel no debe taparlo.
        if (!rightSensor.StartsMinigameOnFocus && rightSensor.CanStartMinigame)
        {
            return true;
        }

        ISensorMinigame game = Screen != null ? Screen.Minigame : null;
        return rightSensor.IsRevealingMap || (game != null && game.IsActive);
    }

    /// <summary>Conecta las referencias visuales (llamado desde ProvisionalSensorScreens).</summary>
    public void Configure(SensorScreen owner, TextMesh text, Renderer display, AudioClip clip)
    {
        screen = owner;
        label = text;
        displayRenderer = display;
        if (clip != null)
            staticClip = clip;
    }

    private bool IsFocused
    {
        get
        {
            SensorScreen owner = Screen;
            return owner != null && owner.IsFocused;
        }
    }

    private void Awake()
    {
        staticSource = GetComponent<AudioSource>();
        staticSource.playOnAwake = false;
        staticSource.loop = true;
        staticSource.spatialBlend = 0f;
    }

    private void Start()
    {
        // Cargar el clip de estática desde Resources si no se asignó en el Inspector.
        if (staticClip == null)
            staticClip = Resources.Load<AudioClip>("ui_static");
    }

    private void LateUpdate()
    {
        bool focused = IsFocused && !ShowsContent();

        if (focused && !wasFocused)
        {
            // Acaba de enfocar: arranca la estática.
            if (staticClip != null)
            {
                staticSource.clip = staticClip;
                staticSource.volume = 0.5f;
                staticSource.Play();
            }
        }
        else if (!focused && wasFocused)
        {
            // Dejó de enfocar: para la estática.
            staticSource.Stop();
        }

        wasFocused = focused;
        Refresh(focused);
    }

    private void Refresh(bool focused)
    {
        if (!focused)
        {
            if (label != null) label.text = string.Empty;
            if (displayRenderer != null)
            {
                if (block == null) block = new MaterialPropertyBlock();
                block.SetColor(EmissionColorId, Color.black);
                displayRenderer.SetPropertyBlock(block);
            }
            return;
        }

        // Efecto de estática visual: parpadeo entre negro y gris.
        float flicker = Random.value > 0.5f ? 0.15f : 0.02f;
        if (displayRenderer != null)
        {
            if (block == null) block = new MaterialPropertyBlock();
            block.SetColor(EmissionColorId, new Color(flicker, flicker, flicker));
            displayRenderer.SetPropertyBlock(block);
        }

        if (label != null)
        {
            label.text = "SIN SEÑAL";
        }
    }

    private void OnDestroy()
    {
        if (staticSource != null && staticSource.isPlaying)
            staticSource.Stop();
    }
}