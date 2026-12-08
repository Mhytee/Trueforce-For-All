---
lang: es
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Trueforce EQ

Algunas frecuencias hacen traquetear el soporte, zumbar un botón o resonar un anclaje, y otras tu volante apenas las reproduce. El Trueforce EQ recorta o realza la vibración del plugin en las frecuencias que elijas, en todos los efectos a la vez.

## Dónde está

En la pestaña **Efectos**, cambia a **Avanzado** y abre **Trueforce EQ** bajo **Ganancia general**.

Es una sola curva para tu volante y tu soporte, no parte de un preset, así que te sigue a cada juego y cada auto. Solo da forma a la vibración del plugin; el force feedback propio del juego no se toca. Empieza en **Graves limpios** (mira Presets más abajo). Elige **Plano** para no cambiar nada.

## Domar un traqueteo

1. Conduce, o pulsa **Probar** en un efecto que provoque el traqueteo.
2. Mira el gráfico. Las barras azules son lo que el volante recibe ahora mismo, y la línea pálida es lo que recibiría sin EQ. Un traqueteo suele verse como una barra más alta que sus vecinas.
3. Haz doble clic en el gráfico en ese punto para añadir un punto, o pulsa **Añadir banda**.
4. Arrastra el punto hacia abajo hasta que pare el traqueteo. Usa la rueda sobre él para cambiar su ancho: estrecho quita el traqueteo y deja en paz el resto de la sensación.
5. Vuelve a conducir. Si ahora el efecto se siente pobre, el recorte es demasiado ancho o demasiado profundo.

Realzar funciona igual, arrastrando hacia arriba, para un rango que tu volante reproduce flojo. Ve con cuidado: un realce grande puede despertar un traqueteo que antes no estaba.

## Los tipos de punto

- **Campana** realza o recorta alrededor de una frecuencia. Casi todos los arreglos son una campana.
- **Estante de graves** y **Estante de agudos** suben o bajan todo lo que queda por debajo o por encima de un punto.
- **Corte de graves** y **Corte de agudos** eliminan todo lo que queda por debajo o por encima de un punto. Un corte aparcado en el borde del gráfico está desactivado hasta que lo arrastres hacia dentro. **Pendiente** fija lo abrupto de su caída.

La tabla bajo el gráfico lista cada punto con sus números, por si prefieres escribir en vez de arrastrar. Cada uno se puede desactivar ahí sin perder sus valores.

## Presets

La lista sobre el gráfico empieza con **Plano** y **Graves limpios**. Plano es no cambiar nada. Graves limpios aprieta la parte baja: quita el retumbo demasiado grave para notarse, recorta la banda turbia alrededor de 200 Hz y adelanta la textura que hay por encima.

**Guardar…** conserva tu propia curva en la lista, después de las de fábrica. Si cambias un preset, aparece como editado hasta que lo guardes o lo vuelvas a elegir.

## Teclas

Las flechas mueven el punto seleccionado, con Shift a pasos más grandes. Alt y arrastrar cambia el ancho de una campana. Delete o clic derecho quita un punto, y Ctrl+Z o **↶** deshacen.

Desmarca **Trueforce EQ** para saltártelo. La curva se guarda para cuando lo vuelvas a activar.
