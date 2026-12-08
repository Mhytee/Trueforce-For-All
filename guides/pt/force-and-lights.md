---
lang: pt
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Onde as suas luzes de giro e a tela funcionam

As luzes de giro e a tela do seu volante funcionam em alguns jogos e em outros não, e às vezes o plugin nem mexe nelas. É isto que decide.

## Dividindo o volante com o jogo

O seu volante escuta em dois lugares. Force feedback, a barra de luzes e a tela chegam todos por uma conexão. O Trueforce chega pela sua própria.

Quando existe um valor de força na conexão do Trueforce, o volante dá preferência a ele e ignora qualquer força enviada pelo outro canal. O jogo continua enviando o próprio FFB e o volante continua recebendo, só que o ignora em favor do sinal do Trueforce.

Esse é todo o truque. O plugin lê o que o jogo está enviando, incorpora isso ao Trueforce, acrescenta os próprios efeitos por cima e nunca precisa brigar com o jogo pelo volante.

Esse método funciona em todos os jogos, desde que eles mesmos não estejam enviando sinal de Trueforce.

## Por que as luzes são a parte difícil

A força do jogo continua chegando ao volante, mesmo sendo ignorada. Se mandarmos um comando de luz ou de tela enquanto o volante está recebendo força, o force feedback corta por cerca de um segundo e meio.

O Trueforce ser a força preferida não ajuda aqui. O que importa é se a força do jogo ainda está chegando.

Então a questão não é se a nossa força está vencendo. É se essa conexão está em silêncio.

## Onde as suas luzes vão funcionar

Duas situações deixam essa conexão em silêncio, e são as duas em que o plugin comanda as suas luzes:

- **[FFB baseado em telemetria](telemetry-ffb.md)**, em que o plugin constrói a força e o jogo não envia nenhuma.
- **[Passagem da força](force-handover.md)**, em que o simulador entrega a força ao plugin em vez do volante. iRacing, RaceRoom, Le Mans Ultimate e Assetto Corsa pelo CSP Bridge.

Em qualquer outro caso, o plugin deixa as suas luzes como estão em vez de custar a sensação do carro. Definir um único padrão é diferente: é uma escrita só, e não um fluxo constante, então as cores de um carro ainda podem chegar num jogo em que as luzes de giro continuam apagadas. Os padrões precisam de um volante com barra programável: o G PRO e o RS50 têm, a barra do G923 tem um visual fixo.

## O que estamos explorando

Formas de chegar às luzes e à tela sem passar pela conexão ocupada, incluindo um driver próprio de roteamento USB e um dispositivo de volante intermediário. Nada está pronto para anunciar.
