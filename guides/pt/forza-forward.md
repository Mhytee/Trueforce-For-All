---
lang: pt
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Encaminhar a telemetria do Forza para o SimHub

## Mantendo o SimHub funcionando também

Como o Forza só envia para um lugar, apontá-lo para o plugin faz a telemetria parar de chegar ao SimHub. Painéis, bass shakers do ShakeIt, tudo o que o SimHub comanda com a telemetria do Forza fica em silêncio.

O encaminhamento devolve isso. O plugin repassa cada pacote que recebe direto para o SimHub, então você fica com o fluxo direto **e** com tudo o que o SimHub fazia antes.

Uma coisa não é cópia exata. O Forza zera os pacotes durante replays, rebobinadas e piscadas de menu, e o SimHub entende isso como o jogo desconectando: os painéis reiniciam e o ShakeIt se reconstrói no meio da sessão. Por isso, em lacunas de menos de quinze segundos, o plugin mantém os últimos dados conhecidos do carro e do motor na cópia encaminhada, e o SimHub segue como se nada tivesse acontecido.

1. No SimHub, clique em **Home** no topo da barra lateral esquerda. Ele deve mostrar o Forza como o jogo ativo; se não mostrar, clique em **Change game**. Abra **Game config** e anote a porta UDP que aparece, muitas vezes `8000`. Só leia, não mude nada.
2. Marque **Também encaminhar para o SimHub** nas configurações de telemetria UDP do plugin, defina o host de encaminhamento como `127.0.0.1` e a porta de encaminhamento como esse número.
3. Dirija um pouco e observe a linha **Encaminhados**. Quando ela começar a contar pacotes, os painéis e shakers do SimHub estão de volta.

Deixe o encaminhamento desligado se você não usa o SimHub para nada no Forza.
