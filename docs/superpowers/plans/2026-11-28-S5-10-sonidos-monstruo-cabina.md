# S5-10 — Los sonidos del monstruo y de la cabina: cada golpe y cada susurro en su sitio

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que el monstruo (interacción, abolladura, destrucción) y la roca (destrucción de frutos) suenen enganchados a los eventos que ya existen, que el ambiente respire con la tensión, y que todo conviva sin taparse y se calibre sin recompilar.

**Architecture:** `CabinAudioController` gana una familia de efectos con **fuente propia por clip** (mismo patrón que el radar, el zumbido y la estática: nunca `PlayOneShot` sobre la fuente compartida, porque mezcla voces y no se puede cortar), un `SetAmbientTension(float)` que modula el ambiente con suavizado, y un `MonsterAudioGateway` estático de **una sola voz** que centraliza los disparos. Ninguna otra HU suena eventos por su cuenta (decisión PM): todas llaman al gateway. Los clips se instalan en la escena con un `[MenuItem]` re-ejecutable, nunca editando el YAML a mano.

**Tech Stack:** Unity 6000.0.83f1, C#, `AudioSource`/`AudioMixerGroup` (grupo `SFX` de `RoverAudioMixer.mixer`), NUnit EditMode.

**Spec:** `~/Documents/rover-dive/user-stories/s5.md` § S5-10. GDD 16.6 (monstruo, Reacciones 1–5), 16.7 (roca, Acciones 1–2) y Mecánicas (atmósfera y audio).

## Global Constraints

- Stack Audio; Épica M-05; Sprint S5; 2 SP; Asignado Noé; Revisor Tobias. Rama `feature/S5-10-sonidos-monstruo-cabina` (base `main`).
- **Máximo 2 SP por HU** (SCRUM.md). Esta HU es 2 SP: no crece.
- **La HU es autosuficiente**: los IDs de otras HUs solo viven en `Bloqueada por` / `Desbloquea a` / `Alcance (Fuera)`; nunca en el cuerpo.
- **No ensuciar con historial de otras tareas**: solo dependencias reales.
- **Regla 1 (negocio):** todos los sonidos de monstruo y roca se disparan desde esta HU, enganchados a eventos que ya existen.
- **Regla 2:** el motor y el ambiente heredan lo ya conectado; el ambiente además responde a la tensión.
- **Regla 3:** motor, ambiente y efectos conviven sin taparse (mezcla clara).
- **Regla 4:** mezcla y volúmenes se ajustan sin recompilar (campos `[SerializeField]` + `StreamingAssets`).
- **Regla 5:** esta HU no toca la mecánica de las reacciones ni de la roca; solo las sonoriza.
- **Clips (los tres archivos provistos, 48 kHz/24-bit salvo el FLAC 44.1 kHz estéreo):** se importan mono, PCM, 44.1 kHz, `DecompressOnLoad`, `preloadAudioData`, `loadInBackground = false`, normalizados a **−23 LUFS / −1 dBTP** con `loudnorm`. Medidos de origen: `metal_impact_effect` −23.47 LUFS / −2.82 dBTP; `suffocating_effect` −54.55 LUFS / −32.30 dBTP (silencioso: **hay que normalizar sí o sí**); `death_effect` −17.85 LUFS / −2.37 dBTP.
- **Instalador re-ejecutable, no YAML a mano** (un merge ya dejó una vez un mando fuera de la escena).
- **`.meta` obligatorio** en todo archivo nuevo (`.cs`, `.wav`); `git status` limpio antes de stagear.
- **Pruebas EditMode por cableado, no por audio audible** (en batchmode no hay dispositivo de salida): se verifica qué fuente, qué clip, `loop`, volumen relativo y grupo del mixer.
- **Decisión explícita (sustitución de un supuesto falso):** el spec dice «los eventos de monstruo y roca ya existen», pero **no es cierto**: `MonsterController` no implementa `IEnemyReaction` y las Reacciones 1–5 no están construidas (llegan con S5-03/S5-04); `LaRoca` solo emite `VehicleEnteredArea`/`VehicleExitedArea`, no la Acción 2. Esta HU **no inventa la mecánica** (Regla 5): deja el punto de enganche (`MonsterController.SoundEvent`, `LaRoca.Break()`) listo y el cableado al gateway en el instalador, de modo que S5-03/S5-04/S5-06 solo llamen al gateway cuando existan. Mientras tanto, el único sonido de monstruo que suena es la estática de S5-19 (ya instalada) y el ambiente por tensión (Task 4).

