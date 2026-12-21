# CI/CD и версия игры

## Правила

Источник версии — `bundleVersion` в `ProjectSettings/ProjectSettings.asset`. Первый релиз — **0.0.1**. Семантическая версия вычисляется от актуального main.

| Тип PR | Метка | Пример |
|---|---|---|
| Обычная задача, исправление, небольшая функция | Нет метки или `version:patch` | 0.0.1 → 0.0.2 |
| Согласованный крупный набор функций | `version:minor` | 0.0.9 → 0.1.0 |
| Первый полноценный выпуск или следующая крупная версия | `version:major` по решению владельца | 0.9.4 → 1.0.0 |

Допустима только одна версия-метка. До 1.0.0 релизы отмечаются как prerelease. Android versionCode и iOS CFBundleVersion задаются отдельным номером `run_number × 100 + run_attempt` из workflow выпуска. Он меняется при повторной попытке, версия продукта сохраняется.

## Работа через PR

1. Специалисты работают в ветках от integration и открывают PR в integration, указывая карточки и критерии. Только Unity-интегратор создаёт release-ветку от integration и открывает итоговый PR в main. Формат имён веток и роли описаны в [TeamWorkflow](TeamWorkflow.md).
2. [PR version](../.github/workflows/pr-version.yml) работает в два этапа. Скрипт берётся из защищённой integration, кандидат читается через API как данные. Запись разрешена только в свою ветку формата `release/<номер>-<два-три-слова>`. GitHub [блокирует pull_request_target в публичных репозиториях](https://docs.github.com/en/actions/reference/security/securely-using-pull_request_target#default-policy-for-pull_request_target), поэтому используются события `push` и `pull_request`.
   - При первой отправке новой ветки от актуальной integration задача `prepare` вычисляет patch от main и меняет только `bundleVersion`. Дождаться завершения задачи, выполнить `git pull --ff-only` и открыть черновой PR в main. Так событие открытия запустит обязательный CI уже на коммите с версией.
   - Для другого типа выпуска поставить одну согласованную метку на черновике. Задача `bump` пересчитывает версию от main при смене метки. После обновления ветки перевести черновик в ready. Повторное событие с той же версией не создаёт коммит. Обычный patch не требует меток.
   - Если PR открыли до завершения подготовки или сменили метку уже после ready, проверить последний коммит. GitHub может [запросить одобрение запуска после изменения PR ботом](https://docs.github.com/en/actions/how-tos/write-workflows/choose-when-workflows-run/trigger-a-workflow#triggering-a-workflow-from-a-workflow). После проверки изменений использовать штатное одобрение GitHub. Отдельный `workflow_dispatch` запускает диагностику и [не заменяет обязательный статус PR](https://docs.github.com/en/pull-requests/how-tos/merge-and-close-pull-requests/troubleshooting-required-status-checks#checks-from-some-workflow-jobs-are-not-evaluated).
3. [Unity CI](../.github/workflows/unity-ci.yml) запускается для PR в integration и main, проверяет имена веток и ожидаемую версию, тестирует её расчёт и запускает EditMode и PlayMode на Ubuntu с Unity 6000.5.1f1. Отчёты сохраняются в артефактах. Обязательная проверка называется **Unity CI Required**.
4. Защита main и integration действует и на владельца. Требуются PR, актуальный main и успешная обязательная проверка. Force-push и удаление main запрещены. Для одного разработчика число обязательных одобрений установлено в ноль.
5. Если целевая ветка изменилась, обновить текущую ветку, разрешить конфликты, дождаться полного CI. После выпуска интегратор возвращает main в integration через отдельный unity PR с меткой sync:main. Для fork PR владелец должен перенести изменения в доверенную ветку и проверить их. GitHub не передаёт секреты внешним PR. Переход в main разрешён после реальной проверки.
6. Идентичность релиза подтверждается merge SHA, тегом версии, подписанным APK и контрольной суммой. Не закрывать карточку проверки при отказе сборки.

Локально проверить вычисление версии:

```sh
python3 -m unittest discover -s .github/scripts -p 'test_*.py'
```

Первое слияние уже содержит 0.0.1. Для ручного исправления на своей ветке используется `python3 .github/scripts/version.py local --base 0.0.1`, при необходимости с `--label version:minor`. Всегда предварительно сверить актуальную версию main.

## Выпуск мобильных сборок

[Mobile release](../.github/workflows/mobile-release.yml) запускается на каждом push в main, который возможен через принятый PR. Ручной повтор разрешён только на main.

- Android собирается GameCI в signed APK, затем в GitHub Releases публикуются пакет и SHA256SUMS. Новые версии получают тег `vX.Y.Z`. Используется один постоянный ключ подписи для обновления установленных APK. Google Play production не запускается этой автоматизацией.
- iOS экспортируется GameCI в Xcode-проект, артефакт передаётся на macOS runner, подписывается Apple Distribution и загружается в TestFlight через Fastlane. App Store production не запускается. Факт успешной загрузки отличается от завершения обработки сборки в App Store Connect.
- Оба направления используют одну и ту же версию исходников. Ошибка iOS не отменяет успешно опубликованный Android-релиз. При сбое проверить этап, исправить причину и повторить. Не создавать фиктивные релизы без пакета.
- В GitHub Release остаётся уже опубликованный APK данной версии. Повтор запуска проверяет тег и не перезаписывает существующий релиз.

## Подключение секретов

Android-ключ создан отдельно для этой игры с явного разрешения владельца. Четыре Android Actions Secrets настроены. UNITY_LICENSE, UNITY_EMAIL и UNITY_PASSWORD добавлены. Для подписи и загрузки iOS нужно отдельно настроить окружение `testflight` по инструкции ниже. Значения секретов не помещать в файлы репозитория, чаты или логи.

### Unity

| Секрет | Назначение |
|---|---|
| `UNITY_EMAIL` | Unity account |
| `UNITY_PASSWORD` | Доступ для активации |
| `UNITY_LICENSE` | GameCI Personal license file, если используется Personal |
| `UNITY_SERIAL` | Serial вместо license file для лицензии с серийным номером |

Активация по [GameCI Activation](https://game.ci/docs/github/activation/). Проверка начинается с реальных тестов, отсутствие активации завершает CI ошибкой.

### Android

| Секрет | Назначение |
|---|---|
| `ANDROID_KEYSTORE_BASE64` | Содержимое выделенного Android keystore в base64 |
| `ANDROID_KEYSTORE_PASSWORD` | Пароль хранилища |
| `ANDROID_KEY_ALIAS` | Alias ключа |
| `ANDROID_KEY_PASSWORD` | Пароль ключа |

Резервная копия нового keystore сохранена локально в ~/Library/Application Support/SpaceDrillFactory/signing/android-release.p12, пароль в Keychain под именем Space Drill Factory Android signing password. Хранить дополнительную защищённую резервную копию у владельца отдельно. Тестовые APK должны быть подписаны одним ключом для обновления без удаления приложения.

### iOS и TestFlight

В App Store Connect потребуется запись приложения для `com.relaxerrgames.spacedrillfactory`, App Store Distribution profile для этого идентификатора и сертификат Apple Distribution с приватным ключом, экспортированный в .p12. У игры также должен быть корректный AppIcon для отправки Apple. До первого реального выпуска проверить его в экспортированном проекте.

Для подписи Apple и доступа к API App Store Connect использовать **только окружение GitHub Actions `testflight`** (Settings → Environments → testflight). В разделе Deployment branches and tags разрешить развёртывание только из ветки `main`. Правила для тегов не добавлять. Сохранить `APPLE_TEAM_ID` в Environment variables, остальные значения из таблицы — в Environment secrets. Не дублировать их в переменных или секретах уровня репозитория.

| Переменная или секрет | Назначение |
|---|---|
| Environment variable `APPLE_TEAM_ID` | Apple Developer Team ID |
| `IOS_CERTIFICATE_BASE64` | Apple Distribution .p12 в base64 |
| `IOS_CERTIFICATE_PASSWORD` | Пароль .p12 |
| `IOS_PROFILE_BASE64` | App Store provisioning profile в base64 |
| `APP_STORE_CONNECT_KEY_ID` | ID API key с правом загрузки TestFlight |
| `APP_STORE_CONNECT_ISSUER_ID` | Issuer ID |
| `APP_STORE_CONNECT_PRIVATE_KEY_BASE64` | Файл .p8 в base64 |

Сценарий подписи устанавливает временную связку ключей на macOS runner, сверяет команду и идентификатор профиля, удаляет signing assets после сборки. Fastlane загружает IPA в TestFlight. После загрузки отдельно убедиться, что обработка сборки завершилась и выбранные тестеры получили доступ.

### Экспортная декларация TestFlight

Для офлайн-версии 0.0.1 (101) владелец подтвердил, что приложение не использует шифрование, требующее экспортной документации. Ответ сохранён вручную в App Store Connect. Для следующих сборок этой реализации [скрипт экспорта](../.github/scripts/ios_compliance.py) записывает в корневой `Info.plist` приложения булево `ITSAppUsesNonExemptEncryption=false` на macOS после распаковки проекта Xcode и до импорта ключей подписи. Файлы из контейнера GameCI могут принадлежать root, поэтому Linux-задание только архивирует экспорт. Атрибуты владельца при распаковке не восстанавливаются. Если в экспорте уже указан другой ответ, сборка останавливается. Перед отправкой Fastlane проверяет идентификатор приложения и значение ключа в архиве Xcode и подписанном IPA.

При добавлении или изменении сетевых функций, криптографии либо сторонних SDK с такими возможностями **до выпуска повторно согласовать ответ с владельцем**. Зафиксировать решение в задаче, обновить декларацию, проверки и этот раздел. Если Apple требует документы, подготовить их в App Store Connect. После следующего выпуска проверить статус обработки и доступность сборки в TestFlight, записать результат в [#94](https://github.com/RelaxerR/space-drill-factory/issues/94).

Источники — [Apple, экспортная декларация для бета-сборок](https://developer.apple.com/help/app-store-connect/test-a-beta-version/provide-export-compliance-information-for-beta-builds/), [Unity Test Runner](https://game.ci/docs/github/test-runner/), [GameCI iOS deployment](https://game.ci/docs/github/deployment/ios/), [GitHub workflow triggers](https://docs.github.com/en/actions/how-tos/write-workflows/choose-when-workflows-run/trigger-a-workflow).
