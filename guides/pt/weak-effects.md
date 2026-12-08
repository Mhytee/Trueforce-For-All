---
lang: pt
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Os efeitos parecem fracos

O dial do volante para de fazer qualquer coisa enquanto o plugin está comandando o Trueforce. Quando assumimos esse fluxo, o ajuste de intensidade do próprio volante fica fora do circuito, então aumentar não muda nada e diminuir também não.

Toda a intensidade é definida no plugin, e ela pode ser atribuída a qualquer controle, para você nunca precisar abrir o painel para isso: veja [o que dá para atribuir](bindings.md).

No próprio painel:

- Primeiro o **Ganho principal**, porque ele levanta tudo de uma vez.
- Depois o **ganho de cada efeito** que você quer mais forte.

O G923 tem transmissão por engrenagens e é naturalmente mais silencioso que o G PRO e o RS50, então costuma precisar de mais ganho que eles.

Se ainda parecer sem vida com o Ganho principal alto, o problema talvez nem seja o ganho: veja [Force feedback: mole, fraco ou mudo](ffb-not-working.md) para o caso em que a força do próprio jogo está faltando, e não apenas baixa.
