# S6-04 — El chirrido del sillón al girar la vista

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que el sillón chirríe con los dos sonidos del diseño mientras la vista gira con el mouse —lateral, atrás o entre paredes— y que el chirrido se corte en cuanto la vista se detiene.

**Architecture:** El giro ya funciona (`CabinCameraLook`: inspección local de ±18° amortiguada a 0.15 s y giro de 90° entre paredes a 0.12 s) pero no expone ninguna señal: la cámara se mueve en silencio. La HU añade tres piezas: (1) dos chirridos recortados de los clips del diseño y nivelados a −26.0 LUFS; (2) una voz dedicada en `CabinAudioController` (`PlayChairSqueak()`, `StopChairSqueak(fadeSeconds)` y un `TickChairFade` público que se puede verificar en EditMode) que alterna los dos clips y se funde en 0.08 s al terminar el giro; (3) `CabinCameraLook.ViewYaw` —una propiedad de **solo lectura** con el yaw del sillón (`baseYaw + localOffset.x`)— y `ChairSqueakAudio`, que convierte ese yaw en velocidad angular y dispara **un** chirrido por episodio de giro con histéresis de 8 → 3 °/s y rearme de 0.15 s.

**Tech Stack:** Unity 6000.0.83f1, C#, `AudioSource` / `AudioMixerGroup` (grupo `SFX` de `RoverAudioMixer.mixer`), NUnit EditMode, ffmpeg 9.0.1 (`atrim`, `highpass`, `afade`, `volume`, `loudnorm` como medidor).

**Spec:** `~/Documents/rover-dive/user-stories/s6.md` § S6-04; GDD § 12 «Giro de Vista (Cámara)»; receta de edición de clips en `docs/audio-levels-reference.md`.

## Global Constraints

- Épica M-05; Sprint S6 (colchón 30/11–04/12); **1 SP**; asignado Noé; revisor Tobias. Rama `feature/S6-04-chirrido-sillon-giro-vista` (base `main`) — ya está creada y es la rama actual del repo.
- **Máximo 2 SP por HU** (SCRUM.md). Esta HU es 1 SP: no crece.
- **La HU es autosuficiente**: los IDs de otras HUs solo viven en `Bloqueada por`, `Desbloquea a` y `Alcance (Fuera)`; nunca en el cuerpo.
- **Regla 1:** los clips son los del diseño y suenan atados al movimiento del giro, **nunca en bucle** (`loop = false` siempre).
- **Regla 2:** son el mismo sillón: los dos efectos se alternan chirrido a chirrido.
- **Regla 3:** volumen bajo, por debajo de los avisos y del motor.
- **Regla 4:** esta HU **no cambia cómo funciona el giro de vista ni su alcance**; solo lee su yaw y le pone sonido.
- **Clips finales:** mono, PCM 16-bit, **44.1 kHz**; `chair_squeak_1_effect.wav` **0.40 s** y `chair_moan_effect.wav` **1.24 s**; ambos **−26.0 LUFS**, techo de proyecto −1 dBTP (medidos: TP −4.34 y −10.99 dBTP), DC < 0.00002.
- **Volumen en la fuente:** `chairSqueakVolume = 0.45` → resultante **−35.9 LUFS** con el master a −3 dB. Escalera de faders: ambiente 0.45 = **sillón 0.45** < cabina 0.55 < motor 0.60 < cadena 0.65 < interfaz 0.70 < impacto 0.80 < alarma 0.85 < muerte 1.00.
- **Instalador re-ejecutable, nunca YAML a mano.** `.meta` obligatorio en todo archivo nuevo (`.cs`, `.wav`); `git status` limpio antes de stagear.
- **Pruebas por cableado, no por audio audible** (en batchmode no hay dispositivo de salida): qué voz, qué clip, `loop`, volumen, grupo, cuántos chirridos disparó el componente y en qué punto se fundió a silencio.
- **No retocar clips de otras HUs.** Si aparece uno mal nivelado es hallazgo para el PM, no edición silenciosa.

## Review Focus

Cinco clases de entrada/fallo que la historia implica y que ningún test cubre hoy; cada una se ancla a la tarea que posee el código.

1. **Roce mínimo del mouse mientras el jugador apunta a un control.** Un desplazamiento de 1° en 0.3 s da **3.3 °/s**, por debajo del arranque de 8 °/s: mirar un mando no puede hacer chirriar el sillón. → Task 3.
2. **Vuelta desde una pantalla de sensor o del modo no-clip.** Al salir, `localOffset` y `baseYaw` se reinician de golpe y el yaw salta hasta 90° en un frame: sin re-anclar, el sillón chirriaría al desconectarse de una pantalla. → Task 3.
3. **Giro lento y sostenido con el cursor cruzando la franja.** La vista no puede convertirse en un bucle: un chirrido por episodio, y el siguiente exige 0.15 s de reposo real. → Task 3.
4. **Giro-pausa-giro muy rápido (corregir el rumbo con dos toques).** El rearme se cuenta desde que la vista **se detuvo**, no desde que el clip terminó: dos toques a 0.10 s de distancia son un solo episodio. → Task 3.
5. **Escena sin clips o sin `CabinAudioController`** (escenas de prueba, arranque a medias): girar la vista no puede lanzar excepción ni sintetizar un sustituto; se queda en silencio, que deja visible el fallo de importación. → Tasks 2 y 3.

## Decisiones explícitas

| Supuesto / valor | Lo que hay realmente | Sustitución que hace este plan | Ratifica |
|---|---|---|---|
| «Los clips del diseño están en la carpeta de audio en la nube» | Se entregan en `~/Downloads`: `old_chair_squeaks_effect.wav` (**6.92 s**, mono 44.1 kHz 16-bit, −27.0 LUFS) y `moaning_chair_effect.mp3` (1.45 s, mono 44.1 kHz, −21.0 LUFS). Se toman como los mismos activos del GDD | Se trabaja con los archivos entregados, identificados por su medida; no se descarga de Drive | PM |
| El GDD entrega **dos** sonidos de sillón | El de Old Chair **no es un chirrido**: es un montaje de 6.92 s con tres chirridos separados por silencio (0–0.29, 0.60–2.25, 3.81–6.13). Reproducirlo entero pondría 7 s de sonido con dos silencios dentro por cada giro | Se extrae **un** chirrido de 0.40 s (0.60→1.00, ataque pleno, valle natural en 1.00 s) como sonido 1, y el Moaning Chair recortado de silencios de cola (0.02→1.26, 1.24 s) como sonido 2. Es el mismo criterio con que se recortó el clip de la cadena | PM |
| «El giro de vista ya funciona y se maneja con el mouse» | Cierto, pero `CabinCameraLook` no expone ninguna señal de movimiento; el yaw vive en dos campos privados (`baseYaw` + `localOffset.x`) | Se añade **una propiedad de solo lectura** `ViewYaw` (no toca el control ni sus límites, Regla 4). El detector la lee; ningún cambio en `Update`/`UpdateRotation` | PM |
| El GDD no fija umbrales de disparo | La cámara amortigua con `SmoothDamp` (0.15 s inspección, 0.12 s giro de pared). Simulado a 60 fps: un roce de 1° en 0.3 s pica **3.3 °/s**; un barrido de 18° en 0.3 s pica **60 °/s**; un giro de pared de 90° pica **550 °/s** | Arranque **8 °/s**, liberación **3 °/s**, rearme **0.15 s**, fundido de corte **0.08 s**, volumen **0.45** | PM |
| Escenario 2: «el chirrido termina con el movimiento» | El Moaning Chair dura 1.24 s y un giro típico mueve el sillón 0.4–0.8 s | El chirrido se **corta con fundido de 0.08 s** en cuanto la velocidad cae bajo 3 °/s: se oye solo mientras el sillón gira, nunca su cola completa | PM |
| El Escenario 4 nombra «el aviso crítico» | La mezcla final está fuera del alcance de la HU | Se ancla al **orden de faders** contra motor (0.60), cadena (0.65), impacto (0.80), alarma (0.85) y muerte (1.00), como el resto de la banda de efectos | PM |
| El giro entre paredes recentra el cursor (0.5 s de cooldown) | Tras el giro de 90° la vista **sigue** moviéndose para volver el offset local a 0: el sillón gira ~72° netos en un solo episodio | El chirrido acompaña esa vuelta completa: un disparo, sin re-disparo mientras el movimiento encadene sin bajar de 3 °/s | PM |