## Review Focus

Estas cinco clases de entrada/fallo las implica la historia pero ningún test las cubre aún; cada una se ancla a la tarea que dueña el código, con el estilo de pasos de esa tarea.

1. **Dos golpes del monstruo en el mismo frame** (Reacción 4 encadenada con la 5): no se encima una segunda voz; una sola voz por clip. → Task 3.
2. **La roca se desactiva sin monstruo en escena** (nivel tutorial): el sonido de ruptura no debe lanzar excepción. → Task 5.
3. **Tensión que baja de golpe** (el monstruo se aleja): el ambiente vuelve a la calma sin saltos ni clics. → Task 4.
4. **Escena cargada real** (motor + ambiente + golpe + roca a la vez): ningún clip satura la mezcla; el techo del proyecto es −1 dBTP. → Task 6 (pico) y Task 2 (banda de volúmenes).
5. **Clips sin asignar en el Inspector** (instalador aún no corrido): el juego sigue funcionando con el provisional sintetizado, no muere. → Task 2.

---

### Task 1: Los tres clips del diseño + instalador de escena

**Files:**
- Create: `Assets/Audio/SFX/metal_impact_effect.wav` (+ `.meta`)
- Create: `Assets/Audio/SFX/suffocating_effect.wav` (+ `.meta`)
- Create: `Assets/Audio/SFX/death_effect.wav` (+ `.meta`)
- Create: `Assets/Scripts/Editor/MonsterCabinAudioInstaller.cs` (+ `.meta`)
- Test: `Assets/Tests/Editor/MonsterCabinAudioTests.cs` (+ `.meta`)

**Interfaces:**
- Consumes: nada previo (es la primera tarea).
- Produces: `MonsterCabinAudioInstaller.ClipImpactPath` / `.ClipSuffocatingPath` / `.ClipDeathPath` (const `string`); `public static void ConfigureClips()`; `public static void InstallInSampleScene()`; `public static CabinAudioController InstallInScene(Scene scene)`.

- [ ] **Step 1: Escribe el test que falla (los tres clips existen y están normalizados)**

```csharp
[Test]
public void DesignClips_ExistAsMonoPcmAudio44k()
{
    AssertClip(MonsterCabinAudioInstaller.ClipImpactPath, 2.5f);
    AssertClip(MonsterCabinAudioInstaller.ClipSuffocatingPath, 180f);
    AssertClip(MonsterCabinAudioInstaller.ClipDeathPath, 6f);
}

private static void AssertClip(string path, float minSeconds)
{
    AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    Assert.IsNotNull(clip, "Falta " + path);
    Assert.AreEqual(1, clip.channels, "mono: " + path);
    Assert.AreEqual(44100, clip.frequency, "44.1 kHz: " + path);
    Assert.Greater(clip.length, minSeconds, "duración: " + path);
}
```

