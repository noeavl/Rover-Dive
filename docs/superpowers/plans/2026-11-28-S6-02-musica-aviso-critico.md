# S6-02 — La música del aviso crítico: el tiempo se agota

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que el estado crítico (oxígeno o energía al límite) y la cercanía del monstruo suenen con una música de alerta sostenida —entra, se mantiene y baja al salir—, por debajo de la alarma y de los efectos y por encima del ambiente y del motor.

**Architecture:** Un componente nuevo `CriticalWarningMusic`, instalado en el `GameObject` del `CabinAudioController`, con dos voces dedicadas (una por clip) ruteadas al grupo `SFX`. Lee el estado en solo lectura —`VehicleOxygenController.IsCritical && !IsDead`, la fracción de `VehicleEnergyController` y `CabinAudioController.AmbientTension` (la misma señal de cercanía que ya mueve el ambiente)— y decide una sola pista activa con prioridad monstruo > recurso. Las voces entran y salen con un fundido por `Tick(dt)`, nunca por frame ni por grupo del mixer. No se toca ningún umbral de juego.

**Tech Stack:** Unity 6000.0.83f1, C#, `AudioSource` / `AudioMixerGroup` (grupo `SFX` de `RoverAudioMixer.mixer`), NUnit EditMode, ffmpeg `loudnorm` + Python (`wave`, `numpy`) para el empalme del lazo.

**Spec:** `~/Documents/rover-dive/user-stories/s6.md` § S6-02; GDD § 12 «Warning Music — Objeto: Estado de alerta global» (`concept-definition.md:801-806`).

## Global Constraints

- Épica M-05; Sprint S6 (colchón 30/11–04/12); **2 SP**; asignado Noé; revisor Tobias. Rama `feature/S6-02-musica-aviso-critico` (base `main`).
- **Máximo 2 SP por HU** (SCRUM.md). Esta HU es 2 SP: no crece; si aparece trabajo extra, va a otra HU.
- **La HU es autosuficiente**: los IDs de otras HUs solo viven en `Bloqueada por`, `Desbloquea a` y `Alcance (Fuera)`; nunca en el cuerpo.
- **Regla 1:** los clips son los del diseño y se usan según el tipo de estado crítico. El GDD lista tres avisos, pero «Warning 2» y «Warning 3» comparten el mismo enlace (`concept-definition.md:805`): existen **dos audios distintos**. Decisión del PM (esta HU): **Warning 1 → oxígeno/energía** (pieza de 2:08, el estado sostenido) y **Warning 3 → monstruo cerca** (lazo corto de 19 s, el estado de aproximación). Los clips van serializados: cambiarlos es Inspector, no código.
- **Regla 2:** es música de fondo sostenida (`loop = true`); **no sustituye** a la alarma, que sigue siendo puntual (`loop = false`, `PlayAlarm()`).
- **Regla 3:** su volumen va por debajo de la alarma y de los efectos, y por encima del ambiente y del motor. Se cumple en las dos lecturas del proyecto: fader `0.65` (ambiente 0.45 < motor 0.60 < **0.65** < efectos 0.70 < alarma 0.85) y resultante **−30.7 LUFS** (ambiente calmado −38.9, ambiente tenso −33.9 < **−30.7** < respiración −29.1 < alarma −25.4).
- **Regla 4:** esta HU **no cambia** los umbrales ni el consumo de oxígeno y energía; solo lee el estado y le pone música.
- **Clips de origen:** `~/Downloads/warning_1_soundtrack.mp3` (2:07.97, estéreo 44.1 kHz, −16.97 LUFS, TP +0.02) y `~/Downloads/warning_3_soundtrack.wav` (19.20 s, estéreo 44.1 kHz, 32-bit, −17.94 LUFS, TP −0.87). Destino: `Assets/Audio/Music/warning_1_loop.wav` (127.97 s) y `warning_3_loop.wav` (19.14 s), **estéreo PCM 16-bit 44.1 kHz, normalizados a −24.0 LUFS / TP ≤ −1.5 dBTP**, DC a cero con `highpass=f=15`.
- **Volumen en la fuente:** `warningVolume = 0.65` → −24.0 + 20·log10(0.65) − 3 (master) ≈ **−30.7 LUFS**.
- **Entrada/salida suaves:** fundido de entrada 0.8 s y de salida 1.2 s sobre la voz propia; el ambiente no se toca.
- **Instalador re-ejecutable, nunca YAML a mano.** `.meta` obligatorio en cada archivo nuevo (`.cs`, `.wav`); `git status` limpio antes de stagear; un `git add` con una ruta inexistente aborta todo el stage sin avisar.
- **Pruebas por cableado, no por audio audible** (en batchmode no hay dispositivo de salida): qué fuente, qué clip, `loop`, volumen, grupo del mixer y transiciones de estado.
- **No retocar clips de otras HUs.** Un clip ajeno mal nivelado es un hallazgo para el PM, no una edición silenciosa.

## Review Focus

Cinco fallos que la historia implica y que ningún test cubre hoy; cada uno se ancla a la tarea que posee el código.

1. **El jugador muere con el oxígeno aún «crítico»** (`IsCritical` sigue en `true` a 0 unidades): sin tratar la muerte como salida, la música seguiría sonando sobre el golpe de muerte y el desvanecido del nivel. → Task 2.
2. **Oxígeno crítico y monstruo encima a la vez**: dos voces sonando serían el doble de cama y dos temas mezclados; debe quedar **una** pista activa, con prioridad, y la otra debe retomar al irse el monstruo. → Task 2.
3. **El monstruo se queda justo en el borde de «muy cerca»**: sin histéresis la música entra y sale 60 veces por segundo y se oye un tartamudeo. → Task 2.
4. **El instalador no se corrió o los clips faltan**: la partida debe seguir en silencio, sin excepción y sin inventar un sustituto sintetizado. → Task 2 y Task 3.
5. **Edición o arranque sin `CabinAudioController`, sin vehículo ni monstruo** (tutorial, escena de pruebas, batchmode): `Poll()` no puede lanzar. → Task 2.

## Decisión explícita (supuestos del spec que no se cumplen)

