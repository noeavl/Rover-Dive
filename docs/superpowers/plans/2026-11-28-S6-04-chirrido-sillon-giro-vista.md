# S6-04 — El chirrido del sillón al girar la vista

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que el sillón chirríe con el sonido del diseño mientras la vista gira con el mouse —lateral, atrás o entre paredes— y que el chirrido se corte en cuanto la vista se detiene.

**Architecture:** El giro ya funciona (`CabinCameraLook`: inspección local de ±18° amortiguada a 0.15 s y giro de 90° entre paredes a 0.12 s) pero no expone ninguna señal: la cámara se mueve en silencio. La HU añade tres piezas: (1) el chirrido recortado del clip del diseño y nivelado a −26.0 LUFS; (2) una voz dedicada en `CabinAudioController` (`PlayChairSqueak()`, `StopChairSqueak(fadeSeconds)` y un `TickChairFade` público que se puede verificar en EditMode) que suena el clip del sillón y se funde en 0.08 s al terminar el giro; (3) `CabinCameraLook.ViewYaw` —una propiedad de **solo lectura** con el yaw del sillón (`baseYaw + localOffset.x`)— y `ChairSqueakAudio`, que convierte ese yaw en velocidad angular y dispara **un** chirrido por episodio de giro con histéresis de 8 → 3 °/s y rearme de 0.15 s.

**Tech Stack:** Unity 6000.0.83f1, C#, `AudioSource` / `AudioMixerGroup` (grupo `SFX` de `RoverAudioMixer.mixer`), NUnit EditMode, ffmpeg 9.0.1 (`atrim`, `highpass`, `afade`, `volume`, `loudnorm` como medidor).

**Spec:** `~/Documents/rover-dive/user-stories/s6.md` § S6-04; GDD § 12 «Giro de Vista (Cámara)»; receta de edición de clips en `docs/audio-levels-reference.md`.

## Global Constraints

