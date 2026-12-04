using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Calibración de la cama de ambiente del AudioManager. La escena quedó serializada a 0.35 desde el audio
/// base (S1-05), mientras la mezcla documentada usa 0.45; a 0.35 el ambiente sonaba ≈ 2.4 dB bajo y el
/// loop nuevo del nivel 2 se leía como un siseo lejano. El instalador deja el fader en el valor de la
/// tabla de niveles, sin tocar los clips (que siguen a −23 LUFS, dentro de la regla Sony ASWG-R001).
/// Sigue el patrón de los demás instaladores de audio: re-ejecutable, nunca edita el YAML a mano.
/// </summary>
public static class AmbientMixInstaller
{
    /// <summary>
    /// Fader del ambiente: 0.42 sube 1.7 dB la cama respecto del 0.35 del audio base sin empatarla con la
    /// cabina (0.45), que es lo que pasaría a 0.45. Mantiene la escalera del proyecto: ambiente &lt; cabina
    /// &lt; motor (0.42 &lt; 0.45 &lt; 0.50).
    /// </summary>
    public const float AmbientVolume = 0.42f;

    private const string ScenePath = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Tools/Rover-Dive/Audio/Calibrar ambiente de la escena")]
    public static void InstallInSampleScene()
    {
        // Re-ejecutarlo con la escena abierta no debe tirar cambios sin guardar del usuario.
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogWarning("[AmbientMixInstaller] Instalación cancelada: hay cambios sin guardar en la escena abierta.");
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (InstallInScene(scene))
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    /// <summary>Deja <c>ambientVolume</c> en <see cref="AmbientVolume"/>; devuelve true si cambió algo.</summary>
    public static bool InstallInScene(Scene scene)
    {
        CabinAudioController audio = Object.FindFirstObjectByType<CabinAudioController>();
        if (audio == null)
        {
            Debug.LogError("[AmbientMixInstaller] No hay CabinAudioController en la escena.");
            return false;
        }

        var serialized = new SerializedObject(audio);
        SerializedProperty volume = serialized.FindProperty("ambientVolume");
        if (volume == null)
        {
            Debug.LogError("[AmbientMixInstaller] CabinAudioController no declara 'ambientVolume'.");
            return false;
        }

        if (Mathf.Approximately(volume.floatValue, AmbientVolume))
        {
            return false;
        }

        volume.floatValue = AmbientVolume;
        serialized.ApplyModifiedProperties();
        EditorUtility.SetDirty(audio);
        Debug.Log("[AmbientMixInstaller] Ambiente calibrado a " + AmbientVolume + ".");
        return true;
    }
}