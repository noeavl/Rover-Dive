# S3-05 · Sensor Frente: duración del trazado, cancelación y efectos sobre el vehículo

## Identidad

| Campo | Valor |
|---|---|
| ID | S3-05 |
| Tipo | feature |
| Producto | rover-dive |
| Stack | Gameplay |
| Épica | M-03 (Sensores base) |
| Sprint | S3 |
| Asignado | Tobias |
| Rama base | main |
| Rama | feature/S3-05-sensor-frente-efectos |
| Story points | 2 |
| Revisor | ... |
| Bloqueada por | S3-04 |
| Desbloquea a | S3-10 |

## 1. Historia de usuario

Como jugador que utiliza el Sensor Frente desde la cabina, quiero que el resultado del escaneo permanezca visible durante tres segundos después de que termine de dibujarse, poder interrumpir su visualización pulsando nuevamente el mismo botón y que cada activación válida aplique sus efectos de energía y Atracción, para interpretar la información obtenida y volver a utilizar el sensor sin esperar obligatoriamente a que desaparezca el resultado anterior.

## 2. Objetivo y límites de la implementación

Implementar únicamente los siguientes comportamientos sobre el Sensor Frente existente:

- Mantener visible el trazado terminado durante tres segundos adicionales.
- Borrar inmediatamente el trazado actual cuando el jugador vuelva a pulsar el botón del sensor y permitir que comience una nueva utilización sin espera adicional.
- Aplicar el consumo energético correspondiente cuando se complete el minijuego.
- Aplicar una sola vez el incremento de Cantidad de Atracción correspondiente a cada activación válida.
- Mantener sin modificaciones directas la Reacción de los objetos y el Área de Atracción del vehículo.

Esta tarea no implementa ni modifica el minijuego, la detección de obstáculos o la construcción de las líneas. Esas funciones pertenecen a S3-04. Aquí se utiliza su funcionamiento existente para controlar cuánto tiempo permanece el resultado, cómo se descarta y cuándo se aplican sus efectos.

## 3. Funcionamiento detallado

### 3.1. Integración con el sensor existente

El Sensor Frente ya dispone de un botón de activación, un minijuego basado en mantenerlo presionado y una representación del recorrido de cada oruga.

S3-05 debe utilizar los estados o señales que proporcione esa implementación para distinguir:

- Cuándo se ha completado correctamente el minijuego.
- Cuándo el trazado todavía se está dibujando.
- Cuándo ha terminado de mostrarse el recorrido de ambas líneas.
- Cuándo el jugador realiza una nueva pulsación mientras el resultado anterior sigue activo.

Completar el minijuego y terminar de dibujar el resultado no son el mismo momento funcional: el primero activa los efectos del sensor; el segundo inicia los tres segundos adicionales de lectura.

No se deben redefinir en esta tarea las condiciones de éxito del minijuego ni la velocidad o distancia del trazado.

### 3.2. Duración del trazado y tiempo adicional de lectura

El sensor realiza una sola presentación del recorrido por cada activación válida. Mientras las líneas se están dibujando, se conserva el comportamiento de S3-04.

Cuando haya terminado la presentación del recorrido de ambas líneas, el resultado completo debe permanecer visible durante tres segundos adicionales.

Durante ese intervalo:

- Las líneas y sus marcas de resultado permanecen visibles.
- El recorrido no vuelve a dibujarse automáticamente.
- No se ejecuta otro escaneo.
- No se vuelven a aplicar efectos por mantener el resultado en pantalla.
- El jugador puede pulsar nuevamente el botón para descartar el resultado antes de que termine el tiempo.

El conteo no debe comenzar al iniciar el escaneo ni simplemente al soltar el botón si todavía queda recorrido por dibujar. Los tres segundos corresponden al resultado terminado, no al tiempo de construcción de las líneas.

Si una línea termina antes que la otra, el intervalo adicional comienza cuando haya terminado la presentación de ambas.

Al cumplirse los tres segundos, se elimina el resultado de ese escaneo y el sensor vuelve a su estado inicial, listo para realizar nuevamente su minijuego. No debe iniciarse otro escaneo por sí solo.

### 3.3. Cancelación mediante una nueva pulsación

Si el jugador vuelve a pulsar el mismo botón mientras el trazado se está dibujando o durante los tres segundos de lectura:

- Se interrumpe inmediatamente la visualización anterior.
- Se borran las líneas y las marcas asociadas a ese resultado.
- Se descarta el tiempo de permanencia que pudiera quedar pendiente.
- El sensor permite comenzar una nueva utilización de inmediato, mediante el funcionamiento del minijuego existente.

No se añade un botón de cancelación independiente, una confirmación ni un tiempo de enfriamiento.

La nueva pulsación permite reiniciar el uso del sensor, pero no sustituye el requisito de completar su minijuego. No debe generar por sí sola un nuevo resultado válido.

