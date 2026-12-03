using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Menú de pausa (S5-15): ESC pausa la partida y vuelve a apretarlo la reanuda. Mientras está abierto congela
/// el juego (tiempo y audio: oxígeno, energía, monstruo y física del foco) y suelta el cursor; la cabina no
/// responde. Texto blanco sobre negro y solo mouse; ESC es la única tecla y solo abre y cierra.
/// Reiniciar nivel recarga la misión en curso (estado inicial, como tras una caída) y Menu abandona el
/// intento y abre el menú de arranque.
/// </summary>
[DisallowMultipleComponent]
public class PauseMenuHost : MonoBehaviour
{
    public static PauseMenuHost Instance { get; private set; }

    private PauseMenu menu;
    private bool open;
    private readonly List<CabinCameraLook> looks = new List<CabinCameraLook>();

    public bool IsOpen => open;

    public PauseMenu Menu => menu;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Application.isPlaying)
        {
            EnsureExists();
        }
    }

    public static PauseMenuHost EnsureExists()
    {
        if (Instance != null)
        {
            return Instance;
        }

        var go = new GameObject("PauseMenu");
        DontDestroyOnLoad(go);
        return go.AddComponent<PauseMenuHost>();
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

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame)
        {
            return;
        }

        if (open)
        {
            Close();
        }
        else if (CanPauseNow())
        {
            Open();
        }
    }

    private static bool CanPauseNow()
    {
        GameFlowPhase phase = GameFlow.Instance != null ? GameFlow.Instance.Phase : GameFlowPhase.Idle;
        bool startMenuOpen = StartMenuHost.Instance != null && StartMenuHost.Instance.IsOpen;
        bool debugMenuOpen = DebugMenuHost.Instance != null && DebugMenuHost.Instance.IsOpen;
        return !debugMenuOpen && PauseMenu.CanPause(phase, startMenuOpen);
    }

    /// <summary>Abre la pausa y congela la partida.</summary>
    public void Open()
    {
        if (open)
        {
            return;
        }

        menu = new PauseMenu(Close, Restart, ToMainMenu);
        open = true;

        // La cabina no debe capturar el cursor ni responder; se recuerdan para devolverlas al reanudar.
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

    /// <summary>Cierra la pausa y devuelve la partida al instante exacto en que se interrumpió.</summary>
    public void Close()
    {
        if (!open)
        {
            return;
        }

        open = false;
        Freeze(false);
        foreach (CabinCameraLook look in looks)
        {
            if (look != null)
            {
                look.enabled = true; // OnEnable vuelve a capturar el cursor
            }
        }

        looks.Clear();
    }

    private void Restart()
    {
        GameFlow flow = GameFlow.EnsureExists();
        int mission = flow.CurrentMission;
        Close();
        flow.LoadMission?.Invoke(mission);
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

        if (menu.Screen == PauseMenuScreen.Options)
        {
            if (MenuGui.OptionsPanel(new Rect(x, h * 0.15f, colW, h * 0.6f)))
            {
                menu.Back();
            }

            return;
        }

        MenuGui.Label(new Rect(x, h * 0.1f, colW, h * 0.15f), PauseMenu.Title, MenuGui.FontSize(0.1f));
        float y = h * 0.32f;
        foreach (PauseMenuEntry entry in PauseMenu.Entries)
        {
            if (MenuGui.Button(new Rect(x, y, colW, rowH), PauseMenu.EntryLabel(entry), font))
            {
                menu.Select(entry);
            }

            y += rowH * 1.15f;
        }
    }
}
