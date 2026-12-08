---
lang: pt
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Le Mans Ultimate

O Le Mans Ultimate publica na memória compartilhada o torque de direção que calcula. Com isto ligado, o plugin lê esse torque e o leva ele mesmo ao volante, com os efeitos por cima, e as suas luzes de giro e a tela do volante param de interrompê-lo.

Três passos:

1. No jogo, **Settings > Controls > Force Feedback**: defina **Vendor Specific Force Feedback** como Off. Esse é o Trueforce do próprio jogo, e o plugin recua para Só Lightsync enquanto ele estiver ligado. A intensidade e os efeitos do force feedback podem ficar como estão.
2. **Settings > Wheel and Pedals > Calibration**: desligue **Use LEDs**, para o jogo parar de comandar as luzes do volante e as luzes de giro e a tela do plugin poderem assumir.
3. Na aba FFB, marque **Assumir o force feedback do Le Mans Ultimate**. ([O que isso faz](force-handover.md).)

Abra o SimHub antes do jogo. Se as luzes ou a tela não fizerem nada, essa é a causa mais comum.

O SimHub precisa estar lendo o jogo: na página Games do SimHub, o Le Mans Ultimate tem que aparecer como configurado. O SimHub lê o jogo por meio de um plugin que ele instala no jogo, e sem isso o plugin mantém o volante liberado, como numa pausa.

## Acertando a intensidade

Dê umas duas voltas limpas. Quando o botão **Auto** ao lado de **Força de pico do carro** na aba FFB mostrar um número, clique nele. É o pico que o carro atingiu, em Nm, e cada carro guarda o seu. Baixe um pouco para o carro parecer mais pesado, suba para parecer mais leve.

Para mudar isso sem abrir o painel, atribua **Força automática** e **Aumentar força de pico** e **Diminuir força de pico** a qualquer controle na aba Controles. ([O que dá para atribuir](bindings.md).)

## Soft lock

O jogo não informa a rotação do volante, então o plugin mede, em cada carro, onde o batente da direção cai no curso do volante durante os primeiros segundos de curva estável. Até isso se acertar, o volante gira livre além do batente.

## Com o volante parado

Esse caminho perde a resistência de estacionamento do jogo, então o plugin acrescenta a sua: firme parado, sumindo conforme você ganha velocidade. Ajuste em **Atrito parado** na aba FFB, e marque ali **Mola parada** se também quiser uma puxada para o centro.

## Voltando atrás

Desmarque a caixa. Com o Vendor Specific Force Feedback ainda desligado, o Le Mans Ultimate volta para a captura USB, como antes.