La finalización o el temporizador del resultado descartado no pueden borrar posteriormente el trazado de la nueva utilización ni devolver el sensor al estado inicial mientras esta continúa.

### 3.4. Relación entre cancelación y efectos

La cancelación de la visualización no tiene un coste energético propio y no genera un incremento adicional de Atracción.

Sin embargo, borrar un resultado no deshace los efectos de una activación cuyo minijuego ya se haya completado:

- No devuelve la energía consumida.
- No elimina el incremento de Atracción aplicado.
- No interrumpe el consumo de un segundo que ya se haya activado.
- No evita los efectos correspondientes a una nueva utilización si su minijuego también se completa.

Por tanto, se debe distinguir entre cancelar una visualización y completar una nueva activación del sensor. Solo la segunda activa nuevamente los efectos definidos para este sensor.

### 3.5. Consumo de energía

Cuando el minijuego se complete correctamente, el sensor debe añadir al consumo energético del vehículo un consumo equivalente al 20 % del «Ratio de consumo actual», durante un segundo.

Este efecto se integra con el sistema de energía existente:

- Es un consumo adicional al que ya tenga el vehículo.
- No representa el 20 % de la energía almacenada.
- No representa el 20 % de la capacidad máxima del tanque.
- No permanece activo durante toda la animación del trazado.
- No se prolonga durante los tres segundos de lectura.
- No se vuelve a activar al desaparecer o cancelar el resultado.

Al terminar ese segundo, debe finalizar únicamente la contribución de consumo de esta activación del sensor. Los consumos de otros sistemas continúan según sus propias reglas.

La integración debe respetar la forma en que el sistema existente calcula y combina los consumos. Esta tarea no modifica el funcionamiento general del tanque de energía.

### 3.6. Incremento de Cantidad de Atracción

Cada vez que se complete correctamente el minijuego, se debe sumar una sola vez a la Cantidad de Atracción actual el valor redondeado correspondiente al 2 %, conforme a la regla del sensor y al cálculo del sistema existente.

Este incremento:

- Modifica la cantidad actual, no el límite máximo propio del vehículo.
- No se repite por cada línea dibujada.
- No se aplica por cada fotograma.
- No se repite durante los tres segundos de lectura.
- No se vuelve a aplicar por borrar el resultado.
- Puede dejar la cantidad actual por encima del máximo propio del vehículo.

La posibilidad de superar el máximo propio no implica eliminar los límites globales del sistema de Atracción. Se conservan sus reglas existentes, incluida su autorregulación. Esta tarea no implementa un sistema alternativo de Atracción.

### 3.7. Reacción y Área de Atracción

El Sensor Frente tiene un impacto directo de 0 % en Reacción y de 0 % en Área de Atracción.

En consecuencia:

- No añade Reacción al enemigo ni a otros objetos.
- No modifica los valores de Reacción que ya tengan.
- No amplía ni reduce el Área de Atracción del vehículo.
- No necesita un efecto temporal nuevo de ocho segundos para representar un cambio de área de 0 %.
- No fuerza ataques, desplazamientos ni acciones específicas del enemigo.

No modificar directamente la Reacción no significa detener su evolución normal. Los sistemas existentes del entorno continúan funcionando; esta tarea únicamente evita añadirles un modificador de Reacción desde el Sensor Frente.

## 4. Apariencia e interacción

### 4.1. Elementos visuales que se conservan

Se reutiliza la presentación del Sensor Frente implementada en S3-04:

- Una línea punteada correspondiente a cada oruga.
- Una «X» roja cuando el recorrido encuentra un obstáculo.
- Una marca verde «✓» cuando el recorrido termina sin detectar una colisión.

Esta descripción identifica el resultado sobre el que actúa S3-05; no convierte su creación o rediseño en parte de esta tarea.

Durante los tres segundos adicionales se conserva ese resultado, sin añadir nuevas capas de información.

### 4.2. Cambios visuales incluidos

Los únicos cambios visuales requeridos son:

- Que el resultado terminado permanezca visible tres segundos.
- Que desaparezca al agotarse ese tiempo.
- Que desaparezca inmediatamente al pulsar nuevamente el botón.

No se solicitan transiciones, desvanecimientos, parpadeos ni animaciones nuevas para el borrado.

### 4.3. Qué puede hacer el jugador

- Leer el resultado mientras permanece visible.
- Descartarlo antes de que termine su duración.
- Reiniciar el uso del sensor sin esperar a que expire el resultado anterior.
- Obtener otro resultado al completar nuevamente el minijuego existente.

### 4.4. Qué no puede hacer el jugador

- Mantener indefinidamente el resultado mediante una función nueva.
- Recuperar un trazado que ya desapareció.
- Conservar varios resultados superpuestos.
- Evitar el coste de una activación válida borrando su resultado.
- Obtener otro escaneo válido sin completar nuevamente el minijuego.
- Utilizar este sensor para detectar huecos, desniveles o garantizar que el suelo sea transitable.