---

### Task 1: Los dos chirridos del diseño, recortados, medidos e importados

**Files:**
- Create: `Assets/Audio/SFX/chair_squeak_1_effect.wav` (+ `.meta`)
- Create: `Assets/Audio/SFX/chair_moan_effect.wav` (+ `.meta`)
- Create: `Assets/Scripts/Editor/ChairSqueakInstaller.cs` (+ `.meta`)
- Create: `Assets/Tests/Editor/ChairSqueakAudioTests.cs` (+ `.meta`)
- Modify: `docs/audio-levels-reference.md` (filas de la tabla + nota S6-04)

**Interfaces:**
- Consumes: nada previo (primera tarea).
- Produces: `ChairSqueakInstaller.ChairSqueak1ClipPath` y `ChairSqueakInstaller.ChairMoanClipPath` (const `string`); `public const float Volume = 0.45f`; `public static void ConfigureClips()` (idempotente).

- [ ] **Step 1: Escribe los tests que fallan (los dos clips y su importación)**

```csharp
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

/// <summary>S6-04 — El chirrido del sillón al girar la vista: clips del diseño, voz, balance y disparo por el giro.</summary>
public class ChairSqueakAudioTests
{
    private const float Dt = 0.0167f;   // 60 fps: el mismo paso al que corre el giro de la cámara

    // ── Task 1: los clips del diseño ──────────────────────────────────────

    [Test]
    public void BothClips_AreTheTrimmedDesignSqueaks_InMono44100()
    {
        AssertClip(ChairSqueakInstaller.ChairSqueak1ClipPath, 0.40f);
        AssertClip(ChairSqueakInstaller.ChairMoanClipPath, 1.24f);
    }

    [Test]
    public void BothClips_StayUnderTheProjectPeakCeiling_AndCarryNoDC()
    {
        foreach (string path in BothPaths())
        {
            AudioClip clip = Load(path);
            var data = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(data, 0), "no se pudo leer " + path);

            float peak = 0f;
            double sum = 0;
            foreach (float sample in data)
            {
                peak = Mathf.Max(peak, Mathf.Abs(sample));
                sum += sample;
            }

            Assert.Less(peak, 0.71f, "techo del proyecto a −26 LUFS: −3 dBFS en " + path);
            Assert.Less(System.Math.Abs(sum / data.Length), 0.001, "el clip no puede traer DC: " + path);
        }
    }

    [Test]
    public void ConfigureClips_LeavesBothImportersAsMonoPcmSfx()
    {
        ChairSqueakInstaller.ConfigureClips();   // idempotente: reescribe los mismos valores

        foreach (string path in BothPaths())
        {
            AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.IsNotNull(importer, "el clip debe existir: " + path);

            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, s.loadType, path);
            Assert.AreEqual(AudioCompressionFormat.PCM, s.compressionFormat, path);
            Assert.AreEqual(AudioSampleRateSetting.OverrideSampleRate, s.sampleRateSetting, path);
            Assert.AreEqual(44100, s.sampleRateOverride, path);
            Assert.IsTrue(s.preloadAudioData, path);
            Assert.IsTrue(importer.forceToMono, path);
            Assert.IsFalse(importer.loadInBackground, path);
        }
    }

    // ── Utilidades ────────────────────────────────────────────────────────

    private static string[] BothPaths() => new[]
    {
        ChairSqueakInstaller.ChairSqueak1ClipPath,
        ChairSqueakInstaller.ChairMoanClipPath
    };

    private static AudioClip Load(string path)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        Assert.IsNotNull(clip, "Falta " + path);
        return clip;
    }

    private static void AssertClip(string path, float expectedLength)
    {
        AudioClip clip = Load(path);
        Assert.AreEqual(1, clip.channels, path + " debe ser mono");
        Assert.AreEqual(44100, clip.frequency, path + " debe ser 44.1 kHz");
        Assert.AreEqual(expectedLength, clip.length, 0.01f, path + " no es el recorte del diseño");
    }
}
```

- [ ] **Step 2: Corre el test y verifica que falla**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ChairSqueakAudioTests"`
Expected: FAIL — `ChairSqueakInstaller` no existe (error de compilación).

- [ ] **Step 3: Producen los dos chirridos con la receta del proyecto**

Las cifras siguientes están **medidas en esta máquina** sobre los archivos entregados; si tu ffmpeg imprime otro `input_i`, usa **ese** en la ganancia y comprueba que el resultado sigue en −26.0 ±0.2.

```bash
FF=~/.hermes/tools/ffmpeg-9.0.1-darwin-arm64/ffmpeg
SRC_SQUEAK=~/Downloads/old_chair_squeaks_effect.wav     # 6.92 s, mono 44.1k, −27.0 LUFS, pico −0.71 dBFS
SRC_MOAN=~/Downloads/moaning_chair_effect.mp3           # 1.45 s, mono 44.1k, −21.0 LUFS

# Chirrido 1: primer chirrido pleno del montaje (silencio termina en 0.6037; valle natural en 1.00)
"$FF" -y -i "$SRC_SQUEAK" \
  -af "atrim=start=0.60:end=1.00,asetpts=N/SR/TB,highpass=f=15,afade=t=in:st=0:d=0.005,afade=t=out:st=0.390:d=0.010" \
  -ar 44100 -ac 1 -c:a pcm_s16le "$TMPDIR/s604_squeak_raw.wav"
"$FF" -hide_banner -nostats -i "$TMPDIR/s604_squeak_raw.wav" \
  -af loudnorm=I=-24:TP=-1:print_format=json -f null - 2>&1 | grep -E 'input_i|input_tp'
# medido: input_i = −22.25, input_tp = −0.59 → ganancia −3.75 dB (objetivo −26.0)

# Chirrido 2: el Moaning Chair sin sus 0.23 s de silencio de cola
"$FF" -y -i "$SRC_MOAN" \
  -af "atrim=start=0.02:end=1.26,asetpts=N/SR/TB,highpass=f=15,afade=t=in:st=0:d=0.005,afade=t=out:st=1.210:d=0.050" \
  -ar 44100 -ac 1 -c:a pcm_s16le "$TMPDIR/s604_moan_raw.wav"
"$FF" -hide_banner -nostats -i "$TMPDIR/s604_moan_raw.wav" \
  -af loudnorm=I=-24:TP=-1:print_format=json -f null - 2>&1 | grep -E 'input_i|input_tp'
# medido: input_i = −21.20, input_tp = −6.19 → ganancia −4.80 dB (objetivo −26.0)

# Ganancia lineal (clips de menos de 3 s: loudnorm no es estable, se desplaza con volume)
"$FF" -y -i "$TMPDIR/s604_squeak_raw.wav" -af "volume=-3.75dB" -ar 44100 -ac 1 -c:a pcm_s16le Assets/Audio/SFX/chair_squeak_1_effect.wav
"$FF" -y -i "$TMPDIR/s604_moan_raw.wav"  -af "volume=-4.80dB" -ar 44100 -ac 1 -c:a pcm_s16le Assets/Audio/SFX/chair_moan_effect.wav
```

Verificación obligatoria:

```bash
for f in chair_squeak_1_effect chair_moan_effect; do
  echo "== $f"
  "$FF" -hide_banner -nostats -i "Assets/Audio/SFX/$f.wav" -af loudnorm=I=-24:TP=-1:print_format=json -f null - 2>&1 | grep -E 'input_i|input_tp'
  "$FF" -hide_banner -nostats -i "Assets/Audio/SFX/$f.wav" -af astats=measure_overall=DC_offset:measure_perchannel=none -f null - 2>&1 | grep -i "DC offset"
  afinfo "Assets/Audio/SFX/$f.wav" | grep -E "Data format|estimated duration"
done
```

Esperado (**cifras medidas en el plan**):

| Archivo | Loudness | True Peak | DC | Formato | Duración | Bytes |
|---|---|---|---|---|---|---|
| `chair_squeak_1_effect.wav` | −25.95 LUFS | −4.34 dBTP | 0.000003 | 1 ch, 44100 Hz, Int16 | 0.400000 s | 35358 |
| `chair_moan_effect.wav` | −26.00 LUFS | −10.99 dBTP | 0.000015 | 1 ch, 44100 Hz, Int16 | 1.240000 s | 109446 |

Pico de muestra 0.596 y 0.279 (−4.50 y −11.09 dBFS): muy por debajo del techo de −3 dBFS que exige la prueba. Primer y último sample a 0 (fundidos de 5 ms y 10–50 ms), sin clic de empalme.

- [ ] **Step 4: Implementa `ChairSqueakInstaller` (solo clips e importación)**

Sigue el patrón exacto de `ChainRattleInstaller`: constantes `ChairSqueak1ClipPath` / `ChairMoanClipPath` / `Volume`, `ConfigureClips()` con `AssetImporter.GetAtPath`, `loadType = DecompressOnLoad`, `compressionFormat = PCM`, `sampleRateSetting = OverrideSampleRate`, `sampleRateOverride = 44100`, `preloadAudioData = true` (**dentro de `defaultSampleSettings`**: en Unity 6 la propiedad vieja del `AudioImporter` es CS0619 y tumba la compilación), `forceToMono = true`, `loadInBackground = false`, `SaveAndReimport()`. `[MenuItem("Tools/Rover-Dive/Audio/Importar clips del sillón")]` para `ConfigureClips`. `ConfigureClip` privado que registre con `Debug.LogError` si el clip no existe y degrade sin lanzar.

- [ ] **Step 5: Corre el test y verifica que pasa**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ChairSqueakAudioTests"`
Expected: PASS (3 tests).

- [ ] **Step 6: Documenta la medición**

En `docs/audio-levels-reference.md`, añade a la tabla de «Los WAV del proyecto»:

```markdown
| `Assets/Audio/SFX/chair_squeak_1_effect.wav` | −26.0 | −4.34 | 0.45 | SFX | −35.9 LUFS |
| `Assets/Audio/SFX/chair_moan_effect.wav` | −26.0 | −10.99 | 0.45 | SFX | −35.9 LUFS |
```

y una nota «Chirrido del sillón (S6-04)» que diga: el Old Chair Squeaks llegó como un montaje de 6.92 s (mono 44.1 kHz, −27.0 LUFS, pico −0.71 dBFS) con tres chirridos separados por silencio; se extrajo **uno** de 0.40 s (0.60→1.00, el de ataque pleno, cortado en su valle natural) y el Moaning Chair se recortó de sus silencios de cabeza y cola a **1.24 s**. Los dos, mono 44.1 kHz, `highpass=f=15` para el DC, fundidos de 5 ms y 10–50 ms, ganancia lineal a −26.0 LUFS. El volumen **0.45** los deja en −35.9 LUFS: 3.0 dB sobre el motor (−38.9) por ser un transitorio corto, y empata en el fader con el ambiente (0.45), por debajo de la cabina (0.55), el motor (0.60), la cadena (0.65) y todos los avisos.

- [ ] **Step 7: Commit**

```bash
git add Assets/Audio/SFX/chair_squeak_1_effect.wav Assets/Audio/SFX/chair_squeak_1_effect.wav.meta \
        Assets/Audio/SFX/chair_moan_effect.wav Assets/Audio/SFX/chair_moan_effect.wav.meta \
        Assets/Scripts/Editor/ChairSqueakInstaller.cs Assets/Scripts/Editor/ChairSqueakInstaller.cs.meta \
        Assets/Tests/Editor/ChairSqueakAudioTests.cs Assets/Tests/Editor/ChairSqueakAudioTests.cs.meta \
        docs/audio-levels-reference.md
git commit -m "feat(S6-04): los dos chirridos del sillón recortados y normalizados"
```

---

### Task 2: La voz del sillón y su instalación en la escena

**Files:**
- Modify: `Assets/Scripts/Audio/CabinAudioController.cs` (bloque nuevo después del de «Cadena del foco colgante (S6-03)»; `Update`, `Ensure…` y contador junto a los existentes)
- Modify: `Assets/Scripts/Editor/ChairSqueakInstaller.cs` (asignación en escena)
- Test: `Assets/Tests/Editor/ChairSqueakAudioTests.cs`

**Interfaces:**
- Consumes: `ChairSqueakInstaller.ChairSqueak1ClipPath` / `ChairMoanClipPath` / `Volume` (Task 1); `sfxGroup` y `SetupSource` de `CabinAudioController`.
- Produces:
  - `public void CabinAudioController.PlayChairSqueak()` — dispara el clip siguiente, one-shot, en su voz.
  - `public void CabinAudioController.StopChairSqueak(float fadeSeconds)` — `<= 0` corta en seco; `> 0` funde y apaga.
  - `public void CabinAudioController.TickChairFade(float deltaTime)` — avanza el fundido; público para verificarlo en EditMode (el `Update` lo llama con tiempo no escalado).
  - `public float CabinAudioController.ChairSqueakVolume` → 0.45.
  - Campos serializados `chairSqueakClip1`, `chairSqueakClip2`, `chairSqueakSource`, `chairSqueakVolume`.
  - `public static CabinAudioController ChairSqueakInstaller.InstallInScene(Scene scene)`; `public static void ChairSqueakInstaller.InstallInSampleScene()`.

- [ ] **Step 1: Escribe los tests que fallan (voz, alternancia, fundido, balance, escena)**

Añade al archivo **antes** de la sección de utilidades:

