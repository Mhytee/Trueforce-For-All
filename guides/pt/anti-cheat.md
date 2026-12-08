---
lang: pt
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Isto é seguro com anti-cheat?

Sim. Em todos os simuladores que o TF4ALL suporta, o plugin roda inteiramente fora do jogo. Ele **nunca** injeta código, lê ou grava a memória do jogo, nem se conecta ao jogo de forma alguma.

O que ele faz no lugar disso:

- Conversa com o seu volante por USB.
- Lê a telemetria que o jogo já transmite, pelo SimHub, por memória compartilhada ou por UDP.
- Captura o áudio do jogo pelo próprio loopback do Windows.

Desligar o Trueforce nativo de um jogo, se você quiser, é feito editando um arquivo de configuração ou mudando uma opção antes de abrir o jogo. Nunca mexendo no jogo em execução.

A ponte do Assetto Corsa é um script do Custom Shaders Patch, carregado pelo CSP do mesmo jeito que os próprios ajustes de FFB dele. O plugin nunca mexe no processo do jogo, e o Assetto Corsa não tem anti-cheat.

O mod de telemetria do Farming Simulator funciona do mesmo jeito: um mod comum que você marca na própria lista de mods do jogo, enviando a física que o jogo não publica de outra forma. Nenhum dos dois é injetado pelo plugin: o jogo carrega o mod da lista de mods, o CSP carrega o script, e nada entra em um processo em execução.