- **La energía no tiene estado crítico en el juego.** `VehicleEnergyController` expone `CurrentEnergy`/`MaxEnergy`/`IsDepleted` y ninguna señal de «crítico»; el GDD solo define 0 como corte total (`concept-definition.md:297`). Para cumplir el Escenario 1 sin tocar la mecánica (Regla 4), la música deriva **en solo lectura** la fracción de energía y la trata como crítica por debajo del **20 %** —el mismo umbral que el oxígeno y serializado en el Inspector para que el PM lo calibre. No se añade evento, estado ni consumo al tanque; cuando exista un estado crítico real de energía, la lectura de `Poll()` se sustituye por esa señal y la música no cambia.
- **La cercanía del monstruo no tiene evento.** La señal existente es `CabinAudioController.AmbientTension` (0 = calma, 1 = monstruo encima), que ya alimenta el `MonsterInterferenceWatcher` con su radio de 15 m. La música usa **la misma** señal y su propio umbral de música (`0.60` de tensión ≈ 6 m, con liberación en `0.50`): no hay una segunda definición de «cerca» y, cuando llegue el aviso real de proximidad, la tensión seguirá siendo el contrato.
- **Música de un solo tema a la vez.** El GDD describe un objeto de alerta global con tres variantes; dos temas simultáneos no son «una» alerta. Prioridad **monstruo > recurso** (la amenaza inmediata manda; el recurso crítico sigue ahí cuando el monstruo se aleja) y vuelta al tema del recurso al salir.
- **El clip del monstruo no empalmaba.** El lazo de `warning_3` saltaba 0.0346 entre el último y el primer sample —el mayor salto del archivo— a −34.8 dB RMS de contenido: un clic cada 19 s. Se le aplica un **crossfade circular de 60 ms** (el archivo queda en 19.14 s) y el salto pasa a ser un paso normal de muestra (máx. 0.0348 es un transitorio interno, el empalme queda en 0). `warning_1` termina en silencio (últimos 100 ms a −55 dBFS) y empalma sin retoque.
- **El MP3 del diseño viene recortado en el pico** (TP +0.02, factor plano 27): la normalización lo baja a −7.3 dBTP y no se puede deshacer el recorte original; se documenta como característica del clip, no se «arregla» con un declip inventado.

---

### Task 1: Los dos clips del diseño, medidos y con lazo cerrado

**Files:**
- Create: `Assets/Audio/Music/warning_1_loop.wav` (+ `.meta`)
- Create: `Assets/Audio/Music/warning_3_loop.wav` (+ `.meta`)
- Create: `Assets/Scripts/Editor/WarningMusicInstaller.cs` (+ `.meta`)
- Create: `Assets/Tests/Editor/WarningMusicTests.cs` (+ `.meta`)
- Modify: `docs/audio-levels-reference.md` (dos filas en la tabla + nota S6-02)

**Interfaces:**
- Consumes: nada previo (primera tarea).
- Produces: `WarningMusicInstaller.OxygenClipPath` / `MonsterClipPath` (const `string`); `public static void ConfigureClips()`; rutas estables para Task 2 y Task 3.

- [ ] **Step 1: Convierte, limpia y normaliza los dos clips**

```bash
mkdir -p Assets/Audio/Music
FF=ffmpeg
# 1) decodificar a PCM 16-bit 44.1 kHz estéreo
"$FF" -y -hide_banner -i ~/Downloads/warning_1_soundtrack.mp3 -ar 44100 -ac 2 -c:a pcm_s16le "$TMPDIR/s602_w1.wav"
"$FF" -y -hide_banner -i ~/Downloads/warning_3_soundtrack.wav -ar 44100 -ac 2 -c:a pcm_s16le "$TMPDIR/s602_w3.wav"
# 2) quitar DC (el MP3 trae −0.037 y el WAV +0.019; roban headroom)
"$FF" -y -hide_banner -i "$TMPDIR/s602_w1.wav" -af highpass=f=15 -c:a pcm_s16le "$TMPDIR/s602_w1hp.wav"
"$FF" -y -hide_banner -i "$TMPDIR/s602_w3.wav" -af highpass=f=15 -c:a pcm_s16le "$TMPDIR/s602_w3hp.wav"
```

Medición de la primera pasada (los valores con los que se aplica la segunda):

```bash
for f in s602_w1hp s602_w3hp; do
  "$FF" -hide_banner -nostats -i "$TMPDIR/$f.wav" -af loudnorm=I=-24:TP=-1.5:print_format=json -f null - 2>&1 \
    | grep -E '"input_i"|"input_tp"|"input_lra"|"input_thresh"|"target_offset"'
done
# esperado w1hp: −17.04 LUFS · TP −0.38 · LRA 3.30 · thresh −27.13 · offset −0.06
# esperado w3hp: −17.99 LUFS · TP −0.45 · LRA 3.00 · thresh −28.10 · offset −0.20
```

- [ ] **Step 2: Cierra el lazo de `warning_3` con un crossfade circular de 60 ms**

El lazo del clip 3 no empalma (salto 0.0346 = el máximo del archivo). El bloque recorta la cabeza, la mezcla en potencia constante con la cola y devuelve el cuerpo: el último sample queda pegado al primero.

```bash
python3 - "$TMPDIR/s602_w3hp.wav" "$TMPDIR/s602_w3loop.wav" <<'PY'
import sys, wave, numpy as np
src, dst = sys.argv[1], sys.argv[2]
w = wave.open(src); n, ch, sr = w.getnframes(), w.getnchannels(), w.getframerate()
d = np.frombuffer(w.readframes(n), dtype=np.int16).reshape(-1, ch).astype(np.float64) / 32768.0
w.close()
M = int(0.060 * sr)
head, tail, body = d[:M].copy(), d[n-M:n].copy(), d[M:n-M].copy()
t = np.linspace(0, 1, M, False)[:, None]
mix = tail * np.cos(t * np.pi / 2) + head * np.sin(t * np.pi / 2)   # potencia constante
out = np.vstack([mix, body])
o = wave.open(dst, 'wb'); o.setnchannels(ch); o.setsampwidth(2); o.setframerate(sr)
o.writeframes(np.clip(out * 32768, -32768, 32767).astype(np.int16).tobytes()); o.close()
PY
```

