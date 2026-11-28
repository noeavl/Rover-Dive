# S6-06 — Los clips definitivos del impacto: el golpe en el estómago

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que cada choque del vehículo contra una roca suene con los dos clips de impacto del diseño —alternados, una vez por golpe— en vez del pitido sintetizado, sin que el impacto tape el ambiente, el motor ni los avisos.

**Architecture:** Los dos WAV del diseño entran a `Assets/Audio/SFX` recortados (cola y silencio de entrada fuera), en mono PCM 44.1 kHz y normalizados a −25.0 LUFS. `CabinAudioController.PlayImpact()` deja de usar la fuente compartida de SFX y el sintetizador, y pasa a una voz propia (`impactSource`) que alterna `impactClip` / `impactClip2` entre choques consecutivos. Un instalador de editor re-ejecutable asigna los dos clips y el volumen `0.80` a la escena; nunca se edita el YAML a mano. El daño, el rebote y las consecuencias del choque no se tocan.

**Tech Stack:** Unity 6000.0.83f1, C#, `AudioSource` / `AudioMixerGroup` (grupo `SFX` de `RoverAudioMixer.mixer`), NUnit EditMode, ffmpeg (`atrim`, `highpass`, `afade`, `volume`, `loudnorm`).

**Spec:** `~/Documents/rover-dive/user-stories/s6.md` § S6-06; GDD § 12 «Choque / Impacto — Objeto: Vehículo / Cabina» (`concept-definition.md:831-835`).

## Global Constraints

- Épica M-05; Sprint S6 (colchón 30/11–04/12); **1 SP**; asignado Noé; revisor Tobias. Rama `feature/S6-06-clips-definitivos-impacto` (base `main`).
- **Máximo 2 SP por HU** (SCRUM.md). Esta HU es 1 SP: no crece; si aparece trabajo extra, va a otra HU.
- **La HU es autosuficiente**: los IDs de otras HUs solo viven en `Bloqueada por`, `Desbloquea a` y `Alcance (Fuera)`; nunca en el cuerpo.
- **Regla 1:** los dos clips son los del diseño (Impact 1 / Impact 2 del GDD § 12) y sustituyen al provisional sintetizado.
- **Regla 2:** suenan **una vez por choque**, `loop = false`. No se repiten en bucle ni se enciman dos voces.
- **Regla 3:** su volumen va por encima del ambiente y del motor y por debajo de los avisos. Se cumple en las dos lecturas del proyecto: fader `0.80` (ambiente 0.45 < motor 0.60 < interfaz/respiración 0.70 < **impacto 0.80** < alarma 0.85 < muerte 1.00) y resultante **−29.9 LUFS** (fondo −38.9 < **−29.9** < respiración −29.1 < muerte −28.1 < alarma −25.4).
- **Regla 4:** esta HU **no** cambia el daño, el rebote, el enfriamiento ni las consecuencias del choque: solo su sonido.
- **Formato de los clips entregados:** mono, PCM 16-bit, 44.1 kHz, `DecompressOnLoad`, `preloadAudioData`, `loadInBackground` apagado, `forceToMono` encendido. `.meta` obligatorio en cada archivo nuevo (`.cs`, `.wav`).
- **Instalador re-ejecutable, nunca YAML a mano.** `git status --short` limpio antes de stagear; un `git add` con una ruta inexistente aborta todo el stage sin avisar.
- **Pruebas por cableado, no por audio audible** (en batchmode no hay dispositivo de salida): qué voz, qué clip, `loop`, volumen y qué disparador.
- **No retocar clips de otras HUs** (monstruo, roca, alarma, respiración, música). Un clip ajeno mal nivelado es un hallazgo para el PM, no una edición silenciosa.

## Review Focus

Cinco fallos que la historia implica y que ningún test cubre hoy; cada uno se ancla a la tarea que posee el código.

1. **Los clips faltan o el instalador no se corrió**: la partida debe seguir en silencio, sin excepción y **sin volver al pitido sintetizado** (si vuelve el placeholder, el fallo de importación se disfraza de función cumplida). → Task 2 y Task 3.
2. **Dos choques seguidos** (empujar la misma roca): el segundo debe reutilizar la misma voz, nunca encimar una segunda ni dejar el primero sonando por debajo; y la alternancia no puede perder un clip ni repetir el mismo dos veces. → Task 2.
3. **Solo un clip asignado** (importación a medias): cada choque debe sonar con el que hay, no alternar hacia el vacío y callar un golpe de cada dos. → Task 2.
4. **Terreno irregular sin choque** (baches, sacudida de la cabina): no puede sonar el impacto — es para golpes, no para baches. → Task 2.
5. **El choque ocurre sin `CabinAudioController`** (escena de pruebas, tutorial, batchmode): el guardia y el disparo no pueden lanzar; la partida sigue. → Task 2.

## Decisiones explícitas

Lo que el spec supone y el código no tiene, y los valores que el plan inventa. **Cada línea la ratifica el PM.**

