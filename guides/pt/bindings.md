---
lang: pt
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Atribuições

Quase tudo o que você abriria este painel para mudar pode ser colocado num controle e mudado enquanto você dirige. As atribuições ficam na aba **Controles**.

Qualquer coisa que o SimHub enxergue funciona: um botão do volante, uma button box, uma tecla, um gamepad, um Stream Deck. Clique num campo dessa aba, aperte o controle que quiser e a atribuição está feita. As atribuições ficam guardadas no SimHub, e não no seu preset, então elas acompanham você entre carros e jogos em vez de mudarem sem você perceber.

## A intensidade, que o dial do volante não ajusta mais

O dial do Trueforce no volante para de fazer qualquer coisa enquanto o plugin comanda o volante, então **Aumentar ganho principal** e **Diminuir ganho principal** são o jeito de mudar a intensidade depois que você está andando. ([Por que o dial fica quieto](weak-effects.md).)

**Passo por toque** define quanto cada toque muda o valor. O ganho principal fica limitado entre 0 e 2.

## Percorrendo a biblioteca de luzes

O seu volante guarda cinco padrões e a biblioteca quantos você quiser, então **Padrão de giro seguinte** (e anterior) é o que percorre o resto no meio da sessão. Sem atribuição você ainda pode trocar o padrão, mas só por este painel, que não é onde você está quando importa. ([A biblioteca e como ela troca](light-patterns.md).)

## O resto da lista

- **Aumentar / diminuir FFB de telemetria.** A intensidade da força que o plugin constrói sozinho, nos jogos em que ele faz isso. ([O que é isso](telemetry-ffb.md).)
- **Força automática.** Roda pelo aro a calibração de força automática do jogo atual: no iRacing e no Le Mans Ultimate ela define a força máxima a partir do pico aprendido, no RaceRoom define o máximo do carro a partir do pico que viu aquele carro atingir, e no Forza reinicia o aprendizado da intensidade automática para a intensidade se reequilibrar para o carro. Um toque, sem ir às configurações.
- **OLED do volante seguinte / anterior.** Passa pelas páginas da tela do volante.
- **Aba do dash seguinte / anterior.** Passa pelas abas do dash no celular, para ele ser comandado por um botão em vez de você esticar a mão.
- **Aumentar / diminuir força de pico.** A força de fundo de escala no iRacing e no Le Mans Ultimate: aumente se o volante estiver fazendo clipping, diminua se o carro parecer fraco. No RaceRoom o mesmo par mexe no máximo do carro, que funciona ao contrário, então aumentar faz o carro pesar mais no volante e diminuir o deixa mais leve. ([configuração do iRacing](iracing-setup.md), [configuração do Le Mans Ultimate](lmu-setup.md), [configuração do RaceRoom](raceroom-setup.md).)

Cada um deles também aparece na própria lista Controls and events do SimHub, em Trueforce For All, se você preferir atribuir por lá.
