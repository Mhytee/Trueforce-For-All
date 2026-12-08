---
lang: pt
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# O TF4ALL CSP Bridge

O TF4ALL CSP Bridge é um pequeno script que roda dentro do Assetto Corsa e entrega o force feedback do jogo direto ao plugin. [Instalá-lo](assetto-corsa-setup.md) leva um clique.

## Por que um script é necessário

O Assetto Corsa não publica a força de direção final em nenhum lugar que o plugin consiga ler. O Custom Shaders Patch tem um lugar onde esse número existe: o slot de pós-processamento de FFB, que o CSP oferece a scripts que querem moldar a força no caminho até o volante.

O bridge fica nesse slot. Ele não molda nada. Ele lê a força no momento em que o jogo termina de mexer nela e a entrega ao plugin.

## O que você ganha

- **O volante fica exatamente como você ajustou.** A força que o bridge entrega é a final, depois do seu ganho no jogo e de cada ajuste de FFB do CSP, então o seu ajuste passa intacto.
- **As mudanças no Dynamic OLED e nos padrões de LED param de custar força.** Com o plugin carregando a força, o FFB do volante não corta quando escrevemos nos LEDs ou no Dynamic OLED. [Por quê](force-and-lights.md).
- **As suas luzes combinam com o carro.** O bridge também lê dos arquivos do carro os dados das luzes de troca: o giro em que cada luz acende, as cores que usa e a velocidade com que pisca no corte de giro.

## O que ele não faz

Ele não muda as configurações de force feedback do seu jogo, nem no jogo nem no CSP, e removê-lo deixa o Assetto Corsa exatamente como estava.

## Mantendo atualizado

O plugin traz o script e atualiza sozinho uma cópia instalada. Na primeira vez que você entrar no Assetto Corsa depois de uma atualização do CSP Bridge, o Assetto Corsa precisa ser reiniciado, porque o CSP só lê os scripts ao iniciar.
