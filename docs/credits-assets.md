# Créditos de assets de terceros

Todo lo que entra al proyecto desde fuera se anota aquí, con su licencia. Si un asset no aparece en
esta lista, es nuestro.

## Imágenes

| Archivo en el proyecto | Original | Autor | Licencia | Qué se hizo |
| --- | --- | --- | --- | --- |
| `Assets/Resources/Manual/handprint.png` | [File:CRIME SCENE.JPG](https://commons.wikimedia.org/wiki/File:CRIME_SCENE.JPG) (Wikimedia Commons) | JRLibby | [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/) | Recorte de la mano y alfa por tono (se quitó el fondo de fibras); reescalado a 238 × 383. La versión derivada queda bajo la misma licencia CC BY-SA 3.0. |

## Audio

| Archivo en el proyecto | Origen | Licencia |
| --- | --- | --- |
| `Assets/Resources/Audio/Manual/page_turn_*.wav` | Sintetizados en casa (ruido filtrado en dos siseos) | Propia |

## Cómo se hizo el recorte de la huella

Se descargó la foto original, se buscó el tono rojo saturado de la mano (HSV: H ≈ 0, S > 110) y se
quedó solo con la componente conexa más grande —las fibras amarillas del fondo tienen H ≈ 30-45 y se
descartan—; el alfa se difuminó para que el borde no salga dentado. El script de extracción vive fuera
del repo (`extract.py`, de un solo uso); si hay que rehacer la huella, se repite ese proceso desde la
foto original.