Esperado: 19.14 s, salto de empalme 0, pico 0.476, máximo salto interno 0.0348 (un transitorio del contenido).

- [ ] **Step 3: Segunda pasada de `loudnorm` y verificación**

```bash
"$FF" -y -hide_banner -i "$TMPDIR/s602_w1hp.wav" \
  -af "loudnorm=I=-24:TP=-1.5:LRA=11:measured_I=-17.04:measured_TP=-0.38:measured_LRA=3.30:measured_thresh=-27.13:offset=-0.06:linear=true" \
  -ar 44100 -ac 2 -c:a pcm_s16le Assets/Audio/Music/warning_1_loop.wav
"$FF" -y -hide_banner -i "$TMPDIR/s602_w3loop.wav" \
  -af "loudnorm=I=-24:TP=-1.5:LRA=11:measured_I=-18.00:measured_TP=-0.45:measured_LRA=3.00:measured_thresh=-28.08:offset=-0.20:linear=true" \
  -ar 44100 -ac 2 -c:a pcm_s16le Assets/Audio/Music/warning_3_loop.wav

for f in warning_1_loop warning_3_loop; do
  echo "== $f"; "$FF" -hide_banner -nostats -i "Assets/Audio/Music/$f.wav" \
    -af loudnorm=I=-24:TP=-1.5:print_format=json -f null - 2>&1 | grep -E 'input_i|input_tp'
  "$FF" -hide_banner -nostats -i "Assets/Audio/Music/$f.wav" -af astats=measure_overall=DC_offset -f null - 2>&1 | grep -m1 "DC offset"
done
```

Esperado: `input_i ≈ −24.0`, `input_tp` entre −7.3 (w1) y −6.5 (w3), DC ≤ 0.000012, y la duración 127.97 s / 19.14 s. Si otra versión de ffmpeg imprime otros `measured_*`, se usan **esos**; el objetivo sigue siendo −24.0 ±0.2 LUFS.

- [ ] **Step 4: Escribe los tests que fallan (clips e importación)**

```csharp
// Assets/Tests/Editor/WarningMusicTests.cs
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>S6-02 — La música del aviso crítico: clips del diseño, lazo, importación y enganche.</summary>
public class WarningMusicTests
{
    [Test]
    public void OxygenClip_IsTheTwoMinuteDesignPiece()
    {
        AudioClip clip = LoadDesignClip(WarningMusicInstaller.OxygenClipPath);
        Assert.AreEqual(2, clip.channels, "es música: conserva el estéreo");
        Assert.AreEqual(44100, clip.frequency, "44.1 kHz");
        Assert.Greater(clip.length, 127f, "la pieza de oxígeno dura 2:07.97");
        Assert.Less(clip.length, 129f);
    }

    [Test]
    public void MonsterClip_IsTheShortDesignLoop()
    {
        AudioClip clip = LoadDesignClip(WarningMusicInstaller.MonsterClipPath);
        Assert.AreEqual(2, clip.channels);
        Assert.AreEqual(44100, clip.frequency);
        Assert.Greater(clip.length, 19f, "el crossfade de 60 ms deja 19.14 s");
        Assert.Less(clip.length, 19.2f);
    }

    [Test]
    public void BothClips_StayUnderTheProjectPeakCeiling()
    {
        foreach (string path in new[] { WarningMusicInstaller.OxygenClipPath, WarningMusicInstaller.MonsterClipPath })
        {
            AudioClip clip = LoadDesignClip(path);
            var data = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(data, 0), "no se pudo leer " + path);
            float peak = 0f;
            foreach (float sample in data) peak = Mathf.Max(peak, Mathf.Abs(sample));
            Assert.Less(peak, 0.9f, "techo del proyecto: −1 dBFS en " + path);
        }
    }

    [Test]
    public void BothClips_LoopWithoutAClick()
    {
        // warning_1 termina en silencio; warning_3 cierra con crossfade: en los dos el salto
        // de empalme debe ser un paso normal de muestra, no un transitorio.
        foreach (string path in new[] { WarningMusicInstaller.OxygenClipPath, WarningMusicInstaller.MonsterClipPath })
        {
            AudioClip clip = LoadDesignClip(path);
            var data = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(data, 0));
            int ch = clip.channels;
            Assert.Less(Mathf.Abs(data[0] - data[data.Length - ch]), 0.05f,
                "el empalme de " + path + " no puede oírse");
        }
    }

    [Test]
    public void ConfigureClips_LeavesBothImportersReadyForASeamlessLoop()
    {
        WarningMusicInstaller.ConfigureClips();   // idempotente

        foreach (string path in new[] { WarningMusicInstaller.OxygenClipPath, WarningMusicInstaller.MonsterClipPath })
        {
            AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.IsNotNull(importer, "el clip debe existir: " + path);
            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, s.loadType);
            Assert.AreEqual(AudioCompressionFormat.PCM, s.compressionFormat, "PCM: el lazo no lleva hueco de codificador");
            Assert.AreEqual(AudioSampleRateSetting.OverrideSampleRate, s.sampleRateSetting);
            Assert.AreEqual(44100, s.sampleRateOverride);
            Assert.IsTrue(s.preloadAudioData);
            Assert.IsFalse(importer.forceToMono, "la música no se aplana a mono");
        }
    }

    private static AudioClip LoadDesignClip(string path)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        Assert.IsNotNull(clip, "Falta " + path);
        return clip;
    }
}
```

- [ ] **Step 5: Corre los tests y verifica que fallan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "WarningMusicTests"`
Expected: FAIL — `WarningMusicInstaller` no existe (error de compilación).

- [ ] **Step 6: Implementa `WarningMusicInstaller.ConfigureClips()`**

Mismo patrón que `OxygenBreathingInstaller.ConfigureClip()`: para cada ruta, `AssetImporter.GetAtPath`, `settings.loadType = DecompressOnLoad`, `compressionFormat = PCM`, `sampleRateSetting = OverrideSampleRate`, `sampleRateOverride = 44100`, `preloadAudioData = true` (**dentro de `defaultSampleSettings`**: en Unity 6 la propiedad vieja es CS0619 y tumba la compilación), `importer.forceToMono = false`, `loadInBackground = false`, `SaveAndReimport()`. Si el importer no existe: `Debug.LogError` y sigue con el otro sin lanzar. Añade `[MenuItem("Tools/Rover-Dive/Audio/Importar música de aviso crítico")]`.

- [ ] **Step 7: Corre los tests y verifica que pasan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "WarningMusicTests"`
Expected: PASS (5 tests). Aplica la importación al proyecto real:

