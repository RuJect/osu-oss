# osu!oss website

Сайт на Astro, TypeScript и Starlight. Для локального запуска нужны Node.js 24, npm, curl и доступ к Forgejo и GitHub. В `nix develop` нужные Node.js 24, npm и curl уже установлены.

```sh
cd site
npm ci
npm run dev
```

Команды dev и build автоматически запускают scripts/sync.ts. Скрипт рекурсивно загружает Markdown из docs ветки master на git.ruject.fun/RuJect/osu-oss, формирует заголовки Starlight и переписывает ссылки. Сгенерированные файлы в src/content/docs/wiki и src/nightly.json заменяются при обновлении. Правьте статьи в исходном репозитории. Для повторной сборки с уже скачанными данными используйте npx astro build с тем же BASE.

Проверить форматирование можно командой `npm run format:check`, применить Prettier — `npm run format`.

Главная выбирает последний опубликованный тег nightly среди 30 последних релизов GitHub RuJect/osu-oss. При открытии страницы браузер обновляет ссылки через публичный API. Если нужного файла нет или архитектура Mac неизвестна, доступен ручной выбор. Имена установщиков задаются в src/releases.ts.

## GitHub Pages

Сайт лежит в каталоге `site` основного репозитория. Публикацией управляет workflow `.github/workflows/pages.yml` в ветке `master`. В GitHub repository Settings → Pages → Source выберите GitHub Actions. Workflow запускается при push в `master` с изменениями в `site/`, `docs/` или самом workflow, раз в 6 часов по UTC и вручную. Задание build определяет адрес Pages, собирает `site/dist` и сохраняет артефакт. Задание deploy публикует его после успешной сборки.

Для проверки сайта в подпапке выполните обе команды из каталога `site` с одним и тем же путём.

```sh
BASE=/osu-oss-site/ SITE=https://example.github.io npm run build
BASE=/osu-oss-site/ npm run preview
```

## Оформление

Оригиналы баннеров и логотипов взяты из [assets/osu-oss](https://git.ruject.fun/RuJect/osu-oss/src/branch/master/assets/osu-oss). SVG логотипа для Starlight хранится в src/logo.svg, остальные файлы в public/brand. При обновлении вики они не меняются.

При оформлении использован [Unslop](https://github.com/heydamir/unslop) — Damir Sokolovsky, CC BY 4.0.
