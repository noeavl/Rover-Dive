using System;
using UnityEngine;

/// <summary>
/// Minijuego provisional de S3-03: mientras hay un intento en curso dibuja un panel con un
/// botón «Resolver minijuego» para poder probar el acceso a las pantallas y el inicio de
/// escaneos. Se reemplaza por los minijuegos concretos de S3-04, S3-06 y S3-08.
/// </summary>
public class ProvisionalSensorMinigame : MonoBehaviour, ISensorMinigame
{
    private const float PanelWidth = 380f;
    private const float PanelHeight = 74f;
    private const float PanelBottomMargin = 150f;

    [Tooltip("Dato del escaneo entregado al resolver (distancia frontal para el Sensor Frente).")]
    [SerializeField] private float scanParameter;

    /// <inheritdoc/>
    public bool IsActive { get; private set; }

    /// <summary>Cantidad de intentos iniciados.</summary>
    public int BeginCount { get; private set; }

    /// <summary>Cantidad de intentos abandonados sin resolver.</summary>
    public int AbortCount { get; private set; }

    /// <summary>Dato del escaneo entregado al resolver.</summary>
    public float ScanParameter
    {
        get => scanParameter;
        set => scanParameter = value;
    }

    /// <inheritdoc/>
    public event Action<float> Solved;

    /// <inheritdoc/>
    public void Begin()
    {
        IsActive = true;
        BeginCount++;
    }

    /// <inheritdoc/>
    public void Abort()
    {
        if (!IsActive)
        {
            return;
        }

        IsActive = false;
        AbortCount++;
    }

    /// <summary>Resuelve el intento en curso. No hace nada si no hay intento.</summary>
    public void Solve()
    {
        if (!IsActive)
        {
            return;
        }

        IsActive = false;
        Solved?.Invoke(scanParameter);
    }

    private void OnGUI()
    {
        if (!IsActive)
        {
            return;
        }

        var panel = new Rect(
            (Screen.width - PanelWidth) / 2f,
            Screen.height - PanelBottomMargin,
            PanelWidth,
            PanelHeight);

        GUI.Box(panel, "Minijuego provisional (lo reemplazan S3-04 / S3-06 / S3-08)");
        if (GUI.Button(new Rect(panel.x + 20f, panel.y + 30f, panel.width - 40f, 32f), "Resolver minijuego"))
        {
            Solve();
        }
    }
}
