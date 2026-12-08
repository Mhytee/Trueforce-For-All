---
lang: pt
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# iRacing

Isto liga os efeitos do plugin, as luzes de giro e a tela do volante no iRacing. A força continua sendo a do iRacing: o simulador segue calculando, e o plugin a entrega ao volante.

Até ser configurado, o plugin fica em **Só Lightsync** no iRacing e deixa o simulador em paz. Num volante cujas luzes aceitam um padrão, ele ainda define esse padrão de acordo com o carro em que você está. Quatro passos, uma única vez:

1. Com o iRacing fechado, abra `Documents\iRacing\app.ini` e defina `loadTrueForceAPI=0`.
2. Abra o iRacing e deixe o force feedback dele **desligado** nas opções. Deixe o número de intensidade onde está: o plugin lê esse número e escala as forças do simulador por ele, então um 0 ali deixa você com o volante morto.
3. Defina o modo no topo do painel como **Normal**.
4. Na aba FFB, marque **Assumir o force feedback do iRacing**. ([O que isso faz](force-handover.md).)

Se o volante continuar quieto depois disso, uma das duas chaves do iRacing (passos 1 e 2) ainda está ligada.

A mesma aba também traz, para o iRacing, um soft lock no limite de esterço do carro e a suavização do impacto nas zebras, ambos ligados por padrão, cada um com a sua própria intensidade.

## Usando o MAIRA

Rodar o MAIRA e o TF4ALL ao mesmo tempo não é suportado. Feche o MAIRA e depois coloque o modo em **Normal** quando estiver pronto.

Fazer os dois funcionarem juntos exige mudanças do lado do MAIRA. Oferecemos essas mudanças ao autor do MAIRA e estamos esperando resposta.
