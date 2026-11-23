using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Conecta el clip de luz fluorescente del diseño con el <see cref="CabinAudioController"/> de la escena
/// (S5-17). Es idempotente: si el clip ya está asignado solo se vuelve a dejar la referencia resuelta, así
/// que se puede ejecutar las veces que haga falta.
///
/// Mismo motivo que <see cref="VehiclePowerInstaller"/> y <see cref="VehicleOxygenInstaller"/>: en este
/// proyecto todo lo que vive en la escena entra por un instalador de editor y nunca editando el YAML a
/// mano, porque un merge ya dejó una vez un mando fuera de la escena y un instalador re-ejecutable lo
/// repara en un comando.
/// </summary>
public static class FluorescentLightInstaller
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    /// <summary>Clip del diseño (GDD 12, «Sensor Frontal / Trasero»).</summary>
    public const string ClipPath = "Assets/Audio/SFX/fluorescent_light.wav";

    [MenuItem("Tools/Rover-Dive/Install Fluorescent Light Clip in SampleScene")]
    public static void InstallInSampleScene()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (InstallInScene(scene) != null)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    /// <summary>
    /// Como <see cref="InstallInSampleScene"/>, pero reporta si la escena quedó con el clip asignado.
    /// Lo usa el runner de aplicación por lotes; el menú de editor no necesita el retorno.
    /// </summary>
    public static bool ApplyClip()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        CabinAudioController audio = InstallInScene(scene);
        if (audio == null)
        {
            return false;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return true;
    }

    /// <summary>
    /// Asigna el clip de luz fluorescente al <see cref="CabinAudioController"/> de <paramref name="scene"/>
    /// y deja su referencia resuelta. Devuelve el controlador, o null si no hay escena/audio.
    /// </summary>
    public static CabinAudioController InstallInScene(Scene scene)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
        if (clip == null)
        {
            Debug.LogError("[FluorescentLightInstaller] No se encontró el clip en " + ClipPath + ".");
            return null;
        }

        CabinAudioController audio = Object.FindFirstObjectByType<CabinAudioController>();
        if (audio == null)
        {
            Debug.LogError("[FluorescentLightInstaller] No hay CabinAudioController en la escena.");
            return null;
        }

        SerializedObject serialized = new SerializedObject(audio);
        SerializedProperty property = serialized.FindProperty("fluorescentClip");
        if (property == null)
        {
            Debug.LogError("[FluorescentLightInstaller] CabinAudioController no declara 'fluorescentClip'.");
            return null;
        }

        if (property.objectReferenceValue != clip)
        {
            property.objectReferenceValue = clip;
            serialized.ApplyModifiedProperties();
            Debug.Log("[FluorescentLightInstaller] Clip de luz fluorescente asignado al CabinAudioController.");
        }

        EditorUtility.SetDirty(audio);
        return audio;
    }
}