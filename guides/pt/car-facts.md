---
lang: pt
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Dados do carro

Os dados do carro são o que é verdade sobre o carro que você está dirigindo: o nome, o layout do motor, onde começa o corte de giro. Eles pertencem ao carro, e não a um preset, e ficam no topo do plugin.

Três coisas os leem. O **Pulso do motor** monta a ordem de ignição a partir do layout, o **Zumbido no corte de giro** dispara quando você entra no corte de giro e as suas **Luzes de giro** acendem até ele.

## De onde vêm os números

Alguns jogos informam esses detalhes ao plugin por conta própria. Para os que não informam, o plugin traz a própria lista de carros. O que ainda faltar pode vir do que outras pessoas preencheram, e se nada tiver resposta, o plugin estima a partir do giro que vê o carro usar.

A linha ao lado de um valor diz de onde ele veio: do jogo, da comunidade ou de uma estimativa. Um valor que você mesmo definiu não leva rótulo, porque você já sabe.

## O que você pode definir

- **Nome do carro.** Para carros que o jogo nomeia mal ou não nomeia.
- **Motor.** O layout, de um monocilíndrico a um rotativo de quatro rotores. Auto escolhe a opção usual para o número de cilindros.
- **Corte de giro.** Onde o conta-giros fica vermelho e você trocaria para cima. **Definir** salva.
- **Cortes de giro por marcha.** Para carros que querem o aviso de troca em outro ponto em certas marchas. O editor aparece quando o plugin está em **Avançado**, com a chave no topo da aba **Efeitos** ([como funciona](tuning-effects.md)), e um carro que já tem valores por marcha salvos o mostra também no Simples.

Dirija o carro um pouco primeiro. O plugin identifica o motor pela telemetria e prende a sua resposta a esse motor, então um carro que vem em várias versões mantém os próprios dados para cada uma.

## Preencher ajuda todo mundo

Definir um valor o oferece à comunidade, e a próxima pessoa a dirigir esse carro o recebe sem esforço. Foi daí que vieram as respostas da comunidade desde o começo. Com os recursos da comunidade desligados, ele fica no seu PC.
