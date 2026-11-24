using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>S5-20 — Configuración de los cuatro avisos de interfaz de los minijuegos.</summary>
public static class MinigameUiAudioSetup
{
    public const string ClickClip = "Assets/Audio/UI/ui_click.wav";
    public const string SuccessClip = "Assets/Audio/UI/ui_success.wav";
    public const string ErrorClip = "Assets/Audio/UI/ui_error.wav";
    public const string ResetClip = "Assets/Audio/UI/ui_reset.wav";
    public const string StaticClip = "Assets/Audio/UI/ui_static.wav";

    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    public static readonly IReadOnlyList<string> Clips =
        new List<string> { ClickClip, SuccessClip, ErrorClip, ResetClip, StaticClip };

    [MenuItem("Tools/Rover-Dive/Audio/Importar avisos de minijuegos")]
    public static void ConfigureClips()
    {
        foreach (string path in Clips)
        {
            AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null)
            {
                Debug.LogError("MinigameUiAudioSetup: no se pudo importar " + path);
                continue;
            }

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
            settings.sampleRateOverride = 44100;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;

            importer.forceToMono = true;
            importer.loadInBackground = false;
            importer.SaveAndReimport();
        }
    }

    [MenuItem("Tools/Rover-Dive/Audio/Instalar avisos de minijuegos en SampleScene")]
    public static void InstallInSampleScene()   // idempotente
    {
        ConfigureClips();

        UnityEngine.SceneManagement.Scene scene =
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        CabinAudioController controller =
            Object.FindFirstObjectByType<CabinAudioController>();
        if (controller == null)
        {
            Debug.LogError(
                "[MinigameUiAudioSetup] No se encontró CabinAudioController en SampleScene.");
            return;
        }

        SerializedObject so = new SerializedObject(controller);
        so.FindProperty("uiClickClip").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<AudioClip>(ClickClip);
        so.FindProperty("uiSuccessClip").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<AudioClip>(SuccessClip);
        so.FindProperty("uiErrorClip").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<AudioClip>(ErrorClip);
        so.FindProperty("uiResetClip").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<AudioClip>(ResetClip);
        so.ApplyModifiedProperties();

        // Asignar el clip de estática al Sensor Derecho (NoSignalScreenView).
        var noSignal = Object.FindFirstObjectByType<NoSignalScreenView>();
        if (noSignal != null)
        {
            SerializedObject noSo = new SerializedObject(noSignal);
            noSo.FindProperty("staticClip").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>(StaticClip);
            noSo.ApplyModifiedProperties();
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log("[MinigameUiAudioSetup] Cuatro avisos asignados al AudioManager.");
    }
}