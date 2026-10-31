# Primera demostración de GVX Motor

Guía para enseñar el editor en unos 5 minutos. Corresponde a la versión 0.5.1 (Fase 5B).

## Antes de empezar

Abre el proyecto con `tools\abrir-vscode.cmd` y comprueba en el terminal integrado que todo está bien:

```powershell
dotnet test --solution GVXMotor.slnx
dotnet run --project src/GVX.Editor -- --smoke-test
```

Deben terminar con todas las pruebas correctas y con "Prueba de humo superada". Después, abre el editor:

```powershell
dotnet run --project src/GVX.Editor
```

## El recorrido

### 1. Qué se ve (30 segundos)

La escena ocupa el panel de la izquierda: un cubo con un color por cara sobre una cuadrícula, con el eje X en rojo y el
eje Z en azul. A la derecha, el panel **Estadísticas** se actualiza en directo.

> Idea que contar: todo está hecho sobre OpenGL 4.5, sin ningún motor por debajo. La interfaz usa Dear ImGui, pero quien
> dibuja sus triángulos es el propio motor.

### 2. La cámara (1 minuto)

| Haz esto | Y fíjate en |
|---|---|
| Arrastra con el **botón derecho** | La vista gira alrededor del cubo y cambian el azimut y la elevación del panel |
| Sigue arrastrando hacia abajo y hacia arriba | Se detiene al llegar encima y debajo: nunca se da la vuelta |
| Arrastra con el **botón central** o **Mayús + derecho** | La escena se desplaza siguiendo exactamente al cursor |
| Gira la **rueda** | Acerca y aleja; cada paso se percibe igual de cerca que de lejos |
| Pulsa **F** | El cubo vuelve al centro sin cambiar el ángulo de la vista |

### 3. Ratón compartido (30 segundos)

| Haz esto | Y fíjate en |
|---|---|
| Gira la rueda sobre **Estadísticas** | No hay zoom: la distancia no cambia |
| Empieza a arrastrar con el botón derecho **sobre Estadísticas** y entra en la escena | La cámara no se mueve |
| Empieza a arrastrar **en la escena** y cruza Estadísticas | La cámara sigue girando: cuenta dónde empezó la pulsación |

### 4. Paneles acoplables (2 minutos)

| Haz esto | Y fíjate en |
|---|---|
| Arrastra el **divisor** entre los dos paneles | La escena cambia de tamaño y el cubo nunca se deforma; mira "Imagen" en el panel |
| Arrastra la pestaña **Estadísticas** hacia la escena | El panel pasa a flotar y la escena ocupa todo el ancho |
| Suelta el título del panel sobre la **diana central** | Se convierte en una pestaña junto a la escena. "Imagen: 0 x 0": la escena no se dibuja mientras no se ve |
| Vuelve a la pestaña **Escena**, saca Estadísticas y suéltalo en la **diana derecha** | Vuelve a su sitio |
| **Ver → Estadísticas** dos veces | El panel se oculta y reaparece en el mismo lugar |

### 5. Cierre (30 segundos)

**Ayuda → Acerca de** muestra las versiones. Sal con **Archivo → Salir** y enseña la consola:

```
Recursos de GPU: 15 creados, 15 liberados.
GVX Motor se cerró correctamente.
```

> Idea que contar: cada objeto que se crea en la tarjeta gráfica se cuenta y se libera. Si alguno quedara sin liberar,
> el editor lo diría y saldría con un código de error.

## Si alguien pregunta

| Pregunta | Respuesta |
|---|---|
| ¿Se puede editar el cubo? | Todavía no. Jerarquía, inspector y selección llegan en la Fase 6, y mover, rotar y escalar, en la 7 |
| ¿Se guarda la disposición de los paneles? | No: cada arranque empieza igual. Guardar llega con la Fase 8 |
| ¿Hay luces o texturas? | Todavía no: cada cara tiene un color fijo. Llegan en la Fase 9 |
| ¿Ya se pueden crear juegos? | Todavía no: faltan objetos, física, audio y scripts. Ver [ROADMAP.md](ROADMAP.md) |
| ¿Cómo se sabe que funciona? | 200 pruebas automáticas, una prueba de humo que lee píxeles y errores provocados a propósito para comprobar que se detectan |

## Si algo sale mal

- **Los paneles quedaron desordenados:** cierra y vuelve a abrir el editor. La disposición inicial se crea en cada arranque.
- **Un panel se perdió:** si es Estadísticas, recupéralo desde **Ver**. Escena no se puede cerrar.
- **La ventana no abre:** ejecuta `--smoke-test` y mira el `[ERROR]` de la consola y el código de salida (ver README).
