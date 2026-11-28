using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Registro de avance del juego (S5-13): misiones completadas, misión disponible y último nivel jugado, en un
/// único archivo JSON. Solo guarda avance por niveles: nunca posición, energía, oxígeno ni nada de mitad de
/// nivel. La ruta es inyectable para poder probarlo; el menú de arranque (S5-14) consume
/// <see cref="ContinueMission"/>, <see cref="UnlockedMissions"/> y <see cref="NewGame"/>.
/// </summary>
public class GameProgress
{
    public const string FileName = "progress.json";

    [Serializable]
    private class Data
    {
        public List<int> completedMissions = new List<int>();
        public int availableMission = GameFlow.FirstMission;
        public int lastPlayedMission = GameFlow.FirstMission;
    }

    private Data data = new Data();

    /// <summary>Archivo único donde vive el avance.</summary>
    public string Path { get; }

    /// <summary>Ruta por defecto: un solo archivo en <see cref="Application.persistentDataPath"/>.</summary>
    public static string DefaultPath => System.IO.Path.Combine(Application.persistentDataPath, FileName);

    /// <summary>Misiones completadas, en orden.</summary>
    public IReadOnlyList<int> CompletedMissions => data.completedMissions;

    /// <summary>Última misión desbloqueada (la 1 al empezar; la 2 tras completar la 1).</summary>
    public int AvailableMission => data.availableMission;

    /// <summary>Último nivel al que se entró (lo que retoma "Continuar").</summary>
    public int LastPlayedMission => data.lastPlayedMission;

    /// <summary>Misión que retoma "Continuar": el último nivel jugado.</summary>
    public int ContinueMission => IsUnlocked(data.lastPlayedMission) ? data.lastPlayedMission : GameFlow.FirstMission;

    /// <summary>Misiones que lista "Cargar": de la 1 a la disponible.</summary>
    public IReadOnlyList<int> UnlockedMissions
    {
        get
        {
            var list = new List<int>();
            for (int m = GameFlow.FirstMission; m <= data.availableMission; m++)
            {
                list.Add(m);
            }

            return list;
        }
    }

    public GameProgress(string path)
    {
        Path = path;
    }

    /// <summary>Lee el avance de <paramref name="path"/>; si no existe o está dañado, devuelve el estado inicial.</summary>
    public static GameProgress Load(string path)
    {
        var progress = new GameProgress(path);
        try
        {
            if (File.Exists(path))
            {
                Data loaded = JsonUtility.FromJson<Data>(File.ReadAllText(path));
                if (loaded != null)
                {
                    progress.data = Sanitize(loaded);
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[GameProgress] No se pudo leer '{path}': {e.Message}. Se empieza de cero.");
        }

        return progress;
    }

    public bool IsUnlocked(int mission)
    {
        return mission >= GameFlow.FirstMission && mission <= data.availableMission;
    }

    public bool IsCompleted(int mission)
    {
        return data.completedMissions.Contains(mission);
    }

    /// <summary>Se entró a un nivel: se recuerda como último jugado.</summary>
    public void RecordLevelStarted(int mission)
    {
        if (!IsValidMission(mission) || data.lastPlayedMission == mission)
        {
            return;
        }

        data.lastPlayedMission = mission;
        if (mission > data.availableMission)
        {
            data.availableMission = mission;
        }

        Save();
    }

    /// <summary>Nivel completado: queda registrado y se habilita el siguiente.</summary>
    public void RecordLevelCompleted(int mission)
    {
        if (!IsValidMission(mission))
        {
            return;
        }

        if (!data.completedMissions.Contains(mission))
        {
            data.completedMissions.Add(mission);
            data.completedMissions.Sort();
        }

        int next = Mathf.Min(mission + 1, GameFlow.FinalMission);
        if (next > data.availableMission)
        {
            data.availableMission = next;
        }

        Save();
    }

    /// <summary>Nueva partida: borra el avance y deja solo la misión 1 disponible.</summary>
    public void NewGame()
    {
        data = new Data();
        Save();
    }

    private void Save()
    {
        try
        {
            string dir = System.IO.Path.GetDirectoryName(Path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            // Se escribe a un temporal y se mueve encima, así un cierre a mitad no deja el archivo a medias.
            string temp = Path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(data, true));
            if (File.Exists(Path))
            {
                File.Delete(Path);
            }

            File.Move(temp, Path);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[GameProgress] No se pudo guardar '{Path}': {e.Message}");
        }
    }

    private static bool IsValidMission(int mission)
    {
        return mission >= GameFlow.FirstMission && mission <= GameFlow.FinalMission;
    }

    private static Data Sanitize(Data d)
    {
        d.completedMissions = d.completedMissions ?? new List<int>();
        d.completedMissions.RemoveAll(m => !IsValidMission(m));
        d.availableMission = Mathf.Clamp(d.availableMission, GameFlow.FirstMission, GameFlow.FinalMission);
        foreach (int m in d.completedMissions)
        {
            d.availableMission = Mathf.Max(d.availableMission, Mathf.Min(m + 1, GameFlow.FinalMission));
        }

        d.lastPlayedMission = Mathf.Clamp(d.lastPlayedMission, GameFlow.FirstMission, d.availableMission);
        return d;
    }
}