- [ ] **Step 2: Corre el test y verifica que falla**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "MonsterCabinAudioTests"`
Expected: FAIL — `MonsterCabinAudioInstaller` no existe (error de compilación).

- [ ] **Step 3: Importa y normaliza los tres clips, e implementa el instalador**

Normaliza con ffmpeg (el `suffocating` está a −54.55 LUFS: sin esto no se oye):

```bash
FF=~/.hermes/tools/ffmpeg-9.0.1-darwin-arm64/ffmpeg
$FF -i ~/Downloads/metal_impact_effect.wav -af loudnorm=I=-23:TP=-1:LRA=11 -ar 44100 -ac 1 "Assets/Audio/SFX/metal_impact_effect.wav"
$FF -i ~/Downloads/suffocating_effect.wav  -af loudnorm=I=-23:TP=-1:LRA=11 -ar 44100 -ac 1 "Assets/Audio/SFX/suffocating_effect.wav"
$FF -i ~/Downloads/death_effect.flac      -af loudnorm=I=-23:TP=-1:LRA=11 -ar 44100 -ac 1 "Assets/Audio/SFX/death_effect.wav"
```

`MonsterCabinAudioInstaller` sigue el patrón de `RadarSoundInstaller`: `ConfigureClips()` idempotente que deja `loadType = DecompressOnLoad`, `compressionFormat = PCM`, `sampleRateSetting = OverrideSampleRate`, `sampleRateOverride = 44100`, `preloadAudioData = true`, `forceToMono = true`, `loadInBackground = false`, `SaveAndReimport()`; `InstallInScene(Scene)` que hace `FindFirstObjectByType<CabinAudioController>()` y asigna por `SerializedObject` los campos `monsterInteractClip`, `monsterImpactClip`, `monsterDeathClip`, `rockBreakClip` (los declara Task 2; si no están, `Debug.LogError` claro y `null`); `InstallInSampleScene()` abre `Assets/Scenes/SampleScene.unity`, llama `InstallInScene`, `MarkSceneDirty` + `SaveScene`. Añade `[MenuItem("Tools/Rover-Dive/Audio/Instalar sonidos monstruo y cabina")]`.

- [ ] **Step 4: Corre el test y verifica que pasa**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "MonsterCabinAudioTests"`
Expected: PASS (los tests de Task 1).

- [ ] **Step 5: Commit**

```bash
git add Assets/Audio/SFX/metal_impact_effect.wav* Assets/Audio/SFX/suffocating_effect.wav* Assets/Audio/SFX/death_effect.wav* Assets/Scripts/Editor/MonsterCabinAudioInstaller.cs* Assets/Tests/Editor/MonsterCabinAudioTests.cs*
git commit -m "feat(S5-10): clips de monstruo y roca + instalador de escena"
```

---

### Task 2: `CabinAudioController` — familia de efectos con fuente propia

**Files:**
- Modify: `Assets/Scripts/Audio/CabinAudioController.cs`
- Test: `Assets/Tests/Editor/MonsterCabinAudioTests.cs`

**Interfaces:**
- Consumes: `sfxGroup` (AudioMixerGroup), `ambientSource`, `ambientVolume`, `ambientFadeIn`.
- Produces: `public void PlayMonsterInteract()`, `public void PlayMonsterImpact()`, `public void PlayMonsterDeath()`, `public void PlayRockBreak()`, `public void SetAmbientTension(float normalized)`; `public float MonsterInteractVolume { get; }` (0.70), `MonsterImpactVolume` (0.95), `MonsterDeathVolume` (1.0), `RockBreakVolume` (0.85); campos privados `AudioClip monsterInteractClip, monsterImpactClip, monsterDeathClip, rockBreakClip` y `AudioSource` homónimas.

- [ ] **Step 1: Escribe los tests que fallan (una voz por clip, volumen relativo, grupo, degradación sin clip)**

