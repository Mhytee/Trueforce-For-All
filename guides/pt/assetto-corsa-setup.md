---
lang: pt
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Assetto Corsa

O Assetto Corsa pode entregar ao plugin o próprio force feedback. O volante fica exatamente como você ajustou, e as mudanças no Dynamic OLED e nos padrões LIGHTSYNC continuam funcionando sem cortar a força. Isso precisa do Custom Shaders Patch (CSP) e de um pequeno script, o TF4ALL CSP Bridge, que o plugin instala para você. ([O que é o bridge](csp-bridge.md).)

## Instalando

Abra Configurações, encontre a seção **Mods de jogo** e clique em **Instalar** no TF4ALL CSP Bridge. O plugin também oferece a instalação na primeira vez que vê o Assetto Corsa, e o guia da Ajuda tem o mesmo botão. Qualquer um deles faz a mesma coisa:

1. Encontra a sua instalação do Assetto Corsa.
2. Copia o script do bridge para `Assetto Corsa\extension\lua\ffb-postprocess\tf4all`.
3. Seleciona o script nas FFB Tweaks do CSP.

Feche o Content Manager antes. Ele guarda a própria cópia da página FFB Tweaks e a escreve de volta por cima de mudanças externas, então o plugin se recusa a instalar ou remover o script enquanto o Content Manager está aberto; feche-o e clique em **Tentar de novo**.

Depois reinicie o Assetto Corsa uma vez, já que o CSP só lê os scripts ao iniciar. Daí em diante é automático: sempre que o script estiver instalado, o plugin usa a força do próprio jogo, e quando não estiver, volta para a captura USB.

Deixe o ganho de force feedback do jogo onde você gosta. O plugin lê a força final do jogo (depois do seu ganho e de cada ajuste de FFB do CSP), então o seu ajuste passa intacto. Use o FFBClip ou o seu próprio julgamento para definir um ganho que preencha a faixa sem clipping.

## Se a instalação disser que já há um script selecionado

O CSP permite só um script de pós-processamento de FFB por vez. Se você já tem um selecionado e ligado em FFB Tweaks, a instalação para e deixa a sua configuração como está (um script selecionado mas desligado não conta). Você tem duas opções:

- **Manter o seu script.** O plugin continua funcionando pelo caminho USB normal, então o seu force feedback está bem. Você só não terá os benefícios do OLED e da troca de padrões no Assetto Corsa.
- **Trocar para o bridge.** No Content Manager, abra Settings, Custom Shaders Patch, FFB Tweaks e escolha `tf4all` como script de pós-processamento adicional (ou desligue o que já existe), depois clique em **Instalar** de novo.

Os próprios ajustes de FFB do CSP (efeito de subesterço, amortecedores, zebras e o resto) não são um script de pós-processamento. Eles continuam funcionando de qualquer jeito, porque o plugin lê a força depois de eles serem aplicados.

## Removendo

**Remover** na seção Mods de jogo apaga o script do Assetto Corsa e o desmarca nas FFB Tweaks do CSP. O seu force feedback continua funcionando pela captura USB. O script deixa de carregar na próxima vez que o jogo iniciar.

## Instalação manual

Se o plugin não encontrar a sua instalação do Assetto Corsa (por exemplo, uma cópia que não é da Steam), instale o script à mão:

1. Baixe a pasta `tf4all` do [projeto no GitHub](https://github.com/Mhytee/Trueforce-For-All), em `gamemods/AssettoCorsaCsp`, e copie para `Assetto Corsa\extension\lua\ffb-postprocess`.
2. No Content Manager, abra Settings, Custom Shaders Patch, FFB Tweaks e selecione `tf4all` como script de pós-processamento adicional.
3. Comece uma sessão e dirija.
