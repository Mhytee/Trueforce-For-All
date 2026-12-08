---
lang: pt
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Preciso pagar pelo SimHub?

Não. O SimHub é gratuito, e o plugin funciona sem licença.

O que uma licença muda é a **taxa de telemetria**. Nos jogos que o plugin não lê diretamente, os números chegam pelo SimHub, e sem licença esse fluxo roda a 10 Hz. Todo efeito é construído a partir desses números, então a 10 Hz eles chegam em degraus visíveis e a sensação fica grosseira. Uma licença sobe isso para 60 Hz, um salto grande.

Assetto Corsa, os títulos Forza e Farming Simulator podem ser lidos diretamente pelo plugin, na taxa deles, e a licença não faz diferença para esses. Dois deles precisam ser configurados antes:

- O Forza só envia a telemetria depois que [o Data Out está ligado e apontado para o plugin](forza-setup.md). Até lá, o plugin usa o fluxo do SimHub, com a taxa da licença e tudo.
- O Farming Simulator precisa do [mod TF4ALL Enhanced Telemetry](farming-sim.md) instalado, pelo mesmo motivo.

O Assetto Corsa não precisa de nada para isso: ele é lido diretamente assim que o jogo inicia.

O iRacing fica no meio. A força de direção que ele entrega chega ao plugin a partir do torque que o próprio simulador publica, então a passagem e os efeitos por cima funcionam de qualquer jeito. O resto dos números ainda chega pelo SimHub, então uma licença os melhora exatamente como em qualquer outro lugar. O mesmo vale para o RaceRoom e o Le Mans Ultimate.
