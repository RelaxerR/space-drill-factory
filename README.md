# Space Drill Factory

Мобильная 3D-игра в портретной ориентации. Учёные на Энцеладе бурят ледяные слои, а роботы-пингвины автоматизируют добычу, чтобы открыть новый океан для настоящих пингвинов.

## Начало работы

Открыть корень репозитория в Unity Hub с редактором **6000.5.1f1**. После импорта открыть `Assets/SpaceDrillFactory/Scenes/Graybox.unity` и выбрать соотношение сторон 9:16 в Game. Проект использует Built-in Render Pipeline, uGUI и Unity Test Framework.

- [Техническая архитектура](docs/TechnicalArchitecture.md) описывает контракты и границы игровых систем.
- [Командная работа](docs/TeamWorkflow.md) описывает семь постоянных чатов и их ветки.
- [CI/CD и версии](docs/CI-CD.md) и [правила для агентов](AGENTS.md) определяют работу через защищённый main, тесты и релизы.
- [План до 27 декабря](docs/DevelopmentPlan.md) задаёт параллельные ветки и контрольные точки.
- [Бэклог](docs/ProjectBacklog.json) связывает карточки с работами фичелиста. Все 86 Issues привязаны к [GitHub Project](https://github.com/users/RelaxerR/projects/8).
- [Graybox](docs/Graybox.md) содержит размеры, узлы крепления, список префабов и команды проверки.
- [Баланс и расчёты](docs/Balance.md) описывает прогрессию, оборудование, переработку и контрольные сценарии. [Balance.csv](Assets/SpaceDrillFactory/Config/Balance.csv) содержит параметры прототипа для подключения к игровой модели.

Текущая сцена статическая. Функциональная сцена `Prototype.unity`, игровой код и мобильные сборки относятся к следующему этапу. Определения игровых и тестовых сборок уже импортированы, исходники будут добавлены по плану.

## Документация игры

[Vision](docs/Vision.md) · [Краткий Vision (PNG)](docs/Vision-one-page.png) · [GDD](docs/GDD.md) · [Feature List](docs/FeatureList.md)

## Graybox

[Локальный вид](docs/graybox/local.png) · [Кольцо из 100 точек](docs/graybox/overview.png) · [Берег океана](docs/graybox/ocean.png)

В редакторе команда **Tools → Space Drill Factory → Build and validate graybox** проверяет существующую сцену и создаёт недостающие ассеты.

[Публичная концепция игры](https://relaxerr.github.io/space-drill-factory/)