- **Los WAV del diseño no son golpes listos para jugar.** `impact_1_effect.wav` es mono 44.1 kHz 24-bit de **11.02 s**: el golpe empieza en **1.50 s** (1.45 s de retumbe a −46 dBFS o menos antes) y de ahí quedan ~6 s de cola por debajo de −50 dBFS. `impact_2_effect.wav` es **estéreo 96 kHz 24-bit de 4.00 s** con el ataque en 0 y 1.8 s de retumbe casi inaudible al final. Reproducidos tal cual, el primero llega **1.45 s tarde** respecto al choque y el segundo ocupa 4 s de un sonido que se repite cada 0.5 s. El plan **recorta a 2.75 s y 2.22 s** (desde 1.45 s en el primero, desde 0 en el segundo), con fundido de salida de 0.20 s, y **no altera el contenido**: es la misma toma del diseño sin el relleno. **Ratificado por el PM (28/11):** el recorte es aceptable; lo que la HU exige es usar estos clips, no su versión íntegra.
- **El clip 2 es estéreo y el juego lo necesita mono.** La fuente del impacto tiene `spatialBlend = 0` (sonido de cabina, no del mundo): el segundo canal no aporta nada y duplicaría el ancho sin razón. Se convierte a mono. Mismo criterio que los clips de monstruo y cabina ya instalados.
- **Loudness objetivo −25.0 LUFS con techo −1.5 dBTP, y `impactVolume` de 0.90 a 0.80.** El GDD solo dice «por encima del ambiente y del motor, sin tapar los avisos»; la cifra sale de la banda que ya usa el proyecto: a 0.90 el impacto quedaría en −28.9 LUFS, **0.8 dB por encima** de la respiración crítica (−29.1), que es un aviso; a 0.80 queda en **−29.9 LUFS** (9.0 dB sobre el fondo −38.9, 1.8 dB bajo la muerte −28.1 y 4.5 dB bajo la alarma −25.4), la banda de efectos del proyecto.
- **Sin provisional de respaldo para el impacto.** Ante un clip ausente o mal importado, la política de este sprint es silencio visible, no un sustituto inventado (el provisional es justo lo que la HU viene a quitar). `TerrainAudioPlaceholders` **no se borra**: su `Crash` sigue sirviendo a la caída por barranco y su `Impact` al chasquido de la palanca de balancín y al golpe del monstruo como último recurso; ninguno de los dos está en el alcance de esta HU.
- **`PlayImpact()` es un solo punto de disparo y lo comparten tres llamadores.** Además del choque contra roca (`VehicleTerrainGuard`), lo usan la abolladura de cabina del monstruo (`VehicleCabinDamage.DentFromRight`) y el golpe que el monstruo reutiliza mientras no tenga su propio sonido (`MonsterVehicleReactionController`). Los tres reciben los clips nuevos: el GDD asigna Impact 1/2 al objeto «Vehículo / Cabina», y una abolladura en la cabina es exactamente eso. Esta HU **no añade ni cambia** sonidos propios del monstruo ni de la roca.
- **Una voz dedicada, no `PlayOneShot` sobre la fuente compartida.** El patrón del proyecto para un efecto que debe poder cortarse y no encimarse es voz propia con `Stop()` + `Play()`. Con `PlayOneShot` dos golpes dejan dos voces del mismo clip mezcladas y la alternancia no sería verificable (el clip no queda en la fuente).
- **El clip alterna por `impactPlayed % 2`, no por «el otro».** Así el primer choque de la partida es siempre Impact 1, el orden es auditable y la alternancia se reinicia con la partida, no con cada roca.

---

### Task 1: Los dos clips del diseño, recortados y normalizados

**Files:**
- Create: `Assets/Audio/SFX/impact_1_effect.wav` (+ `.meta`)
- Create: `Assets/Audio/SFX/impact_2_effect.wav` (+ `.meta`)
- Create: `Assets/Scripts/Editor/ImpactClipInstaller.cs` (+ `.meta`)
- Create: `Assets/Tests/Editor/ImpactAudioTests.cs` (+ `.meta`)
- Modify: `docs/audio-levels-reference.md` (dos filas en la tabla)

**Interfaces:**
- Consumes: nada previo (primera tarea).
- Produces: `ImpactClipInstaller.Impact1ClipPath` / `Impact2ClipPath` (`const string`, rutas `Assets/Audio/SFX/...`); `public static void ConfigureClips()`; los dos clips de **2.750 s** y **2.220 s**, mono PCM 44.1 kHz, −25.0 LUFS, TP ≤ −1.5 dBTP. Rutas estables para Task 2 y Task 3.

- [ ] **Step 1: Recorta, convierte y normaliza los dos clips**

Medido durante la planeación con estos mismos comandos (fuente: `~/Downloads`, `ffmpeg` del sistema):

