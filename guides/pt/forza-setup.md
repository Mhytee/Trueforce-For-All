---
lang: pt
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Forza

O Forza envia a telemetria para **um lugar só**. Para o plugin fazer o melhor trabalho, esse lugar tem que ser o plugin, e não o SimHub.

Apontada direto para o plugin, a telemetria traz uma textura de pista mais fina, a sensação no ar e o suficiente para o [FFB baseado em telemetria](telemetry-ffb.md) funcionar. Pelo SimHub o plugin ainda funciona, com menos material para construir.

## Aponte o Forza para o plugin

1. No Forza, abra **Settings**, depois **HUD and Gameplay**, e encontre **UDP Race Telemetry**.
2. Ligue **Data Out** (ON).
3. Defina **DATA OUT IP ADDRESS** como `127.0.0.1`.
4. Defina **DATA OUT IP PORT** com o mesmo valor da caixa **Porta** nas configurações de telemetria UDP do plugin, na aba Configurações. É `5300`, a menos que você tenha mudado.

Quando funcionar, a linha **Status** começa a contar pacotes. Se ficar em zero, abra **Não está recebendo pacotes?** para ver as soluções em ordem.