- Épica M-05; Sprint S6 (colchón 30/11–04/12); **1 SP**; asignado Noé; revisor Tobias. Rama `feature/S6-04-chirrido-sillon-giro-vista` (base `main`) — ya está creada y es la rama actual del repo.
- **Máximo 2 SP por HU** (SCRUM.md). Esta HU es 1 SP: no crece.
- **La HU es autosuficiente**: los IDs de otras HUs solo viven en `Bloqueada por`, `Desbloquea a` y `Alcance (Fuera)`; nunca en el cuerpo.
- **Regla 1:** los clips son los del diseño y suenan atados al movimiento del giro, **nunca en bucle** (`loop = false` siempre).
- **Regla 2:** un chirrido por episodio de giro, con **tres variaciones** del clip del diseño rotando; nunca un bucle ni una ametralladora.
- **Regla 3:** volumen bajo, por debajo de los avisos y del motor.
- **Regla 4:** esta HU **no cambia cómo funciona el giro de vista ni su alcance**; solo lee su yaw y le pone sonido.
- **Clips finales:** `chair_squeak_1/2/3_effect.wav`, mono, PCM 16-bit, **44.1 kHz**, **0.40 / 0.56 / 0.49 s**, los tres **−26.0 LUFS**, techo de proyecto −1 dBTP (medidos: TP −4.34 / −4.61 / −4.65 dBTP; picos 0.596 / 0.585 / 0.582), DC < 0.00001.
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
| «Los clips del diseño están en la carpeta de audio en la nube» | Se entregan en `~/Downloads`: `old_chair_squeaks_effect.wav` (**6.92 s**, mono 44.1 kHz 16-bit, −27.0 LUFS) y `moaning_chair_effect.mp3` (1.45 s, mono 44.1 kHz, −21.0 LUFS) | Se trabaja con los archivos entregados, identificados por su medida; no se descarga de Drive | PM |
| El GDD entrega **dos** sonidos de sillón | El de Old Chair **no es un chirrido**: es un montaje de 6.92 s con tres chirridos separados por silencio (0–0.29, 0.60–2.25, 3.81–6.13). Reproducirlo entero pondría 7 s de sonido con dos silencios dentro por cada giro. **El PM descartó el Moaning Chair al oírlo**: no entra en la HU | Se recortan **tres variaciones** del propio montaje —0.60→1.00, 1.27→1.83 y 5.54→6.03—, cada una cortada en un valle natural del nivel, y rotan giro a giro (1 → 2 → 3 → 1). La variedad sale del clip del diseño, no de un segundo archivo | PM (decidido el 28/11/2026) |
| «El giro de vista ya funciona y se maneja con el mouse» | Cierto, pero `CabinCameraLook` no expone ninguna señal de movimiento; el yaw vive en dos campos privados (`baseYaw` + `localOffset.x`) | Se añade **una propiedad de solo lectura** `ViewYaw` (no toca el control ni sus límites, Regla 4). El detector la lee; ningún cambio en `Update`/`UpdateRotation` | PM |
| El GDD no fija umbrales de disparo | La cámara amortigua con `SmoothDamp` (0.15 s inspección, 0.12 s giro de pared). Simulado a 60 fps: un roce de 1° en 0.3 s pica **3.3 °/s**; un barrido de 18° en 0.3 s pica **60 °/s**; un giro de pared de 90° pica **550 °/s** | Arranque **8 °/s**, liberación **3 °/s**, rearme **0.15 s**, fundido de corte **0.08 s**, volumen **0.45** | PM |
| Escenario 2: «el chirrido termina con el movimiento» | Un giro típico mueve el sillón 0.3–0.6 s y el clip dura 0.40 s | El chirrido se **corta con fundido de 0.08 s** en cuanto la velocidad cae bajo 3 °/s: si el giro es más corto que el clip no queda cola sonando, y si el sillón sigue girando el chirrido sigue con él | PM |
| El Escenario 4 nombra «el aviso crítico» | La mezcla final está fuera del alcance de la HU | Se ancla al **orden de faders** contra motor (0.60), cadena (0.65), impacto (0.80), alarma (0.85) y muerte (1.00), como el resto de la banda de efectos | PM |
| El giro entre paredes recentra el cursor (0.5 s de cooldown) | Tras el giro de 90° la vista **sigue** moviéndose para volver el offset local a 0: el sillón gira ~72° netos en un solo episodio | El chirrido acompaña esa vuelta completa: un disparo, sin re-disparo mientras el movimiento encadene sin bajar de 3 °/s | PM |

---

### Task 1: El chirrido del diseño, recortado, medido e importado

**Files:**
- Create: `Assets/Audio/SFX/chair_squeak_1_effect.wav` (+ `.meta`)
- Create: `Assets/Audio/SFX/chair_squeak_2_effect.wav` (+ `.meta`)
- Create: `Assets/Audio/SFX/chair_squeak_3_effect.wav` (+ `.meta`)
- Create: `Assets/Scripts/Editor/ChairSqueakInstaller.cs` (+ `.meta`)
- Create: `Assets/Tests/Editor/ChairSqueakAudioTests.cs` (+ `.meta`)
- Modify: `docs/audio-levels-reference.md` (fila de la tabla + nota S6-04)

**Interfaces:**
- Consumes: nada previo (primera tarea).
- Produces: `ChairSqueakInstaller.ChairSqueak1ClipPath`, `ChairSqueak2ClipPath` y `ChairSqueak3ClipPath` (const `string`); `public const float Volume = 0.45f`; `public static void ConfigureClips()` (idempotente).

- [ ] **Step 1: Escribe los tests que fallan (el clip y su importación)**

