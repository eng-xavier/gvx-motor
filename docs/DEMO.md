# Demostración de GVX Motor

Guía para enseñar el editor en unos 13 minutos. Corresponde a la versión 0.9.0 (Fase 9A).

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

La escena ocupa el centro: un cubo con un color por cara sobre una cuadrícula, con el eje X en rojo y el eje Z en azul. A la
izquierda, la **Jerarquía** lista los objetos. A la derecha, el **Inspector** muestra el objeto elegido, y **Estadísticas** se
actualiza en directo.

> Idea que contar: todo está hecho sobre OpenGL 4.5, sin ningún motor por debajo. La interfaz usa Dear ImGui, pero quien
> dibuja sus triángulos es el propio motor.

### 2. Objetos (2 minutos)

| Haz esto | Y fíjate en |
|---|---|
| **Crear → Esfera** y **Crear → Plano** | Aparecen junto al cubo, sin quedar dentro de él, y queda seleccionado el último |
| Haz clic en la fila **Cubo** | Se resalta y el Inspector muestra su nombre, posición, rotación y escala |
| Arrastra el primer número de **Posición** | El cubo se mueve en directo |
| Haz doble clic en el segundo número de **Rotación**, escribe 200 e Intro | Gira, y el campo sigue diciendo 200 |
| Escribe −1 en el primer número de **Escala** | El cubo queda reflejado, como en un espejo, y sigue viéndose bien |
| Cambia el **Nombre** y pulsa Intro | La fila cambia. Prueba con acentos y **ñ** |
| Escribe algo en el nombre y pulsa **Esc** | Se cancela el texto y el editor no se cierra |
| Selecciona un objeto y pulsa **Supr** | Desaparece de la escena y de la lista |

### 3. Elegir y agrupar (1 minuto)

| Haz esto | Y fíjate en |
|---|---|
| Haz clic en un objeto, **en la escena** | Se selecciona y una caja blanca lo rodea |
| Haz clic en el suelo | La caja desaparece: no hay nada seleccionado |
| Arrastra la fila **Esfera** sobre la fila **Cubo** | Pasa a colgar de él, y no se mueve en la escena |
| Selecciona **Cubo** y cambia su posición | La esfera lo sigue |
| Selecciona **Esfera** | El Inspector dice quién es su padre y dónde queda en el mundo |
| Suelta la fila **Esfera** en la zona vacía de la lista | Vuelve a no tener padre, sin moverse |

> Idea que contar: un clic es un rayo que sale de la cámara y busca el primer triángulo que corta, con las mismas reglas que
> el dibujo. Por eso se elige exactamente lo que se ve.

### 4. Manipuladores y deshacer (1 minuto)

| Haz esto | Y fíjate en |
|---|---|
| Selecciona un objeto y arrastra el asa roja | Se mueve solo en X, y el Inspector sigue el valor en directo |
| Pulsa **E** y arrastra un anillo | Gira alrededor de ese eje |
| Pulsa **R** y arrastra un asa | Se estira en ese eje. Las asas giran con el objeto |
| Arrastra un asa y pulsa **Esc** sin soltar | Vuelve a donde estaba, y el editor no se cierra |
| Pulsa **Ctrl+Z** varias veces y después **Ctrl+Y** | Deshace y rehace paso a paso. Un arrastre entero cuenta como un solo paso |
| Elimina un padre y pulsa **Ctrl+Z** | Vuelve con su hijo, en su sitio de la lista |

> Idea que contar: cada arrastre calcula desde cómo estaba el objeto al empezar, y por eso los errores de redondeo no se acumulan.

### 5. Guardar y abrir (2 minutos)

| Haz esto | Y fíjate en |
|---|---|
| Mira el título de la ventana tras los cambios anteriores | Dice "Sin título" y lleva un `*`: hay cambios sin guardar |
| Pulsa **Ctrl+S**, elige una carpeta y un nombre, y guarda | Se abre el diálogo de Windows. Después, el título dice el nombre del archivo, sin `*` |
| Abre el archivo con el Bloc de notas o VS Code | Es texto: cada objeto con su nombre, su padre, sus números y su forma |
| Mueve algo y pulsa **Ctrl+Z** | El `*` aparece y desaparece: deshacer hasta lo guardado cuenta como sin cambios |
| Mueve algo y pulsa **Ctrl+N** | Pregunta si se guardan los cambios. Elige **No guardar**: vuelve la escena inicial |
| **Archivo → Abrir...** y elige el archivo guardado | Vuelve la escena tal como estaba, con sus padres e hijos, y la cámara a la vista inicial |
| Cambia algo y pulsa la X de la ventana | Pregunta antes de cerrar. **Cancelar** o **Esc** dejan todo como estaba |

> Idea que contar: guardar nunca deja el archivo a medias. Se escribe uno nuevo al lado y, solo cuando está completo, sustituye al
> anterior. Y un archivo roto no se abre a medias: el editor explica qué falla y la escena actual no cambia.

### 6. Luz y materiales (2 minutos)