```bash
unity command script eval 'WarningMusicInstaller.ConfigureClips(); UnityEditor.AssetDatabase.Refresh();'
grep -E 'compressionFormat|preloadAudioData|forceToMono' Assets/Audio/Music/warning_1_loop.wav.meta
```

Expected: `compressionFormat: 0`, `preloadAudioData: 1`, `forceToMono: 0`.

- [ ] **Step 8: Documenta y commitea**

Añade a `docs/audio-levels-reference.md` dos filas:

```markdown
| `Assets/Audio/Music/warning_1_loop.wav` | −24.0 | −7.3 | 0.65 | SFX | −30.7 LUFS |
| `Assets/Audio/Music/warning_3_loop.wav` | −24.0 | −6.5 | 0.65 | SFX | −30.7 LUFS |
```

y una nota «Música del aviso crítico (S6-02)»: dos clips del diseño (Warning 1 → oxígeno/energía, Warning 3 → monstruo), estéreo PCM 44.1 kHz, 127.97 s y 19.14 s, −24.0 LUFS; el lazo de `warning_3` se cerró con crossfade circular de 60 ms; DC quitado con `highpass=f=15`; fader 0.65 → −30.7 LUFS, por encima del ambiente tenso (−33.9) y por debajo de la respiración (−29.1).

```bash
git add Assets/Audio/Music Assets/Scripts/Editor/WarningMusicInstaller.cs \
        Assets/Scripts/Editor/WarningMusicInstaller.cs.meta \
        Assets/Tests/Editor/WarningMusicTests.cs Assets/Tests/Editor/WarningMusicTests.cs.meta \
        docs/audio-levels-reference.md
git commit -m "feat(S6-02): clips musicales del aviso crítico normalizados y con lazo cerrado"
```

---

### Task 2: `CriticalWarningMusic` — una pista activa, dos voces y fundidos

**Files:**
- Create: `Assets/Scripts/Audio/CriticalWarningMusic.cs` (+ `.meta`)
- Test: `Assets/Tests/Editor/WarningMusicTests.cs`

**Interfaces:**
- Consumes: `WarningMusicInstaller.OxygenClipPath` / `MonsterClipPath`; `VehicleOxygenController.IsCritical` / `.IsDead` / `.Tick(float)` / `.Initialize()`; `VehicleEnergyController.CurrentEnergy` / `.MaxEnergy` / `.ConsumeExternal(float)`; `CabinAudioController.Instance` / `.AmbientTension` / `.SetAmbientTension(float)`; `AudioMixerGroup` del grupo `SFX`.
- Produces: `CriticalWarningMusic` (`MonoBehaviour`, `[DisallowMultipleComponent]`) con `enum Track { None, Resource, Monster }`, `const float DefaultWarningVolume = 0.65f`, `const float DefaultMonsterCloseTension = 0.60f`, `const float DefaultMonsterReleaseTension = 0.50f`, `const float DefaultEnergyCriticalPercent = 20f`; propiedades `Track ActiveTrack`, `AudioSource OxygenSource`, `AudioSource MonsterSource`, `float WarningVolume`, `VehicleOxygenController Oxygen {get;set;}`, `VehicleEnergyController Energy {get;set;}`, `AudioMixerGroup MusicGroup {get;set;}`; métodos `void SetResourceCritical(bool)`, `void SetMonsterClose(bool)`, `void Poll()`, `void Tick(float deltaTime)`.

- [ ] **Step 1: Escribe los tests que fallan (estado, prioridad, histéresis, muerte, banda, ruteo, degradación)**

Añade a `WarningMusicTests`, antes de la llave final:

