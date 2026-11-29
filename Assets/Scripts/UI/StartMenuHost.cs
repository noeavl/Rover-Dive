using UnityEngine;

/// <summary>
/// Pantalla de arranque (S5-14): lo primero que ve el jugador y también la pantalla de créditos del final.
/// Texto blanco sobre negro, solo mouse. Mientras está abierta congela el juego (tiempo y audio) y suelta
/// el cursor; elegir una misión recarga la escena con esa misión, igual que el paso de misión de
/// <see cref="GameFlow"/>. Si en el Editor se elige otra cosa que la Misión 1 al dar Play, no aparece.
/// </summary>
[DisallowMultipleComponent]
public class StartMenuHost : MonoBehaviour
{
    public static StartMenuHost Instance { get; private set; }

    private StartMenu menu;
    private bool open;
    private StartMenuMusic music;

    public bool IsOpen => open;

    public StartMenu Menu => menu;

    /// <summary>La música de la pantalla (S6-01). Se crea la primera vez que se pide.</summary>
    public StartMenuMusic Music => music != null ? music : (music = gameObject.AddComponent<StartMenuMusic>());

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    // Antes de cargar la escena: sin nivel instalado, así el avance no registra la misión 1 como jugada.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        if (!Application.isPlaying || LevelSession.MissionToInstall != GameFlow.FirstMission)
        {
            return;
        }

        LevelSession.MissionToInstall = 0;
        EnsureExists().Open(StartMenuScreen.Main);
    }

    public static StartMenuHost EnsureExists()
    {
        if (Instance != null)
        {
            return Instance;
        }

        var go = new GameObject("StartMenu");
        DontDestroyOnLoad(go);
        return go.AddComponent<StartMenuHost>();
    }

    /// <summary>Muestra los créditos como final del juego (al volver, queda el menú de arranque).</summary>
    public static void ShowCredits()
    {
        if (Application.isPlaying)
        {
            EnsureExists().Open(StartMenuScreen.Credits);
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            if (music != null) music.Cut();
            Freeze(false);
        }
    }

    public void Open(StartMenuScreen screen)
    {
        GameFlow flow = GameFlow.EnsureExists();
        menu = new StartMenu(flow.Progress, StartMission, () => flow.QuitGame?.Invoke());
        menu.Show(screen);
        open = true;
        flow.Fader.Alpha = 0f; // el menú trae su propio fondo negro
        Freeze(true);
        Music.Play();          // la música del menú suena con el juego congelado (GDD § 12)
    }

    /// <summary>
    /// Entra a la misión elegida: corta la música del menú, descongela el juego y carga el nivel. El corte va
    /// antes de <see cref="Freeze"/> para que no se mezcle con el ambiente del nivel (Regla 2 de S6-01).
    /// </summary>
    public void StartMission(int mission)
    {
        Music.Cut();
        open = false;
        Freeze(false);
        GameFlow.EnsureExists().LoadMission?.Invoke(mission);
    }

    private static void Freeze(bool frozen)
    {
        Time.timeScale = frozen ? 0f : 1f;
        AudioListener.pause = frozen;
    }

    private void LateUpdate()
    {
        if (!open)
        {
            return;
        }

        // La cabina no debe capturar el cursor ni responder mientras el menú está abierto.
        foreach (CabinCameraLook look in FindObjectsByType<CabinCameraLook>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            look.enabled = false;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OnGUI()
    {
        if (!open || menu == null)
        {
            return;
        }

        MenuGui.Background();
        float w = Screen.width;
        float h = Screen.height;
        int font = MenuGui.FontSize(0.045f);
        float rowH = font * 1.6f; // 6 entradas + título caben con margen en cualquier resolución
        float colW = Mathf.Min(w, h * 1.2f);
        float x = (w - colW) / 2f;

        switch (menu.Screen)
        {
            case StartMenuScreen.Main:
                MenuGui.Label(new Rect(x, h * 0.06f, colW, h * 0.15f), StartMenu.Title, MenuGui.FontSize(0.1f));
                float y = h * 0.27f;
                foreach (StartMenuEntry entry in StartMenu.Entries)
                {
                    if (MenuGui.Button(new Rect(x, y, colW, rowH), StartMenu.EntryLabel(entry), font))
                    {
                        menu.Select(entry);
                    }

                    y += rowH * 1.15f;
                }

                break;

            case StartMenuScreen.ConfirmNewGame:
                MenuGui.Label(new Rect(x, h * 0.3f, colW, h * 0.2f),
                    "Esto borra todo tu avance y empieza desde la misión 1.\n¿Continuar?", font);
                if (MenuGui.Button(new Rect(x, h * 0.55f, colW, rowH), "Sí, borrar y empezar", font))
                {
                    menu.ConfirmNewGame();
                }

                if (MenuGui.Button(new Rect(x, h * 0.55f + rowH * 1.15f, colW, rowH), "Cancelar", font))
                {
                    menu.Back();
                }

                break;

            case StartMenuScreen.Load:
                MenuGui.Label(new Rect(x, h * 0.1f, colW, h * 0.12f), "Cargar", MenuGui.FontSize(0.07f));
                float ly = h * 0.28f;
                foreach (int mission in menu.LoadableMissions)
                {
                    if (MenuGui.Button(new Rect(x, ly, colW, rowH), StartMenu.MissionTitle(mission), font))
                    {
                        menu.LoadMission(mission);
                    }

                    ly += rowH * 1.15f;
                }

                if (MenuGui.Button(new Rect(x, ly + rowH * 0.5f, colW, rowH), "Volver", font))
                {
                    menu.Back();
                }

                break;

            case StartMenuScreen.Options:
                if (MenuGui.OptionsPanel(new Rect(x, h * 0.15f, colW, h * 0.6f)))
                {
                    menu.Back();
                }

                break;

            case StartMenuScreen.Credits:
                // La lista crece con el equipo: el alto de renglón se calcula sobre el espacio disponible
                // para que «Volver» siga entrando en pantalla con cualquier resolución y cualquier plantilla.
                float creditTop = h * 0.08f;
                float creditBottom = h * 0.86f;
                float creditRows = StartMenu.CreditsLines.Length + 2f;   // + renglón y medio del botón
                float creditRow = Mathf.Min(rowH, (creditBottom - creditTop) / creditRows);
                int creditFont = Mathf.Max(10, Mathf.RoundToInt(creditRow / 1.6f));
                float cy = creditTop;
                foreach (string line in StartMenu.CreditsLines)
                {
                    int size = line == StartMenu.Title ? Mathf.RoundToInt(creditFont * 1.4f) : creditFont;
                    MenuGui.Label(new Rect(x, cy, colW, creditRow), line, size);
                    cy += creditRow;
                }

                if (MenuGui.Button(new Rect(x, cy + creditRow * 0.5f, colW, creditRow), "Volver", creditFont))
                {
                    menu.Back();
                }

                break;
        }
    }
}
