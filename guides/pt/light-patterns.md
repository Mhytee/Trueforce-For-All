---
lang: pt
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Padrões de luz

## Criando e mudando padrões

Na aba **LIGHTSYNC & OLED**, **Editar** e **Novo** ficam ao lado do seletor de padrões. Qualquer um deles abre o **Editor de padrões** logo abaixo, e fechar o cabeçalho dele o guarda de novo. As quatro varreduras que já vêm no volante não podem ser mudadas, então **Editar** numa delas abre uma cópia sua que preenche do mesmo jeito.

## Os seus cinco primeiros padrões ficam salvos no próprio volante

Mova um padrão para os cinco primeiros, reordene-os ou edite um que já esteja lá, e o volante é atualizado para combinar. Os padrões ficam no volante com o SimHub fechado e em outros jogos. Se o volante tiver um padrão que a sua lista não tem, como um mudado no G HUB, ele é acrescentado à sua lista naquela posição em vez de ser sobrescrito.

## O resto da biblioteca precisa do SimHub aberto

O volante sozinho guarda só cinco padrões. Para percorrer a biblioteca estendida, atribua **Padrão de giro seguinte** a qualquer controle que o SimHub enxergue; a atribuição fica na aba Controles junto com [tudo o que vale a pena atribuir](bindings.md). Sem atribuição, a biblioteca funciona do mesmo jeito. Você só troca os padrões pelo painel.

## O volante pode combinar automaticamente com o carro que você está dirigindo

Marque **Combinar o meu volante com o carro que estou dirigindo** e, nos carros cobertos, o seu volante assume as cores e a direção de preenchimento do carro real quando você entra nele. Um carro sem registro mantém o padrão que você escolheu. [De onde vêm os dados e o que mais eles definem](lovely-car-data.md).

## Acertando as cores no aro

As três cores dentro de um LED não têm o mesmo brilho, então uma cor que parece certa na tela pode chegar ao aro parecendo outra coisa. O plugin corrige isso com a seção Ajuste de cor, no modo Avançado. Ela já vem ajustada, mas pode ser ajustada à mão para o seu volante. Ela funciona escurecendo canais de cor em vez de reforçá-los, então a precisão custa um pouco de brilho.

## Ajustando para o seu volante

A seção Ajuste de cor tem os botões **Mostrar amarelo** e **Mostrar branco**, que acendem os dez LEDs nas duas cores que denunciam um tom mais cedo. Julgue no aro, e não na tela, e mexa poucos por cento de cada vez.

1. Clique em **Mostrar amarelo**. Parece verde ou cor de limão? Baixe o controle **Verde** até parecer amarelo.
2. Clique em **Mostrar branco**. Segure uma folha de papel ao lado do aro e compare.
3. O branco parece azulado ou ciano? Baixe o controle **Azul**.
4. O branco parece rosado ou quente? Baixe o controle **Vermelho**. Se isso deixar outro canal como o mais alto, tudo bem; só muda quais cores pagam pela correção.
5. Confira de novo depois de cada mudança. Um canal só um pouco forte demais precisa de uma mudança pequena, e é fácil passar do ponto para o tom oposto.

Para desligar a correção, deixe os três controles no mesmo nível. Para voltar ao ajuste com que o plugin vem, use **Restaurar** em vez de arrastá-los para 100%: um valor que você define à mão fica lembrado como sua escolha deliberada, e 100% é uma escolha como qualquer outra.

## Cada padrão escolhe se o ajuste se aplica

- **Ligado.** Para cores que você escolheu na tela, para chegarem ao volante com a aparência que têm aqui.
- **Desligado.** Para um padrão que você tirou do volante, ou ajustou a olho no aro. Esses já levam em conta o equilíbrio de cor do volante, e ajustá-los duas vezes os mudaria.
