---
lang: pt
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Ajustar os efeitos

Cada efeito já vem ajustado, então talvez o ganho seja tudo o que você queira mexer. Passar por eles um de cada vez é como você aprende a sensação de cada um e encontra os poucos que quer mudar.

## Simples e Avançado

Uma chave, **Simples** ou **Avançado**, define quanto do plugin você vê; ela fica no topo das abas **Efeitos**, **FFB por telemetria** e **LIGHTSYNC & OLED**. Simples mostra as configurações que a maioria das pessoas muda, e Avançado mostra tudo. Uma instalação nova começa em Simples.

Na aba **Efeitos**, Simples mostra o liga/desliga de cada efeito e o ganho dele, que é tudo o que a maioria mexe. Avançado mostra também todos os controles abaixo.

Trocar de modo nunca muda a sensação do volante. Um controle que você não vê mantém o valor e continua valendo, então tudo o que foi ajustado no Avançado fica exatamente como estava.

## Um de cada vez

1. Na aba **Efeitos**, desligue tudo menos aquele em que você está trabalhando.
2. Dispare-o. A maioria dos efeitos tem um botão **Testar** ao lado; clique de novo para parar o teste. A maioria dos testes reproduz pelo efeito, com as suas configurações, um momento gravado na pista, então eles respondem ao seu ajuste. Dirigir ainda é o jeito mais fiel de sentir um efeito.
3. Mexa no **Ganho** dele até ficar onde você quer.
4. Desligue esse, ligue o próximo e repita.

No fim, ligue todos de novo.

## Os outros controles

O ganho é o volume de um efeito, e ele está no Simples. O resto está no **Avançado**:

- **Frequência** é o tom dele: grave parece peso e pancada, agudo parece textura e zumbido. É o que mais muda a sensação de um efeito, então é o primeiro a testar.
- **Forma de onda** é o caráter, e a maioria dos efeitos tem uma. Senoide é redonda e suave, Quadrada e Dente de serra têm arestas e arranham, Triangular fica entre elas, e Ruído é um revolver áspero sem tom definido.
- **Passa-baixa** corta as frequências altas, deixando o corpo do efeito.
- **Passa-alta** corta as frequências baixas.
- **Taxa de pulso** é a rapidez com que o pulso abre e fecha, e **Duração do pulso** é quanto de cada um é preenchido. Lento e curto é pontuado; rápido e cheio é um zumbido.
- **Duração** e **Amplitude**, nos efeitos que as têm, definem quanto um golpe isolado dura e com que força ele bate.

Para um chacoalho ou zumbido que aparece em todos os efeitos de uma vez, a correção fica num lugar só, e não em cada efeito: veja [Trueforce EQ](trueforce-eq.md).

## Pulso do motor

O pulso do motor é montado a partir da ordem de ignição do carro. Cada cilindro dispara no seu próprio ponto do ciclo do motor, então um V8 cross-plane galopa, um V-twin deixa a sua pausa e um rotativo zune reto.

Por isso, a primeira coisa a acertar é o layout do motor. Ele é definido no topo do plugin, nos **Dados do carro** do carro ativo, então acompanha o carro aonde você o levar. A maioria dos carros já chega conhecida. A lista vai de um monocilíndrico, passando por bicilíndricos paralelos a 180 e 360 graus, seis em linha, quatro em linha cross-plane, boxer, V6 de ignição uniforme e irregular, V4 incluindo o Twin Pulse da Panigale, V8 cross-plane e flat-plane, V10, V12, motores W e V-twins de três ângulos, até rotativos de até quatro rotores.

Além do ganho e da forma de onda, tudo no **Avançado**:

- **Tom** é calculado a partir do número de cilindros e do giro, então não precisa de ajuste. O controle desloca para cima ou para baixo se você quiser o motor mais agudo ou mais grave que na vida real.
- **Corpo nos graves** acrescenta uma camada que ajuda o ronco grave a continuar presente em giro alto.
- **Reforço em giro alto** aumenta o ganho conforme o giro sobe, a partir da metade, para o topo da faixa bater tão forte quanto a base.
- **Carros elétricos** recebem um zumbido abafado ou silêncio. Os elétricos de verdade não são silenciosos e muitos emitem som sintético, então o zumbido é a escolha usual.

## O zumbido no corte de giro

O zumbido dispara quando você entra no corte de giro, então ele só é tão certo quanto o corte de giro. Se chegar cedo ou tarde, o corte de giro do carro é definido nos mesmos **Dados do carro** que o layout do motor.

**Deslocamento do corte**, no **Avançado**, é a preferência por cima disso. Negativo faz o zumbido disparar antes do corte de giro, como aviso antecipado de troca, positivo depois, e 0 fica exatamente nele.

## Presets e compartilhamento

**★ Salvar**, no topo do painel, grava o seu ajuste no preset de jogo ativo, e **Salvar como novo…** o guarda com um nome próprio. A linha do carro ao lado faz o mesmo para o carro em que você está, então um carro pode ter a própria sensação sem mexer no preset do jogo.

O botão de compartilhar ao lado oferece um preset à comunidade, e a aba **Presets** é onde você navega pelo que outras pessoas compartilharam. Os seus próprios presets também ficam lá, prontos para serem renomeados, duplicados, definidos como padrão de um jogo ou levados para um arquivo e trazidos de um.
