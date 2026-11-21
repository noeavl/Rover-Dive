# S4-07 — Misión 2: nivel plano con La Roca — Implementation Plan

**Goal:** Segundo mapa fijo, más plano y abierto que el tutorial. Tiene zonas de caza amplias para el monstruo (S5), peligros puntuales y La Roca colocada como obstáculo único con Atracción propia, calibrada y ajustable sin recompilar.

**Spec:** HU S4-07 (Épica M-04). GDD: Contenido, 16.3 (Sistema de Atracción), 16.7 (Roca). Rama `feature/S4-07-nivel2-plano-con-roca`, creada sobre `feature/S4-06-nivel1-tutorial-escarpado`, porque reutiliza su infraestructura de niveles, que aún no está en `main`.

## Architecture

- **`Mision2PlanoLayout`:** mapa de 17 × 39 celdas de 12 m (204 × 468 m), en `x = 1300 m`. Usa el mismo formato que el tutorial (`LevelLayout`).
  - Solo dos escalones generales de 0.5 m.
  - Dos barrancos que cruzan todo el ancho. El 1 se cruza por el oeste o por el este; el 2, por el paso central (junto a La Roca) o por el este.
  - Hoyos y peñascos puntuales.
  - Meta: una puerta continua de 5 celdas al norte.
- **`LevelRock.kind`:** nuevo campo con `Boulder` (peñasco común, S4-05) o `LaRoca`.
- **`LevelGeometryBuilder`** construye La Roca así:
  - un núcleo con `BoxCollider`, `TerrainObstacle`, `AttractionBody` y `LaRoca`;
  - dos bloques girados sin collider, para darle una silueta propia;
  - el material `M_LaRoca` (basalto rojizo), distinto del gris de los peñascos.
- **`AttractionBody`** (`Assets/Scripts/Attraction/`) aplica las reglas compartidas del GDD 16.3:
  - cantidad de 1 a 100 con máximo propio;
  - autorregulación de ±1 cada 2 s;
  - los incrementos externos pueden pasar el máximo, nunca 100;
  - Área circular con modificaciones temporales.

  También implementa los turnos de La Roca del GDD 16.7: cada 9–13 s el máximo pasa a 24 ±10 y, hasta alcanzarlo, la generación va un +300 % más rápido.

  Implementa `IEnvironmentAttention`, el mismo puerto que usan los sensores, y se registra en `AttractionRegistry` para que S5 consulte quién atrae en cada punto.
- **`AttractionConfig`:** `StreamingAssets/Config/Attraction/LaRoca.json` (máximo 24, ±10, turnos de 9–13 s, +300 %, radio de 120 m). Se ajusta sin recompilar; los valores fuera de rango se sanean.
- **`LaRoca`:** detecta la entrada y salida del vehículo en su Área (`VehicleEnteredArea`, `VehicleExitedArea`). La parte reactiva frente al monstruo llega con S5.
- **`LevelSession.MissionToInstall`:** 1, 2 o 0. **Tools/Rover-Dive/Niveles/Al dar Play** sustituye al interruptor de S4-06. `SpawnsProvisionalThreats` es true solo sin nivel: con la Misión 1 o la 2 instalada, `CabinTestRig` no crea el monstruo ni los Interesados provisionales.
- **`Mision2PlanoBuilder`:** **Tools/Rover-Dive/Niveles/Generar Misión 2 (Plano con La Roca)** escribe `Assets/Resources/Levels/Mision2_Plano.prefab`.
- **Pruebas:** el piloto automático de S4-06 pasa a `Assets/Tests/Editor/LevelTestDriver.cs` y lo comparten ambas misiones.

## Decisiones para revisión

- **"Las reglas se aplican al vehículo por causa de la roca" (Escenario 4).** No existía el sistema definitivo de Atracción, solo el provisional del vehículo (S3). Se interpretó así: La Roca usa las reglas compartidas (autorregulación hacia su máximo, Área con geometría propia) y detecta cuando el vehículo entra en su Área. El vehículo conserva su atención provisional de S3: cambiarla redefiniría el sistema, y eso está fuera de alcance.
- **`hasThreats = true` en la Misión 2.** El nivel admite al monstruo, pero en esta HU no aparece: los provisionales de S3 solo existen sin nivel.
- **Ruta y La Roca.** La Roca está pegada al paso central del barranco 2, el cuello de botella natural para usarla como señuelo. Todas las rutas a la meta cruzan su Área de 120 m. El inicio queda fuera (a ~253 m).

## Verificación

- `AttractionBodyTests`: reglas de Atracción y valores del JSON.
- `Mision2PlanoTests`: mapa fijo y más plano que el tutorial, 3 zonas de caza de al menos 60 × 60 m, peligros concentrados, varios caminos, sin trampas, meta única. También La Roca (única, grande, material propio, X en el Sensor Frente, Área), filos coherentes con los sensores y el piloto automático a la meta en 5–8 min, repetible.
