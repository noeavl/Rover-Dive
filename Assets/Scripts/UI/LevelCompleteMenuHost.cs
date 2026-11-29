using UnityEngine;

/// <summary>
/// La pantalla de cierre de nivel en escena (GDD 17.3 corregido por P14): después del fundido a negro del
/// nivel 1, sobre ese fondo aparecen dos botones, <b>Siguiente nivel</b> y <b>Menu</b>. Sin título y sin
/// texto de «Nivel completado».
/// <para>
/// Congela el juego mientras está abierta, como la pausa y el Game Over: el intento ya terminó y el motor,
/// el oxígeno y las amenazas no deben seguir corriendo detrás del negro. La cámara de la cabina ya quedó
/// apagada por <see cref="GameFlow"/> al cruzar la meta.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class LevelCompleteMenuHost : MonoBehaviour
{
    public static LevelCompleteMenuHost Instance { get; private set; }

    private LevelCompleteMenu menu;
    private bool open;

    public bool IsOpen => open;

    public LevelCompleteMenu Menu => menu;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    /// <summary>Entrada por defecto de <see cref="GameFlow.ShowLevelComplete"/>.</summary>
    public static void Show(int mission)
    {
        if (!Application.isPlaying)
        {
            return;
        }

        EnsureExists().Open(mission);
    }

    public static LevelCompleteMenuHost EnsureExists()
    {
        if (Instance != null)
        {
            return Instance;
        }

        var go = new GameObject("LevelCompleteMenu");
        DontDestroyOnLoad(go);
        return go.AddComponent<LevelCompleteMenuHost>();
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
            if (open)
            {
                Close();
            }

            Instance = null;
        }
    }

    /// <summary>Muestra el cierre del nivel y congela la partida.</summary>
    public void Open(int mission)
    {
        if (open)
        {
            return;
        }

        menu = new LevelCompleteMenu(mission, ContinueToNextLevel, ToMainMenu);
        open = true;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Freeze(true);
    }

    /// <summary>Cierra la pantalla y descongela. No decide a dónde va el jugador: eso ya se eligió.</summary>
    public void Close()
    {
        if (!open)
        {
            return;
        }

        open = false;
        menu = null;
        Freeze(false);
    }

    private void ContinueToNextLevel()
    {
        GameFlow flow = GameFlow.EnsureExists();
        Close();
        flow.ContinueToNextMission();
    }

    private void ToMainMenu()
    {
        GameFlow flow = GameFlow.EnsureExists();
        Close();
        flow.Abandon();
        flow.LoadMission?.Invoke(GameFlow.NoMission); // sin nivel instalado: el menú de arranque queda encima
        StartMenuHost.EnsureExists().Open(StartMenuScreen.Main);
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
        int font = MenuGui.FontSize(0.05f);
        float rowH = font * 1.8f;
        float colW = Mathf.Min(w, h * 1.2f);
        float x = (w - colW) / 2f;

        float y = h * 0.42f;
        foreach (LevelCompleteEntry entry in LevelCompleteMenu.Entries)
        {
            if (MenuGui.Button(new Rect(x, y, colW, rowH), LevelCompleteMenu.EntryLabel(entry), font))
            {
                menu.Select(entry);
                return;
            }

            y += rowH * 1.2f;
        }
    }
}