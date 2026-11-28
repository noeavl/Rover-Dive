using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// La pantalla de Game Over en escena (S5-04, Escenario 5): aparece cuando termina la percepción del
/// accidente y espera al jugador con la causa y dos salidas, <b>Reintentar</b> (vuelve al inicio del nivel
/// con estado inicial) y <b>Menu</b>. Texto blanco sobre negro y solo mouse, igual que el arranque (S5-14)
/// y la pausa (S5-15), con las mismas piezas de <see cref="MenuGui"/>.
/// <para>
/// Como la pausa, congela el juego y suelta el cursor mientras está abierta: tras la derrota no queda nada
/// que simular, y el oxígeno, la energía y el monstruo no deben seguir corriendo bajo la pantalla.
/// </para>
/// <para>
/// <b>Lo que esta HU no hace.</b> Las tres secuencias de muerte, una por causa, son una HU aparte; aquí la
/// causa es el texto que acompaña al título.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class GameOverMenuHost : MonoBehaviour
{
    public static GameOverMenuHost Instance { get; private set; }

    private GameOverMenu menu;
    private bool open;
    private readonly List<CabinCameraLook> looks = new List<CabinCameraLook>();

    public bool IsOpen => open;

    public GameOverMenu Menu => menu;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    /// <summary>Entrada por defecto de <see cref="GameFlow.ShowGameOver"/>.</summary>
    public static void Show(VehicleDestructionCause cause)
    {
        if (!Application.isPlaying)
        {
            return;
        }

        EnsureExists().Open(cause);
    }

    public static GameOverMenuHost EnsureExists()
    {
        if (Instance != null)
        {
            return Instance;
        }

        var go = new GameObject("GameOverMenu");
        DontDestroyOnLoad(go);
        return go.AddComponent<GameOverMenuHost>();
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

    /// <summary>Muestra la derrota con su causa y congela la partida.</summary>
    public void Open(VehicleDestructionCause cause)
    {
        if (open)
        {
            return;
        }

        menu = new GameOverMenu(cause, Retry, ToMainMenu);
        open = true;

        // La cabina no debe capturar el cursor ni responder mientras el jugador elige.
        looks.Clear();
        foreach (CabinCameraLook look in FindObjectsByType<CabinCameraLook>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (look.enabled)
            {
                looks.Add(look);
                look.enabled = false;
            }
        }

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

        // La cabina del intento perdido se va con la recarga de escena; devolver la cámara solo tiene
        // sentido para las que sigan vivas.
        foreach (CabinCameraLook look in looks)
        {
            if (look != null)
            {
                look.enabled = true;
            }
        }

        looks.Clear();
    }

    private void Retry()
    {
        GameFlow flow = GameFlow.EnsureExists();
        Close();
        flow.RetryCurrentMission();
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
        int font = MenuGui.FontSize(0.045f);
        float rowH = font * 1.6f;
        float colW = Mathf.Min(w, h * 1.2f);
        float x = (w - colW) / 2f;

        MenuGui.Label(new Rect(x, h * 0.1f, colW, h * 0.15f), GameOverMenu.Title, MenuGui.FontSize(0.1f));
        MenuGui.Label(new Rect(x, h * 0.26f, colW, h * 0.08f), menu.CauseText, font);

        float y = h * 0.42f;
        foreach (GameOverEntry entry in GameOverMenu.Entries)
        {
            if (MenuGui.Button(new Rect(x, y, colW, rowH), GameOverMenu.EntryLabel(entry), font))
            {
                menu.Select(entry);
                return;
            }

            y += rowH * 1.15f;
        }
    }
}
