# РТМ: предупреждения и аварийные оповещения.
# Источники: DarkCoreAlarmSystem.GetMessage, ContainmentConsoleWindow.BuildWarning /
# BuildContainmentWarning / BuildProjectorBreakdown / футер, CoolingBlockCoolantSystem.OnExamined,
# попапы ContainmentStabilizerSystem.
# Числа передаются уже отформатированными (в форке нет NUMBER()).
# Проценты приходят целыми числами 0–100, знак «%» стоит здесь, в тексте.

## Оповещения в чат (DarkCoreAlarmSystem), отправитель — reactor-sender.

reactor-sender = РТМ
reactor-assembly-report = Сборка РТМ: { $summary }

reactor-alarm-overload = РТМ. Перегрузка энергосети. Выработка { $output } кВт, нагрузка { $load } кВт. Требуется снижение нагрузки или повышение мощности ядра.
reactor-alarm-unstable = РТМ. Стабильность { $stability }/100, сдерживание { $integrity }/100. Активных эмиттеров { $active } из { $total }. Требуется проверка патронов, лучей и охлаждения.
reactor-alarm-expanding = РТМ. Расширение ядра { $expansion }/200, стабильность { $stability }/100. До распада установки { $seconds } с. Требуется повышение стабилизации.
reactor-alarm-compressing = РТМ. Сжатие { $compression }, плотность { $density }/200. До коллапса { $seconds } с. Требуется снижение сжатия или интенсивности эмиттеров.
reactor-alarm-expanding-stopped = РТМ. Расширение ядра { $expansion }/200, стабильность { $stability }/100. До распада установки { $seconds } с. Стержни сброшены, но ядро не остыло: охладите контур.
reactor-alarm-containment-failure-stopped = РТМ. Потеря сдерживания. Сдерживание { $integrity }/100. До расплавления { $seconds } с. Стержни сброшены, но сдерживание не восстановилось. Персоналу покинуть отсек.
reactor-alarm-start-aborted = РТМ. Срыв разгона: условия пуска нарушены. Реактор остановлен, стержни сброшены.
reactor-alarm-emergency-stop = РТМ. Аварийный сброс. Реактор остановлен, подача энергии в сеть прекращена.
reactor-alarm-clear = РТМ. Авария устранена. Реактор в штатном режиме, угрозы установке нет.
reactor-alarm-temperature-critical = РТМ. Критическая температура { $temperature } K. Оборудование разрушается, сдерживание теряется само по себе. Немедленно остановите реактор.
reactor-alarm-temperature-high = РТМ. Температура { $temperature } K выше 700 K. Эмиттеры и вспомогательные системы получают повреждения. Добавьте охлаждение или снизьте интенсивность.
reactor-alarm-containment-failure = РТМ. Потеря сдерживания. Сдерживание { $integrity }/100. До расплавления { $seconds } с. Персоналу покинуть отсек.
reactor-alarm-generic = РТМ. Параметры реактора вне допуска.

## Плашка предупреждения на консоли (BuildWarning).

reactor-warning-no-core = Нет связи с ядром. Проверьте питание терминала и расстояние до ядра.
reactor-warning-temperature-critical = КРИТИЧЕСКАЯ ТЕМПЕРАТУРА: оборудование разрушается. Немедленно остановите реактор.
reactor-warning-temperature-damage = Температура выше 700 K: эмиттеры и вспомогательные системы получают повреждения.
reactor-warning-temperature-emitters = Температура выше 500 K: эффективность эмиттеров снижена.
reactor-warning-temperature-check = Температура выше 300 K: проверьте охлаждение.
reactor-warning-compression-critical = Критическое сжатие. До коллапса { $seconds } с. Немедленно снизьте интенсивность эмиттеров или мощность поля.
reactor-warning-compression-high = Сжатие выше нормы: { $compression } / { $threshold }. Снизьте эмиттеры или замените Дигамму — коллапса пока нет.
reactor-warning-expanding = Ядро расширяется. Проверьте патроны и поднимите стабилизацию эмиттеров.
reactor-warning-expanding-hot = Ядро не остыло и продолжает расширяться. Остудите контур, иначе распад.
reactor-warning-stopped = Реактор остановлен.
reactor-warning-destroyed = Катастрофа. Установка разрушена.
reactor-warning-nominal = Все системы в норме.
reactor-warning-containment-lost = Сдерживание потеряно. Реактор вот-вот расплавится.
reactor-warning-overload = Выработка ниже нагрузки сети. Снизьте нагрузку или поднимите мощность ядра.
reactor-warning-unstable = Стабильность ниже нормы. Проверьте патроны, включение и исправность эмиттеров.
reactor-warning-initialization = Идёт первичная стабилизация ядра.