```csharp
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

/// <summary>S6-04 — El chirrido del sillón al girar la vista: clip del diseño, voz, balance y disparo por el giro.</summary>
public class ChairSqueakAudioTests
{
    private const float Dt = 0.0167f;   // 60 fps: el mismo paso al que corre el giro de la cámara

    // ── Task 1: el clip del diseño ────────────────────────────────────────

    [Test]
    public void TheClips_AreThreeTrimmedVariationsOfTheDesignSqueak_InMono44100()
    {
        AssertClip(ChairSqueakInstaller.ChairSqueak1ClipPath, 0.40f);
        AssertClip(ChairSqueakInstaller.ChairSqueak2ClipPath, 0.56f);
        AssertClip(ChairSqueakInstaller.ChairSqueak3ClipPath, 0.49f);
    }

    [Test]
    public void TheClips_StayUnderTheProjectPeakCeiling_AndCarryNoDC()
    {
        foreach (string path in AllPaths())   // { las tres rutas de ChairSqueakInstaller }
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
    public void ConfigureClips_LeavesEveryImporterAsMonoPcmSfx()
    {
        ChairSqueakInstaller.ConfigureClips();   // idempotente: reescribe los mismos valores

        foreach (string path in AllPaths())
        {
        AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(path);
        Assert.IsNotNull(importer, "el clip debe existir");

        AudioImporterSampleSettings s = importer.defaultSampleSettings;
        Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, s.loadType);
        Assert.AreEqual(AudioCompressionFormat.PCM, s.compressionFormat);
        Assert.AreEqual(AudioSampleRateSetting.OverrideSampleRate, s.sampleRateSetting);
        Assert.AreEqual(44100, s.sampleRateOverride);
        Assert.IsTrue(s.preloadAudioData);
        Assert.IsTrue(importer.forceToMono);
        Assert.IsFalse(importer.loadInBackground);
        }
    }

    private static string[] AllPaths() => new[]
    {
        ChairSqueakInstaller.ChairSqueak1ClipPath,
        ChairSqueakInstaller.ChairSqueak2ClipPath,
        ChairSqueakInstaller.ChairSqueak3ClipPath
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

- [ ] **Step 3: Produce las tres variaciones con la receta del proyecto**

Las cifras están **medidas en esta máquina** sobre el archivo entregado; si tu ffmpeg imprime otro `input_i`, usa **ese** en la ganancia y comprueba que el resultado sigue en −26.0 ±0.2.

```bash
FF=~/.hermes/tools/ffmpeg-9.0.1-darwin-arm64/ffmpeg
SRC=~/Downloads/old_chair_squeaks_effect.wav    # 6.92 s, mono 44.1k, −27.0 LUFS, pico −0.71 dBFS

# Tres trozos del mismo montaje, cada uno cortado en un valle natural del nivel
# V1 0.60→1.00 (ataque pleno) · V2 1.27→1.83 (sostenido) · V3 5.54→6.03 (alto y entrecortado)
"$FF" -y -i "$SRC" -af "atrim=start=0.60:end=1.00,asetpts=N/SR/TB,highpass=f=15,afade=t=in:st=0:d=0.005,afade=t=out:st=0.390:d=0.010" -ar 44100 -ac 1 -c:a pcm_s16le "$TMPDIR/s604_v1_raw.wav"
"$FF" -y -i "$SRC" -af "atrim=start=1.27:end=1.83,asetpts=N/SR/TB,highpass=f=15,afade=t=in:st=0:d=0.005,afade=t=out:st=0.540:d=0.020" -ar 44100 -ac 1 -c:a pcm_s16le "$TMPDIR/s604_v2_raw.wav"
"$FF" -y -i "$SRC" -af "atrim=start=5.54:end=6.03,asetpts=N/SR/TB,highpass=f=15,afade=t=in:st=0:d=0.005,afade=t=out:st=0.470:d=0.020" -ar 44100 -ac 1 -c:a pcm_s16le "$TMPDIR/s604_v3_raw.wav"

for v in v1 v2 v3; do
  echo "== $v"
  "$FF" -hide_banner -nostats -i "$TMPDIR/s604_${v}_raw.wav" -af loudnorm=I=-24:TP=-1:print_format=json -f null - 2>&1 | grep -E 'input_i|input_tp'
done
# medido: v1 −22.25 / −0.59 → −3.75 dB · v2 −27.94 / −6.55 → +1.94 dB · v3 −26.15 / −4.80 → +0.15 dB

