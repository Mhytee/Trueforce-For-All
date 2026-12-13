---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Force feedback: flojo, débil o mudo

Empieza con **Lanzar la autoprueba** en la pestaña Ajustes. Envía un zumbido de prueba, informa de lo que llega al volante y termina nombrando el problema que más bloquea. Lo que sientas durante ese zumbido te dice en cuál de estos casos estás.

## Sientes nuestros efectos, pero en el juego el volante está flojo

Eso apunta a [USBPcap](usbpcap.md). Captura el force feedback del juego en el bus USB. Cuando no está capturando, la fuerza del juego nunca llega al volante y solo llegan nuestros efectos.

1. Ejecuta SimHub como administrador, con la opción **Run as administrator** del propio SimHub en vez de hacer clic derecho en el exe, y luego reinicia SimHub.
2. Reinicia el PC si acabas de instalar USBPcap. Su controlador de captura se engancha al arrancar.
3. Cierra G HUB desde la bandeja del sistema. Puede entrar en conflicto con el plugin.
4. Comprueba que el force feedback del propio juego está activado y que el juego tiene seleccionado este volante.
5. Vuelve a conectar el volante, o pásalo a un puerto USB 2.0 de la parte trasera de la placa base en vez de un hub o un puerto del panel frontal.

Si la pestaña Ajustes dice que falta USBPcap por completo, el botón **Reinstalar** de al lado ejecuta el instalador incluido.

## El volante está flojo y el [FFB basado en telemetría](telemetry-ffb.md) está activado en este juego

Entonces la fuerza la construimos nosotros, y la construimos a partir de la telemetría. Si esa telemetría no llega al plugin, no hay nada que enviar, y el volante se queda ligero junto con los efectos.

Cuando la telemetría deja de llegar al plugin, la pestaña FFB lo indica y ofrece un botón **Configurar**. O bien apunta la telemetría del juego al plugin, o bien desactiva el FFB basado en telemetría en ese juego y deja pasar el force feedback del propio juego.

## No sientes nada en absoluto

Entonces el plugin no está manejando el volante.

1. Comprueba que el modo de la parte de arriba del panel está en **Normal**, y no en Desactivado ni en Solo Lightsync. El plugin pasa por sí mismo a Solo Lightsync cuando un juego emite su propio Trueforce a la vez; una ventana emergente y la línea ámbar bajo el estado lo indican, y [Juegos con Trueforce nativo](native-trueforce.md) tiene la solución.
2. Cierra G HUB del todo desde la bandeja del sistema. Mientras está abierto, puede entrar en conflicto con el plugin.
3. Desconecta el volante y vuelve a conectarlo.
4. En un G923 de PlayStation, abre G HUB una vez para devolver el volante al modo PC y luego ciérralo otra vez. Ese volante puede salirse del modo PC después de reiniciar o de reconectarlo.
5. Reinicia SimHub y luego comprueba que el diagnóstico de la pestaña Ajustes dice que el volante está detectado.

Si el volante responde pero todo se siente débil, es otro problema: mira [Los efectos se sienten flojos](weak-effects.md).