```csharp
    // ── Task 2: la voz del sillón ─────────────────────────────────────────

    [Test]
    public void PlayChairSqueak_PlaysTheDesignClipInItsOwnVoice_AsAOneShot()
    {
        audio.PlayChairSqueak();
        AudioSource voice = Voice();

        Assert.IsNotNull(voice, "el chirrido debe prender su propia voz");
        Assert.AreEqual(Load(ChairSqueakInstaller.ChairSqueak1ClipPath), voice.clip, "suena el clip del diseño");
        Assert.IsFalse(voice.loop, "un chirrido, nunca un bucle (Regla 1)");
        Assert.AreEqual(audio.ChairSqueakVolume, voice.volume, 1e-3f);
        Assert.AreEqual(0f, voice.spatialBlend, 1e-3f, "es un sonido de cabina, no del mundo");
    }

    [Test]
    public void TwoTurns_AlternateTheTwoClips_AndTheThirdStartsOver()
    {
        AudioClip first = Load(ChairSqueakInstaller.ChairSqueak1ClipPath);
        AudioClip second = Load(ChairSqueakInstaller.ChairMoanClipPath);

        audio.PlayChairSqueak();
        Assert.AreEqual(first, Voice().clip, "el primer chirrido es el 1");

        audio.PlayChairSqueak();
        Assert.AreEqual(second, Voice().clip, "el segundo no repite el mismo clip");

        audio.PlayChairSqueak();
        Assert.AreEqual(first, Voice().clip, "la alternancia vuelve a empezar");
    }

    [Test]
    public void EverySqueakReusesOneVoice_ItNeverStacks()
    {
        audio.PlayChairSqueak();
        AudioSource firstVoice = Voice();
        int voiceCount = audio.GetComponents<AudioSource>().Length;

        audio.PlayChairSqueak();

        Assert.AreSame(firstVoice, Voice(), "un chirrido a la vez: reutiliza la voz");
        Assert.AreEqual(voiceCount, audio.GetComponents<AudioSource>().Length,
            "no se crea una voz por chirrido");
        Assert.LessOrEqual(CountSourcesWithClip(audio, Load(ChairSqueakInstaller.ChairSqueak1ClipPath)), 1);
        Assert.LessOrEqual(CountSourcesWithClip(audio, Load(ChairSqueakInstaller.ChairMoanClipPath)), 1);
    }

    [Test]
    public void StopChairSqueak_FadesToSilence_InsteadOfCuttingInPlace()
    {
        audio.PlayChairSqueak();
        audio.StopChairSqueak(0.08f);

        audio.TickChairFade(0.04f);
        Assert.AreEqual(audio.ChairSqueakVolume * 0.5f, Voice().volume, 1e-2f,
            "a mitad del fundido el chirrido va a la mitad");
        Assert.IsTrue(Voice().isPlaying, "todavía suena mientras se funde");

        audio.TickChairFade(0.05f);
        Assert.AreEqual(0f, Voice().volume, 1e-3f, "al terminar el fundido el volumen queda en 0");
        Assert.IsFalse(Voice().isPlaying, "y la voz se apaga: el chirrido termina con el movimiento");
    }

    [Test]
    public void StopChairSqueak_WithoutFade_CutsImmediately()
    {
        audio.PlayChairSqueak();
        audio.StopChairSqueak(0f);

        Assert.IsFalse(Voice().isPlaying, "sin fundido el corte es inmediato");
        Assert.AreEqual(0f, Voice().volume, 1e-3f);
    }

    [Test]
    public void PlayChairSqueak_CancelsAPendingFade()
    {
        audio.PlayChairSqueak();
        audio.StopChairSqueak(0.08f);
        audio.TickChairFade(0.04f);

        audio.PlayChairSqueak();

        Assert.AreEqual(audio.ChairSqueakVolume, Voice().volume, 1e-3f,
            "un giro nuevo manda sobre el fundido de salida en curso");
        Assert.IsTrue(Voice().isPlaying, "y el chirrido vuelve a sonar");
    }

    [Test]
    public void Scenario4_TheSqueakSitsUnderTheEngine_AndTheAlerts()
    {
        Assert.AreEqual(0.45f, audio.ChairSqueakVolume, 1e-3f);
        Assert.Less(audio.ChairSqueakVolume, ReadVolume("cabinVolume"), "por debajo de la cabina");
        Assert.Less(audio.ChairSqueakVolume, audio.EngineVolume, "por debajo del motor");
        Assert.Less(audio.ChairSqueakVolume, audio.ChainRattleMinVolume, "por debajo de la cadena");
        Assert.Less(audio.ChairSqueakVolume, ReadVolume("impactVolume"), "por debajo del impacto");
        Assert.Less(audio.ChairSqueakVolume, audio.AlarmVolume, "sin tapar la alarma");
        Assert.Less(audio.ChairSqueakVolume, audio.MonsterDeathVolume, "sin tapar la muerte");
    }

    [Test]
    public void WithoutTheDesignClips_ItStaysSilent_InsteadOfSynthesizing()
    {
        Assign(audio, "chairSqueakClip1", null);
        Assign(audio, "chairSqueakClip2", null);

        Assert.DoesNotThrow(() => audio.PlayChairSqueak());
        AudioSource voice = Voice();
        Assert.IsFalse(voice != null && voice.isPlaying,
            "sin clip del diseño no se inventa un sustituto");
    }

    [Test]
    public void ChairSqueakSource_RoutesToTheSfxGroup()
    {
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Scripts/Audio/Resources/RoverAudioMixer.mixer");
        Assert.IsNotNull(mixer, "falta el mixer del proyecto");
        AudioMixerGroup[] groups = mixer.FindMatchingGroups("SFX");
        Assert.Greater(groups.Length, 0, "el mixer debe tener un grupo SFX");
        AssignGroup(audio, groups[0]);

        audio.PlayChairSqueak();

        Assert.AreEqual(groups[0], Voice().outputAudioMixerGroup, "el sillón va al grupo SFX");
    }

    [Test]
    public void SampleScene_HasBothClips_AndTheCalibratedVolume()
    {
        string sceneYaml = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");

        foreach (string path in BothPaths())
        {
            string guid = AssetDatabase.AssetPathToGUID(path);
            Assert.AreNotEqual(string.Empty, guid, "clip sin .meta: " + path);

            string field = path == ChairSqueakInstaller.ChairSqueak1ClipPath
                ? "chairSqueakClip1:" : "chairSqueakClip2:";
            Assert.That(sceneYaml, Does.Contain(field + " {fileID: 8300000, guid: " + guid),
                field + " sin asignar en SampleScene");
        }

        Assert.That(sceneYaml, Does.Contain("chairSqueakVolume: 0.45"), "el volumen debe quedar en 0.45");
    }

    // ── Escenario de pruebas ──────────────────────────────────────────────

    private GameObject rig;
    private CabinAudioController audio;

    [SetUp]
    public void SetUp()
    {
        ClearSingleton();
        rig = new GameObject("Audio_S6-04_Test");
        audio = rig.AddComponent<CabinAudioController>();
        // En EditMode AddComponent no ejecuta Awake: sin esto no hay Instance ni fuentes.
        typeof(CabinAudioController)
            .GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(audio, null);
        Assign(audio, "chairSqueakClip1", Load(ChairSqueakInstaller.ChairSqueak1ClipPath));
        Assign(audio, "chairSqueakClip2", Load(ChairSqueakInstaller.ChairMoanClipPath));
    }

    [TearDown]
    public void TearDown()
    {
        ClearSingleton();
        if (rig != null) Object.DestroyImmediate(rig);
    }

    private static void ClearSingleton() =>
        typeof(CabinAudioController)
            .GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .SetValue(null, null);

    private static void Assign(CabinAudioController controller, string field, AudioClip clip)
    {
        var serialized = new SerializedObject(controller);
        serialized.FindProperty(field).objectReferenceValue = clip;
        serialized.ApplyModifiedProperties();
    }

    private static void AssignGroup(CabinAudioController controller, AudioMixerGroup group)
    {
        var serialized = new SerializedObject(controller);
        serialized.FindProperty("sfxGroup").objectReferenceValue = group;
        serialized.ApplyModifiedProperties();
    }

    private static AudioSource Voice() =>
        (AudioSource)typeof(CabinAudioController)
            .GetField("chairSqueakSource", System.Reflection.BindingFlags.Instance |
                                           System.Reflection.BindingFlags.NonPublic)
            .GetValue(CabinAudioController.Instance);

    private static float ReadVolume(string field) =>
        (float)typeof(CabinAudioController)
            .GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(CabinAudioController.Instance);

    private static int CountSourcesWithClip(CabinAudioController controller, AudioClip clip)
    {
        int count = 0;
        foreach (AudioSource source in controller.GetComponents<AudioSource>())
            if (source.clip == clip) count++;
        return count;
    }
```

Mueve a esta sección de utilidades las `BothPaths`, `Load` y `AssertClip` creadas en Task 1; no las dupliques.

- [ ] **Step 2: Corre el test y verifica que falla**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ChairSqueakAudioTests"`
Expected: FAIL — `CabinAudioController` no declara `PlayChairSqueak` (error de compilación).

- [ ] **Step 3: Implementa la voz en `CabinAudioController`**

Bloque de campos, después del de «Cadena del foco colgante (S6-03)»:

```csharp
[Header("Chirrido del sillón (S6-04)")]
[Tooltip("Chirridos del diseño (GDD § 12, «Old Chair Squeaks Effect» / «Moaning Chair Effect»). Se alternan giro a giro.")]
[SerializeField] private AudioClip chairSqueakClip1;
[SerializeField] private AudioClip chairSqueakClip2;
[Tooltip("Fuente del chirrido. Vacía: se crea una al arrancar, para no tener que tocar la escena.")]
[SerializeField] private AudioSource chairSqueakSource;
[Tooltip("Volumen bajo del sillón: por debajo de la cabina (0.55), el motor (0.60) y todos los avisos.")]
[SerializeField, Range(0f, 1f)] private float chairSqueakVolume = 0.45f;
```

Junto a `impactPlayed` / `chainRattlePlayed`:

```csharp
private int chairSqueaksPlayed;   // S6-04: cuántos chirridos van, para alternar los dos clips
private float chairFadeLeft;      // S6-04: segundos que le quedan al fundido de salida
private float chairFadeTotal;     // S6-04: duración total del fundido, para interpolar
private float chairFadeFrom;      // S6-04: volumen desde el que arranca el fundido
```

Propiedades y métodos, junto a los de la cadena:

```csharp
/// <summary>Volumen del chirrido del sillón (S6-04): el más bajo de la banda de efectos.</summary>
public float ChairSqueakVolume => chairSqueakVolume;

/// <summary>
/// Chirrido del sillón al girar la vista (S6-04, GDD § 12). Lo dispara el giro de la cámara, no un
/// temporizador (Regla 1), y siempre es un one-shot (<c>loop = false</c>): nunca un bucle.
/// <para>
/// Va en su propia voz y no por <see cref="PlaySFX"/>: un <c>PlayOneShot</c> de la fuente compartida
/// mezcla voces y no se puede fundir, así que el corte al detenerse la vista (<see cref="StopChairSqueak"/>)
/// no podría bajar el volumen sin tocar el resto de los efectos.
/// </para>
/// <para>
/// Sin clips del diseño no suena nada —no se sintetiza un sustituto—, porque un silencio deja visible
/// el fallo de importación.
/// </para>
/// </summary>
public void PlayChairSqueak()
{
    EnsureChairSqueakSource();
    if (chairSqueakSource == null)
    {
        return;
    }

    AudioClip next = NextChairSqueakClip();
    if (next == null)
    {
        return;
    }

    // Un giro nuevo manda sobre el fundido de salida en curso: si siguiera vivo, cortaría el chirrido
    // que se acaba de disparar.
    chairFadeLeft = 0f;

    chairSqueakSource.Stop();
    chairSqueakSource.clip = next;
    chairSqueakSource.loop = false;
    chairSqueakSource.volume = chairSqueakVolume;
    chairSqueakSource.Play();
}

/// <summary>
/// Corta el chirrido cuando la vista se detiene (Escenario 2). Con <paramref name="fadeSeconds"/> no
/// positivo se apaga en seco; con un valor positivo funde y apaga, para que el final del chirrido no
/// deje un clic al caer en mitad de la señal.
/// </summary>
public void StopChairSqueak(float fadeSeconds)
{
    if (chairSqueakSource == null)
    {
        return;   // sin voz no hubo chirrido que cortar: no se crea una aquí
    }

    chairFadeLeft = 0f;

    if (!(fadeSeconds > 0f))
    {
        chairSqueakSource.Stop();
        chairSqueakSource.volume = 0f;
        return;
    }

    chairFadeFrom = chairSqueakSource.volume;
    chairFadeTotal = fadeSeconds;
    chairFadeLeft = fadeSeconds;
}

/// <summary>
/// Avanza el fundido de salida <paramref name="deltaTime"/> segundos. Lo llama <c>Update</c> con tiempo
/// no escalado; es público para poder verificarlo en EditMode. Al terminarlo deja el volumen en cero,
/// de modo que el chirrido siguiente arranca desde <see cref="ChairSqueakVolume"/> y no desde un resto.
/// </summary>
public void TickChairFade(float deltaTime)
{
    if (chairFadeLeft <= 0f || chairSqueakSource == null || deltaTime <= 0f)
    {
        return;
    }

    chairFadeLeft -= deltaTime;
    if (chairFadeLeft <= 0f)
    {
        chairSqueakSource.volume = 0f;
        chairSqueakSource.Stop();
        chairFadeLeft = 0f;
        return;
    }

    chairSqueakSource.volume = Mathf.Lerp(chairFadeFrom, 0f, 1f - chairFadeLeft / Mathf.Max(0.0001f, chairFadeTotal));
}

/// <summary>
/// Clip del próximo chirrido (S6-04): alterna los dos del diseño empezando siempre por el primero, de
/// modo que dos giros seguidos no suenan igual y el orden es el mismo en cada partida (Regla 2). Con uno
/// solo asignado se repite ese, en vez de alternar hacia el vacío.
/// </summary>
private AudioClip NextChairSqueakClip()
{
    if (chairSqueakClip1 == null)
    {
        return chairSqueakClip2;
    }

    if (chairSqueakClip2 == null)
    {
        return chairSqueakClip1;
    }

    return (chairSqueaksPlayed++ % 2 == 0) ? chairSqueakClip1 : chairSqueakClip2;
}

/// <summary>
/// Garantiza la fuente del chirrido. Se crea aquí y no en la escena por el mismo motivo que
/// <see cref="EnsureImpactSource"/>: añadir AudioSource serializadas al gestor obligaría a editar el
/// YAML de SampleScene. Es idempotente.
/// </summary>
private void EnsureChairSqueakSource()
{
    if (chairSqueakSource == null)
    {
        chairSqueakSource = gameObject.AddComponent<AudioSource>();
    }

    SetupSource(chairSqueakSource, sfxGroup, false);
}
```

Y en `Update`, junto a `TickUiCues()`:

```csharp
TickChairFade(Time.unscaledDeltaTime);
```

- [ ] **Step 4: Añade `InstallInScene` / `InstallInSampleScene` al instalador**

Copia la forma de `ChainRattleInstaller`: `InstallInSampleScene()` llama `ConfigureClips()`, guarda la escena si el usuario quiere, abre `Assets/Scenes/SampleScene.unity` en `Single`, llama `InstallInScene(scene)`, `MarkSceneDirty` + `SaveScene`. `InstallInScene(Scene)` carga los dos clips con `AssetDatabase.LoadAssetAtPath<AudioClip>`, busca `Object.FindFirstObjectByType<CabinAudioController>()`, asigna `chairSqueakClip1`, `chairSqueakClip2` y `chairSqueakVolume` (**`Volume` = 0.45f**) por `SerializedObject`, aplica y `EditorUtility.SetDirty`. Si falta un clip o el controlador, `Debug.LogError` y devuelve `null` sin tocar la escena. `[MenuItem("Tools/Rover-Dive/Audio/Instalar sillón en SampleScene")]`.

- [ ] **Step 5: Corre el instalador y verifica la asignación**

Cierra el editor si está abierto: batchmode necesita el lock del proyecto.

```bash
pgrep -fl "Unity.app/Contents/MacOS/Unity"    # esperado: vacío
"/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath "$HOME/Rover Dive" \
  -executeMethod ChairSqueakInstaller.InstallInSampleScene -quit -logFile "$TMPDIR/s604-install.log"
grep -n "chairSqueakClip1:\|chairSqueakClip2:\|chairSqueakVolume" "Assets/Scenes/SampleScene.unity"
# esperado: dos GUIDs (no fileID: 0) y 0.45
```

- [ ] **Step 6: Corre el test y verifica que pasa**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ChairSqueakAudioTests"`
Expected: PASS (los 13 tests de Tasks 1 y 2).

- [ ] **Step 7: Commit**