## Панель сдерживания (BuildContainmentWarning).

reactor-containment-stopped = Реактор остановлен. Сдерживание не требуется.
reactor-containment-critical = Критическое сжатие. Снизьте эмиттеры или замените Дигамму.
reactor-containment-high = Сжатие выше нормы. Снизьте эмиттеры или замените Дигамму.
reactor-containment-low = Сдерживание ниже нормы. Проверьте поле и охлаждение.
reactor-containment-nominal = Сдерживание в норме.

## Подсказки по охлаждению.

reactor-cooling-stopped = Реактор остановлен. Охлаждение не требуется.
reactor-cooling-nominal = Охлаждение справляется с текущей тепловой нагрузкой.
reactor-cooling-insufficient = Охлаждение не успевает отводить тепло. Снизьте интенсивность эмиттеров.

## Экзамайн охладителя (CoolingBlockCoolantSystem.OnExamined).

reactor-cooling-block-empty = Бак пуст: залейте хладагент канистрой.
reactor-cooling-block-mixture = В баке смесь жидкостей: отвод снижен.
reactor-cooling-block-sump-full = Отстойник полон: слейте отработку, блок не охлаждает.
reactor-cooling-block-no-transfer = Блок не отводит тепло: проверьте жидкость, температуру бака и загрязнение.
reactor-cooling-block-pair = Один блок обслуживает один эмиттер — держите его ближе к своему эмиттеру.

## Предупреждения по эмиттерам и патронам (ContainmentStabilizerSystem).

reactor-emitter-cartridge-spent = Патрон выработан. Эмиттер остановлен, оставлен радиоактивный патрон.
reactor-emitter-cartridge-present = В эмиттере уже установлен патрон. Сначала извлеките его.
reactor-emitter-cartridge-depleted = Отработанный патрон не выдаёт луч. Утилизируйте его.
reactor-emitter-cartridge-installed = Установлен { $cartridge }-патрон.
reactor-emitter-cartridge-removed = Патрон извлечён, эмиттер остановлен.
reactor-emitter-repaired = Эмиттер отремонтирован: { $integrity }% исправности.

## Строка пар «эмиттер — охладитель» на консоли.

reactor-console-emitters-missing = Эмиттеры не найдены.
reactor-console-no-pairs = Нет пар «эмиттер — охладитель».
reactor-console-pairs = Пары: { $pairs }
reactor-console-beams-ok = все лучи работают
reactor-console-beams-partial = не все лучи работают

## Лампы состояния в футере консоли.

reactor-footer-core-none = Ядро: Нет связи
reactor-footer-core-active = Ядро: Активно
reactor-footer-core-off = Ядро: Остановлено
reactor-footer-emitters-none = Эмиттеры: Нет связи
reactor-footer-emitters-nominal = Эмиттеры: Норма
reactor-footer-emitters-check = Эмиттеры: Проверка
reactor-footer-cooling-none = Охлаждение: Нет связи
reactor-footer-cooling-nominal = Охлаждение: Норма
reactor-footer-cooling-attention = Охлаждение: Внимание

## Патроны.

reactor-cartridge-alpha = Альфа
reactor-cartridge-beta = Бета
reactor-cartridge-gamma = Гамма
reactor-cartridge-digamma = Дигамма
reactor-cartridge-none = нет
reactor-cartridge-empty = нет патрона

## Сводка сборки.

reactor-assembly-offline = { $index }: { $name } — не работает
reactor-assembly-no-cooler = { $index }: { $name } — нет охладителя (нужно { $heat })
reactor-assembly-no-liquid = нет жидкости
reactor-assembly-ok = ок
reactor-assembly-short = НЕ ХВАТАЕТ
reactor-assembly-pair = { $index }: { $name } + { $coolant } { $capacity }/{ $heat } — { $verdict }
reactor-assembly-none = эмиттеры не найдены

## Экзамен ядра, систем и эмиттера.