```bash
FF=ffmpeg
TMP="$TMPDIR/s606"; mkdir -p "$TMP"
SRC1="$HOME/Downloads/impact_1_effect.wav"   # mono 44.1 kHz 24-bit, 11.018 s; ataque en 1.50 s
SRC2="$HOME/Downloads/impact_2_effect.wav"   # estéreo 96 kHz 24-bit, 4.000 s; ataque en 0

# 1) primer recorte: fuera el aire de entrada y la cola de retumbe; 44.1 kHz mono 16-bit; DC a cero
"$FF" -y -hide_banner -loglevel error -i "$SRC1" \
  -af "atrim=start=1.45:end=4.20,asetpts=N/SR/TB,highpass=f=15,afade=t=in:st=0:d=0.003,afade=t=out:st=2.55:d=0.20" \
  -ar 44100 -ac 1 -c:a pcm_s16le "$TMP/i1_pre.wav"
"$FF" -y -hide_banner -loglevel error -i "$SRC2" \
  -af "atrim=start=0:end=2.22,asetpts=N/SR/TB,highpass=f=15,afade=t=in:st=0:d=0.003,afade=t=out:st=2.02:d=0.20" \
  -ar 44100 -ac 1 -c:a pcm_s16le "$TMP/i2_pre.wav"

# 2) ganancia exacta medida en la primera pasada (I objetivo −25.0 LUFS)
"$FF" -y -hide_banner -loglevel error -i "$TMP/i1_pre.wav" -af "volume=-5.76dB" \
  -ar 44100 -ac 1 -c:a pcm_s16le Assets/Audio/SFX/impact_1_effect.wav
"$FF" -y -hide_banner -loglevel error -i "$TMP/i2_pre.wav" -af "volume=-1.21dB" \
  -ar 44100 -ac 1 -c:a pcm_s16le Assets/Audio/SFX/impact_2_effect.wav
```

Se usa ganancia lineal y no `loudnorm` en la segunda pasada porque un golpe de 2 s tiene demasiado pocos bloques de 400 ms para que el *gating* de BS.1770 sea estable: la ganancia medida desplaza el LUFS exactamente y deja el mismo carácter.

- [ ] **Step 2: Verifica la medición (los números que el test va a fijar)**

```bash
for f in impact_1_effect impact_2_effect; do
  echo "== $f"
  afinfo "Assets/Audio/SFX/$f.wav" | grep -E "Data format|estimated duration"
  "$FF" -hide_banner -nostats -i "Assets/Audio/SFX/$f.wav" \
    -af loudnorm=I=-25:TP=-1.5:print_format=json -f null - 2>&1 | grep -E 'input_i|input_tp'
  "$FF" -hide_banner -nostats -i "Assets/Audio/SFX/$f.wav" \
    -af astats=measure_overall=DC_offset:measure_perchannel=none -f null - 2>&1 | grep -m1 "DC offset"
done
```

Esperado: `impact_1` → mono 44.1 kHz Int16, **2.750 s**, `input_i −25.00`, `input_tp −6.19`, DC −0.000011 · `impact_2` → mono 44.1 kHz Int16, **2.220 s**, `input_i −25.01`, `input_tp −5.88`, DC 0.000001. Si otra versión de `ffmpeg` imprime otro `input_i`, se corrige la ganancia del Step 1 hasta −25.0 ±0.2 LUFS; **el recorte no se cambia**.

- [ ] **Step 3: Escribe los tests que fallan (clips e importación)**

```csharp
// Assets/Tests/Editor/ImpactAudioTests.cs
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>S6-06 — Los clips definitivos del impacto: alternancia, una voz, balance y escena.</summary>
public class ImpactAudioTests
{
    // ── Task 1: los clips del diseño ───────────────────────────────────────

    [Test]
    public void Impact1_IsTheTrimmedDesignClip_InMono44100()
    {
        AssertClip(ImpactClipInstaller.Impact1ClipPath, 2.75f);
    }

    [Test]
    public void Impact2_IsTheTrimmedDesignClip_InMono44100()
    {
        AssertClip(ImpactClipInstaller.Impact2ClipPath, 2.22f);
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

            Assert.Less(peak, 0.71f, "techo del proyecto a −25 LUFS: −3 dBFS en " + path);
            Assert.Less(System.Math.Abs(sum / data.Length), 0.001, "el clip no puede traer DC: " + path);
        }
    }

    [Test]
    public void ConfigureClips_LeavesBothImportersAsMonoPcmSfx()
    {
        ImpactClipInstaller.ConfigureClips();   // idempotente: reescribe los mismos valores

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

    // ── Utilidades ─────────────────────────────────────────────────────────

    private static string[] BothPaths() => new[]
    {
        ImpactClipInstaller.Impact1ClipPath,
        ImpactClipInstaller.Impact2ClipPath
    };

    private static AudioClip Load(string path)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        Assert.IsNotNull(clip, "Falta " + path);
        return clip;
    }

    private static void AssertClip(string path, float expectedSeconds)
    {
        AudioClip clip = Load(path);
        Assert.AreEqual(1, clip.channels, path + " debe ser mono");
        Assert.AreEqual(44100, clip.frequency, path + " debe ser 44.1 kHz");
        Assert.AreEqual(expectedSeconds, clip.length, 0.02f, path + " dura " + expectedSeconds + " s");
    }
}
```