```csharp
    // ── Task 2: el componente y sus transiciones ──────────────────────────

    [Test]
    public void ResourceCritical_PlaysTheOxygenWarningInLoop()
    {
        using (var rig = new WarningRig())
        {
            rig.Music.SetResourceCritical(true);
            rig.Music.Tick(1f);

            AudioSource voice = rig.Music.OxygenSource;
            Assert.IsNotNull(voice, "entrar en crítico debe prender una voz");
            Assert.AreEqual(LoadDesignClip(WarningMusicInstaller.OxygenClipPath), voice.clip);
            Assert.IsTrue(voice.loop, "es música sostenida, no un aviso puntual");
            Assert.IsTrue(voice.isPlaying);
            Assert.AreEqual(CriticalWarningMusic.DefaultWarningVolume, voice.volume, 1e-3f);
            Assert.AreEqual(CriticalWarningMusic.Track.Resource, rig.Music.ActiveTrack);
        }
    }

    [Test]
    public void RepeatingTheSameState_DoesNotRestartTheLoop()
    {
        using (var rig = new WarningRig())
        {
            rig.Music.SetResourceCritical(true);
            rig.Music.Tick(1f);
            rig.Music.OxygenSource.time = 3f;            // semilla: en batchmode el reloj no avanza
            float before = rig.Music.OxygenSource.time;

            rig.Music.SetResourceCritical(true);
            rig.Music.SetResourceCritical(true);
            rig.Music.Tick(1f);

            Assert.AreEqual(before, rig.Music.OxygenSource.time, 1e-3f,
                "el estado se consulta por frame: repetirlo no puede rebobinar el lazo");
        }
    }

    [Test]
    public void LeavingTheState_FadesOutAndStops()
    {
        using (var rig = new WarningRig())
        {
            rig.Music.SetResourceCritical(true);
            rig.Music.Tick(1f);
            AudioSource voice = rig.Music.OxygenSource;

            rig.Music.SetResourceCritical(false);
            rig.Music.Tick(1.2f);                        // fadeOutSeconds

            Assert.IsFalse(voice.isPlaying, "al salir del estado la música baja y se corta");
            Assert.AreEqual(0f, voice.volume, 1e-3f, "no queda cama bajo el ambiente normal");
            Assert.AreEqual(CriticalWarningMusic.Track.None, rig.Music.ActiveTrack);
        }
    }

    [Test]
    public void MonsterClose_TakesOverAndTheResourceResumesAfterItLeaves()
    {
        using (var rig = new WarningRig())
        {
            rig.Music.SetResourceCritical(true);
            rig.Music.Tick(1f);
            AudioSource oxygen = rig.Music.OxygenSource;

            rig.Music.SetMonsterClose(true);
            rig.Music.Tick(1f);

            Assert.AreEqual(CriticalWarningMusic.Track.Monster, rig.Music.ActiveTrack,
                "la amenaza inmediata manda: una sola pista activa");
            Assert.AreEqual(LoadDesignClip(WarningMusicInstaller.MonsterClipPath), rig.Music.MonsterSource.clip);
            Assert.IsTrue(rig.Music.MonsterSource.isPlaying);
            Assert.AreEqual(CriticalWarningMusic.DefaultWarningVolume, rig.Music.MonsterSource.volume, 1e-3f);

            rig.Music.Tick(1.2f);
            Assert.IsFalse(oxygen.isPlaying, "el tema del recurso baja mientras el monstruo está encima");

            rig.Music.SetMonsterClose(false);
            rig.Music.Tick(1f);

            Assert.AreEqual(CriticalWarningMusic.Track.Resource, rig.Music.ActiveTrack);
            Assert.IsTrue(oxygen.isPlaying, "al irse el monstruo vuelve el tema del recurso");
            Assert.IsFalse(rig.Music.MonsterSource.isPlaying);
        }
    }

    [Test]
    public void MonsterProximity_HasHysteresis_SoItDoesNotFlutter()
    {
        using (var rig = new WarningRig())
        {
            rig.Cabin.SetAmbientTension(0.55f);          // bajo el umbral de entrada (0.60)
            rig.Music.Poll();
            Assert.AreEqual(CriticalWarningMusic.Track.None, rig.Music.ActiveTrack);

            rig.Cabin.SetAmbientTension(0.60f);          // el borde exacto cuenta
            rig.Music.Poll();
            Assert.AreEqual(CriticalWarningMusic.Track.Monster, rig.Music.ActiveTrack);

            rig.Cabin.SetAmbientTension(0.52f);          // sigue por encima de la liberación (0.50)
            rig.Music.Poll();
            Assert.AreEqual(CriticalWarningMusic.Track.Monster, rig.Music.ActiveTrack,
                "oscilar en el borde no debe apagar y encender la música");

            rig.Cabin.SetAmbientTension(0.50f);
            rig.Music.Poll();
            Assert.AreEqual(CriticalWarningMusic.Track.None, rig.Music.ActiveTrack);
        }
    }

    [Test]
    public void EnergyBelowTwentyPercent_CountsAsCritical()
    {
        using (var rig = new WarningRig())
        {
            rig.Energy.ConsumeExternal(801f);            // 1000 → 199 u = 19.9 %
            rig.Music.Poll();
            rig.Music.Tick(1f);

            Assert.AreEqual(CriticalWarningMusic.Track.Resource, rig.Music.ActiveTrack,
                "la energía al límite es el mismo estado crítico que el oxígeno");
            Assert.IsTrue(rig.Music.OxygenSource.isPlaying);

            rig.Energy.RestoreEnergy(1f);                 // 200 u = 20 %: deja de ser crítico
            rig.Music.Poll();
            Assert.AreEqual(CriticalWarningMusic.Track.None, rig.Music.ActiveTrack);
        }
    }

    [Test]
    public void DeathWhileCritical_CutsTheMusic()
    {
        using (var rig = new WarningRig())
        {
            rig.Oxygen.Tick(1601f);                       // 199.5 u: crítico
            rig.Music.Poll();
            rig.Music.Tick(1f);
            Assert.IsTrue(rig.Music.OxygenSource.isPlaying);

            rig.Oxygen.Tick(400f);                        // muere; IsCritical sigue en true
            Assert.IsTrue(rig.Oxygen.IsDead);
            rig.Music.Poll();
            rig.Music.Tick(1.2f);

            Assert.IsFalse(rig.Music.OxygenSource.isPlaying,
                "la música no puede seguir sonando sobre el golpe de muerte");
            Assert.AreEqual(CriticalWarningMusic.Track.None, rig.Music.ActiveTrack);
        }
    }

    [Test]
    public void Volumes_AreBelowTheAlarmAndTheEffects_AndAboveAmbientAndEngine()
    {
        using (var rig = new WarningRig())
        {
            float v = rig.Music.WarningVolume;
            Assert.AreEqual(0.65f, v, 1e-3f);
            Assert.Greater(v, rig.Cabin.AmbientVolume, "por encima del ambiente");
            Assert.Greater(v, rig.Cabin.EngineVolume, "por encima del motor");
            Assert.Less(v, rig.Cabin.BreathingVolume, "por debajo de los efectos (respiración)");
            Assert.Less(v, rig.Cabin.UiVolume, "por debajo de la interfaz");
            Assert.Less(v, rig.Cabin.AlarmVolume, "por debajo de la alarma puntual");
        }
    }

    [Test]
    public void Voices_RouteToTheSfxGroup()
    {
        using (var rig = new WarningRig())
        {
            var mixer = AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>("Assets/Scripts/Audio/Resources/RoverAudioMixer.mixer");
            Assert.IsNotNull(mixer, "falta el mixer del proyecto");
            AudioMixerGroup sfx = mixer.FindMatchingGroups("SFX")[0];
            rig.Music.MusicGroup = sfx;

            rig.Music.SetResourceCritical(true);
            rig.Music.Tick(1f);

            Assert.AreEqual(sfx, rig.Music.OxygenSource.outputAudioMixerGroup,
                "una fuente sin grupo no baja con el master");
        }
    }

    [Test]
    public void WithoutClips_StaysSilentAndDoesNotThrow()
    {
        using (var rig = new WarningRig(assignClips: false))
        {
            Assert.DoesNotThrow(() => rig.Music.SetResourceCritical(true));
            rig.Music.Tick(2f);
            Assert.IsFalse(rig.Music.OxygenSource != null && rig.Music.OxygenSource.isPlaying,
                "sin clips instalados: silencio, no un sustituto inventado");
        }
    }

    [Test]
    public void Poll_WithoutControllersOrAudio_DoesNotThrow()
    {
        if (CabinAudioController.Instance != null)
            Object.DestroyImmediate(CabinAudioController.Instance.gameObject);

        var music = new GameObject("WarningMusic_S6-02_Test").AddComponent<CriticalWarningMusic>();
        Assert.DoesNotThrow(music.Poll, "sin vehículo, monstruo ni audio la partida sigue");
        Object.DestroyImmediate(music.gameObject);
    }

    /// <summary>Componente + audio de cabina + tanques inyectados, todo en un GameObject desechable.</summary>
    private sealed class WarningRig : System.IDisposable
    {
        public readonly CabinAudioController Cabin;
        public readonly CriticalWarningMusic Music;
        public readonly VehicleOxygenController Oxygen;
        public readonly VehicleEnergyController Energy;

        public WarningRig(bool assignClips = true)
        {
            var root = new GameObject("Audio_S6-02_Test");
            Cabin = root.AddComponent<CabinAudioController>();
            typeof(CabinAudioController)
                .GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(Cabin, null);                      // en EditMode AddComponent no ejecuta Awake

            Music = root.AddComponent<CriticalWarningMusic>();
            Music.MusicGroup = AssetDatabase
                .LoadAssetAtPath<UnityEngine.Audio.AudioMixer>("Assets/Scripts/Audio/Resources/RoverAudioMixer.mixer")
                .FindMatchingGroups("SFX")[0];
            if (assignClips)
            {
                Assign(Music, "oxygenWarningClip", LoadDesignClip(WarningMusicInstaller.OxygenClipPath));
                Assign(Music, "monsterWarningClip", LoadDesignClip(WarningMusicInstaller.MonsterClipPath));
            }

            var oxygenGo = new GameObject("Oxygen_S6-02_Test");
            Oxygen = oxygenGo.AddComponent<VehicleOxygenController>();
            VehicleStorageConfig config = VehicleStorageConfig.CreateDefault();
            config.oxygenCapacity = 1000f;
            config.oxygenIncrementMinSeconds = 100000f;
            config.oxygenIncrementMaxSeconds = 100000f;
            Oxygen.Config = config;
            Oxygen.RandomRange = (min, max) => 100000f;
            Oxygen.Initialize();
            Music.Oxygen = Oxygen;

            var energyGo = new GameObject("Energy_S6-02_Test");
            Energy = energyGo.AddComponent<VehicleEnergyController>();
            Energy.Initialize();
            Music.Energy = Energy;
        }

        public void Dispose()
        {
            if (CabinAudioController.Instance != null) Object.DestroyImmediate(CabinAudioController.Instance.gameObject);
            if (Oxygen != null) Object.DestroyImmediate(Oxygen.gameObject);
            if (Energy != null) Object.DestroyImmediate(Energy.gameObject);
        }

        private static void Assign(UnityEngine.Object target, string field, AudioClip clip)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = clip;
            serialized.ApplyModifiedProperties();
        }
    }
```