No se añaden controles de teclado, historial de escaneos, contadores visibles, avisos de Atracción ni indicadores nuevos de consumo.

## 5. Criterios de aceptación

**Escenario 1. Permanencia del resultado completo**

Dado un escaneo cuyo recorrido todavía se está dibujando, cuando termine la presentación de ambas líneas, entonces el resultado permanece visible durante tres segundos adicionales, sin repetirse ni generar nuevos efectos.

**Escenario 2. Regreso automático al estado inicial**

Dado un resultado terminado que no ha sido cancelado, cuando transcurran los tres segundos adicionales, entonces desaparece el resultado y el sensor queda listo para una nueva utilización que requiere completar su minijuego.

**Escenario 3. Cancelación durante el trazado**

Dado un trazado en curso, cuando el jugador vuelva a pulsar el botón del sensor, entonces se interrumpe y borra la visualización anterior inmediatamente, y se permite comenzar otra utilización sin espera adicional.

**Escenario 4. Cancelación durante la lectura**

Dado un resultado dentro de sus tres segundos de permanencia, cuando el jugador vuelva a pulsar el botón, entonces el resultado desaparece inmediatamente y su temporizador deja de afectar al sensor.

**Escenario 5. Independencia del nuevo resultado**

Dado un resultado cancelado y una nueva utilización iniciada, cuando llegue el momento en que habría terminado el resultado anterior, entonces no se borra ni se interrumpe la nueva utilización.

**Escenario 6. Consumo energético**

Dado un minijuego completado correctamente, cuando se activen los efectos del sensor, entonces se añade el consumo correspondiente al 20 % del Ratio de consumo actual durante un segundo, sin extenderlo por la duración del trazado o su permanencia.

**Escenario 7. Incremento único de Atracción**

Dado un minijuego completado correctamente, cuando se activen sus efectos, entonces se aplica una sola vez el incremento redondeado del 2 % de Atracción, permitiendo superar el máximo propio del vehículo sin modificar las reglas globales.

**Escenario 8. Cancelación sin coste adicional ni devolución**

Dado un resultado cuya activación ya aplicó sus efectos, cuando el jugador lo cancele, entonces la cancelación no añade consumo ni Atracción y tampoco revierte los efectos ya activados.

**Escenario 9. Ausencia de modificadores de Reacción y área**

Dado un minijuego completado correctamente, cuando se apliquen los efectos del Sensor Frente, entonces no se añade Reacción ni se modifica el Área de Atracción del vehículo.

## 6. Alcance

### Incluido

- Integración con la finalización del minijuego y del trazado de S3-04.
- Permanencia del resultado durante tres segundos adicionales.
- Limpieza automática del resultado.
- Cancelación y disponibilidad inmediata mediante una nueva pulsación.
- Descarte de operaciones pendientes de la visualización anterior.
- Consumo energético del 20 % durante un segundo por activación válida.
- Incremento único de Atracción del 2 % redondeado.
- Verificación de que no se añaden modificadores de Reacción o Área de Atracción.

### Excluido

- Crear o modificar el minijuego.
- Crear o modificar las líneas, hitboxes, colisiones o marcas de resultado.
- Cambiar el alcance, la velocidad o la cobertura del sensor.
- Añadir detección de suelo, huecos o desniveles.
- Rediseñar la pantalla, el botón o la cabina.
- Añadir sonidos, animaciones, indicadores o mensajes.
- Implementar o rehacer los sistemas de energía, Atracción, Reacción o inteligencia artificial.
- Modificar otros sensores.
- Añadir penalizaciones, reembolsos, tiempos de enfriamiento o requisitos de activación no indicados.

## 7. Dependencias y precisiones pendientes

- **S3-04:** debe proporcionar el minijuego y el trazado sobre los que se integra esta tarea.
- **S3-02:** se mantiene el supuesto de que las conexiones con energía y Atracción ya están disponibles.
- **Redondeo de Atracción:** se reutiliza la convención existente. Si no está definida, debe aclararse antes de implementar el cálculo; no se introduce una regla arbitraria en esta tarea.
- **Momento de activación:** los efectos se vinculan a la finalización válida del minijuego, no a la desaparición del trazado.
- **Cancelación:** no tiene coste propio y no revierte efectos de una activación válida anterior.

## 8. Glosario

- **Activación válida:** utilización en la que se completa correctamente el minijuego y se habilitan los efectos del sensor.
- **Trazado en curso:** presentación del recorrido mientras las líneas todavía se están dibujando.
- **Resultado terminado:** presentación en la que ambas líneas han concluido su recorrido.
- **Permanencia adicional:** tres segundos durante los que se conserva el resultado terminado.
- **Cancelación de la visualización:** interrupción y borrado del resultado actual, sin devolución de efectos ya activados.
- **Cantidad de Atracción:** valor del vehículo que recibe el incremento definido para este sensor.
- **Reacción:** parámetro de los objetos interesados que este sensor no modifica directamente.