- [ ] **Step 4: Corre los tests y verifica que fallan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ImpactAudioTests"`
Expected: FAIL — `ImpactClipInstaller` no existe (error de compilación).

- [ ] **Step 5: Implementa `ImpactClipInstaller.ConfigureClips()`**

Mismo patrón que `MonsterCabinAudioInstaller.ConfigureClip`: por cada ruta, `AssetImporter.GetAtPath` → `AudioImporterSampleSettings` con `loadType = DecompressOnLoad`, `compressionFormat = PCM`, `sampleRateSetting = OverrideSampleRate`, `sampleRateOverride = 44100`, `preloadAudioData = true`; `importer.forceToMono = true`; `importer.loadInBackground = false`; `importer.SaveAndReimport()`. Si el importer no existe, `Debug.LogError` y sigue con el otro sin lanzar.

```csharp
public const string Impact1ClipPath = "Assets/Audio/SFX/impact_1_effect.wav";
public const string Impact2ClipPath = "Assets/Audio/SFX/impact_2_effect.wav";

[MenuItem("Tools/Rover-Dive/Audio/Importar clips de impacto del terreno")]
public static void ConfigureClips()   // idempotente
```

- [ ] **Step 6: Corre los tests y verifica que pasan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ImpactAudioTests"`
Expected: PASS (4 tests).

Si `Assets/Audio/SFX/*.wav.meta` no existe todavía (Unity no los importó porque el editor está en pausa), se corre la importación en la copia y se traen de vuelta los dos `.meta` **junto con** la escena en Task 3: un `.meta` regenerado tendría otro GUID y la escena apuntaría a un clip inexistente.

- [ ] **Step 7: Documenta y commitea**

Añade a la tabla de `docs/audio-levels-reference.md`, después de `alarm_effect.wav`:

```markdown
| `Assets/Audio/SFX/impact_1_effect.wav` | −25.0 | −6.19 | 0.80 | SFX | −29.9 LUFS |
| `Assets/Audio/SFX/impact_2_effect.wav` | −25.0 | −5.88 | 0.80 | SFX | −29.9 LUFS |
```

```bash
git add Assets/Audio/SFX/impact_1_effect.wav Assets/Audio/SFX/impact_1_effect.wav.meta \
        Assets/Audio/SFX/impact_2_effect.wav Assets/Audio/SFX/impact_2_effect.wav.meta \
        Assets/Scripts/Editor/ImpactClipInstaller.cs Assets/Scripts/Editor/ImpactClipInstaller.cs.meta \
        Assets/Tests/Editor/ImpactAudioTests.cs Assets/Tests/Editor/ImpactAudioTests.cs.meta \
        docs/audio-levels-reference.md
git commit -m "feat(S6-06): clips de impacto del diseño recortados y normalizados"
```

---

### Task 2: `PlayImpact()` alterna los dos clips en una voz propia

**Files:**
- Modify: `Assets/Scripts/Audio/CabinAudioController.cs:56-62` (campos del bloque «Efectos de terreno») y `:257-261` (`PlayImpact`)
- Test: `Assets/Tests/Editor/ImpactAudioTests.cs`

**Interfaces:**
- Consumes: `ImpactClipInstaller.Impact1ClipPath` / `Impact2ClipPath`; `CabinAudioController.ambientVolume` / `engineVolume` / `alarmVolume` / `monsterDeathVolume`.
- Produces: campos serializados `impactClip2` (`AudioClip`) e `impactSource` (`AudioSource`); `public float ImpactVolume => impactVolume;`; `PlayImpact()` con la semántica «un clip por choque, alternando, en voz propia, sin bucle y sin sustituto sintetizado». `PlayCrash()`, `PlaySFX()` y `PlayMonsterImpact()` **no cambian**.

- [ ] **Step 1: Escribe los tests que fallan (alternancia, voz única, baches, degradación, banda)**

Añade a `ImpactAudioTests`, antes de la sección «Utilidades»:

```csharp
    // ── Task 2: el disparo ─────────────────────────────────────────────────

    [Test]
    public void Scenario1_AnObstacleHit_PlaysTheDesignImpact()
    {
        var vehicle = NewVehicleWithGuard(out VehicleTerrainGuard guard);
        var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rock.AddComponent<TerrainObstacle>();

        Assert.IsTrue(guard.HandleCollision(rock.GetComponent<Collider>()), "la roca es obstáculo");

        AudioSource voice = Voice("impactSource");
        Assert.IsNotNull(voice, "el choque debe prender la voz del impacto");
        Assert.AreEqual(Load(ImpactClipInstaller.Impact1ClipPath), voice.clip, "suena el clip del diseño");
        Assert.IsFalse(voice.loop, "un golpe, nunca un bucle");
        Assert.AreEqual(audio.ImpactVolume, voice.volume, 1e-3f);

        Object.DestroyImmediate(rock);
        Object.DestroyImmediate(vehicle);
    }

    [Test]
    public void Scenario2_TwoHits_AlternateTheTwoClips_AndTheThirdStartsOver()
    {
        AudioClip first = Load(ImpactClipInstaller.Impact1ClipPath);
        AudioClip second = Load(ImpactClipInstaller.Impact2ClipPath);

        audio.PlayImpact();
        Assert.AreEqual(first, Voice("impactSource").clip, "el primer choque es Impact 1");

        audio.PlayImpact();
        Assert.AreEqual(second, Voice("impactSource").clip, "el segundo no repite el mismo clip");

        audio.PlayImpact();
        Assert.AreEqual(first, Voice("impactSource").clip, "la alternancia vuelve a empezar");
    }

    [Test]
    public void Scenario2_EveryHitReusesOneVoice_ItNeverStacks()
    {
        audio.PlayImpact();
        AudioSource firstVoice = Voice("impactSource");

        audio.PlayImpact();

        Assert.AreSame(firstVoice, Voice("impactSource"), "un golpe a la vez: reutiliza la voz");
        Assert.LessOrEqual(CountSourcesWithClip(audio, Load(ImpactClipInstaller.Impact1ClipPath)), 1);
        Assert.LessOrEqual(CountSourcesWithClip(audio, Load(ImpactClipInstaller.Impact2ClipPath)), 1);
        Assert.AreEqual(0f, firstVoice.spatialBlend, 1e-3f, "es un sonido de cabina, no del mundo");
    }

    [Test]
    public void Scenario3_ACollisionThatIsNotAnObstacle_StaysSilent()
    {
        var vehicle = NewVehicleWithGuard(out VehicleTerrainGuard guard);
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);

        Assert.IsFalse(guard.HandleCollision(wall.GetComponent<Collider>()), "una pared no es obstáculo");
        Assert.IsNull(Voice("impactSource"), "solo el choque contra obstáculo suena a impacto");

        Object.DestroyImmediate(wall);
        Object.DestroyImmediate(vehicle);
    }

    [Test]
    public void Scenario3_ATerrainBump_ShakesTheCabin_WithoutTheImpact()
    {
        var cabin = new GameObject("Cabin_S6-06_Test");
        var shake = cabin.AddComponent<CabinShake>();
        shake.Random01 = () => 0.5f;

        shake.Shake(0.2f, 0.05f);
        shake.Tick(0.05f);

        Assert.IsTrue(shake.IsShaking, "la cabina se sacude");
        Assert.IsNull(Voice("impactSource"), "un bache no es un choque: no suena el impacto");
        Object.DestroyImmediate(cabin);
    }

    [Test]
    public void Scenario4_TheImpactSitsAboveTheBed_BelowTheAlerts()
    {
        Assert.AreEqual(0.80f, audio.ImpactVolume, 1e-3f);
        Assert.Greater(audio.ImpactVolume, ReadVolume("ambientVolume"), "por encima del ambiente");
        Assert.Greater(audio.ImpactVolume, ReadVolume("engineVolume"), "por encima del motor");
        Assert.Less(audio.ImpactVolume, audio.AlarmVolume, "sin tapar la alarma");
        Assert.Less(audio.ImpactVolume, audio.MonsterDeathVolume, "sin tapar la muerte");
    }

    [Test]
    public void WithoutClips_ItStaysSilent_InsteadOfSynthesizing()
    {
        Assign(audio, "impactClip", null);
        Assign(audio, "impactClip2", null);

        Assert.DoesNotThrow(() => audio.PlayImpact());
        AudioSource voice = Voice("impactSource");
        Assert.IsFalse(voice != null && voice.isPlaying,
            "sin clips del diseño no se inventa un sustituto");
    }

    [Test]
    public void WithOnlyOneClip_EveryHitPlaysThatClip()
    {
        AudioClip first = Load(ImpactClipInstaller.Impact1ClipPath);
        Assign(audio, "impactClip2", null);

        audio.PlayImpact();
        Assert.AreEqual(first, Voice("impactSource").clip);

        audio.PlayImpact();
        Assert.AreEqual(first, Voice("impactSource").clip, "no alterna hacia el vacío");
    }

    [Test]
    public void WithoutAudioController_TheGuard_DoesNotThrow()
    {
        ClearSingleton();
        var vehicle = NewVehicleWithGuard(out VehicleTerrainGuard guard);
        var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rock.AddComponent<TerrainObstacle>();

        Assert.DoesNotThrow(() => guard.HandleCollision(rock.GetComponent<Collider>()));

        Object.DestroyImmediate(rock);
        Object.DestroyImmediate(vehicle);
    }

    // ── Escenario de pruebas ───────────────────────────────────────────────

    private GameObject rig;
    private CabinAudioController audio;

    [SetUp]
    public void SetUpScene()
    {
        ClearSingleton();
        rig = new GameObject("Audio_S6-06_Test");
        audio = rig.AddComponent<CabinAudioController>();
        // En EditMode AddComponent no ejecuta Awake: sin esto no hay Instance ni fuentes.
        typeof(CabinAudioController)
            .GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(audio, null);
        Assign(audio, "impactClip", Load(ImpactClipInstaller.Impact1ClipPath));
        Assign(audio, "impactClip2", Load(ImpactClipInstaller.Impact2ClipPath));
    }

    [TearDown]
    public void TearDownScene()
    {
        ClearSingleton();
        if (rig != null) Object.DestroyImmediate(rig);
    }

    private static GameObject NewVehicleWithGuard(out VehicleTerrainGuard guard)
    {
        var vehicle = new GameObject("Vehicle_S6-06_Test");
        guard = vehicle.AddComponent<VehicleTerrainGuard>();
        return vehicle;
    }

    private static void ClearSingleton()
    {
        typeof(CabinAudioController)
            .GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .SetValue(null, null);
    }

    private static void Assign(CabinAudioController controller, string field, AudioClip clip)
    {
        var serialized = new SerializedObject(controller);
        serialized.FindProperty(field).objectReferenceValue = clip;
        serialized.ApplyModifiedProperties();
    }

    private static AudioSource Voice(string field) =>
        (AudioSource)typeof(CabinAudioController)
            .GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(CabinAudioController.Instance);

    private static float ReadVolume(string field) =>
        (float)typeof(CabinAudioController)
            .GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(CabinAudioController.Instance);

    private static int CountSourcesWithClip(CabinAudioController controller, AudioClip clip)
    {
        int count = 0;
        foreach (AudioSource source in controller.GetComponents<AudioSource>())
        {
            if (source.clip == clip) count++;
        }
        return count;
    }
```