"$FF" -y -i "$TMPDIR/s604_v1_raw.wav" -af "volume=-3.75dB" -ar 44100 -ac 1 -c:a pcm_s16le Assets/Audio/SFX/chair_squeak_1_effect.wav
"$FF" -y -i "$TMPDIR/s604_v2_raw.wav" -af "volume=1.94dB"  -ar 44100 -ac 1 -c:a pcm_s16le Assets/Audio/SFX/chair_squeak_2_effect.wav
"$FF" -y -i "$TMPDIR/s604_v3_raw.wav" -af "volume=0.15dB"  -ar 44100 -ac 1 -c:a pcm_s16le Assets/Audio/SFX/chair_squeak_3_effect.wav
```

Verificación obligatoria:

```bash
for f in 1 2 3; do
  echo "== chair_squeak_${f}_effect"
  "$FF" -hide_banner -nostats -i "Assets/Audio/SFX/chair_squeak_${f}_effect.wav" -af loudnorm=I=-24:TP=-1:print_format=json -f null - 2>&1 | grep -E 'input_i|input_tp'
  "$FF" -hide_banner -nostats -i "Assets/Audio/SFX/chair_squeak_${f}_effect.wav" -af astats=measure_overall=DC_offset:measure_perchannel=none -f null - 2>&1 | grep -i "DC offset"
  afinfo "Assets/Audio/SFX/chair_squeak_${f}_effect.wav" | grep -E "Data format|estimated duration"
done
```

Esperado (**cifras medidas en el plan**):

| Archivo | Loudness | True Peak | DC | Formato | Duración | Bytes |
|---|---|---|---|---|---|---|
| `chair_squeak_1_effect.wav` | −25.95 LUFS | −4.34 dBTP | 0.000003 | 1 ch, 44100 Hz, Int16 | 0.400000 s | 35358 |
| `chair_squeak_2_effect.wav` | −25.99 LUFS | −4.61 dBTP | −0.000002 | 1 ch, 44100 Hz, Int16 | 0.560000 s | 49470 |
| `chair_squeak_3_effect.wav` | −26.05 LUFS | −4.65 dBTP | −0.000007 | 1 ch, 44100 Hz, Int16 | 0.490000 s | 43296 |

Picos de muestra 0.596, 0.585 y 0.582; primer y último sample a 0 en las tres (fundidos de 5 ms y 10–20 ms), sin clic de empalme.

- [ ] **Step 4: Implementa `ChairSqueakInstaller` (solo clips e importación)**

Sigue el patrón exacto de `ChainRattleInstaller`: constantes `ChairSqueak1ClipPath`, `ChairSqueak2ClipPath`, `ChairSqueak3ClipPath` y `Volume`, `ConfigureClips()` recorre las tres, `ConfigureClips()` con `AssetImporter.GetAtPath`, `loadType = DecompressOnLoad`, `compressionFormat = PCM`, `sampleRateSetting = OverrideSampleRate`, `sampleRateOverride = 44100`, `preloadAudioData = true` (**dentro de `defaultSampleSettings`**: en Unity 6 la propiedad vieja del `AudioImporter` es CS0619 y tumba la compilación), `forceToMono = true`, `loadInBackground = false`, `SaveAndReimport()`. `[MenuItem("Tools/Rover-Dive/Audio/Importar clips del sillón")]` para `ConfigureClips`. `ConfigureClip` privado que registre con `Debug.LogError` si el clip no existe y degrade sin lanzar.

- [ ] **Step 5: Corre el test y verifica que pasa**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ChairSqueakAudioTests"`
Expected: PASS (3 tests).

- [ ] **Step 6: Documenta la medición**

En `docs/audio-levels-reference.md`, añade a la tabla de «Los WAV del proyecto»:

```markdown
| `Assets/Audio/SFX/chair_squeak_1_effect.wav` | −26.0 | −4.34 | 0.45 | SFX | −35.9 LUFS |
| `Assets/Audio/SFX/chair_squeak_2_effect.wav` | −26.0 | −4.61 | 0.45 | SFX | −35.9 LUFS |
| `Assets/Audio/SFX/chair_squeak_3_effect.wav` | −26.0 | −4.65 | 0.45 | SFX | −35.9 LUFS |
```

