---
lang: pt
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Force feedback: mole, fraco ou mudo

Comece com **Executar o autoteste** na aba Configurações. Ele envia uma vibração de teste, informa o que está chegando ao volante e termina apontando o problema que mais está atrapalhando. O que você sente durante essa vibração diz em qual destes casos você está.

## Você sente os nossos efeitos, mas no jogo o volante fica mole

Isso aponta para o [USBPcap](usbpcap.md). Ele captura o force feedback do jogo no barramento USB. Quando ele não está capturando, a força do jogo nunca chega ao volante, e só os nossos efeitos chegam.

1. Rode o SimHub como administrador, usando a própria opção **Run as administrator** do SimHub em vez de clicar com o botão direito no exe, e depois reinicie o SimHub.
2. Reinicie o PC se o USBPcap acabou de ser instalado. O driver de captura dele é carregado na inicialização.
3. Feche o G HUB pela bandeja do sistema. Ele pode entrar em conflito com o plugin.
4. Confira se o force feedback do próprio jogo está ligado e se o jogo está com este volante selecionado.
5. Reconecte o volante, ou passe-o para uma porta USB 2.0 na traseira da placa-mãe em vez de um hub ou de uma porta do painel frontal.

Se a aba Configurações disser que o USBPcap não está instalado, o botão **Reinstalar** ao lado dele executa o instalador incluído.

## O volante está mole e o [FFB baseado em telemetria](telemetry-ffb.md) está ligado para este jogo

Então a força é construída por nós, e a matéria-prima é a telemetria. Se essa telemetria não chega ao plugin, não há nada para enviar, e o volante fica leve junto com os efeitos.

Quando a telemetria para de chegar ao plugin, a aba FFB avisa e oferece um botão **Configurar**. Aponte a telemetria do jogo para o plugin, ou desligue o FFB baseado em telemetria para esse jogo e deixe passar o force feedback do próprio jogo.

## Você não sente nada

Então o plugin não está controlando o volante.

1. Confira se o modo no topo do painel está em **Normal**, e não em Desligado ou Só Lightsync. O plugin cai sozinho para Só Lightsync quando um jogo transmite o próprio Trueforce ao lado dele; um pop-up e a linha âmbar abaixo do status avisam, e [Jogos com Trueforce nativo](native-trueforce.md) traz a solução.
2. Feche o G HUB por completo pela bandeja do sistema. Enquanto está aberto, ele pode entrar em conflito com o plugin.
3. Desconecte o volante e conecte de novo.
4. Num G923 de PlayStation, abra o G HUB uma vez para devolver o volante ao modo PC e depois feche-o de novo. Esse volante pode sair do modo PC depois de reiniciar ou reconectar.
5. Reinicie o SimHub e depois confira se o diagnóstico na aba Configurações diz que o volante foi detectado.

Se o volante responde mas tudo parece fraco, é outro problema: veja [Os efeitos parecem fracos](weak-effects.md).
