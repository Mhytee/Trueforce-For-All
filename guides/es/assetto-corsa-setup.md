---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Assetto Corsa

Assetto Corsa puede entregar al plugin su propio force feedback. El volante se siente exactamente como lo ajustaste, y los cambios de la pantalla OLED dinámica y de los patrones de LIGHTSYNC siguen funcionando sin cortar la fuerza. Para eso hace falta Custom Shaders Patch (CSP) y un pequeño script, el puente TF4ALL CSP, que el plugin instala por ti. ([Qué es el puente](csp-bridge.md).)

## Instalarlo

Abre Ajustes, busca la sección **Mods del juego** y haz clic en **Instalar** en el puente TF4ALL CSP. El plugin también ofrece la instalación la primera vez que ve Assetto Corsa, y la guía de la Ayuda tiene el mismo botón. Cualquiera de ellos hace lo mismo:

1. Encuentra tu instalación de Assetto Corsa.
2. Copia el script del puente en `Assetto Corsa\extension\lua\ffb-postprocess\tf4all`.
3. Lo selecciona en las FFB Tweaks de CSP.

Cierra antes Content Manager. Guarda su propia copia de la página FFB Tweaks y la vuelve a escribir encima de los cambios externos, así que el plugin se niega a instalar o quitar el script mientras Content Manager esté abierto; ciérralo y haz clic en **Volver a intentarlo**.

Luego reinicia Assetto Corsa una vez, ya que CSP solo lee sus scripts al arrancar. A partir de ahí es automático: siempre que el script esté instalado, el plugin usa la fuerza propia del juego, y cuando no, vuelve a la captura USB.

Deja la ganancia de force feedback del juego donde te guste. El plugin lee la fuerza final del juego (después de tu ganancia y de cada ajuste de FFB de CSP), así que tu ajuste llega intacto. Usa FFBClip o tu propio criterio para fijar una ganancia que llene el rango sin recortar.

## Si la instalación dice que ya hay un script seleccionado

CSP solo permite un script de posprocesado de FFB a la vez. Si ya tienes uno seleccionado y activado en FFB Tweaks, la instalación se detiene y deja tu configuración intacta (un script seleccionado pero desactivado no cuenta). Tienes dos opciones:

- **Quedarte con tu script.** El plugin sigue funcionando por su vía USB normal, así que tu force feedback está bien. Solo no tendrás en Assetto Corsa las ventajas de la OLED y del cambio de patrones.
- **Cambiar al puente.** En Content Manager, abre Settings, Custom Shaders Patch, FFB Tweaks y elige `tf4all` como script de posprocesado adicional (o desactiva el que ya hay), y luego haz clic otra vez en **Instalar**.

Los propios ajustes de FFB de CSP (efecto de subviraje, amortiguadores, pianos y el resto) no son un script de posprocesado. Siguen funcionando en cualquier caso, porque el plugin lee la fuerza después de que se hayan aplicado.

## Quitarlo

**Quitar** en la sección Mods del juego borra el script de Assetto Corsa y lo deselecciona en las FFB Tweaks de CSP. Tu force feedback sigue funcionando con la captura USB. El script deja de cargarse la próxima vez que arranque el juego.

## Instalación manual

Si el plugin no encuentra tu instalación de Assetto Corsa (por ejemplo, una copia que no es de Steam), instala el script a mano:

1. Descarga la carpeta `tf4all` desde [el proyecto en GitHub](https://github.com/Mhytee/Trueforce-For-All), en `gamemods/AssettoCorsaCsp`, y cópiala en `Assetto Corsa\extension\lua\ffb-postprocess`.
2. En Content Manager, abre Settings, Custom Shaders Patch, FFB Tweaks y selecciona `tf4all` como script de posprocesado adicional.
3. Empieza una sesión y conduce.