| Haz esto | Y fíjate en |
|---|---|
| Mira el cubo inicial | Cada cara tiene un tono distinto: la de arriba recibe más luz. Sin luces en la escena, se usa una luz por defecto |
| Selecciona el cubo y cambia su **Color** en el Inspector | El cubo se tiñe, pero sus caras siguen siendo distintas: el color del material multiplica el de cada cara |
| Sube su **Brillo** | Aparece un reflejo, que se mueve si giras la cámara: depende de desde dónde se mira |
| **Crear → Luz direccional** | Aparece un círculo con una flecha encima de la escena. La luz por defecto deja de usarse |
| Pulsa **E** y gira esa luz | Las caras iluminadas cambian según hacia dónde apunte la flecha |
| **Crear → Luz puntual**, muévela cerca de un objeto y baja su **Alcance** | Ilumina solo lo que tiene cerca, y se apaga con la distancia |
| Haz clic donde no hay nada y cambia la **Luz ambiente** | Cambia lo que no recibe ninguna luz |
| **Ctrl+Z** | Cada cambio de color o de luz se deshace de una vez, aunque arrastraras mucho rato |

> Idea que contar: la GPU calcula la luz de cada píxel con el modelo de Blinn-Phong. La prueba de humo calcula ese mismo color en C# y lo compara
> con la imagen: en este equipo coinciden byte a byte.
### 7. La cámara (1 minuto)

| Haz esto | Y fíjate en |
|---|---|
| Arrastra con el **botón derecho** | La vista gira y cambian el azimut y la elevación del panel |
| Sigue arrastrando hacia abajo y hacia arriba | Se detiene al llegar encima y debajo: nunca se da la vuelta |
| Arrastra con el **botón central** o **Mayús + derecho** | La escena se desplaza siguiendo exactamente al cursor |
| Gira la **rueda** | Acerca y aleja; cada paso se percibe igual de cerca que de lejos |
| Selecciona un objeto y pulsa **F** | Queda en el centro, sin cambiar el ángulo de la vista |

### 8. Ratón compartido (30 segundos)

| Haz esto | Y fíjate en |
|---|---|
| Gira la rueda sobre **Estadísticas** | No hay zoom: la distancia no cambia |
| Empieza a arrastrar con el botón derecho **sobre Estadísticas** y entra en la escena | La cámara no se mueve |
| Empieza a arrastrar **en la escena** y cruza Estadísticas | La cámara sigue girando: cuenta dónde empezó la pulsación |

### 9. Paneles acoplables (2 minutos)

| Haz esto | Y fíjate en |
|---|---|
| Arrastra el **divisor** entre la escena y la columna derecha | La escena cambia de tamaño y nada se deforma; mira "Imagen" en el panel |
| Arrastra la pestaña **Estadísticas** hacia la escena | El panel pasa a flotar |
| Suelta el título del panel sobre la **diana central** | Se convierte en una pestaña junto a la escena. "Imagen: 0 x 0": la escena no se dibuja mientras no se ve |
| Vuelve a la pestaña **Escena**, saca Estadísticas y suéltalo en una diana del borde | Se acopla ahí |
| **Ver → Jerarquía** dos veces | El panel se oculta y reaparece en el mismo lugar |

### 10. Cierre (30 segundos)

**Ayuda → Acerca de** muestra las versiones. Sal con **Archivo → Salir** (si hay cambios, elige **No guardar**) y enseña la consola:
dice cómo quedó cada objeto, de qué archivo salió la escena y si tenía cambios sin guardar, y al final:

```
Recursos de GPU: 24 creados, 24 liberados.
GVX Motor se cerró correctamente.
```

> Idea que contar: cada objeto que se crea en la tarjeta gráfica se cuenta y se libera. Si alguno quedara sin liberar,
> el editor lo diría y saldría con un código de error. El número depende de las formas usadas: 19 con solo el cubo, y 3 más por
> cada forma distinta.

## Si alguien pregunta

| Pregunta | Respuesta |
|---|---|
| ¿Se guarda algo? | La escena sí, en un archivo `.gvxscene` de texto. La cámara y la disposición de los paneles, no |
| ¿Hay luces o texturas? | Luces sí: direccionales y puntuales, hasta 4. Texturas, todavía no: llegan en la Fase 9B |
| ¿Ya se pueden crear juegos? | Todavía no: faltan física, audio y scripts. Ver [ROADMAP.md](ROADMAP.md) |
| ¿Cómo se sabe que funciona? | Pruebas automáticas, una prueba de humo que lee píxeles y errores provocados a propósito para comprobar que se detectan |

## Si algo sale mal

- **Los paneles quedaron desordenados:** cierra y vuelve a abrir el editor. La disposición inicial se crea en cada arranque.
- **Un panel se perdió:** recupéralo desde **Ver**. Escena no se puede cerrar.
- **Un objeto nuevo no se ve:** puede haber quedado fuera de la vista. Selecciónalo en la Jerarquía y pulsa **F**.
- **La ventana no abre:** ejecuta `--smoke-test` y mira el `[ERROR]` de la consola y el código de salida (ver README).
- **Una escena no se abre:** la ventana que aparece dice qué objeto y qué dato fallan. La escena que había sigue igual.
