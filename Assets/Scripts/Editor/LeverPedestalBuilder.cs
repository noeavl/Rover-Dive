// Assets/Scripts/Editor/LeverPedestalBuilder.cs
using UnityEngine;

/// <summary>
/// Soporte de piso de las consolas de palancas (marchas y dirección).
/// </summary>
public static class LeverPedestalBuilder
{
    public const string GearPedestalName = "Pedestal_GearLever";
    public const string DirectionPedestalName = "Pedestal_DirectionLever";

    /// <summary>Devuelve el soporte de la consola; en este paso todavía no construye nada.</summary>
    public static Transform EnsurePedestal(Transform vehicleRoot, Transform console, string pedestalName)
    {
        return null;
    }

    /// <summary>Centro de la cara superior o inferior de una pieza, en coordenadas de mundo.</summary>
    public static Vector3 FaceCenter(Transform piece, bool top)
    {
        return piece != null ? piece.position : Vector3.zero;
    }
}