```csharp
[Test]
public void MonsterImpact_UsesOneDedicatedVoice_AboveAmbientBelowDeath()
{
    var go = new GameObject("Audio_S5-10_Test");
    var c = go.AddComponent<CabinAudioController>();
    AssignClip(c, "monsterImpactClip", Load(MonsterCabinAudioInstaller.ClipImpactPath));

    c.PlayMonsterImpact();
    AudioSource v = Voice(c, "monsterImpactSource");
    Assert.IsNotNull(v, "PlayMonsterImpact debe prender su voz");
    Assert.AreEqual(Load(MonsterCabinAudioInstaller.ClipImpactPath), v.clip);
    Assert.IsFalse(v.loop, "es un golpe, nunca un bucle");
    Assert.AreEqual(c.MonsterImpactVolume, v.volume, 1e-3f);

    c.PlayMonsterImpact();
    Assert.AreSame(v, Voice(c, "monsterImpactSource"), "un solo golpe: reutiliza la voz");
    Assert.AreEqual(1, CountSourcesUsing(c, Load(MonsterCabinAudioInstaller.ClipImpactPath)), "no encima otra voz");
    Object.DestroyImmediate(go);
}

[Test]
public void Volumes_StayBetweenTheAmbienceAndTheCriticalAlerts()
{
    var go = new GameObject("Audio_S5-10_Test");
    var c = go.AddComponent<CabinAudioController>();
    Assert.Greater(c.MonsterImpactVolume, ReadVolume(c, "ambientVolume"));
    Assert.Greater(c.MonsterInteractVolume, ReadVolume(c, "ambientVolume"));
    Assert.Less(c.MonsterImpactVolume, c.MonsterDeathVolume);
    Assert.Less(c.MonsterInteractVolume, c.MonsterDeathVolume);
    Assert.Less(c.RockBreakVolume, c.MonsterDeathVolume);
    Object.DestroyImmediate(go);
}

[Test]
public void WithoutClips_TheEffectsDegradeToTheSynthesizedPlaceholder()
{
    var go = new GameObject("Audio_S5-10_Test");
    var c = go.AddComponent<CabinAudioController>();
    Assert.DoesNotThrow(() => c.PlayMonsterImpact());
    Assert.IsNotNull(Voice(c, "monsterImpactSource"), "sin clip sigue sonando el provisional");
    Object.DestroyImmediate(go);
}

[Test]
public void EveryEffectVoice_RoutesToTheSfxGroup()
{
    var root = new GameObject("Root");
    var c = NewAudioController(root);
    var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("/Assets/Scripts/Audio/RoverAudioMixer.mixer");
    AudioMixerGroup[] groups = mixer.FindMatchingGroups("SFX");
    AssignGroup(c, groups[0]);
    AssignClip(c, "monsterDeathClip", Load(MonsterCabinAudioInstaller.ClipDeathPath));
    c.PlayMonsterDeath();
    Assert.AreEqual(groups[0], Voice(c, "monsterDeathSource").outputAudioMixerGroup);
    Object.DestroyImmediate(root);
}
```

- [ ] **Step 2: Corre los tests y verifica que fallan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "MonsterCabinAudioTests"`
Expected: FAIL — `PlayMonsterImpact` / `MonsterImpactVolume` no existen.

- [ ] **Step 3: Implementa la familia en `CabinAudioController`**

Añade los cuatro `[SerializeField] AudioClip` y sus cuatro `AudioSource` (vacías: se crean en runtime con `EnsureEffectSource`, como `EnsureRadarSource`), los cuatro `Play*()` con `volume` propio y `loop = false`, y un `EnsureEffectSource(ref AudioSource, AudioClip)` idempotente que hace `AddComponent<AudioSource>()` + `SetupSource(source, sfxGroup, false)`. Sin clip, cae al provisional: reutiliza `TerrainAudioPlaceholders.Impact` para el golpe y `OxygenAudioPlaceholders.Death` para la muerte; para interacción y roca, un clip sintetizado corto análogo a `TerrainAudioPlaceholders.Build`. Volúmenes por defecto: interacción 0.70, golpe 0.95, muerte 1.0, roca 0.85 (por encima del ambiente 0.45 y del motor 0.60, por debajo o igual que los avisos críticos).

- [ ] **Step 4: Corre los tests y verifica que pasan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "MonsterCabinAudioTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Audio/CabinAudioController.cs Assets/Tests/Editor/MonsterCabinAudioTests.cs
git commit -m "feat(S5-10): familia de efectos de monstruo y roca en CabinAudioController"
```