```bash
# Cualquier corrida batchmode reescribe .mat/.prefab/.unity que no tocó. Revisa `git status --short`
# y restaura SOLO esos archivos ajenos (git checkout -- <ruta exacta>); nunca los de esta HU.
git add Assets/Scripts/Audio/CabinAudioController.cs Assets/Scripts/Editor/ChairSqueakInstaller.cs \
        Assets/Tests/Editor/ChairSqueakAudioTests.cs Assets/Scenes/SampleScene.unity
git commit -m "feat(S6-04): voz del sillón en el controlador de audio, instalada y balanceada"
```

---

### Task 3: El disparo por el giro de la vista

**Files:**
- Modify: `Assets/Scripts/Camera/CabinCameraLook.cs` (propiedad `ViewYaw` de solo lectura, junto a las demás propiedades públicas)
- Create: `Assets/Scripts/Audio/ChairSqueakAudio.cs` (+ `.meta`)
- Modify: `Assets/Scripts/Editor/ChairSqueakInstaller.cs` (deja el componente en la cámara)
- Test: `Assets/Tests/Editor/ChairSqueakAudioTests.cs`

**Interfaces:**
- Consumes: `CabinAudioController.PlayChairSqueak()` / `StopChairSqueak(float)` / `TickChairFade(float)` (Task 2); `CabinCameraLook.IsNavigationSuspended` y `CabinCameraLook.NoClipActive` (ya existen).
- Produces:
  - `public float CabinCameraLook.ViewYaw { get; }` — grados de yaw del sillón (`baseYaw + localOffset.x`), sin efecto sobre el control.
  - `public class ChairSqueakAudio : MonoBehaviour` con `Tick(float dt)`, `Configure(CabinCameraLook)`, `YawSource { get; set; }` (`Func<float>`) y `SuspendedSource { get; set; }` (`Func<bool>`, inyección para pruebas), `SqueaksFired { get; }` y `SqueaksStopped { get; }`.
  - `ChairSqueakInstaller.InstallInScene` deja un `ChairSqueakAudio` en el GameObject de la cámara.

- [ ] **Step 1: Escribe los tests que fallan (disparo, corte, alternancia, rearme, suspensión, degradación)**

Añade al final del archivo, después de las utilidades de Task 2:

```csharp
    // ── Task 3: el disparo por el giro de la vista ────────────────────────

    [Test]
    public void FirstTick_DoesNotSqueak()
    {
        // La vista arranca ya girada 40°: sin la guarda de inicialización, ese primer frame sería un giro.
        float yaw = 40f;
        ChairSqueakAudio squeak = NewSqueak(() => yaw);

        for (int i = 0; i < 15; i++) squeak.Tick(Dt);

        Assert.AreEqual(0, squeak.SqueaksFired, "el yaw de partida no es un giro");
        Object.DestroyImmediate(squeak.gameObject);
    }

    [Test]
    public void Scenario1_IdleView_StaysSilent()
    {
        float yaw = 0f;
        ChairSqueakAudio squeak = NewSqueak(() => yaw);

        for (int i = 0; i < 300; i++) squeak.Tick(Dt);   // 5 s con la vista quieta

        Assert.AreEqual(0, squeak.SqueaksFired, "sin giro no hay chirrido (Regla 1)");
        Object.DestroyImmediate(squeak.gameObject);
    }

    [Test]
    public void Scenario1_AViewTurn_MakesTheSeatSqueak()
    {
        var rigTurn = new YawScript(18f, 0.30f);        // barrido local: 60 °/s
        ChairSqueakAudio squeak = NewSqueak(rigTurn.Read);
        rigTurn.Tick(squeak, 100);                      // 1.6 s (barrido + reposo)

        Assert.AreEqual(1, squeak.SqueaksFired, "girar la vista hace chirriar el sillón una vez");
        Assert.IsFalse(Voice().loop, "sigue siendo un one-shot");
        Assert.That(Voice().clip, Is.EqualTo(Load(ChairSqueakInstaller.ChairSqueak1ClipPath)).Or
            .EqualTo(Load(ChairSqueakInstaller.ChairMoanClipPath)), "suena un clip del diseño");
        Assert.AreEqual(audio.ChairSqueakVolume, Voice().volume, 1e-3f, "al volumen bajo del sillón");

        var wallTurn = new YawScript(90f, 0.12f);       // giro entre paredes: 750 °/s
        ChairSqueakAudio wall = NewSqueak(wallTurn.Read);
        wallTurn.Tick(wall, 100);

        Assert.AreEqual(1, wall.SqueaksFired, "el giro de 90° entre paredes también chirría");
        Object.DestroyImmediate(squeak.gameObject);
        Object.DestroyImmediate(wall.gameObject);
    }

    [Test]
    public void ReviewFocus2_TinyNudge_StaysSilent()
    {
        // Roce de 1° repartido en 0.3 s = 3.3 °/s: mirar un mando no puede hacer sonar el sillón.
        var nudge = new YawScript(1f, 0.30f);
        ChairSqueakAudio squeak = NewSqueak(nudge.Read);
        nudge.Tick(squeak, 120);

        Assert.AreEqual(0, squeak.SqueaksFired, "el roce mínimo queda bajo el arranque de 8 °/s");
        Object.DestroyImmediate(squeak.gameObject);
    }

    [Test]
    public void Scenario2_WhenTheViewStops_TheSqueakStops()
    {
        var turn = new YawScript(18f, 0.30f);
        ChairSqueakAudio squeak = NewSqueak(turn.Read);

        turn.Tick(squeak, 40);                          // gira y se detiene
        Assert.AreEqual(1, squeak.SqueaksFired);
        Assert.AreEqual(1, squeak.SqueaksStopped, "al detenerse la vista el chirrido se corta");

        audio.TickChairFade(0.05f);
        audio.TickChairFade(0.05f);
        Assert.IsFalse(Voice().isPlaying, "no queda nada sonando: el chirrido termina con el movimiento");

        int firedBefore = squeak.SqueaksFired;
        for (int i = 0; i < 300; i++) squeak.Tick(Dt);   // 5 s más quieto
        Assert.AreEqual(firedBefore, squeak.SqueaksFired, "quieto no vuelve a sonar: nunca en bucle");

        Object.DestroyImmediate(squeak.gameObject);
    }

    [Test]
    public void Scenario3_TwoSeparateTurns_AlternateTheClips()
    {
        var yaw = new YawScript(18f, 0.30f);
        ChairSqueakAudio squeak = NewSqueak(yaw.Read);

        yaw.Tick(squeak, 20);            // primer giro
        // 0.30 s de reposo: por encima del rearme, así que el segundo giro es un episodio nuevo
        for (int i = 0; i < 20; i++) squeak.Tick(Dt);
        yaw.Restart();
        yaw.Tick(squeak, 20);

        Assert.AreEqual(2, squeak.SqueaksFired, "dos giros separados son dos chirridos");
        Assert.AreEqual(Load(ChairSqueakInstaller.ChairMoanClipPath), Voice().clip,
            "el segundo giro suena el otro clip del sillón (Regla 2)");

        Object.DestroyImmediate(squeak.gameObject);
    }

    [Test]
    public void ReviewFocus4_RearmIsCountedFromTheStop_NotFromTheClip()
    {
        var yaw = new YawScript(18f, 0.30f);
        ChairSqueakAudio squeak = NewSqueak(yaw.Read);

        yaw.Tick(squeak, 20);                            // primer giro
        Assert.AreEqual(1, squeak.SqueaksFired);

        // 0.10 s de reposo: menos que los 0.15 s de rearme, así que el toque siguiente es el mismo episodio.
        for (int i = 0; i < 6; i++) squeak.Tick(Dt);
        yaw.Restart();
        yaw.Tick(squeak, 20);

        Assert.AreEqual(1, squeak.SqueaksFired, "dos toques encadenados no reinician el chirrido");

        // 0.30 s de reposo: el rearme se cumple y el tercer giro vuelve a chirriar.
        for (int i = 0; i < 18; i++) squeak.Tick(Dt);
        yaw.Restart();
        yaw.Tick(squeak, 20);

        Assert.AreEqual(2, squeak.SqueaksFired, "el chirrido siguiente exige reposo real");

        Object.DestroyImmediate(squeak.gameObject);
    }

    [Test]
    public void ReviewFocus3_SuspendedView_DoesNotSqueak()
    {
        // Con la vista en una pantalla de sensor el yaw salta al volver: no es el sillón girando.
        float yaw = 0f;
        bool suspended = true;
        ChairSqueakAudio squeak = NewSqueak(() => yaw, () => suspended);

        for (int i = 0; i < 20; i++) squeak.Tick(Dt);
        yaw = 90f;                                        // con la vista en la pantalla el yaw se mueve solo
        for (int i = 0; i < 20; i++) squeak.Tick(Dt);
        Assert.AreEqual(0, squeak.SqueaksFired, "mientras la vista está en la pantalla no chirría");

        suspended = false;                                // vuelve la navegación: el primer frame re-ancla
        yaw = 126f;                                       // el salto de pose llega ya con la navegación de vuelta
        squeak.Tick(Dt);
        Assert.AreEqual(0, squeak.SqueaksFired, "el salto de vuelta se toma como reposo");

        yaw = 144f;                                       // y a partir de ahí, un giro normal sí chirría
        squeak.Tick(Dt);
        Assert.AreEqual(1, squeak.SqueaksFired);

        Object.DestroyImmediate(squeak.gameObject);
    }

    [Test]
    public void WithoutTheAudioController_TickingTheCamera_DoesNotThrow()
    {
        ClearSingleton();
        var yaw = new YawScript(18f, 0.30f);
        ChairSqueakAudio squeak = NewSqueak(yaw.Read);

        Assert.DoesNotThrow(() => yaw.Tick(squeak, 60), "sin audio en escena la partida sigue corriendo");
        Assert.Greater(squeak.SqueaksFired, 0, "la cámara sigue decidiendo sus chirridos");

        Object.DestroyImmediate(squeak.gameObject);
    }

    [Test]
    public void SampleScene_HasTheSqueakDriverOnTheCamera()
    {
        string sceneYaml = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");
        string guid = AssetDatabase.AssetPathToGUID("Assets/Scripts/Audio/ChairSqueakAudio.cs");

        Assert.AreNotEqual(string.Empty, guid, "el componente no tiene .meta");
        Assert.That(sceneYaml, Does.Contain("guid: " + guid),
            "la cámara de SampleScene debe llevar ChairSqueakAudio");
    }

    // ── Rig de pruebas del disparo ────────────────────────────────────────

    private static ChairSqueakAudio NewSqueak(System.Func<float> yaw, System.Func<bool> suspended = null)
    {
        var go = new GameObject("Squeak_S6-04_Test");
        ChairSqueakAudio squeak = go.AddComponent<ChairSqueakAudio>();
        squeak.YawSource = yaw;
        squeak.SuspendedSource = suspended;
        return squeak;
    }

    /// <summary>Barrido lineal de <c>degrees</c> grados en <c>seconds</c>, y luego reposo en el yaw final.</summary>
    private sealed class YawScript
    {
        private readonly float degrees, seconds;
        private float baseline, elapsed;

        public YawScript(float degrees, float seconds)
        {
            this.degrees = degrees;
            this.seconds = seconds;
        }

        /// <summary>Empieza un barrido nuevo desde el yaw donde quedó el anterior.</summary>
        public void Restart()
        {
            baseline = Read();
            elapsed = 0f;
        }

        public float Read() => baseline + degrees * Mathf.Clamp01(elapsed / seconds);

        public void Tick(ChairSqueakAudio squeak, int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                squeak.Tick(Dt);
                elapsed += Dt;
            }
        }
    }
```