y una nota «Chirrido del sillón (S6-04)» que diga: el Old Chair Squeaks llegó como un montaje de 6.92 s (mono 44.1 kHz, −27.0 LUFS, pico −0.71 dBFS) con tres chirridos separados por silencio; se recortan **tres variaciones** de 0.40, 0.56 y 0.49 s (0.60→1.00, 1.27→1.83 y 5.54→6.03), cada una cortada en un valle natural, con `highpass=f=15` para el DC, fundidos de 5 ms y 10–20 ms y ganancia lineal a −26.0 LUFS, que rotan giro a giro. El Moaning Chair del GDD **no entra**: el PM lo descartó al oírlo. El volumen **0.45** deja el chirrido en −35.9 LUFS: 3.0 dB sobre el motor (−38.9) por ser un transitorio corto, y en el fader por debajo de la cabina (0.55), el motor (0.60), la cadena (0.65) y todos los avisos.

- [ ] **Step 7: Commit**

```bash
git add Assets/Audio/SFX/chair_squeak_1_effect.wav Assets/Audio/SFX/chair_squeak_1_effect.wav.meta \
        Assets/Audio/SFX/chair_squeak_2_effect.wav Assets/Audio/SFX/chair_squeak_2_effect.wav.meta \
        Assets/Audio/SFX/chair_squeak_3_effect.wav Assets/Audio/SFX/chair_squeak_3_effect.wav.meta \
        Assets/Scripts/Editor/ChairSqueakInstaller.cs Assets/Scripts/Editor/ChairSqueakInstaller.cs.meta \
        Assets/Tests/Editor/ChairSqueakAudioTests.cs Assets/Tests/Editor/ChairSqueakAudioTests.cs.meta \
        docs/audio-levels-reference.md
git commit -m "feat(S6-04): las tres variaciones del chirrido del sillón recortadas y normalizadas"
```

---

### Task 2: La voz del sillón y su instalación en la escena

**Files:**
- Modify: `Assets/Scripts/Audio/CabinAudioController.cs` (bloque nuevo después del de «Cadena del foco colgante (S6-03)»; `Update`, `Ensure…` y el estado del fundido junto a los existentes)
- Modify: `Assets/Scripts/Editor/ChairSqueakInstaller.cs` (asignación en escena)
- Test: `Assets/Tests/Editor/ChairSqueakAudioTests.cs`

**Interfaces:**
- Consumes: `ChairSqueakInstaller.ChairSqueak1ClipPath` / `Volume` (Task 1); `sfxGroup` y `SetupSource` de `CabinAudioController`.
- Produces:
  - `public void CabinAudioController.PlayChairSqueak()` — rota las tres variaciones del sillón, one-shot, en su voz propia.
  - `public void CabinAudioController.StopChairSqueak(float fadeSeconds)` — `<= 0` corta en seco; `> 0` funde y apaga.
  - `public void CabinAudioController.TickChairFade(float deltaTime)` — avanza el fundido; público para verificarlo en EditMode (`Update` lo llama con tiempo no escalado).
  - `public float CabinAudioController.ChairSqueakVolume` → 0.45.
  - Campos serializados `chairSqueakClip1`, `chairSqueakClip2`, `chairSqueakClip3`, `chairSqueakSource`, `chairSqueakVolume`.
  - `public static CabinAudioController ChairSqueakInstaller.InstallInScene(Scene scene)`; `public static void ChairSqueakInstaller.InstallInSampleScene()`.

- [ ] **Step 1: Escribe los tests que fallan (voz, fundido, balance, escena)**

Los 10 tests de voz son, en este orden: `PlayChairSqueak_PlaysTheDesignClipInItsOwnVoice_AsAOneShot`, `ThreeTurns_RotateTheThreeVariations_AndTheFourthStartsOver`, `EverySqueakReusesOneVoice_ItNeverStacks`, `StopChairSqueak_FadesToSilence_InsteadOfCuttingInPlace`, `StopChairSqueak_WithoutFade_CutsImmediately`, `PlayChairSqueak_CancelsAPendingFade`, `Scenario4_TheSqueakSitsUnderTheEngine_AndTheAlerts`, `WithoutTheDesignClips_ItStaysSilent_InsteadOfSynthesizing`, `ChairSqueakSource_RoutesToTheSfxGroup` y `SampleScene_HasTheThreeVariations_AndTheCalibratedVolume`. Los tres que discriminan de verdad:

