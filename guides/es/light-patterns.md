---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Patrones de luces

## Crear y cambiar patrones

En la pestaña **LIGHTSYNC y OLED**, **Editar** y **Nuevo** están junto al selector de patrones. Cualquiera de los dos abre debajo el **Editor de patrones**, y al cerrar su cabecera se vuelve a recoger. Los cuatro barridos de fábrica del volante no se pueden cambiar, así que **Editar** sobre uno abre una copia tuya que se llena igual.

## Tus cinco primeros patrones se guardan en el propio volante

Mueve un patrón a los cinco primeros, reordénalos o edita uno que ya esté ahí, y el volante se actualiza para coincidir. Los patrones se quedan en el volante con SimHub cerrado y en otros juegos. Si el volante tiene un patrón que tu lista no tiene, como uno cambiado en G HUB, se añade a tu lista en ese lugar en vez de sobrescribirse.

## El resto de la biblioteca necesita SimHub abierto

El volante solo guarda cinco patrones por sí mismo. Para recorrer la biblioteca ampliada, asigna **Patrón de luces siguiente** a cualquier control que SimHub pueda ver; la asignación está en la pestaña Controles con [todo lo demás que merece la pena asignar](bindings.md). Sin asignar, la biblioteca sigue funcionando. Solo cambias los patrones desde el panel.

## El volante puede igualarse automáticamente al auto que conduces

Marca **Igualar mi volante al auto que conduzco** y, en los autos cubiertos, tu volante adopta los colores y la dirección de llenado del auto real al subirte. Un auto sin entrada conserva el patrón que elegiste. [De dónde salen los datos y qué más fijan](lovely-car-data.md).

## Acertar con los colores en el aro

Los tres colores de dentro de un LED no tienen el mismo brillo, así que un color que se ve bien en pantalla puede llegar al aro pareciendo otra cosa. El plugin lo corrige con la sección Ajuste de color, en Avanzado. Viene preajustada, pero se puede ajustar a mano para tu volante. Funciona atenuando canales de color en vez de subirlos, así que la precisión cuesta algo de brillo.

## Ajustarlo para tu volante

La sección Ajuste de color tiene los botones **Mostrar amarillo** y **Mostrar blanco**, que encienden los diez LED en los dos colores que delatan antes un tinte. Júzgalo en el aro y no en la pantalla, y muévete unos pocos puntos cada vez.

1. Pulsa **Mostrar amarillo**. ¿Se ve verde o lima? Baja el deslizador **Verde** hasta que se vea amarillo.
2. Pulsa **Mostrar blanco**. Pon una hoja de papel junto al aro y compara.
3. ¿El blanco se ve azul o cian? Baja el deslizador **Azul**.
4. ¿El blanco se ve rosa o cálido? Baja el deslizador **Rojo**. Si eso deja otro canal en lo más alto, no pasa nada; solo cambia qué colores pagan la corrección.
5. Vuelve a comprobar después de cada cambio. Un canal que solo está un poco fuerte necesita un cambio pequeño, y es fácil pasarse al tinte contrario.

Para desactivar la corrección, iguala los tres deslizadores. Para volver al ajuste con el que viene el plugin, usa **Restablecer** en vez de llevarlos al 100%: un valor que pones a mano se recuerda como tu elección deliberada, y el 100% es una elección como cualquier otra.

## Cada patrón elige si se aplica el ajuste

- **Activado.** Para colores que elegiste en pantalla, para que lleguen al volante con el aspecto que tienen aquí.
- **Desactivado.** Para un patrón que sacaste del volante o ajustaste a ojo en el aro. Esos ya tienen en cuenta el equilibrio de color del volante, y ajustarlos dos veces los cambiaría.