- [ ] **Step 2: Corre el test y verifica que falla**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ChairSqueakAudioTests"`
Expected: FAIL — `ChairSqueakAudio` no existe y `CabinCameraLook` no declara `ViewYaw` (errores de compilación).

- [ ] **Step 3: Añade `ViewYaw` a `CabinCameraLook`**

Junto a las demás propiedades públicas (`IsNavigationSuspended`, `CurrentWall`…):

```csharp
/// <summary>
/// Yaw actual del sillón en grados: el giro acumulado entre paredes más la inspección local. Es solo
/// lectura —no toca el control ni sus límites (Regla 4)— y existe para que el sonido del sillón siga
/// el giro real de la vista. Se leen los dos campos que ya mueve <see cref="UpdateRotation"/>, no la
/// rotación del transform: así la entrada y la salida de una pantalla de sensor no cuentan como giro.
/// </summary>
public float ViewYaw => baseYaw + localOffset.x;
```

- [ ] **Step 4: Implementa `ChairSqueakAudio`**

```csharp
using UnityEngine;

/// <summary>
/// S6-04 — El chirrido del sillón al girar la vista. Lee el yaw real de la cámara
/// (<see cref="CabinCameraLook.ViewYaw"/>) y dispara un chirrido cuando la vista empieza a girar; nunca
/// por temporizador (Regla 1) y nunca en bucle. No toca el giro ni sus límites (Regla 4).
/// <para>
/// La señal no es el yaw sino su <b>velocidad</b> (grados por segundo), con histéresis: arranca a
/// 8 °/s y suelta a 3 °/s. Un roce de mouse mientras se apunta a un mando queda por debajo; un barrido
/// de la vista o el giro de 90° entre paredes quedan muy por encima. La amortiguación de la cámara
/// estira el final del giro, así que el chirrido se apaga con el último movimiento del sillón, no con
/// el último movimiento del mouse.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class ChairSqueakAudio : MonoBehaviour
{
    [Tooltip("Cámara a escuchar. Vacío: se busca en el mismo GameObject.")]
    [SerializeField] private CabinCameraLook look;

    [Header("Disparo")]
    [Tooltip("Velocidad (grados/s) a la que la vista empieza a girar de verdad. Medido: un roce de 1° en 0.3 s pica 3.3 °/s.")]
    [SerializeField, Min(0.1f)] private float startDegreesPerSecond = 8f;

    [Tooltip("Por debajo de esta velocidad el giro se da por terminado y el chirrido se corta.")]
    [SerializeField, Min(0f)] private float releaseDegreesPerSecond = 3f;

    [Tooltip("Segundos de reposo real antes de que un giro nuevo cuente como otro episodio.")]
    [SerializeField, Min(0f)] private float rearmSeconds = 0.15f;

    [Header("Corte")]
    [Tooltip("Fundido de salida (s) al detenerse la vista: sin él, cortar en mitad de la señal deja un clic.")]
    [SerializeField, Min(0f)] private float stopFadeSeconds = 0.08f;

    private float previousYaw, quiet;
    private bool initialized, armed, playing;

    /// <summary>Cuántos chirridos ha disparado el giro (lectura para pruebas y calibración).</summary>
    public int SqueaksFired { get; private set; }

    /// <summary>Cuántas veces se cortó el chirrido al detenerse la vista.</summary>
    public int SqueaksStopped { get; private set; }

    /// <summary>Yaw inyectable en pruebas. Vacío: lee <see cref="CabinCameraLook.ViewYaw"/>.</summary>
    public System.Func<float> YawSource { get; set; }

    /// <summary>Suspensión inyectable en pruebas. Vacía: pantalla de sensor o modo no-clip.</summary>
    public System.Func<bool> SuspendedSource { get; set; }

    /// <summary>Vincula la cámara (lo usa el instalador y las pruebas).</summary>
    public void Configure(CabinCameraLook target) => look = target;

    private void Awake()
    {
        if (look == null)
        {
            look = GetComponent<CabinCameraLook>();
        }
    }

    private void Update() => Tick(Time.deltaTime);

    /// <summary>
    /// Un paso del detector. Lo llama <see cref="Update"/>; las pruebas de edición lo invocan a mano.
    /// </summary>
    public void Tick(float dt)
    {
        if (dt <= 0f)
        {
            return;
        }

        // Con la vista en una pantalla o en no-clip el yaw no lo mueve el sillón: se re-ancla al volver,
        // para que el salto de pose no se lea como un giro.
        if (IsSuspended())
        {
            playing = false;
            armed = false;
            initialized = false;
            quiet = 0f;
            return;
        }

        float yaw = CurrentYaw();
        if (!initialized)
        {
            initialized = true;
            armed = true;
            previousYaw = yaw;
            return;
        }

        float speed = Mathf.Abs(Mathf.DeltaAngle(previousYaw, yaw)) / dt;
        previousYaw = yaw;

        if (armed && !playing && speed > startDegreesPerSecond)
        {
            armed = false;
            playing = true;
            quiet = 0f;
            SqueaksFired++;

            CabinAudioController audio = CabinAudioController.Instance;
            if (audio != null)
            {
                audio.PlayChairSqueak();
            }
        }
        else if (playing && speed < releaseDegreesPerSecond)
        {
            playing = false;
            quiet = 0f;
            SqueaksStopped++;

            CabinAudioController audio = CabinAudioController.Instance;
            if (audio != null)
            {
                audio.StopChairSqueak(stopFadeSeconds);
            }
        }

        // El rearme se cuenta desde que la vista se detuvo, no desde que el clip terminó: dos toques
        // encadenados son un solo episodio de giro.
        if (!playing && speed <= releaseDegreesPerSecond)
        {
            quiet += dt;
            if (quiet >= rearmSeconds)
            {
                armed = true;
            }
        }
        else
        {
            quiet = 0f;
        }
    }

    private float CurrentYaw()
    {
        if (YawSource != null)
        {
            return YawSource();
        }

        return look != null ? look.ViewYaw : 0f;
    }

    private bool IsSuspended()
    {
        if (SuspendedSource != null)
        {
            return SuspendedSource();
        }

        return look != null && (look.IsNavigationSuspended || look.NoClipActive);
    }
}
```

