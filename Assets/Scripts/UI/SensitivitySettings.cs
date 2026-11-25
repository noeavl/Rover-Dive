using UnityEngine;

/// <summary>
/// Sensibilidad del cursor elegida por el jugador (S5-14): valor entero de 1 a 10, guardado entre sesiones.
/// Es único para todo el juego: el mismo control (<see cref="MenuGui.OptionsPanel"/>) se abre desde el
/// arranque y, en S5-15, desde la pausa. <see cref="CabinCameraLook"/> escala su velocidad con
/// <see cref="Multiplier"/>.
/// </summary>
public static class SensitivitySettings
{
    public const int Min = 1;
    public const int Max = 10;

    /// <summary>Valor por defecto: deja la velocidad del cursor exactamente como estaba antes de S5-14.</summary>
    public const int Default = 5;

    public const string PrefKey = "RoverDive.CursorSensitivity";

    private static int value = -1;

    /// <summary>Sensibilidad de 1 a 10. Al asignarla se recorta al rango y se guarda.</summary>
    public static int Value
    {
        get
        {
            if (value < 0)
            {
                value = Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, Default), Min, Max);
            }

            return value;
        }
        set
        {
            int clamped = Mathf.Clamp(value, Min, Max);
            SensitivitySettings.value = clamped;
            PlayerPrefs.SetInt(PrefKey, clamped);
            PlayerPrefs.Save();
        }
    }

    /// <summary>Factor sobre la sensibilidad base del cursor: 1 en el valor por defecto.</summary>
    public static float Multiplier => Value / (float)Default;

    /// <summary>Olvida lo guardado y lo leído (pruebas).</summary>
    public static void ResetStored()
    {
        PlayerPrefs.DeleteKey(PrefKey);
        value = -1;
    }
}
