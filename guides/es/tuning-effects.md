---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Ajustar los efectos

Cada efecto viene ajustado, así que puede que solo quieras mover la ganancia. Recorrerlos de uno en uno es como aprendes qué se siente con cada uno y encuentras los pocos que quieres cambiar.

## Sencillo y Avanzado

Un interruptor, **Sencillo** o **Avanzado**, fija cuánto del plugin ves; está en la parte de arriba de las pestañas **Efectos**, **FFB de telemetría** y **LIGHTSYNC y OLED**. Sencillo muestra los ajustes que cambia la mayoría de la gente, y Avanzado lo muestra todo. Una instalación nueva empieza en Sencillo.

En la pestaña **Efectos**, Sencillo muestra el encendido y apagado de cada efecto y su ganancia, que es todo lo que la mayoría mueve. Avanzado muestra además todos los controles de abajo.

Cambiar de modo nunca cambia cómo se siente el volante. Un control que no ves conserva su valor y sigue aplicándose, así que todo lo ajustado en Avanzado se queda exactamente como estaba.

## De uno en uno

1. En la pestaña **Efectos**, desactiva todo menos el que estás ajustando.
2. Dispáralo. Casi todos los efectos tienen un botón **Probar** al lado; púlsalo otra vez para detener la prueba. Casi todas las pruebas reproducen a través del efecto, con tus ajustes, un momento grabado en pista, así que responden a tu ajuste. Conducir sigue siendo la forma más fiel de sentir un efecto.
3. Mueve su **Ganancia** hasta que quede donde quieres.
4. Desactiva ese, activa el siguiente y vuelta a empezar.

Vuelve a activarlos todos al final.

## Los demás controles

La ganancia es lo fuerte que suena un efecto, y está en Sencillo. El resto está en **Avanzado**:

- **Frecuencia** es su tono: baja se siente como peso y golpe, alta como textura y zumbido. Es lo que más cambia la sensación de un efecto, así que es lo primero que conviene probar.
- **Forma de onda** es el carácter, y casi todos los efectos tienen una. Senoidal es redonda y suave, Cuadrada y Sierra tienen aristas y raspan, Triangular queda en medio, y Ruido es un revuelo áspero sin tono.
- **Paso bajo** quita las frecuencias altas y deja el cuerpo del efecto.
- **Paso alto** quita las frecuencias bajas.
- **Frecuencia del pulso** es lo rápido que se abre y se cierra el pulso, y **Duración del pulso** es cuánto se llena cada uno. Lento y corto es entrecortado; rápido y lleno es un zumbido.
- **Duración** y **Amplitud**, en los efectos que las tienen, fijan cuánto dura un golpe único y con qué fuerza pega.

Para un traqueteo o zumbido que aparece en todos los efectos a la vez, el arreglo está en un solo sitio y no en cada efecto: mira [Trueforce EQ](trueforce-eq.md).

## Pulso del motor

El pulso del motor se construye a partir del orden de encendido del auto. Cada cilindro se enciende en su propio punto del ciclo del motor, así que un V8 de cigüeñal cruzado va a trompicones, un V-twin deja su hueco y un rotativo zumba plano.

Por eso, lo primero que hay que acertar es la disposición del motor. Se fija en la parte de arriba del plugin, en los **Datos del auto** del auto activo, así que va con el auto a donde lo lleves. La mayoría de los autos ya vienen conocidos. La lista va desde un monocilíndrico, pasando por bicilíndricos paralelos a 180 y 360 grados, seis en línea, cuatro en línea de cigüeñal cruzado, bóxer, V6 de encendido regular e irregular, V4 incluido el Twin Pulse de la Panigale, V8 de cigüeñal cruzado y plano, V10, V12, motores W y V-twins de tres ángulos, hasta rotativos de hasta cuatro rotores.

Más allá de la ganancia y la forma de onda, todo en **Avanzado**:

- **Tono** se calcula a partir del número de cilindros y las vueltas, así que no necesita ajuste. El deslizador lo desplaza hacia arriba o abajo si quieres el motor más agudo o más grave que en la realidad.
- **Cuerpo de graves** añade una capa que ayuda a que el retumbo de la parte baja siga presente a altas RPM.
- **Refuerzo a RPM altas** sube la ganancia a medida que suben las vueltas, desde la mitad, para que la parte alta pegue tan fuerte como la baja.
- **Autos eléctricos** reciben un zumbido apagado o silencio. Los eléctricos reales no son silenciosos y muchos emiten sonido sintético, así que el zumbido es la elección habitual.

## El zumbido de línea roja

El zumbido salta al entrar en la línea roja, así que solo acierta tanto como acierte la línea roja. Si llega antes o después de tiempo, la línea roja del auto se fija en los mismos **Datos del auto** que la disposición del motor.

**Desplazamiento de la línea roja**, en **Avanzado**, es la preferencia que va encima. Negativo hace saltar el zumbido antes de la línea roja como aviso de cambio anticipado, positivo después, y 0 queda justo en ella.

## Presets y compartir

**★ Guardar**, en la parte de arriba del panel, escribe tu ajuste en el preset de juego activo, y **Guardar como nuevo…** lo conserva con un nombre propio. La fila del auto de al lado hace lo mismo para el auto en el que vas, así que un auto puede tener su propia sensación sin tocar el preset del juego.

El botón de compartir de al lado ofrece un preset a la comunidad, y la pestaña **Presets** es donde exploras lo que otros han compartido. Tus propios presets también están ahí, listos para cambiarles el nombre, duplicarlos, fijarlos como predeterminado de un juego o pasarlos a un archivo y desde él.