reactor-core-task = [color=lightblue]Задача:[/color] удерживать реакцию в штатном режиме.
reactor-core-console = Пуск и остановка — с центральной консоли РТМ.
reactor-support-task-loop = держать целостность камеры
reactor-support-task-screen = снижать радиацию от ядра
reactor-support-task-cooling = отводить тепло от реактора
reactor-support-task-generic = обслуживать реактор
reactor-support-task = [color=lightblue]Задача:[/color] { $task }.
reactor-support-integrity = Исправность: [color={$color}]{ $integrity }%[/color]. Ремонт — сварочным аппаратом.
reactor-support-cooling = Мощность охлаждения: { $power } ед. тепла/с. Обслуживает ближайший эмиттер.
reactor-support-clamps = Бонус: +{ $stability } стабилизации, +{ $containment } сдерживания. Зажимы должны стоять прямо на ядре.
reactor-distributor-task = [color=lightblue]Задача:[/color] передавать выработку реактора в сеть.
reactor-distributor-status = Нагрузка: { $load } кВт. Исправность: [color={$color}]{ $integrity }%[/color]. Ремонт — сварочным аппаратом.
reactor-support-repaired = Исправность системы: { $integrity }%
reactor-distributor-repaired = Исправность распределителя: { $integrity }%

reactor-start-running = Реактор уже работает.
reactor-start-hot = Ядро не остыло: { $temperature } K. Пуск возможен ниже { $limit } K.
reactor-start-lockout = Стержни возвращаются в исходное положение: осталось { $seconds } с.
reactor-start-emitter-off = Эмиттер { $index } выключен.
reactor-start-no-cartridge = В эмиттере { $index } нет рабочего патрона.
reactor-start-broken = Эмиттер { $index } неисправен.
reactor-start-overdrive = Эмиттер { $index } в форсаже: { $intensity }% (для пуска — не выше { $limit }%).
reactor-start-no-cooling = Эмиттер { $index } без рабочего охлаждения.
reactor-start-no-emitters = В реакторе нет эмиттеров.

reactor-emitter-status = Эмиттер: интенсивность { $intensity }%, исправность { $integrity }%
reactor-emitter-no-cartridge = [color=red]Патрон не установлен.[/color]
reactor-emitter-cartridge-status = Патрон: [color=lightblue]{ $name }[/color], ресурс { $resource }/{ $max }
reactor-emitter-no-core = [color=red]Связь с ядром: нет[/color] (ядро не найдено в радиусе привязки)
reactor-emitter-beam-off = [color=orange]Луч выключен[/color]
reactor-emitter-beam-on = [color=cyan]Луч активен[/color]

## Охладитель: строки, которых не было в плашках выше.

reactor-cooling-block-contents = Хладагент: { $name }, { $amount } ед., загрязнение { $contamination }%.
reactor-cooling-block-rate = Теплоотвод: { $power } ед. тепла/с.
reactor-cooling-block-drain-verb = Слить хладагент в ёмкость
reactor-cooling-block-drained = Слито { $amount } единиц хладагента.

## Окно консоли.

reactor-ui-title = РТМ · Центральный реактор
reactor-ui-brand = Вселенский
reactor-ui-brand-sub = Союз
reactor-ui-nav-reactor = ◈   Реактор
reactor-ui-nav-systems = ▤   Системы
reactor-ui-nav-settings = ⚙   Настройки
reactor-ui-circuit = РТМ-01 · КОНТУР УПРАВЛЕНИЯ
reactor-ui-stability = ◈  Стабильность
reactor-ui-stability-hint = норма
reactor-ui-temperature = ◉  Температура
reactor-ui-temperature-hint = ядро
reactor-ui-output = ϟ  Выработка энергии
reactor-ui-output-hint = сеть
reactor-ui-containment = ⬡  Сдерживание
reactor-ui-containment-hint = поле
reactor-ui-start = ▶  Запустить ядро
reactor-ui-scram = ■  Аварийный сброс
reactor-ui-scram-confirm = ⚠  Подтвердить сброс
reactor-ui-telemetry = ⌁  Телеметрия
reactor-ui-diagnostics-tab = ⚒  Диагностика
reactor-ui-range-1m = 1м
reactor-ui-range-5m = 5м
reactor-ui-range-15m = 15м
reactor-ui-range-1h = 1ч
reactor-ui-legend-stability = Стабильность
reactor-ui-legend-temperature = Температура
reactor-ui-legend-output = Выработка
reactor-ui-diagnostics = Диагностика ядра и контура.
reactor-ui-diagnostics-hint = Сводка обновляется вместе с телеметрией.
reactor-ui-systems = СИСТЕМЫ РЕАКТОРА
reactor-ui-systems-hint = Исправность эмиттеров, патроны и параметры сдерживающего поля.
reactor-ui-projectors = ЭМИТТЕРЫ СТАБИЛИЗАЦИИ
reactor-ui-projectors-hint = Интенсивность задаёт нагрузку луча и расход патрона.
reactor-ui-header-health = ИСПРАВНОСТЬ · ХЛАДАГЕНТ · ПАТРОН
reactor-ui-header-cartridge = ПАТРОН / ХЛАДАГЕНТ
reactor-ui-header-toggle = ВКЛ
reactor-ui-header-intensity = ИНТЕНСИВНОСТЬ
reactor-ui-on = ВКЛ
reactor-ui-off = ВЫКЛ
reactor-ui-field = СДЕРЖИВАЮЩЕЕ ПОЛЕ
reactor-ui-field-compression = Сжатие поля
reactor-ui-cooling = ОХЛАЖДЕНИЕ
reactor-ui-settings = НАСТРОЙКИ РЕАКТОРА
reactor-ui-settings-hint = Мощность ядра, баланс сети и радиационный контур.
reactor-ui-power = МОЩНОСТЬ ЯДРА
reactor-ui-power-caption = Мощность ядра
reactor-ui-load = БАЛАНС СЕТИ
reactor-ui-radiation = РАДИАЦИЯ