Añade al inicio `using UnityEngine.Audio;` y `using Object = UnityEngine.Object;`.

- [ ] **Step 2: Corre los tests y verifica que fallan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "WarningMusicTests"`
Expected: FAIL — `CriticalWarningMusic` no existe (error de compilación).

- [ ] **Step 3: Implementa `CriticalWarningMusic`**

Campos serializados exactamente así (el instalador de Task 3 los busca por nombre):

```csharp
[SerializeField] private AudioClip oxygenWarningClip;
[SerializeField] private AudioClip monsterWarningClip;
[SerializeField] private AudioMixerGroup musicGroup;
[SerializeField, Range(0f, 1f)] private float warningVolume = DefaultWarningVolume;
[SerializeField, Min(0f)] private float fadeInSeconds = 0.8f;
[SerializeField, Min(0f)] private float fadeOutSeconds = 1.2f;
[SerializeField, Range(0f, 1f)] private float monsterCloseTension = DefaultMonsterCloseTension;
[SerializeField, Range(0f, 1f)] private float monsterReleaseTension = DefaultMonsterReleaseTension;
[SerializeField, Range(0f, 100f)] private float energyCriticalPercent = DefaultEnergyCriticalPercent;
[SerializeField] private VehicleOxygenController oxygen;
[SerializeField] private VehicleEnergyController energy;
```

Reglas del cuerpo (no hace falta transcribir más):

- **`SetResourceCritical(bool)` / `SetMonsterClose(bool)`**: guardan la bandera y llaman `Evaluate()`. Si el valor no cambió, retornan sin tocar nada (idempotencia: el estado se consulta por frame).
- **`Evaluate()`**: `Track desired = monsterClose ? Track.Monster : (resourceCritical ? Track.Resource : Track.None);` si `desired == ActiveTrack`, retorna; si no, `ActiveTrack = desired` y, cuando la pista no es `None` **y su clip está asignado**, `EnsureSource(desired)` (crea la `AudioSource` con `AddComponent` una sola vez, `loop = true`, `spatialBlend = 0`, `playOnAwake = false`, `outputAudioMixerGroup = musicGroup`), le asigna su clip si cambió, `volume = 0f` y `Play()` si no está sonando. **Sin clip no crea ni reproduce nada** (silencio, no un sustituto). **No** toca la voz que sale: la baja `Tick`.
- **`Tick(float dt)`**: si `dt <= 0`, retorna. Para cada voz existente, objetivo = `warningVolume` si es la de `ActiveTrack`, si no `0`; avanza con `Mathf.MoveTowards(volume, target, dt / (target > volume ? fadeInSeconds : fadeOutSeconds) * warningVolume)`; si una voz no activa llega a 0 y sigue sonando, `Stop()`. Sin fuentes no hace nada.
- **`Poll()`**: resuelve perezosamente `oxygen`, `energy` con `FindFirstObjectByType` cuando están vacíos; `SetResourceCritical((oxygen != null && oxygen.IsCritical && !oxygen.IsDead) || EnergyIsCritical());` y la cercanía con histéresis sobre `CabinAudioController.Instance?.AmbientTension ?? 0f`: si no está cerca y `tension >= monsterCloseTension` → cerca; si está cerca y `tension <= monsterReleaseTension` → no cerca; si no, conserva. `EnergyIsCritical()` = `energy != null && energy.MaxEnergy > 0f && energy.CurrentEnergy / energy.MaxEnergy * 100f < energyCriticalPercent`.
- **`Update()`**: `Poll(); Tick(Time.unscaledDeltaTime);` (el `AudioListener` del menú pausa el audio, no el tiempo no escalado; la música debe bajar aunque el juego esté pausado).
- Sin `CabinAudioController`, sin clips o sin vehículo: silencio, sin excepción. No hay clip sintetizado de respaldo.

- [ ] **Step 4: Corre los tests y verifica que pasan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "WarningMusicTests"`
Expected: PASS (16 tests). Si `MonsterProximity_HasHysteresis_...` falla, es que `Poll` reemplazó la bandera por el valor crudo: repón la histéresis, no relajes el test.