---

### Task 3: `MonsterAudioGateway` — un solo punto de disparo

**Files:**
- Create: `Assets/Scripts/Audio/MonsterAudioGateway.cs` (+ `.meta`)
- Test: `Assets/Tests/Editor/MonsterCabinAudioTests.cs`

**Interfaces:**
- Consumes: `CabinAudioController.Instance` y sus `PlayMonsterInteract/Impact/Death`, `PlayRockBreak`.
- Produces: `public static void MonsterInteract()`, `MonsterImpact()`, `MonsterDeath()`, `RockBreak()`; `public static int PlayCount { get; }` (telemetría para pruebas).

- [ ] **Step 1: Escribe los tests que fallan (centralización y sin controller no rompe)**

```csharp
[Test]
public void Gateway_RoutesEveryMonsterSoundToTheController()
{
    var root = new GameObject("Root");
    var c = NewAudioController(root);
    AssignAllClips(c);

    MonsterAudioGateway.MonsterInteract();
    Assert.IsNotNull(Voice(c, "monsterInteractSource"));
    MonsterAudioGateway.MonsterImpact();
    Assert.IsNotNull(Voice(c, "monsterImpactSource"));
    MonsterAudioGateway.MonsterDeath();
    Assert.IsNotNull(Voice(c, "monsterDeathSource"));
    MonsterAudioGateway.RockBreak();
    Assert.IsNotNull(Voice(c, "rockBreakSource"));
    Assert.AreEqual(4, MonsterAudioGateway.PlayCount);
    Object.DestroyImmediate(root);
}

[Test]
public void Gateway_WithoutController_DoesNotThrow()
{
    ClearSingleton();
    Assert.DoesNotThrow(() => MonsterAudioGateway.MonsterImpact());
    Assert.AreEqual(0, MonsterAudioGateway.PlayCount);
}
```

- [ ] **Step 2: Corre los tests y verifica que fallan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "MonsterCabinAudioTests"`
Expected: FAIL — `MonsterAudioGateway` no existe.

- [ ] **Step 3: Implementa el gateway**

Clase estática: cada método llama `CabinAudioController.Instance?.PlayX()` e incrementa `PlayCount` solo si hubo controller. Es el único punto que la roca y el monstruo usan (Regla 1). Sin controller, no hace nada (Escenario 2 del Review Focus, Task 5).

- [ ] **Step 4: Corre los tests y verifica que pasan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "MonsterCabinAudioTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Audio/MonsterAudioGateway.cs* Assets/Tests/Editor/MonsterCabinAudioTests.cs*
git commit -m "feat(S5-10): MonsterAudioGateway centraliza los disparos"
```

---

### Task 4: Ambiente que respira con la tensión

**Files:**
- Modify: `Assets/Scripts/Audio/CabinAudioController.cs`
- Modify: `Assets/Scripts/Monster/MonsterInterferenceWatcher.cs`
- Test: `Assets/Tests/Editor/MonsterCabinAudioTests.cs`

**Interfaces:**
- Consumes: `ambientSource`, `ambientVolume`, `ambientFadeIn`; `MonsterController.CurrentPosition`, `VehicleMovementController.transform.position`.
- Produces: `public void SetAmbientTension(float normalized)` (0 = calma, 1 = tensión máxima); `public float AmbientTension { get; }`; `MonsterInterferenceWatcher` llama `SetAmbientTension` además de `SetInterference`.

- [ ] **Step 1: Escribe los tests que fallan (sube con la cercanía, baja sin saltos, no rebota el bucle)**