- [ ] **Step 5: Deja el componente instalado en la cámara**

En `ChairSqueakInstaller.InstallInScene`, después de asignar clips y volumen:

```csharp
// El disparador vive con la cámara; se añade aquí y no en la escena a mano, para que reinstalar
// no dependa de acordarse del inspector.
CabinCameraLook camera = Object.FindFirstObjectByType<CabinCameraLook>();
if (camera != null && camera.GetComponent<ChairSqueakAudio>() == null)
{
    camera.gameObject.AddComponent<ChairSqueakAudio>();
    EditorUtility.SetDirty(camera.gameObject);
}
```

- [ ] **Step 6: Vuelve a correr el instalador y verifica el componente**

```bash
"/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath "$HOME/Rover Dive" \
  -executeMethod ChairSqueakInstaller.InstallInSampleScene -quit -logFile "$TMPDIR/s604-install.log"
GUID=$(grep -m1 "^guid:" Assets/Scripts/Audio/ChairSqueakAudio.cs.meta | awk '{print $2}')
grep -c "guid: $GUID" Assets/Scenes/SampleScene.unity
# esperado: 1 (el m_Script del componente que el instalador dejó en la cámara)
```

- [ ] **Step 7: Corre el test y verifica que pasa**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ChairSqueakAudioTests"`
Expected: PASS (23 tests: 3 de clips + 10 de voz + 10 de disparo).

- [ ] **Step 8: Commit**

```bash
cd "$HOME/Rover Dive"
git status --short   # restaura solo archivos ajenos que haya reescrito batchmode
git add Assets/Scripts/Camera/CabinCameraLook.cs Assets/Scripts/Audio/ChairSqueakAudio.cs \
        Assets/Scripts/Audio/ChairSqueakAudio.cs.meta Assets/Scripts/Editor/ChairSqueakInstaller.cs \
        Assets/Tests/Editor/ChairSqueakAudioTests.cs Assets/Scenes/SampleScene.unity
git commit -m "feat(S6-04): el sillón chirría con el giro de la vista y calla al detenerse"
```

---

### Task 4: Verificación en Play Mode, documentación y cierre

**Files:**
- Modify: `docs/audio-levels-reference.md` (nota «Chirrido del sillón (S6-04)»)

**Interfaces:**
- Consumes: todo lo anterior.
- Produces: nada de código; deja medida y escrita la calibración.

- [ ] **Step 1: Verifica en Play Mode los cuatro escenarios**

Abre el editor, entra en Play en `SampleScene`:

1. **Suena al girar:** mueve el mouse para mirar a la derecha, a la izquierda y atrás; cada barrido de la vista **chirría** (Escenario 1). Sostén el cursor en el borde lateral hasta que la cámara gire 90° a la pared vecina: el chirrido acompaña el giro completo, incluida la vuelta del sillón.
2. **Termina con el movimiento:** suelta el mouse y espera; el chirrido se apaga en el mismo instante en que la vista deja de girar y **no queda nada sonando** (Escenario 2).
3. **Dos chirridos, un sillón:** da varios giros seguidos en direcciones distintas; los dos sonidos se **alternan** y no se repite el mismo dos veces (Escenario 3).
4. **No tapa los avisos:** con el motor encendido (marcha 1) y la alarma de oxígeno sonando, gira la vista: el chirrido se oye **bajo el motor** y muy por debajo de la alarma (Escenario 4).

- [ ] **Step 2: Documenta la calibración**

En `docs/audio-levels-reference.md`, añade la nota «Chirrido del sillón (S6-04)»: clips del diseño (GDD § 12) recortados a 0.40 s y 1.24 s, mono 44.1 kHz, −26.0 LUFS, volumen **0.45**; disparo por la velocidad del yaw del sillón (`CabinCameraLook.ViewYaw`, solo lectura) con arranque 8 °/s, liberación 3 °/s, rearme 0.15 s y fundido de salida 0.08 s; un chirrido por episodio de giro, sin bucle, con los dos clips alternados; y la escalera de faders del sillón contra el resto de la banda.

- [ ] **Step 3: Verificación final de la rama**

```bash
bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh \
  "$HOME/Rover Dive" "ChairSqueakAudioTests|ChainRattleAudioTests|ImpactAudioTests|AlarmAudioTests|SensorScreenAccessTests"
```

Expected: PASS los cinco archivos, `ChairSqueakAudioTests` con 23 tests y sin regresiones en `SensorScreenAccessTests` (el giro de vista no cambió). Antes de atribuir un fallo a esta HU, córrelo también sobre el merge-base en un worktree desechable y compara **nombres** de fallos, no conteos.

- [ ] **Step 4: Commit**

```bash
git add docs/audio-levels-reference.md
git commit -m "docs(S6-04): el chirrido del sillón medido y balanceado"
```

---

## Verificación final

- Los dos chirridos son los del diseño: 0.40 s y 1.24 s, mono 44.1 kHz, −26.0 ±0.2 LUFS, pico por debajo de −3 dBFS, sin DC.
- `PlayChairSqueak()` alterna los dos clips en una sola voz, `loop = false` siempre; `StopChairSqueak(0.08)` los funde a silencio y `TickChairFade` lo verifica.
- `ChairSqueakAudio` dispara **un** chirrido por episodio: arranque 8 °/s, liberación 3 °/s, rearme 0.15 s contado desde que la vista se detiene; un roce de 1° en 0.3 s (3.3 °/s) no suena y un salto de pose al volver de una pantalla tampoco.
- El giro de vista sigue igual: `CabinCameraLook` solo gana una propiedad de lectura y ningún test de navegación se rompe.
- Escalera de faders: ambiente 0.45 = **sillón 0.45** < cabina 0.55 < motor 0.60 < cadena 0.65 < interfaz 0.70 < impacto 0.80 < alarma 0.85 < muerte 1.00.