Nota: `Voice(...)`/`ReadVolume(...)` resuelven el controlador por `CabinAudioController.Instance`, que `ClearSingleton` deja en null al empezar cada prueba y `Awake` vuelve a fijar; en `WithoutAudioController_...` no se usan.

- [ ] **Step 2: Corre los tests y verifica que fallan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ImpactAudioTests"`
Expected: FAIL — `CabinAudioController` no tiene `ImpactVolume` ni `impactSource` (error de compilación).

- [ ] **Step 3: Implementa los campos y el disparo**

En el bloque «Efectos de terreno (S4-05)» de `CabinAudioController`:

```csharp
[Tooltip("Sonido de Impacto al chocar con un obstáculo del terreno (roca). Sin clip no suena: no se inventa un sustituto.")]
[SerializeField] private AudioClip impactClip;
[Tooltip("Segundo clip de Impacto del diseño (GDD § 12). Se alterna con el primero choque a choque.")]
[SerializeField] private AudioClip impactClip2;
[Tooltip("Fuente del Impacto. Vacía: se crea una al arrancar, para no tener que tocar la escena.")]
[SerializeField] private AudioSource impactSource;
[SerializeField, Range(0f, 1f)] private float impactVolume = 0.80f;
```

Cuerpo de `PlayImpact()` y sus dos ayudantes (el resto de la lógica lo determina la firma y los tests):

```csharp
public float ImpactVolume => impactVolume;

public void PlayImpact()
{
    EnsureImpactSource();
    if (impactSource == null) return;

    AudioClip next = NextImpactClip();
    if (next == null) return;

    impactSource.Stop();
    impactSource.clip = next;
    impactSource.loop = false;
    impactSource.volume = impactVolume;
    impactSource.Play();
}

private AudioClip NextImpactClip()
{
    if (impactClip == null) return impactClip2;   // solo el segundo asignado
    if (impactClip2 == null) return impactClip;   // solo el primero asignado
    return (impactPlayed++ % 2 == 0) ? impactClip : impactClip2;
}

private void EnsureImpactSource()
{
    if (impactSource == null)
    {
        impactSource = gameObject.AddComponent<AudioSource>();
    }

    SetupSource(impactSource, sfxGroup, false);
}
```

Con `private int impactPlayed;` junto a los demás contadores del bloque. Reglas que el implementador no debe relajar:

- **Sin clip no se toca el provisional.** `PlayImpact` ya no consulta `TerrainAudioPlaceholders`; si los dos clips faltan, vuelve en silencio.
- **`Stop()` antes de `Play()`.** Es lo que garantiza una sola voz: dos choques seguidos reutilizan la misma y la alternancia es audible sin doble cuerpo.
- **El contador solo avanza cuando hay dos clips.** Con uno solo, `NextImpactClip` retorna sin incrementar y cada choque suena.
- **El provisional sigue vivo para los demás.** No se edita `TerrainAudioPlaceholders.cs` ni `PlayCrash()`.

Actualiza el comentario XML de `PlayImpact` (hoy dice «S4-05» y describe el provisional) para que diga: dos clips del diseño alternados, una vez por choque, voz propia y silencio si falta el clip.

- [ ] **Step 4: Corre los tests y verifica que pasan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ImpactAudioTests"`
Expected: PASS (13 tests). Añade los archivos vecinos que ya tocaban el controlador o el guardia:
`"ImpactAudioTests|VehicleTerrainGuardTests|MonsterCabinAudioTests|AlarmAudioTests"` → mismos fallos que la base, comparados por **nombre** en `test-results.xml`.

- [ ] **Step 5: Commitea**

