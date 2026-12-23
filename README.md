# MoonGram

Скрипт, который делает из официального архива AyuGram Desktop личную версию со своим именем, значком, русскими текстами и тёмной темой.

**Это переделка чужой программы, а не самостоятельный мессенджер.** Основа: [AyuGram Desktop](https://github.com/AyuGram/AyuGramDesktop), который сделан на базе [Telegram Desktop](https://github.com/telegramdesktop/tdesktop). Авторство и права на них принадлежат их авторам. Проект не связан ни с Telegram, ни с AyuGram.

Готовой программы здесь нет, только скрипт и оформление.

## Сборка

1. Скачайте архив AyuGram Desktop для Windows с официальной страницы.
2. Выполните, указав путь к архиву:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -Source "C:\путь\к\AyuGram.zip"
```

Скрипт рассчитан на ту версию AyuGram, под которую написан. На других версиях часть замен может не сработать, он об этом предупредит.

## Лицензии

Палитра `src/night.palette` и тексты `src/lang` основаны на материалах Telegram Desktop и AyuGram, на них действуют лицензии этих проектов.