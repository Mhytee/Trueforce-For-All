---
lang: pt
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Isto muda ou substitui o meu force feedback normal?

Não, a menos que você peça. Por padrão, o force feedback do próprio volante chega exatamente como antes, com as suas configurações intactas, e os efeitos do plugin entram por cima dele.

A exceção é o **FFB baseado em telemetria**, que constrói de propósito a força da direção a partir da telemetria em vez de deixar passar a do jogo:

- Nos títulos **Forza** ele fica desligado até você ligar.
- No **Farming Simulator** ele funciona sozinho, porque a mola de centralização que ele substitui é tudo o que o jogo oferece.

No **iRacing**, e no **Assetto Corsa** com o TF4ALL CSP Bridge, a força é a do próprio simulador, entregue direto ao plugin e levada ao volante, então a sensação é exatamente a que você ajustou. **RaceRoom** e **Le Mans Ultimate** entregam a deles do mesmo jeito, mas o que publicam é a força antes do próprio ajuste de intensidade, então o peso é definido do lado do plugin. ([Como funciona a passagem](force-handover.md).)
