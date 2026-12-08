---
lang: ru
---
<!-- Generated from src/TrueforceForAll.Plugin/Guides by scripts/gen_public_guides.py. Edit the source, not this file. -->

# Игры со встроенным Trueforce

Несколько игр сами поддерживают Trueforce на ПК. В них плагин по умолчанию работает в режиме **Только Lightsync**, а не воюет с игрой за один и тот же канал руля.

Вы можете забрать управление у игры, если хотите сами настроить ощущения, а не мириться с тем, что в ней зашито: выключите собственный Trueforce игры, а затем переключите режим наверху панели на **Обычный**.

> [!WARNING]
> Ползунок на 0 не означает «выключено». Некоторые из этих игр держат Trueforce API активным даже на нуле. Плагин видит этот поток в захвате USB: если он всё ещё есть, когда вы выбираете **Обычный**, плагин на время сеанса возвращается в «Только Lightsync», а не гудит рядом с ним, и панель статуса сообщает об этом. Отдать руль может только настоящий выключатель или параметр в конфигурации.

Где есть настоящий выключатель:

- iRacing: `loadTrueForceAPI=0` в `app.ini` ([полная настройка](iracing-setup.md))
- Dirt Rally 2.0: переключатель Trueforce в игре
- GRID (2019): переключатель Trueforce в игре
- Automobilista 2: параметр запуска Steam `disableTF`
- Le Mans Ultimate: **Vendor Specific Force Feedback** в положение Off, в Settings > Controls > Force Feedback ([полная настройка](lmu-setup.md))

В Assetto Corsa Competizione, EVO и Rally есть ползунок, а выключателя пока никто не нашёл, поэтому плагин в них не вмешивается. Обычная Assetto Corsa вообще не из этих игр: в ней нет Trueforce, поэтому плагин работает там как обычно и читает её телеметрию напрямую.

Полная таблица, включая игры, которые ещё никто не проверял, есть в [README на GitHub](https://github.com/Mhytee/Trueforce-For-All#readme).