```bash
git add Assets/Scripts/Audio/CabinAudioController.cs Assets/Tests/Editor/ImpactAudioTests.cs
git commit -m "feat(S6-06): PlayImpact alterna los dos clips del diseño en una voz propia"
```

---

### Task 3: Instalación en `SampleScene` y balance auditivo

**Files:**
- Modify: `Assets/Scripts/Editor/ImpactClipInstaller.cs` (instalación en escena)
- Modify: `Assets/Tests/Editor/ImpactAudioTests.cs` (test de escena)
- Modify: `Assets/Scenes/SampleScene.unity` (solo lo escribe el instalador)
- Modify: `docs/audio-levels-reference.md` (nota S6-06)

**Interfaces:**
- Consumes: `ImpactClipInstaller.Impact1ClipPath` / `Impact2ClipPath` (Task 1); campos `impactClip`, `impactClip2`, `impactVolume` y `sfxGroup` de `CabinAudioController` (Task 2).
- Produces: `public static CabinAudioController InstallInScene(Scene scene)`; `public static void InstallInSampleScene()` con entrada en `Tools/Rover-Dive/Audio/Instalar clips de impacto en SampleScene`; el `CabinAudioController` de `SampleScene` con los dos clips, `impactVolume: 0.8` y la voz en el grupo `SFX`.

- [ ] **Step 1: Escribe el test de escena que falla**

```csharp
    [Test]
    public void SampleScene_AssignsBothImpactClips_AndTheBalancedVolume()
    {
        string sceneYaml = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");

        foreach (string path in new[] { ImpactClipInstaller.Impact1ClipPath, ImpactClipInstaller.Impact2ClipPath })
        {
            string guid = AssetDatabase.AssetPathToGUID(path);
            Assert.AreNotEqual(string.Empty, guid, "clip sin .meta: " + path);

            string field = path == ImpactClipInstaller.Impact1ClipPath ? "impactClip:" : "impactClip2:";
            Assert.That(sceneYaml, Does.Contain(field + " {fileID: 8300000, guid: " + guid),
                field + " sin asignar en SampleScene");
        }

        Assert.That(sceneYaml, Does.Contain("impactVolume: 0.8"),
            "el impacto debe quedar balanceado a 0.80 en la escena");
    }
```

- [ ] **Step 2: Corre el test y verifica que falla**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ImpactAudioTests"`
Expected: FAIL en `SampleScene_AssignsBothImpactClips_AndTheBalancedVolume` (la escena sigue con `impactClip: {fileID: 0}` y `impactVolume: 0.9`).

- [ ] **Step 3: Implementa la instalación**

Patrón de `MonsterCabinAudioInstaller` / `AlarmClipInstaller`:

- `InstallInSampleScene()`: `ConfigureClips()` primero; `EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()`; `OpenScene("Assets/Scenes/SampleScene.unity", Single)`; `InstallInScene(scene)`; si devolvió algo, `MarkSceneDirty` + `SaveScene`.
- `InstallInScene(Scene scene)`: carga los dos clips con `AssetDatabase.LoadAssetAtPath<AudioClip>` (si falta alguno → `Debug.LogError` y `null` **antes** de tocar la escena); `Object.FindFirstObjectByType<CabinAudioController>()` (si no hay → `Debug.LogError` y `null`); `SerializedObject` con `Assign(serialized, "impactClip", clip1)`, `Assign(serialized, "impactClip2", clip2)` y `serialized.FindProperty("impactVolume").floatValue = 0.8f`; `ApplyModifiedProperties()`; `EditorUtility.SetDirty(audio)`; devuelve el controlador.
- `Assign(...)` reutiliza el ayudante del instalador hermano: si `FindProperty` es null, registra el error y degrada sin lanzar (una escena sin los campos nuevos no deja el editor a medias).

- [ ] **Step 4: Corre el instalador y verifica por GUID**

```bash
pgrep -fl "Unity.app/Contents/MacOS/Unity"   # si hay editor abierto, se usa la copia, no el proyecto vivo
```

Con el editor cerrado:

```bash
"/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath "$HOME/Rover Dive" \
  -executeMethod ImpactClipInstaller.InstallInSampleScene -quit -logFile "$TMPDIR/s6-06-install.log"
grep -n "impactClip:\|impactClip2:\|impactVolume:\|impactSource:" Assets/Scenes/SampleScene.unity
```

Con el editor abierto (lo normal en esta sesión): se corre sobre la copia que hace el script de pruebas, y se traen de vuelta `Assets/Scenes/SampleScene.unity` y `Assets/Audio/SFX/impact_*.wav.meta` **de la misma copia**, en ese orden — el GUID de la escena tiene que ser el del `.meta` que va al proyecto.

Expected: `impactClip:` y `impactClip2:` con `{fileID: 8300000, guid: <guid del wav>, type: 3}`, `impactVolume: 0.8` y `impactSource: {fileID: 0}` (la fuente se crea al arrancar).

