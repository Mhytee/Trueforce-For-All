---
lang: pt
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Por que ele precisa do USBPcap, e isso é seguro?

O USBPcap é um driver de captura USB de código aberto, incluído no nosso instalador.

O plugin o usa para ler o tráfego de force feedback do próprio volante no barramento USB, para poder levar essa força ao fluxo do Trueforce. É isso que mantém o seu force feedback normal vivo enquanto o plugin comanda o volante. Sem ele, o volante fica mole no jogo e só sobram os efeitos do Trueforce.

Alguns simuladores entregam a força direto ao plugin e não precisam de captura para isso: iRacing, RaceRoom, Le Mans Ultimate e Assetto Corsa com o TF4ALL CSP Bridge.

A captura também fica de olho em um segundo fluxo de Trueforce no volante, e é assim que o plugin sabe que deve sair do caminho para [o Trueforce do próprio jogo](native-trueforce.md).

Ele lê o tráfego USB deste PC, e nada do que ele captura sai da máquina. Normalmente ele escuta apenas o seu volante. Em alguns volantes o plugin precisa ampliar a captura para o controlador USB inteiro e separar sozinho o tráfego do volante. A linha de status da passagem de FFB mostra **(whole-bus)** quando isso acontece. O USBPcap é muito usado fora deste projeto, e você pode desinstalá-lo separadamente quando quiser.

Se o volante ficou mole no jogo, o USBPcap costuma ser o motivo: [Force feedback: mole, fraco ou mudo](ffb-not-working.md) mostra o passo a passo.
