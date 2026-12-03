using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Menú de debug (Ctrl+Shift+N): superpone una lista con «Nivel 1», «Nivel 2», «Vuelo libre» y
/// «Cerrar». Mientras está abierto congela la partida (tiempo y audio) y suelta el cursor, como la
/// pausa, y suspende el controlador de vuelo libre para que el ratón no gire la cámara al elegir.
/// Cambiar de nivel delega en <see cref="GameFlow.LoadMission"/> (recarga la escena, como el paso
/// de misión) y el vuelo libre en <see cref="VehicleNoClipController.ToggleNoClip"/>, que ya no lee
/// la tecla por su cuenta.
/// </summary>
[DisallowMultipleComponent]
public class DebugMenuHost : MonoBehaviour
{
    public static DebugMenuHost Instance { get; private set; }

    private DebugMenu menu;
    private VehicleNoClipController noClip;
    private readonly List<CabinCameraLook> looks = new List<CabinCameraLook>();

    public bool IsOpen { get; private set; }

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

    public static DebugMenuHost EnsureExists()
    {
        if (Instance != null)
        {
            return Instance;
        }

        var go = new GameObject("DebugMenuHost");
        DontDestroyOnLoad(go);
        return go.AddComponent<DebugMenuHost>();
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
            if (IsOpen)
            {
                Close();
            }

            Instance = null;
        }
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        bool ctrl = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
        bool shift = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
        if (ctrl && shift && keyboard.nKey.wasPressedThisFrame)
        {
            Toggle();
        }
    }

    /// <summary>Abre el menú si se puede; si ya está abierto, lo cierra.</summary>
    public void Toggle()
    {
        if (IsOpen)
        {
            Close();
            return;
        }

        GameFlowPhase phase = GameFlow.Instance != null ? GameFlow.Instance.Phase : GameFlowPhase.Idle;
        bool pauseOpen = PauseMenuHost.Instance != null && PauseMenuHost.Instance.IsOpen;
        bool startMenuOpen = StartMenuHost.Instance != null && StartMenuHost.Instance.IsOpen;
        if (CanOpen(phase, pauseOpen, startMenuOpen))
        {
            Open();
        }
    }

    /// <summary>¿Tiene sentido abrir el menú en esta fase y sin otro menú encima?</summary>
    public static bool CanOpen(GameFlowPhase phase, bool pauseOpen, bool startMenuOpen)
    {
        if (pauseOpen || startMenuOpen)
        {
            return false;
        }

        return phase == GameFlowPhase.Playing || phase == GameFlowPhase.Idle;
    }

    /// <summary>Abre el menú, congela la partida y suspende cámara y vuelo libre.</summary>
    public void Open()
    {
        if (IsOpen)
        {
            return;
        }

        menu = new DebugMenu(LoadMission, Fly, () => IsFlying, Close);
        IsOpen = true;

        looks.Clear();
        foreach (CabinCameraLook look in FindObjectsByType<CabinCameraLook>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (look.enabled)
            {
                looks.Add(look);
                look.enabled = false;
            }
        }

        noClip = FindFirstObjectByType<VehicleNoClipController>();
        if (noClip != null)
        {
            noClip.enabled = false;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Freeze(true);
    }

    /// <summary>Cierra el menú y devuelve la partida (y el vuelo libre, si estaba) al instante previo.</summary>
    public void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        IsOpen = false;
        Freeze(false);

        foreach (CabinCameraLook look in looks)
        {
            if (look != null)
            {
                look.enabled = true;
            }
        }
        looks.Clear();

        if (noClip != null)
        {
            noClip.enabled = true;
            noClip = null;
        }
    }

    private bool IsFlying
    {
        get
        {
            if (noClip != null)
            {
                return noClip.IsActive;
            }

            VehicleNoClipController found = FindFirstObjectByType<VehicleNoClipController>();
            return found != null && found.IsActive;
        }
    }

    private void Fly()
    {
        Close();
        VehicleNoClipController target = noClip != null ? noClip : FindFirstObjectByType<VehicleNoClipController>();
        if (target != null)
        {
            target.ToggleNoClip();
        }
    }

    private void LoadMission(int mission)
    {
        Close();
        GameFlow.EnsureExists().LoadMission?.Invoke(mission);
    }

    private static void Freeze(bool frozen)
    {
        Time.timeScale = frozen ? 0f : 1f;
        AudioListener.pause = frozen;
    }

    private void LateUpdate()
    {
        if (!IsOpen)
        {
            return;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OnGUI()
    {
        if (!IsOpen || menu == null)
        {
            return;
        }

        MenuGui.Background();
        float w = Screen.width;
        float h = Screen.height;
        int font = MenuGui.FontSize(0.05f);
        float rowH = font * 1.6f;
        float colW = Mathf.Min(w, h * 1.2f);
        float x = (w - colW) / 2f;

        MenuGui.Label(new Rect(x, h * 0.12f, colW, h * 0.12f), DebugMenu.Title, MenuGui.FontSize(0.09f));

        float y = h * 0.34f;
        foreach (DebugMenuEntry entry in DebugMenu.Entries)
        {
            if (MenuGui.Button(new Rect(x, y, colW, rowH), DebugMenu.EntryLabel(entry, IsFlying), font))
            {
                menu.Select(entry);
            }

            y += rowH * 1.15f;
        }

        MenuGui.Label(new Rect(x, h * 0.86f, colW, rowH), "Ctrl+Shift+N para cerrar", MenuGui.FontSize(0.03f));
    }
}
