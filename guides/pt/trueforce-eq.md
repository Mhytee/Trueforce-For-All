---
lang: pt
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Trueforce EQ

Algumas frequências fazem o rig chacoalhar, um botão zumbir ou um suporte vibrar, e outras o seu volante mal reproduz. O Trueforce EQ corta ou realça a vibração do plugin nas frequências que você escolher, em todos os efeitos de uma vez.

## Onde fica

Na aba **Efeitos**, mude para **Avançado** e abra **Trueforce EQ** abaixo de **Ganho principal**.

É uma única curva para o seu volante e o seu rig, e não parte de um preset, então ela acompanha você em todo jogo e todo carro. Ela molda só a vibração do plugin; o force feedback do próprio jogo não é tocado. Ela começa em **Graves limpos** (veja Presets abaixo). Escolha **Plano** para nenhuma mudança.

## Domando um chacoalho

1. Dirija, ou clique em **Testar** num efeito que provoque o chacoalho.
2. Observe o gráfico. As barras azuis são o que o volante está recebendo agora, e a linha clara é o que ele receberia sem EQ. Um chacoalho geralmente aparece como uma barra mais alta que as vizinhas.
3. Dê um duplo clique no gráfico nesse ponto para adicionar um ponto ali, ou clique em **Adicionar banda**.
4. Arraste o ponto para baixo até o chacoalho parar. Use a roda do mouse sobre ele para mudar a largura: estreito tira o chacoalho e deixa o resto da sensação em paz.
5. Dirija de novo. Se o efeito agora parecer magro, o corte está largo ou fundo demais.

Realçar funciona do mesmo jeito, arrastando para cima, para uma faixa que o seu volante reproduz fraca. Vá com calma: um realce grande pode acordar um chacoalho que não existia antes.

## Os tipos de ponto

- **Bell** realça ou corta em torno de uma frequência. A maioria das correções é uma bell.
- **Shelf de graves** e **Shelf de agudos** sobem ou baixam tudo abaixo ou acima de um ponto.
- **Corte de graves** e **Corte de agudos** removem tudo abaixo ou acima de um ponto. Um corte estacionado na borda do gráfico fica desligado até você arrastá-lo para dentro. **Inclinação** define quão íngreme é a queda.

A tabela abaixo do gráfico lista cada ponto com os números dele, se você preferir digitar em vez de arrastar. Cada um pode ser desligado ali sem perder os valores.

## Presets

A lista acima do gráfico começa com **Plano** e **Graves limpos**. Plano é nenhuma mudança. Graves limpos aperta a parte baixa: tira o ronco grave demais para ser sentido, corta a banda embolada em torno de 200 Hz e traz para frente a textura acima dela.

**Salvar…** guarda a sua própria curva na lista, depois das que vêm no plugin. Mude um preset e ele aparece como editado até você salvá-lo ou escolhê-lo de novo.

## Teclas

As setas movem o ponto selecionado, com Shift em passos maiores. Alt e arrastar muda a largura de uma bell. Delete ou clique com o botão direito remove um ponto, e Ctrl+Z ou **↶** desfaz.

Desmarque **Trueforce EQ** para ignorá-lo. A curva fica guardada para quando você ligá-lo de novo.