```csharp
    [Test]
    public void ThreeTurns_RotateTheThreeVariations_AndTheFourthStartsOver()
    {
        AudioClip first = Load(ChairSqueakInstaller.ChairSqueak1ClipPath);
        AudioClip second = Load(ChairSqueakInstaller.ChairSqueak2ClipPath);
        AudioClip third = Load(ChairSqueakInstaller.ChairSqueak3ClipPath);

        audio.PlayChairSqueak();
        Assert.AreEqual(first, Voice().clip, "el primer giro es la variación 1");

        audio.PlayChairSqueak();
        Assert.AreEqual(second, Voice().clip, "el segundo no repite el sonido anterior");

        audio.PlayChairSqueak();
        Assert.AreEqual(third, Voice().clip, "el tercero tampoco");

        audio.PlayChairSqueak();
        Assert.AreEqual(first, Voice().clip, "la rotación vuelve a empezar");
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
```

El `[SetUp]` crea el `CabinAudioController` en un GameObject, invoca su `Awake` por reflexión (en EditMode `AddComponent` no lo ejecuta), y asigna `chairSqueakClip1..3` con `SerializedObject`. `AllPaths()` devuelve las tres rutas. `Voice()` lee el campo privado `chairSqueakSource`; `ReadVolume(field)` lee cualquier fader privado.

- [ ] **Step 2: Corre el test y verifica que falla**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ChairSqueakAudioTests"`
Expected: FAIL — `CabinAudioController` no declara `PlayChairSqueak` (error de compilación).

- [ ] **Step 3: Implementa la voz en `CabinAudioController`**

Bloque de campos, después del de «Cadena del foco colgante (S6-03)»:

```csharp
[Header("Chirrido del sillón (S6-04)")]
[Tooltip("Chirridos del sillón (GDD § 12, «Old Chair Squeaks Effect»). Tres recortes del mismo montaje del diseño que se rotan giro a giro.")]
[SerializeField] private AudioClip chairSqueakClip1;
[SerializeField] private AudioClip chairSqueakClip2;
[SerializeField] private AudioClip chairSqueakClip3;
[Tooltip("Fuente del chirrido. Vacía: se crea una al arrancar, para no tener que tocar la escena.")]
[SerializeField] private AudioSource chairSqueakSource;
[Tooltip("Volumen bajo del sillón: por debajo de la cabina (0.55), el motor (0.60) y todos los avisos.")]
[SerializeField, Range(0f, 1f)] private float chairSqueakVolume = 0.45f;
```

Estado del fundido, junto a `impactPlayed` / `chainRattlePlayed`:

```csharp
private int chairSqueaksPlayed;   // S6-04: cuántos chirridos van, para rotar las tres variaciones
private float chairFadeLeft;      // S6-04: segundos que le quedan al fundido de salida
private float chairFadeTotal;     // S6-04: duración total del fundido, para interpolar
private float chairFadeFrom;      // S6-04: volumen desde el que arranca el fundido
```

Métodos, junto a los de la cadena: `ChairSqueakVolume`; `PlayChairSqueak()` que llama `EnsureChairSqueakSource()`, sale si `NextChairSqueakClip()` devuelve null, cancela el fundido pendiente, hace `Stop()`+`clip`+`loop = false`+`volume`+`Play()`; `StopChairSqueak(fadeSeconds)` que con valor no positivo hace `Stop()` y volumen 0 y con positivo fija `chairFadeFrom`/`chairFadeTotal`/`chairFadeLeft`; `TickChairFade(deltaTime)` que descuenta y al llegar a cero deja volumen 0 y `Stop()`, interpolando con `Mathf.Lerp(chairFadeFrom, 0f, 1f - chairFadeLeft / chairFadeTotal)`; y `NextChairSqueakClip()` que arranca en `chairSqueaksPlayed++ % 3` y devuelve la primera variación asignada desde ahí (rota 1 → 2 → 3 → 1 y salta los huecos); y `EnsureChairSqueakSource()` con `SetupSource(chairSqueakSource, sfxGroup, false)`.

Y en `Update`, junto a `TickUiCues()`:

```csharp
TickChairFade(Time.unscaledDeltaTime);
```