reactor-ui-mode-reactor = Реактор
reactor-ui-mode-reactor-sub = Центральный реактор станции
reactor-ui-mode-emitters = Эмиттеры
reactor-ui-mode-emitters-sub = Контур стабилизации ядра
reactor-ui-mode-field = Поле
reactor-ui-mode-field-sub = Камера сдерживания
reactor-ui-mode-power = Мощность
reactor-ui-mode-power-sub = Энергия и нагрузка
reactor-ui-mode-log = Журнал
reactor-ui-mode-log-sub = Диагностика реактора
reactor-ui-mode-terminal = РТМ
reactor-ui-mode-terminal-sub = Терминал управления

reactor-ui-status-none = Нет связи
reactor-ui-status-stopped = Система остановлена
reactor-ui-status-nominal = Система в норме
reactor-ui-status-unstable = Система нестабильна
reactor-ui-signal-lost = СИГНАЛ ПОТЕРЯН
reactor-ui-glitch-warning = Нет связи с ядром. Канал повреждён.
reactor-ui-no-core-short = Нет связи с ядром.
reactor-ui-dashboard = Ядро [color={$stabilityColor}]{ $stability }/100[/color] · поле [color={$fieldColor}]{ $field }/100[/color] · радиация { $radiation } рад/с · эмиттеры { $active }/{ $total }
reactor-ui-projectors-missing = не найдены
reactor-ui-projectors-count = активно [color={$color}]{ $active }[/color] из { $total }
reactor-ui-projectors-offline = нет связи
reactor-ui-density = плотность [color={$color}]{ $density }[/color]/200
reactor-ui-compression = сжатие [color={$color}]{ $compression }/{ $threshold }[/color]
reactor-ui-field-stats = стабильность [color={$stabilityColor}]{ $stability }[/color] · сдерживание [color={$fieldColor}]{ $field }[/color] · расширение { $expansion }/200
reactor-ui-cooling-status = эффективность [color={$color}]{ $efficiency }[/color] · { $heat }/{ $capacity } ед.
reactor-ui-power-value = ядра [color={$color}]{ $scale }%[/color] · выработка { $output } кВт
reactor-ui-power-stopped = Реактор остановлен. Запустите его, чтобы подать мощность в сеть.
reactor-ui-power-overdrive = Форсирование: энергии больше, но эмиттеры греются и изнашиваются быстрее, растёт фон, падает стабильность и проседает сдерживание.
reactor-ui-power-ok = Выработка покрывает нагрузку сети.
reactor-ui-power-short = Выработка ниже нагрузки — сеть тянет энергию из запасов.
reactor-ui-load-line = выработка [color={$color}]{ $output }[/color] MW · нагрузка { $load } MW
reactor-ui-radiation-line = [color={$color}]{ $radiation }[/color] рад/с
reactor-ui-start-none = Нет связи с ядром
reactor-ui-start-running = Ядро уже работает
reactor-ui-start-ready = Готово к пуску
reactor-ui-scram-unavailable = Недоступно
reactor-ui-scram-confirm-hint = Нажмите ещё раз в течение 3 секунд
reactor-ui-scram-irreversible = Необратимая остановка