- [ ] **Step 5: Commitea**

```bash
git add Assets/Scripts/Audio/CriticalWarningMusic.cs Assets/Scripts/Audio/CriticalWarningMusic.cs.meta \
        Assets/Tests/Editor/WarningMusicTests.cs
git commit -m "feat(S6-02): música de aviso crítico con dos voces, prioridad y fundidos"
```

---

### Task 3: Instalación en `SampleScene` y verificación en Play Mode

**Files:**
- Modify: `Assets/Scripts/Editor/WarningMusicInstaller.cs` (instalación en escena)
- Modify: `Assets/Tests/Editor/WarningMusicTests.cs` (test de escena)
- Modify: `docs/audio-levels-reference.md` (nota de calibración en el Inspector)
- Modify: `Assets/Scenes/SampleScene.unity` (solo lo escribe el instalador)

**Interfaces:**
- Consumes: `CriticalWarningMusic` (Task 2), `WarningMusicInstaller.OxygenClipPath` / `MonsterClipPath` (Task 1), `CabinAudioController.sfxGroup`.
- Produces: `public static CriticalWarningMusic InstallInSampleScene()`; componente presente en `SampleScene` con clips y grupo asignados.

- [ ] **Step 1: Escribe el test de escena que falla**

```csharp
    [Test]
    public void SampleScene_InstallsTheWarningMusicWithBothClipsAndTheSfxGroup()
    {
        string sceneYaml = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");

        string scriptGuid = AssetDatabase.AssetPathToGUID("Assets/Scripts/Audio/CriticalWarningMusic.cs");
        Assert.AreNotEqual(string.Empty, scriptGuid,
            "componente sin .meta: el GUID cambiaría en el siguiente clon");
        StringAssert.Contains(scriptGuid, sceneYaml,
            "el componente debe estar instalado en la escena, no solo en las pruebas");

        foreach (string path in new[] { WarningMusicInstaller.OxygenClipPath, WarningMusicInstaller.MonsterClipPath })
        {
            string clipGuid = AssetDatabase.AssetPathToGUID(path);
            string field = path == WarningMusicInstaller.OxygenClipPath ? "oxygenWarningClip:" : "monsterWarningClip:";
            Assert.That(sceneYaml, Does.Contain(field + " {fileID: 8300000, guid: " + clipGuid),
                field + " sin asignar en la escena");
        }

        Assert.That(sceneYaml, Does.Contain("musicGroup:"), "la fuente de música debe quedar dentro del mixer");
    }
```

- [ ] **Step 2: Corre el test y verifica que falla**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "WarningMusicTests"`
Expected: FAIL en `SampleScene_InstallsTheWarningMusic...` (la escena no tiene el componente).

- [ ] **Step 3: Implementa `InstallInSampleScene()`**

Patrón de `AlarmClipInstaller`: `ConfigureClips()` primero, `EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()` (re-ejecutarlo no puede tirar cambios sin guardar), `OpenScene("Assets/Scenes/SampleScene.unity", Single)`, y en `InstallInScene(scene)`:

- `CabinAudioController cabin = Object.FindFirstObjectByType<CabinAudioController>()`; si falta, `Debug.LogError` y `null`.
- `var music = cabin.GetComponent<CriticalWarningMusic>() ?? cabin.gameObject.AddComponent<CriticalWarningMusic>();` (idempotente, en el mismo GameObject que el audio de cabina).
- `AudioMixerGroup sfx = new SerializedObject(cabin).FindProperty("sfxGroup").objectReferenceValue as AudioMixerGroup;` y se asigna a `musicGroup`; si es nulo, `Debug.LogError` (una fuente sin grupo se salta el master).
- Asigna `oxygenWarningClip` y `monsterWarningClip` con `AssetDatabase.LoadAssetAtPath<AudioClip>(...)`; si algún clip falta, `Debug.LogError` y `null` antes de tocar la escena.
- `ApplyModifiedProperties()`, `EditorUtility.SetDirty(music)`; el llamador hace `MarkSceneDirty` + `SaveScene`.
- `[MenuItem("Tools/Rover-Dive/Audio/Instalar música de aviso crítico en SampleScene")]`.

- [ ] **Step 4: Corre el instalador en batchmode y verifica por GUID**

```bash
pgrep -fl "Unity.app/Contents/MacOS/Unity"     # esperado: vacío (el editor abierto bloquea el proyecto)
"/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath "$HOME/Rover Dive" \
  -executeMethod WarningMusicInstaller.InstallInSampleScene -quit -logFile "$TMPDIR/s6-02-install.log"
grep -n "oxygenWarningClip:\|monsterWarningClip:\|musicGroup:" Assets/Scenes/SampleScene.unity
```

Expected: los tres campos con GUID del `.wav` y del mixer, no `{fileID: 0}`. Si el editor está abierto y no se puede cerrar, se corre sobre una copia (`rsync -a --exclude Library --exclude Temp`) y se traen de vuelta `SampleScene.unity` y los `.meta` nuevos; el GUID del `.meta` de la copia es el que la escena referencia.

- [ ] **Step 5: Corre los tests y verifica que pasan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "WarningMusicTests|OxygenBreathingAudioTests|AlarmAudioTests|InterferenceStaticTests|MonsterCabinAudioTests"`
Expected: PASS los cinco archivos; `total = base + 17`, **mismos fallos que la base** (comparar nombres en `test-results.xml`, no conteos).