- [ ] **Step 4: Añade `InstallInScene` / `InstallInSampleScene` al instalador**

Copia la forma de `ChainRattleInstaller`: `InstallInSampleScene()` llama `ConfigureClips()`, guarda la escena si el usuario quiere, abre `Assets/Scenes/SampleScene.unity` en `Single`, llama `InstallInScene(scene)`, `MarkSceneDirty` + `SaveScene`. `InstallInScene(Scene)` carga el clip con `AssetDatabase.LoadAssetAtPath<AudioClip>`, busca `Object.FindFirstObjectByType<CabinAudioController>()`, asigna `chairSqueakClip1`, `chairSqueakClip2`, `chairSqueakClip3` y `chairSqueakVolume` (**`Volume` = 0.45f**) por `SerializedObject`, aplica y `EditorUtility.SetDirty`. Si falta alguna variación o el controlador, `Debug.LogError` y devuelve `null` sin tocar la escena.

- [ ] **Step 5: Corre el instalador y verifica la asignación**

Cierra el editor si está abierto: batchmode necesita el lock del proyecto.

```bash
pgrep -fl "Unity.app/Contents/MacOS/Unity"    # esperado: vacío
"/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath "$HOME/Rover Dive" \
  -executeMethod ChairSqueakInstaller.InstallInSampleScene -quit -logFile "$TMPDIR/s604-install.log"
grep -n "chairSqueakClip1:\|chairSqueakClip2:\|chairSqueakClip3:\|chairSqueakVolume" "Assets/Scenes/SampleScene.unity"
# esperado: tres GUIDs (no fileID: 0) y 0.45
```

- [ ] **Step 6: Corre el test y verifica que pasa**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ChairSqueakAudioTests"`
Expected: PASS (13 tests: 3 de clip + 10 de voz).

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

- [ ] **Step 1: Escribe los tests que fallan (disparo, corte, cadencia, rearme, suspensión, degradación)**

Los 10 tests de disparo son: `FirstTick_DoesNotSqueak`, `Scenario1_IdleView_StaysSilent`, `Scenario1_AViewTurn_MakesTheSeatSqueak`, `ReviewFocus2_TinyNudge_StaysSilent`, `Scenario2_WhenTheViewStops_TheSqueakStops`, `Scenario3_OneSqueakPerTurn_NeverAMechanicalRepeat`, `ReviewFocus4_RearmIsCountedFromTheStop_NotFromTheClip`, `ReviewFocus3_SuspendedView_DoesNotSqueak`, `WithoutTheAudioController_TickingTheCamera_DoesNotThrow` y `SampleScene_HasTheSqueakDriverOnTheCamera`. Los tres que discriminan:

```csharp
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
```

El rig de pruebas inyecta el yaw con un `YawScript` (barrido lineal de `degrees` grados en `seconds`, con `Restart()` desde el yaw donde quedó), así que la velocidad es exactamente la pendiente y los umbrales se verifican sin depender del amortiguado de la cámara.

- [ ] **Step 2: Corre el test y verifica que falla**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ChairSqueakAudioTests"`
Expected: FAIL — `ChairSqueakAudio` no existe y `CabinCameraLook` no declara `ViewYaw` (errores de compilación).

- [ ] **Step 3: Añade `ViewYaw` a `CabinCameraLook`**

Junto a las demás propiedades públicas (`IsNavigationSuspended`, `CurrentWall`…):

```csharp
/// <summary>
/// Yaw actual del sillón en grados: el giro acumulado entre paredes más la inspección local. Es solo
/// lectura —no toca el control ni sus límites (S6-04, Regla 4)— y existe para que el sonido del
/// sillón siga el giro real de la vista. Se leen los dos campos que ya mueve <see cref="UpdateRotation"/>,
/// no la rotación del transform: así la entrada y la salida de una pantalla de sensor no cuentan como giro.
/// </summary>
public float ViewYaw => baseYaw + localOffset.x;
```

- [ ] **Step 4: Implementa `ChairSqueakAudio`**

