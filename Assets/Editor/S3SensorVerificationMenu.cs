using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Punto de entrada de escritorio para la verificación de aceptación de S3-01.
/// Ejecuta todas las comprobaciones de <see cref="SensorVerification"/> desde el menú
/// del Editor (sin necesidad de Play Mode), las reporta en la consola y deja un informe
/// Markdown en <c>Logs/S3-01-verification.md</c>.
/// </summary>
public static class S3SensorVerificationMenu
{
    private const string MenuPath = "Rover-Dive/Verificar S3-01 (Sensores)";
    private const string ReportFileName = "S3-01-verification.md";

    [MenuItem(MenuPath)]
    public static void RunVerification()
    {
        var checks = SensorVerification.RunAll();
        int passed = 0;

        foreach (var check in checks)
        {
            if (check.Passed)
            {
                passed++;
                Debug.Log("[S3-01][OK] " + check.Name);
            }
            else
            {
                Debug.LogError("[S3-01][FALLO] " + check.Name + ": " + check.Details);
            }
        }

        string summary = SensorVerification.BuildSummary(checks);
        if (passed == checks.Count)
        {
            Debug.Log("[S3-01] " + summary);
        }
        else
        {
            Debug.LogError("[S3-01] " + summary);
        }

        string reportPath = WriteReport(checks);
        Debug.Log("[S3-01] Informe escrito en " + reportPath);

        EditorUtility.DisplayDialog(
            "Verificación S3-01",
            summary + "\n\nInforme:\n" + reportPath,
            "Cerrar");
    }

    private static string WriteReport(System.Collections.Generic.IReadOnlyList<SensorVerificationCheck> checks)
    {
        string repositoryRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string logsDirectory = Path.Combine(repositoryRoot, "Logs");
        Directory.CreateDirectory(logsDirectory);

        string reportPath = Path.Combine(logsDirectory, ReportFileName);
        File.WriteAllText(reportPath, SensorVerification.BuildReport(checks));
        return reportPath;
    }
}