- [ ] **Step 6: Verifica a oído en Play Mode (los cuatro escenarios)**

Con el editor abierto y la misión 1 instalada, en Play, sobre `Rover_Vehicle`:

1. Baja `Current Oxygen` a 190 en «Telemetría»: entra el tema de oxígeno subiendo en 0.8 s (Escenario 1) y se sostiene sin reiniciarse (Escenario 2).
2. Con el vehículo y el monstruo (`ProvisionalRearMonster`) acércate a menos de ~6 m: el tema de oxígeno baja y entra el del monstruo; al alejarte vuelve el de oxígeno.
3. Sube `Current Oxygen` por inspección a 400 (solo alcanzable así, el oxígeno no se recupera): la música baja en 1.2 s y queda el ambiente (Escenario 3).
4. Con el estado crítico, activa los logs (tecla 8) hasta la alarma: la alarma puntual se distingue sobre la cama musical, que queda 1.6 dB por debajo de la respiración y 5.3 dB por debajo de la alarma (Escenario 4).
5. Pon `Current Oxygen = 0`: la música se corta y suena el golpe de muerte, sin pelear con él.

Si nadie lo escuchó, se reporta como «verificación auditiva pendiente», no como hecho.

- [ ] **Step 7: Documenta la calibración y commitea**

En `docs/audio-levels-reference.md`, añade a la nota S6-02 los parámetros de Inspector: `warningVolume 0.65`, `fadeInSeconds 0.8`, `fadeOutSeconds 1.2`, `monsterCloseTension 0.60` (≈ 6 m con el radio de 15 m), `monsterReleaseTension 0.50`, `energyCriticalPercent 20` (provisional, el GDD no define estado crítico de energía).

```bash
# Una corrida batchmode reescribe .mat/.prefab/.unity ajenos: revisa `git status --short`
# y restaura SOLO esos con `git checkout -- <ruta exacta>`.
git add Assets/Scenes/SampleScene.unity Assets/Scripts/Editor/WarningMusicInstaller.cs \
        Assets/Tests/Editor/WarningMusicTests.cs docs/audio-levels-reference.md
git commit -m "feat(S6-02): música de aviso crítico instalada en la escena y balanceada"
```

---

## Verificación final

```bash
bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" \
  "WarningMusicTests|OxygenBreathingAudioTests|AlarmAudioTests|InterferenceStaticTests|MonsterCabinAudioTests|VehicleOxygenControllerTests|VehicleEnergyControllerTests"
```

Expected: PASS; `total = base + 17`, cero fallos nuevos. Antes de atribuir un fallo a esta HU, corre la misma suite sobre el merge-base en un worktree desechable y compara **nombres** de fallos.
---

## Ejecución (28/11/2026)

- Tareas 1–3 completadas en `feature/S6-02-musica-aviso-critico` (commits `13eb8e1`, `a628f5d`, `074f5c5`).
- **Ruling:** en `MonsterClose_TakesOverAndTheResourceResumesAfterItLeaves` el regreso del recurso necesita
  `Tick(2f)`: 0.8 s de entrada del recurso + 1.2 s de salida del monstruo. Con 1 s la voz del monstruo
  seguía fundiéndose y `isPlaying` era true. El plan traía 1 s.
- **Ruling:** al guardar `SampleScene`, el instalador serializó dos campos de `WallCrashAlarmWatcher`
  (`minImpactSpeed: 0.5`, `rearmSeconds: 5`) que la escena no tenía. Se conservan (mismos valores que el
  componente) porque la alternativa es editar el YAML a mano.
- **Verificación:** `WarningMusicTests` 19/19; los siete archivos de audio y vehículo, más `GameFlowTests`, 159/160 con el
  único fallo ya presente en la base; suite completa 1149/1161 con **los mismos 12 fallos de la base**
  (1142 en `main`, cero nuevos; total = base + 19).
- **Play Mode:** oxígeno a 100 → pista `Resource`, `warning_1_loop` a 0.65 en `SFX`; oxígeno a 400 → funde a
  0 y pista `None`; oxígeno a 0 → muerte y la música queda en `None`; tensión 0.80 → pista `Monster` con
  `warning_3_loop` a 0.65; tensión 0.40 → `None` y volumen 0. El menú de arranque pausa el `AudioListener`,
  así que `isPlaying` es false con el menú abierto: **la comprobación a oído queda pendiente** y se hace
  dentro de una misión.

## Revisión independiente (28/11/2026)

- **Important corregido:** la rama de energía de `IsResourceCritical()` no consultaba la muerte: con el
  oxígeno a 0 y la energía por debajo del 20 % la música volvía sobre el golpe de muerte.
  `IsResourceCritical()` retorna false con `IsDead` y se añadió
  `EnergyBelowTheThreshold_WithThePlayerAlreadyDead_StaysSilent` (RED→GREEN).
- **Important corregido:** la urgencia seguía sonando al cruzar la meta (sobre el jingle) y al chocar o
  ser aplastado (sobre el estruendo), porque `CabinAudioController.FadeOutLevel` no incluye estas voces.
  `Poll()` ahora corta en las fases de fin de partida de `GameFlow` (solo lectura: Idle/Playing/Loading/
  FadingIn siguen vivos; el resto apaga) y se añadió `EndOfTheRun_StopsTheMusic` (RED→GREEN).
- **Minor diferidos:** solape de ~1 s entre pistas al cambiar (es el fundido intencional, no una voz
  colgada); el fundido de entrada avanza con el `AudioListener` pausado (pop al reanudar el menú); el
  grupo del mixer se asigna solo al crear la voz; las pruebas comprueban estados finales, no el punto
  medio del fundido; el test de escena verifica `musicGroup:` pero no su GUID.
- **Documentación corregida:** la nota de niveles decía 5.7 y 7.8 dB; los valores reales son 8.2 dB sobre
  el ambiente calmado y 5.3 dB bajo la alarma (3.2 y 1.6 estaban bien).