Campos: `look` (`CabinCameraLook`, se busca en el mismo GameObject si falta), `startDegreesPerSecond = 8`, `releaseDegreesPerSecond = 3`, `rearmSeconds = 0.15`, `stopFadeSeconds = 0.08`. Estado: `previousYaw`, `quiet`, `initialized`, `armed`, `playing`. Lecturas: `SqueaksFired`, `SqueaksStopped`. Inyección: `YawSource`, `SuspendedSource`. `Awake` resuelve `look`; `Update` llama `Tick(Time.deltaTime)`.

El cuerpo de `Tick(float dt)` es el algoritmo, no una obviedad:

```csharp
if (dt <= 0f) return;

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
    CabinAudioController.Instance?.PlayChairSqueak();
}
else if (playing && speed < releaseDegreesPerSecond)
{
    playing = false;
    quiet = 0f;
    SqueaksStopped++;
    CabinAudioController.Instance?.StopChairSqueak(stopFadeSeconds);
}

// El rearme se cuenta desde que la vista se detuvo, no desde que el clip terminó: dos toques
// encadenados son un solo episodio de giro.
if (!playing && speed <= releaseDegreesPerSecond)
{
    quiet += dt;
    if (quiet >= rearmSeconds) armed = true;
}
else
{
    quiet = 0f;
}
```

`CurrentYaw()` devuelve `YawSource()` si está inyectado y si no `look.ViewYaw` (o 0 sin cámara). `IsSuspended()` devuelve `SuspendedSource()` si está inyectado y si no `look != null && (look.IsNavigationSuspended || look.NoClipActive)`.

- [ ] **Step 5: Deja el componente instalado en la cámara**

En `ChairSqueakInstaller.InstallInScene`, después de asignar clip y volumen:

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
Expected: PASS (23 tests: 3 de clip + 10 de voz + 10 de disparo).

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
3. **Tres chirridos, un sillón:** da varios giros seguidos en direcciones distintas; las **tres variaciones rotan** (no repiten la anterior) y la cadencia impide que se encadenen cuando la vista se queda quieta (Escenario 3, con el Moaning Chair descartado por el PM).
4. **No tapa los avisos:** con el motor encendido (marcha 1) y la alarma de oxígeno sonando, gira la vista: el chirrido se oye **bajo el motor** y muy por debajo de la alarma (Escenario 4).

- [ ] **Step 2: Documenta la calibración**

En `docs/audio-levels-reference.md`, añade la nota «Chirrido del sillón (S6-04)»: la nota que describe el recorte del montaje, el descarte del Moaning Chair, el disparo por la velocidad del yaw del sillón (`CabinCameraLook.ViewYaw`, solo lectura) con arranque 8 °/s, liberación 3 °/s, rearme 0.15 s y fundido de salida 0.08 s, un chirrido por episodio de giro sin bucle, y la escalera de faders del sillón contra el resto de la banda. Es la misma nota que se escribió en Task 1 Step 6; si ya está, no la dupliques.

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

- Los chirridos son del diseño: tres variaciones de 0.40 / 0.56 / 0.49 s, mono 44.1 kHz, −25.95 / −25.99 / −26.05 LUFS, TP −4.34 / −4.61 / −4.65 dBTP; el Moaning Chair **no** entra en la HU.
- `PlayChairSqueak()` rota las tres variaciones en una sola voz, `loop = false` siempre; `StopChairSqueak(0.08)` lo funde a silencio y `TickChairFade` lo verifica.
- `ChairSqueakAudio` dispara **un** chirrido por episodio: arranque 8 °/s, liberación 3 °/s, rearme 0.15 s contado desde que la vista se detiene; un roce de 1° en 0.3 s (3.3 °/s) no suena y un salto de pose al volver de una pantalla tampoco.
- El giro de vista sigue igual: `CabinCameraLook` solo gana una propiedad de lectura y ningún test de navegación se rompe.
- La variedad sale del propio clip del diseño: rotación 1 → 2 → 3 → 1, sin repetir nunca la anterior.
- Escalera de faders: ambiente 0.45 = **sillón 0.45** < cabina 0.55 < motor 0.60 < cadena 0.65 < interfaz 0.70 < impacto 0.80 < alarma 0.85 < muerte 1.00.