```csharp
[Test]
public void Tension_RaisesTheAmbientAndReturnsToCalmSmoothly()
{
    var go = new GameObject("Audio_S5-10_Test");
    var c = go.AddComponent<CabinAudioController>();
    c.StartLevelAudio();

    c.SetAmbientTension(1f);
    Assert.AreEqual(1f, c.AmbientTension, 1e-3f);
    c.SetAmbientTension(0f);
    Assert.AreEqual(0f, c.AmbientTension, 1e-3f);
    Assert.IsFalse(c.AmbientSource.loop == false, "el ambiente sigue en bucle");
    Object.DestroyImmediate(go);
}

[Test]
public void Watcher_DrivesTensionFromProximity()
{
    var root = new GameObject("Root");
    var c = NewAudioController(root);
    var monster = new GameObject("Monster").AddComponent<MonsterController>();
    var vehicle = new GameObject("Vehicle").AddComponent<VehicleMovementController>();
    var watcher = new GameObject("Watcher").AddComponent<MonsterInterferenceWatcher>();
    watcher.Monster = monster; watcher.Vehicle = vehicle; watcher.InterferenceRadius = 15f;

    monster.transform.position = new Vector3(0, 0, 5);   // dentro
    watcher.Evaluate();
    Assert.Greater(c.AmbientTension, 0.5f);
    monster.transform.position = new Vector3(0, 0, 50);  // lejos
    watcher.Evaluate();
    Assert.AreEqual(0f, c.AmbientTension, 1e-3f);
    Object.DestroyImmediate(root);
}
```

- [ ] **Step 2: Corre los tests y verifica que fallan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "MonsterCabinAudioTests"`
Expected: FAIL — `SetAmbientTension` no existe.

- [ ] **Step 3: Implementa `SetAmbientTension` y engancha el watcher**

`SetAmbientTension` guarda el objetivo y, en `Update`, mueve `ambientSource.volume` hacia `Mathf.Lerp(0f, ambientVolume, tension)` con `Time.unscaledDeltaTime` (suavizado, sin `Play`/`Stop`: el bucle nunca se rebobina). `MonsterInterferenceWatcher.Evaluate` ya calcula la distancia: añade `audio?.SetAmbientTension(1f - Mathf.Clamp01(distance / interferenceRadius))` y `SetAmbientTension(0f)` cuando falta monstruo o vehículo.

- [ ] **Step 4: Corre los tests y verifica que pasan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "MonsterCabinAudioTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Audio/CabinAudioController.cs Assets/Scripts/Monster/MonsterInterferenceWatcher.cs Assets/Tests/Editor/MonsterCabinAudioTests.cs
git commit -m "feat(S5-10): ambiente que responde a la tensión del monstruo"
```

---

### Task 5: Enganche a los eventos que ya existen (roca y monstruo)

**Files:**
- Modify: `Assets/Scripts/Levels/LaRoca.cs`
- Modify: `Assets/Scripts/Monster/MonsterController.cs`
- Test: `Assets/Tests/Editor/MonsterCabinAudioTests.cs`

**Interfaces:**
- Consumes: `MonsterAudioGateway` (Task 3); `LaRoca` ya emite `VehicleEnteredArea`/`VehicleExitedArea`; `MonsterController` ya emite `TurnStarted`.
- Produces: `LaRoca` dispara `MonsterAudioGateway.RockBreak()` al desactivarse; `MonsterController` expone `public event Action<MonsterSoundEvent> SoundEvent` con `enum MonsterSoundEvent { Interact, Impact, Death }` que el instalador engancha al gateway.

- [ ] **Step 1: Escribe los tests que fallan (la roca suena al desactivarse; sin monstruo no rompe)**

```csharp
[Test]
public void RockBreaking_PlaysTheBreakSoundThroughTheGateway()
{
    var root = new GameObject("Root");
    var c = NewAudioController(root);
    AssignAllClips(c);
    var roca = new GameObject("Roca").AddComponent<LaRoca>();

    roca.Break();   // dispara el evento de ruptura
    Assert.IsNotNull(Voice(c, "rockBreakSource"), "la roca debe sonar al desactivarse");
    Object.DestroyImmediate(root);
}

[Test]
public void RockBreaking_WithoutController_DoesNotThrow()
{
    ClearSingleton();
    var roca = new GameObject("Roca").AddComponent<LaRoca>();
    Assert.DoesNotThrow(() => roca.Break());
}
```

