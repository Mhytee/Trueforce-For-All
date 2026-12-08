---
lang: pt
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Jogos com Trueforce nativo

Alguns jogos já trazem Trueforce no PC. Neles, o plugin começa por padrão em **Só Lightsync**, em vez de brigar com o jogo pelo mesmo canal do volante.

Você pode assumir no lugar do jogo se preferir ajustar a sensação por conta própria em vez de aceitar o que ele deixa fixo: desligue o Trueforce do próprio jogo e depois coloque o modo no topo do painel em **Normal**.

> [!WARNING]
> Um controle em 0 não é desligado. Vários desses jogos mantêm a API do Trueforce ativa mesmo em zero. O plugin consegue ver esse fluxo na captura USB: se ele ainda estiver lá quando você escolher **Normal**, o plugin volta para Só Lightsync durante a sessão em vez de ficar chiando ao lado, e o painel de status avisa. Só uma chave de verdade ou uma configuração em arquivo libera o volante.

Onde existe uma chave de desligar de verdade:

- iRacing: `loadTrueForceAPI=0` no `app.ini` ([configuração completa](iracing-setup.md))
- Dirt Rally 2.0: uma chave de liga/desliga do Trueforce no jogo
- GRID (2019): uma chave de liga/desliga do Trueforce no jogo
- Automobilista 2: a opção de inicialização da Steam `disableTF`
- Le Mans Ultimate: **Vendor Specific Force Feedback** em Off, em Settings > Controls > Force Feedback ([configuração completa](lmu-setup.md))

Assetto Corsa Competizione, EVO e Rally oferecem um controle deslizante e nenhuma chave de desligar que alguém tenha encontrado, então o plugin fica fora do caminho neles. O Assetto Corsa comum nem é um desses jogos: ele não traz Trueforce, então o plugin funciona normalmente nele e lê a telemetria direto.

A tabela completa, incluindo os títulos que ninguém testou ainda, está no [README no GitHub](https://github.com/Mhytee/Trueforce-For-All#readme).
