Alguns simuladores publicam a força de direção que calculam. Onde fazem isso, o plugin lê essa força e a leva ao volante pelo Trueforce, em vez de capturá-la da conexão USB. A sensação continua sendo a do próprio simulador, com os efeitos do plugin por cima.

Isso é o oposto do [FFB baseado em telemetria](guide:telemetry-ffb), em que o plugin constrói a força da direção sozinho. Os dois ficam na aba FFB, e a aba muda o texto de acordo com o jogo em que você está.

## Onde funciona

- **iRacing**, que continua publicando o torque de direção mesmo com o próprio force feedback desligado. [Configuração](guide:iracing-setup).
- **RaceRoom**, que publica a força de direção na telemetria. [Configuração](guide:raceroom-setup).
- **Le Mans Ultimate**, que publica o torque da coluna de direção na memória compartilhada. [Configuração](guide:lmu-setup).
- **Assetto Corsa**, pelo [TF4ALL CSP Bridge](guide:csp-bridge), que entrega a força final do jogo depois do seu ganho no jogo e de cada ajuste do CSP. [Configuração](guide:assetto-corsa-setup).

## Por que passar a força

Isso nos permite controlar as outras partes do volante. As luzes de giro e o Dynamic OLED dividem um único canal com a força do jogo, então usá-los normalmente a interrompe. Com o plugin carregando a força, não há nada para interromper. [Por quê](guide:force-and-lights).

## A configuração muda de simulador para simulador e não se transfere

No iRacing, **não** coloque a intensidade em 0: o plugin lê esse número e um 0 deixa você com o volante morto. Desligue o force feedback dele e deixe o número como está.

No RaceRoom, desative o force feedback. O controle de intensidade pode ficar onde está.

No Le Mans Ultimate, defina Vendor Specific Force Feedback como Off e deixe a intensidade onde está.

Siga o guia de configuração do próprio simulador em vez de reaproveitar configurações de outro.