- [ ] **Step 2: Corre los tests y verifica que fallan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "MonsterCabinAudioTests"`
Expected: FAIL — `LaRoca.Break()` no existe.

- [ ] **Step 3: Engancha roca y monstruo**

`LaRoca.Break()` (público, idempotente) marca la roca desactivada y llama `MonsterAudioGateway.RockBreak()`; es el enganche de la Acción 2 del GDD 16.7, sin tocar la mecánica (Regla 5). En `MonsterController`, añade el `enum MonsterSoundEvent` y el `event Action<MonsterSoundEvent> SoundEvent`; el instalador lo suscribe al gateway al instalar en la escena. **No se dispara desde aquí**: las Reacciones 1–5 no existen todavía, así que el evento queda declarado y sin emisor; S5-03/S5-04 lo dispararán y S5-06 llamará a `RockBreak()` (ver la decisión explícita en Global Constraints).

- [ ] **Step 4: Corre los tests y verifica que pasan**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "MonsterCabinAudioTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Levels/LaRoca.cs Assets/Scripts/Monster/MonsterController.cs Assets/Scripts/Editor/MonsterCabinAudioInstaller.cs Assets/Tests/Editor/MonsterCabinAudioTests.cs
git commit -m "feat(S5-10): roca y monstruo enganchados al gateway de audio"
```

---

### Task 6: Verificación de mezcla y calibración sin recompilar

**Files:**
- Modify: `Assets/Scripts/Audio/CabinAudioController.cs` (exponer `AmbientVolume`, `EngineVolume` como lectura)
- Test: `Assets/Tests/Editor/MonsterCabinAudioTests.cs`
- Modify: `docs/audio-levels-reference.md`

**Interfaces:**
- Consumes: los volúmenes de la Task 2 y `ambientVolume`/`engineVolume`.
- Produces: `public float AmbientVolume { get; }`, `public float EngineVolume { get; }`; entrada nueva en la tabla de `docs/audio-levels-reference.md`.

- [ ] **Step 1: Escribe el test que falla (mezcla clara: cada familia en su banda, nada satura)**

```csharp
[Test]
public void Mix_StaysClear_EveryFamilyInItsBand()
{
    var go = new GameObject("Audio_S5-10_Test");
    var c = go.AddComponent<CabinAudioController>();
    float ambient = c.AmbientVolume, engine = c.EngineVolume;
    Assert.Less(ambient, c.MonsterInteractVolume, "los efectos por encima del fondo");
    Assert.Less(engine, c.MonsterImpactVolume);
    Assert.LessOrEqual(c.MonsterDeathVolume, 1f, "nada pasa de 1");
    Assert.Less(ReadPeak(MonsterCabinAudioInstaller.ClipDeathPath), 0.9f, "el clip no satura");
    Object.DestroyImmediate(go);
}
```

- [ ] **Step 2: Corre el test y verifica que falla**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "MonsterCabinAudioTests"`
Expected: FAIL — `AmbientVolume`/`EngineVolume` no existen.

- [ ] **Step 3: Expón los volúmenes, documenta y verifica la mezcla**

Añade las dos propiedades de lectura. Añade a `docs/audio-levels-reference.md` una fila por clip nuevo (LUFS −23, TP −1, volumen de Inspector, grupo SFX, resultante) y una nota: la calibración se hace en el Inspector y en `StreamingAssets/Config`, sin recompilar (Regla 4).

- [ ] **Step 4: Corre el test y verifica que pasa**

Run: `bash ~/.hermes/skills/software-development/unity-acceptance-review/scripts/unity-editmode-tests.sh "$HOME/Rover Dive" "MonsterCabinAudioTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Audio/CabinAudioController.cs Assets/Tests/Editor/MonsterCabinAudioTests.cs docs/audio-levels-reference.md
git commit -m "test(S5-10): verificación de mezcla clara y calibración sin recompilar"
```