- [ ] **Step 5: Corre los tests y verifica que pasan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "ImpactAudioTests|VehicleTerrainGuardTests|MonsterCabinAudioTests|AlarmAudioTests|VehicleCabinDamageTests"`
Expected: PASS los cinco archivos; `total = base + 14`, **mismos fallos que la base** (comparar nombres, no conteos).

```bash
git status --short   # una corrida batchmode reescribe .mat/.prefab/.unity ajenos:
                     # restaurar SOLO esos con `git checkout -- <ruta exacta>`
```

- [ ] **Step 6: Verifica a oído en Play Mode (los cuatro escenarios)**

Con el editor abierto y la misión 1 instalada, en Play, sobre `Rover_Vehicle`:

1. Choca contra una roca: suena el golpe metálico **(Escenario 1)** y no el pitido.
2. Mantén el vehículo empujando la roca (el enfriamiento es de 0.5 s): los dos golpes se alternan y el oído no reconoce el mismo disparo repetido **(Escenario 2)**.
3. Cruza el terreno irregular sin tocar rocas: la cabina se sacude y **no** suena el impacto **(Escenario 3)**.
4. Con el motor en marcha y el ambiente sonando, choca: el impacto se oye por encima y el ambiente y el motor siguen audibles al terminar; la alarma y el golpe de muerte siguen por encima del impacto **(Escenario 4)**.

Si nadie lo escuchó, se reporta como «verificación auditiva pendiente», no como hecho.

- [ ] **Step 7: Documenta y commitea**

Añade a `docs/audio-levels-reference.md` la nota «Impacto del terreno (S6-06)»: dos clips del diseño (Impact 1 / Impact 2, GDD § 12), mono PCM 44.1 kHz, 2.750 s y 2.220 s, recortados desde 1.45 s (el primero traía el ataque tarde y 7 s de cola) y normalizados a −25.0 LUFS; `impactVolume 0.80` → **−29.9 LUFS**, 9.0 dB sobre el ambiente y el motor, 0.8 dB bajo la respiración crítica y 4.5 dB bajo la alarma; sin provisional de respaldo (silencio si falta el clip); `TerrainAudioPlaceholders` sigue vivo para el estruendo de la caída y el chasquido del balancín.

```bash
git add Assets/Scenes/SampleScene.unity Assets/Scripts/Editor/ImpactClipInstaller.cs \
        Assets/Tests/Editor/ImpactAudioTests.cs docs/audio-levels-reference.md
git commit -m "feat(S6-06): clips de impacto instalados en la escena y balanceados"
```

---

## Verificación final

```bash
bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" \
  "ImpactAudioTests|VehicleTerrainGuardTests|MonsterCabinAudioTests|AlarmAudioTests|VehicleCabinDamageTests|SeesawLeverTests|VehicleMovementControllerTests"
```

Expected: PASS; `total = base + 14`, cero fallos nuevos. Antes de atribuir un fallo a esta HU, corre la misma suite sobre el merge-base en un worktree desechable y compara **nombres** de fallos.

---

## Ejecución (28/11/2026)

- **Tareas 1–3 completadas** en `feature/S6-06-clips-definitivos-impacto` (commits `e09e7cc`, `3618b29`).
- **Clips:** medidos con `ffmpeg` y `afinfo` tal como los fija el plan — `impact_1_effect.wav` 2.750 s / −25.00 LUFS / −6.19 dBTP / DC −0.000011 y `impact_2_effect.wav` 2.220 s / −25.01 LUFS / −5.88 dBTP / DC 0.000001, mono 44.1 kHz 16-bit.
- **RED→GREEN:** la primera corrida falló por compilación (`ImpactVolume` no existía); tras Task 2 quedaron 13/14 con la única roja en `SampleScene_AssignsBothImpactClips_AndTheBalancedVolume`; tras el instalador, 14/14.
- **Instalador:** corrido en batchmode sobre la copia de pruebas (el editor estaba abierto y con el proyecto bloqueado) y se trajeron de vuelta `SampleScene.unity` y los cuatro `.meta`. El diff de la escena son **solo** los cuatro campos del bloque de impacto (`impactClip`, `impactClip2`, `impactSource: {fileID: 0}`, `impactVolume: 0.8`): no hubo reescritura colateral de otros componentes.
- **Verificación:** 86/86 en `ImpactAudioTests|VehicleTerrainGuardTests|MonsterCabinAudioTests|AlarmAudioTests|VehicleCabinDamageTests|SeesawLeverTests`; suite completa **1163/1175** con **los mismos 12 fallos de la base** (minijuegos de sensores, flujo, tutorial, jerarquía de escena y ajustes de movimiento), total = base + 14.
- **Rulings:** el clip 1 traía el ataque en 1.50 s y el clip 2 era estéreo 96 kHz; el recorte y la conversión a mono del plan se aplicaron sin retoque. El `atrim` con `end=4.20` sobre el archivo de 11.02 s deja exactamente 2.750 s.
- **Play Mode:** pendiente. La comprobación a oído de los cuatro escenarios necesita una partida real contra una roca y no se puede hacer en batchmode; se reporta como «verificación auditiva pendiente», no como hecha.