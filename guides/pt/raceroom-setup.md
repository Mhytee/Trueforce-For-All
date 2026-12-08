---
lang: pt
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# RaceRoom

O RaceRoom publica na telemetria a força de direção que calcula. Com isto ligado, o plugin lê essa força e a leva ele mesmo ao volante, com os efeitos por cima, e as suas luzes de giro e a tela do volante param de interrompê-la.

Dois passos:

1. No RaceRoom, desative o force feedback. O controle de intensidade não importa.
2. Na aba FFB, marque **Assumir o force feedback do RaceRoom**. ([O que isso faz](force-handover.md).)

O passo 1 também é o que libera as luzes de giro e a tela: com o force feedback desligado, o RaceRoom para de comandar as luzes do volante.

Abra o SimHub antes do RaceRoom. Se as luzes ou a tela não fizerem nada, essa é a causa mais comum.

## Acertando a intensidade

Dê umas duas voltas limpas. Quando o botão **Aplicar** ao lado de **Máximo do carro** na aba FFB mostrar um número, clique nele. Cada carro guarda o próprio número. Baixe um pouco o **Máximo do carro** para mais peso, suba para menos.

Para mudar isso sem abrir o painel, atribua **Força automática** e **Aumentar força de pico** e **Diminuir força de pico** a qualquer controle na aba Controles. ([O que dá para atribuir](bindings.md).)

## Com o volante parado

Esse caminho perde a resistência de estacionamento do RaceRoom, então o plugin acrescenta a sua: firme parado, sumindo conforme você ganha velocidade. Ajuste em **Atrito parado** na aba FFB, e marque ali **Mola parada** se também quiser uma puxada para o centro.

## Se o volante puxar para o lado errado

A opção **Invert FFB** do RaceRoom inverte a força que o plugin lê. Deixe ligada. Se o volante puxa para dentro das curvas em vez de centralizar, a causa é essa.

## Voltando atrás

Desmarque a caixa e ligue de novo o force feedback do RaceRoom. O RaceRoom volta para a captura USB, como antes.
