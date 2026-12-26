# UI language. The window and scripts are written in Russian; for English every
# Russian string is looked up here (XAML attributes by Load-Window, code through L).
if (-not $script:Lang) { $script:Lang = "ru" }

$script:English = @{
    # window
    "Свернуть" = "Minimize"; "Закрыть" = "Close"; "HUD и прицел · Forts 1.39" = "HUD and crosshair · Forts 1.39"
    "Компактный HUD" = "Compact HUD"; "Вкл." = "On"; "Выкл." = "Off"; "Прицел" = "Crosshair"
    "Резервная копия" = "Backup"; "Папка игры" = "Game folder"; "Изменить…" = "Change…"; "Выбрать папку игры" = "Choose the game folder"
    "Есть" = "Saved"; "Язык" = "Language"
    # About
    "О разработчике" = "About the developer"; "Forts Setup делаю я. Установщик бесплатный и без модов." = "I make Forts Setup. The installer is free and mod-free."
    "Даниил · Starkoff" = "Daniil · Starkoff"; "Автор Forts Setup и компактного HUD Starkoff" = "Author of Forts Setup and the Starkoff compact HUD"
    "Ещё для Forts" = "More for Forts"; "Программа для Forts: история матчей и рейтинг 1v1 по реплеям, твоя эффективность в каждом матче, аватарки и ники Steam, радар сильных игроков." = "A Forts app: match history and 1v1 rating from replays, your own performance in every match, Steam avatars and names, a radar for strong players."
    "А ещё у меня есть крутой скриншотер!" = "I also made a great screenshot tool!"; "Скачать Kadr" = "Download Kadr"
    "Очень быстрый скриншотер на Rust: запись экрана, мгновенный перевод текста на экране, блюр важных данных. Помнит 25 последних снимков и 50 скопированных текстов, вызов по Win+V." = "A very fast screenshot tool written in Rust: screen recording, instant translation of on-screen text, blur for sensitive data. Remembers the last 25 screenshots and 50 copied texts, opened with Win+V."
    "Скачать последнюю версию" = "Download the latest version"; "Страница на GitHub" = "GitHub page"; "Скачиваю…" = "Downloading…"; "Скачано в «Загрузки»: " = "Saved to Downloads: "; "Закрой этот установщик и запусти новый." = "Close this installer and run the new one."
    "Не удалось получить последнюю версию. Проверьте подключение." = "Could not get the latest version. Check your connection."
    "Не удалось скачать файл. Проверьте подключение и повторите позже." = "Could not download the file. Check your connection and try later."
    "Контрольная сумма не совпала. Файл удалён, попробуйте ещё раз." = "Checksum mismatch. The file was deleted, please try again."
    # HUD page
    "Меньше места внизу экрана, ресурсы всегда перед глазами. Без модов: меняются только файлы интерфейса." =
        "Less space at the bottom of the screen, resources always in sight. No mods: only interface files change."
    "Компактный HUD в бою" = "Compact HUD in a match"; "Установить компактный HUD" = "Install the compact HUD"
    "Иконки на 20% меньше, панель ниже" = "Icons 20% smaller, panel lower"; "Экран игры" = "Game screen"
    "Строить сквозь прозрачный HUD" = "Build through transparent HUD"
    "Пустые места HUD пропускают клики, карточки и кнопки — нет" = "Empty parts of the HUD let clicks through; cards and buttons do not"
    "Ресурсы" = "Resources"; "«запас / лимит» по центру, над иконками" = '“stock / cap” in the centre, above the icons'
    "Кнопки" = "Buttons"; "сетка, двери, раскосы, пауза и меню в один ряд" = "grid, doors, bracing, pause and menu in one row"
    "Направление оружия" = "Weapon facing"; "открывается над рядом кнопок" = "opens above the button row"
    "Командир и реактор" = "Commander and reactor"; "в левом нижнем углу" = "in the bottom-left corner"
    "Не подходит к этой версии игры" = "Does not fit this game version"
    "Уже стоит. Переустановка ничего не сломает" = "Already installed. Reinstalling is safe"
    "не удалось узнать — HUD рассчитан на 16:9" = "unknown — the HUD is made for 16:9"
    "{0}×{1} · 16:9, подходит" = "{0}×{1} · 16:9, fits"
    "{0}×{1} — не 16:9, ресурсы сместятся" = "{0}×{1} — not 16:9, resources will be off"
    # crosshair page
    "Выбери вариант, цвет и размер. Слева — стандартный прицел игры." = "Pick a style, colour and size. On the left is the game's default crosshair."
    "Стандартный прицел" = "Default crosshair"; "Было" = "Before"; "Новый прицел" = "New crosshair"; "Станет" = "After"
    "Заменить прицел" = "Replace the crosshair"; "Вместо большого круглого" = "Instead of the big round one"; "Менять прицел" = "Replace the crosshair"
    "Цвет" = "Colour"; "Размер" = "Size"; "Размер прицела в процентах" = "Crosshair size in percent"
    "От 50 до 200%. Стрелки: шаг 5%." = "From 50 to 200%. Arrow keys: 5% steps."
    "Крест" = "Cross"; "Разрыв" = "Gap"; "Тонкий" = "Fine"; "Кольцо" = "Ring"; "Рамка" = "Brackets"; "Оптика" = "Scope"
    "Жирный" = "Bold"; "Точка" = "Dot"; "Два кольца" = "Double ring"; "Квадрат" = "Square"; "Ромб" = "Diamond"
    "Шеврон" = "Chevron"; "Шевроны" = "Chevrons"; "Икс" = "X"; "Т-образный" = "T-shape"
    "Снайпер" = "Sniper"; "Мил-дот" = "Mil-dot"; "Аркада" = "Arcade"
    "Duo Крест" = "Duo Cross"; "Подкова" = "Horseshoe"; "Крылья" = "Wings"; "Фокус" = "Focus"
    "Тренога" = "Tripod"; "Грани" = "Facets"; "Чаша" = "Bowl"; "Диагональ" = "Diagonal"
    "Скобки" = "Parens"; "Апертура" = "Aperture"; "Остриё" = "Point"; "Выемка" = "Notch"
    "Соты" = "Hex"; "Указатели" = "Pointers"; "Дальномер" = "Rangefinder"; "Три луча" = "Three posts"
    "Призма" = "Prism"; "Клык" = "Fang"; "Ореол" = "Halo"; "Камертон" = "Fork"
    "Триада" = "Triad"; "Игла" = "Needle"; "Затмение" = "Eclipse"; "Кайт" = "Kite"
    "Якорь" = "Anchor"; "Маяк" = "Beacon"; "Орбита" = "Orbit"; "Горизонт" = "Horizon"
    "Лепесток" = "Petal"; "Импульс" = "Pulse"; "Врата" = "Gate"; "Звезда" = "Star"
    "Duo · белый прицел, красный центр" = "Duo · white reticle, red centre"
    "Neo · фигурный центр, авторские цвета" = "Neo · shaped centre, original colours"
    "Бой" = "Match"; "Небо" = "Sky"; "Скалы" = "Rocks"; "Огонь" = "Fire"; "Фон: " = "Background: "
    "Белый" = "White"; "Зелёный" = "Green"; "Жёлтый" = "Yellow"; "Красный" = "Red"; "Бирюзовый" = "Cyan"; "Цвет: " = "Colour: "
    "Прицел: " = "Crosshair: "; "Не меняется" = "Unchanged"; "Сейчас стоит: {0}, {1}%" = "Installed now: {0}, {1}%"
    # backup page
    "Перед первой установкой файлы игры сохраняются. Кнопка «Вернуть оригинал» кладёт их обратно." =
        'Before the first install the game''s files are saved. “Restore original” puts them back.'
    "Состояние" = "Status"; "Где лежит" = "Location"; "Если игра обновилась" = "If the game updated"; "новые файлы не трогаются" = "new files are left alone"
    "Полностью чистый интерфейс вернёт и Steam: Свойства → Установленные файлы → Проверить целостность." =
        "Steam can also restore a clean interface: Properties → Installed Files → Verify integrity."
    "есть, файлы игры сохранены" = "saved, the game's files are kept"; "нет — пак сюда ещё не ставился" = "none — the pack was never installed here"
    # footer and work states
    "Вернуть оригинал" = "Restore original"; "Установить" = "Install"; "Далее" = "Next"; "Назад" = "Back"
    "Будет установлено: " = "Will install: "; "Ничего не выбрано" = "Nothing selected"; " и " = " and "
    "прицел «{0}»" = 'the “{0}” crosshair'
    "Forts не найден" = "Forts not found"; "Нажми «Изменить…» слева и выбери папку, где лежит Forts.exe." = 'Click “Change…” on the left and choose the folder with Forts.exe.'
    "Папка Forts (где лежит Forts.exe)" = "The Forts folder (with Forts.exe)"
    "Устанавливаю…" = "Installing…"; "Сохраняю оригинальные файлы игры" = "Saving the game's original files"
    "Готово" = "Done"; "Поставлено: {0}. Запускай Forts." = "Installed: {0}. Start Forts."
    "Не получилось" = "That didn't work"; "Возвращаю оригинал…" = "Restoring the original…"; "Проверяю резервную копию" = "Checking the backup"
    "Файлы игры снова такие, какими были до установки." = "The game's files are back as they were before the install."
    "Не тронул изменившиеся после установки: {0}." = "Left alone files changed after the install: {0}."
    "Оригинал на месте" = "Original restored"
    "Скин HUD в игре" = "HUD skin in the game"; "Кнопки рисуются под выбранный скин" = "Our buttons are drawn for the chosen skin"
    "{0} · определён по настройкам игры" = "{0} · read from the game's settings"; "По умолчанию" = "Default"; "Луноход" = "Moonshot"; "Классика" = "Classic"; "Склад оружия" = "Armoury"
    "Скин HUD: " = "HUD skin: "; "Фото {0}" = "Photo {0}"; "Неизвестный скин HUD." = "Unknown HUD skin."
    "Неизвестный HUD." = "Unknown HUD."; "Прозрачность иконок: от 0 до 100%." = "Icon opacity: 0 to 100%."
    "Компактный" = "Compact"; "Тушение" = "Extinguish"; "Строительство" = "Construction"; "Ремонт" = "Repair"
    "Таймеры у курсора" = "Cursor timers"
    "КД при прицеливании" = "Reload while aiming"
    "Время строительства" = "Build time"
    "Размер таймера" = "Timer size"
    "Масштаб меняет значок и цифры. Чтобы скрыть обычный значок, поставь непрозрачность 0%." = "Scale changes the icon and digits. Set opacity to 0% to hide a regular icon."
    "Недопустимый размер таймера." = "Invalid timer size."
    "Формат таймера не поддерживается. Верни стандартный размер или проверь файлы Forts." = "Unsupported timer format. Reset the size or verify your Forts files."
    # layouts and icons
    "Выбери вид интерфейса. Без модов: меняются только файлы интерфейса, оригиналы сохраняются." = 'Pick a HUD. No mods: only interface files change, the originals are kept.'
    "Установить HUD" = "Install the HUD"; "Выбранный HUD" = "Chosen HUD"; "Мастерская Steam" = "Steam Workshop"
    "Компактный · наш" = "Compact · ours"; "Zors.o · фиолетовая тема" = "Zors.o · purple theme"; "Minimalist · автор nutellafish" = "Minimalist · by nutellafish"
    "Ресурсы «запас / лимит» по центру, кнопки в один ряд, иконки на 20% меньше." = 'Resources "stock / cap" in the centre, buttons in one row, icons 20% smaller.'
    "Наш компактный HUD в фиолетовом, плюс фон меню, курсоры с прицелом и иконки от Zors.o." = "Our compact HUD in purple, plus the menu background, cursors with a crosshair and icons by Zors.o."
    "Прозрачный минимальный интерфейс; убранные кнопки нажимаются горячими клавишами." = "A transparent minimal interface; removed buttons work through hotkeys."
    "Известные проблемы (от автора)" = "Known issues (from the author)"
    "• В редакторе карт нет вкладок внизу." = "• The map editor has no tabs at the bottom."; "• Скорее всего работает только на 16:9." = "• Probably works only at 16:9."
    "• Обновление игры может сбросить интерфейс — поставь заново." = "• A game update can reset the interface: install again."
    "• Новые значки (в т. ч. рейтинговые) не видны, пока автор не обновит мод." = "• New badges (ranked ones too) do not show until the author updates the mod."
    "• Сейчас в игре скин «{0}». Для этого HUD выбери в игре: Настройки → Игра → Скин HUD → «По умолчанию»." = '• The game now uses the "{0}" skin. For this HUD choose in the game: Options → Game → HUD Skin → "Default".'
    "• Нужен скин HUD «По умолчанию» (Настройки → Игра → Скин HUD)." = '• Needs the "Default" HUD skin (Options → Game → HUD Skin).'
    "У этого HUD свой прицел. Включи, чтобы поставить наш вместо него." = "This HUD has its own crosshair. Turn on to put ours instead."
    "Оригиналы сохраняются, вернуть можно одной кнопкой" = "The originals are kept; restore with one button"
    "Иконки" = "Icons"; "Вернуть всем 100%" = "Set all back to 100%"; "Непрозрачность: " = "Opacity: "; "{0} изм." = "{0} changed"
    "иконки: " = "icons: "; "полупрозрачные иконки" = "see-through icons"
    "Настрой вид значков над фортом." = "Adjust the icons shown over your fort."
    "Непрозрачность" = "Opacity"; "сброс иконок" = "reset icons"
    "Размер иконок должен быть от 10 до 100%." = "Icon size must be between 10% and 100%."
    "Фон главного меню" = "Main menu background"; "Скины в игре" = "Skins in the game"
    "Наш компактный HUD в космическом фиолетовом: кнопки, вкладки, командир, реактор, иконки и прицел; фон меню и заставка от Zors.o." = "Our compact HUD in cosmic purple: buttons, tabs, commander, reactor, icons and crosshair; menu background and splash by Zors.o."
    "• Сейчас в игре скин меню «{0}», с ним фон Zors.o не виден: DLC-скины берут фон из своих файлов. Выбери в игре: Настройки → Игра → Скин меню → «По умолчанию», «Классика» или «Склад оружия»." = '• The game now uses the "{0}" menu skin, which does not show the Zors.o background: DLC skins use their own files. In the game choose Options → Game → Menu Skin → "Default", "Classic" or "Armoury".'
    "• Фон меню виден со скинами меню «По умолчанию», «Классика» и «Склад оружия»." = '• The menu background shows with the "Default", "Classic" and "Armoury" menu skins.'
    "• Сейчас в игре скин HUD «{0}». Чтобы были видны фиолетовые вкладки, командир и реактор, выбери: Настройки → Игра → Скин HUD → «По умолчанию»." = '• The game now uses the "{0}" HUD skin. For the purple tabs, commander and reactor choose Options → Game → HUD Skin → "Default".'
    "• Скин HUD «По умолчанию» — как нужно: вкладки, командир и реактор будут фиолетовыми." = '• The HUD skin is "Default", as needed: tabs, commander and reactor will be purple.'
    "Сейчас в игре скин меню «{0}», с ним фон Zors.o не виден: DLC-скины берут фон из своих файлов. Выбери в игре: Настройки → Игра → Скин меню → «По умолчанию», «Классика» или «Склад оружия»." = 'The game now uses the "{0}" menu skin, which does not show the Zors.o background: DLC skins use their own files. In the game choose Options → Game → Menu Skin → "Default", "Classic" or "Armoury".'
    "Виден со скинами меню «По умолчанию», «Классика» и «Склад оружия». У «Лунохода», High Seas и Firebird фон свой." = 'Shows with the "Default", "Classic" and "Armoury" menu skins. Moonshot, High Seas and Firebird keep their own.'
    "← → листать · Esc закрыть" = "← → browse · Esc closes"; "⤢  На весь экран" = "⤢  Full screen"; "На весь экран" = "Full screen"
    "Открыть на весь экран (Esc — закрыть)" = "Open full screen (Esc closes)"; "Открыть на весь экран" = "Open full screen"
    "Прицел Zors.o выбран по умолчанию — можно поменять на любой." = "The Zors.o crosshair is picked by default; any other one can be chosen."
    "Профиль Steam" = "Steam profile"; "Иконки и запуск" = "Icons and start-up"; "Запуск игры" = "Game start"
    "Пропускать заставку" = "Skip the intro"; "Логотипы при запуске Forts" = "The logos when Forts starts"
    "без заставки" = "no intro"; "с заставкой" = "with the intro"
    # update check
    "Доступна версия {0}" = "Version {0} is available"; "Скачать" = "Download"
    # engine
    "В этой папке нет Forts.exe." = "There is no Forts.exe in this folder."; "Закрой Forts и попробуй ещё раз." = "Close Forts and try again."
    "Файлы интерфейса не совпадают с поддерживаемыми версиями Forts 1.39 и 1.40. Проверь файлы игры в Steam и попробуй снова." =
        "The interface files do not match supported Forts 1.39 or 1.40 versions. Verify the game files in Steam and try again."
    "Размер прицела должен быть от 50 до 200%, с шагом 5%." = "Crosshair size must be 50 to 200% in 5% steps."
    "Неизвестный прицел." = "Unknown crosshair."; "Не хватает текстуры прицела." = "A crosshair texture is missing."
    "Неизвестный цвет прицела." = "Unknown crosshair colour."; "Копирую {0}" = "Copying {0}"; "Не удалось записать {0}." = "Could not write {0}."
    "Сохраняю резервную копию" = "Saving the backup"; "Возвращаю {0}" = "Restoring {0}"; "Убираю резервную копию" = "Removing the backup"
    "Резервной копии нет: пак сюда не ставился. Оригинал можно вернуть через Steam (Проверить целостность файлов)." =
        "There is no backup: the pack was never installed here. Steam can restore the original (Verify integrity of game files)."
    "Копия {0} повреждена, остановился." = "The backup of {0} is damaged; stopped."
    "Фон меню" = "Menu background"
    "Свой фон Forts" = "Your Forts background"
    "Фон по желанию. Перетащи картинку на экран меню или в блок лобби. «Установить» применит весь набор." = "Backgrounds are optional. Drop an image on the menu or lobby preview. Install applies all your choices."
    "Главное меню" = "Main menu"
    "Лобби и другие экраны" = "Lobby and other screens"
    "Изображение не выбрано" = "No image selected"
    "Без изменений" = "No changes"
    "Выбрать изображение…" = "Choose image…"
    "Убрать" = "Clear"
    "Выбрать фон главного меню" = "Choose main menu background"
    "Убрать выбранный фон главного меню" = "Clear selected main menu background"
    "Выбрать фон остальных экранов" = "Choose other screens background"
    "Убрать выбранный фон остальных экранов" = "Clear selected other screens background"
    "PNG, JPG или BMP · обрезка по центру до 16:9 · 1920×1080. Прозрачные области станут чёрными." = "PNG, JPG or BMP · centre crop to 16:9 · 1920×1080. Transparent areas become black."
    "Применяется к обычным темам меню, включая DLC. Сезонные темы могут показывать свой фон. После установки перезапусти Forts." = "Applies to regular menu themes, including DLC. Seasonal themes may show their own background. Restart Forts after installing."
    "Вернуть сохранённые фоны" = "Restore saved backgrounds"
    "Не удалось открыть изображение. " = "Could not open the image. "
    "Выбранное изображение" = "Selected image"
    "Выбран" = "Selected"
    "свой фон" = "custom background"
    "возврат фонов" = "restore backgrounds"
    "Выбери PNG, JPG или BMP." = "Choose a PNG, JPG or BMP image."
    "Изображение слишком большое: максимум 64 МБ." = "Image is too large: maximum 64 MB."
    "Изображение слишком большое: максимум 40 мегапикселей." = "Image is too large: maximum 40 megapixels."
    "Некорректная текстура фона." = "Invalid background texture."
    "Выбери установку или возврат фона." = "Choose either installing or restoring backgrounds."
    "Готовые фоны" = "Built-in backgrounds"
    "Выбери набор сразу для меню и остальных экранов — искать файл не нужно." = "Choose a set for the menu and other screens — no file needed."
    "Горный закат" = "Mountain sunset"
    "Грибной лес" = "Mushroom forest"
    "Неизвестный набор фонов." = "Unknown background set."

    "Оставить надпись Forts" = "Keep the Forts logo"
    "Логотип добавляется только в главное меню." = "The logo is added to the main menu only."
    "Свои изображения" = "Your images"
    "Не выбрано" = "Not selected"

    "Обновить" = "Update"

    "Даниил" = "Daniil"
    "GitHub ↗" = "GitHub ↗"
    "GitHub разработчика" = "Developer's GitHub"
    "Портрет Starkoff с ошейником и медалью" = "Starkoff portrait with collar and medal"

    "Добавить логотип Forts" = "Add the Forts logo"
    "Только для главного меню. Если логотип уже есть на картинке, не включай." = "Main menu only. Leave off if the image already has a logo."
    "PNG, JPG или BMP · изображение сохраняется целиком. Прозрачные области станут чёрными." = "PNG, JPG or BMP · the full image is preserved. Transparent areas become black."

    "Обрезать" = "Crop"
    "Обрезать фон главного меню" = "Crop main menu background"
    "Обрезать фон остальных экранов" = "Crop other screens background"

}

$script:English['Готово. Запускай Forts.'] = 'Done. Start Forts.'
$script:English['Настроить HUD'] = 'Customize HUD'
$script:English['Кнопки в один ряд. Расположение ресурсов, размер карточек, фон и цвет выбираются в настройках HUD.'] = 'Buttons in one row. Choose resource placement, card size, background and colour in Customize HUD.'
$script:English['Развернуть'] = 'Expand'
$script:English['‹ Назад'] = '‹ Previous'
$script:English['Далее ›'] = 'Next ›'
$script:English['Предыдущий скриншот'] = 'Previous screenshot'
$script:English['Следующий скриншот'] = 'Next screenshot'
$script:English['Тактический'] = 'Tactical'
$script:English['Тактический · по HUD RobberFox'] = 'Tactical · based on RobberFox HUD'
$script:English['Плоские тёмно-синие боковые панели, свободный центр. Расположение ресурсов, фон, масштаб и оттенок настраиваются.'] = 'Flat navy side panels and a clear centre. Customize resource placement, background, scale and hue.'
$script:English['Референс · HUD RobberFox'] = 'Reference · RobberFox HUD'
$script:English['Тема по HUD RobberFox. Превью — исходный референс.'] = 'Theme based on RobberFox HUD. Preview shows the original reference.'
$script:English['Ресурсы справа внизу'] = 'Resources at bottom right'
$script:English['Ресурсы по центру'] = 'Resources in the centre'
$script:English['• Фон меню Zors.o виден только со скинами «По умолчанию», «Классика» и «Склад оружия». Выбери один из них в настройках игры.'] = '• The Zors.o menu background requires Default, Classic or Tons of Guns. Choose one in the game settings.'
$script:English['Не тронул изменившиеся после установки: '] = 'Left files changed since installation untouched: '
$script:English['Демонтаж'] = 'Demolition'
$script:English['Гриб'] = 'Mushroom'
$script:English['Концепт оформления'] = 'Design concept'
$script:English['• Для фона меню Zors.o выбери скин меню «По умолчанию» в настройках Forts.'] = '• For the Zors.o menu background, select the Default menu skin in Forts settings.'
$script:English['Мухоморные вкладки, лесные панели и грибной прицел. 100% гриб. Скилл в комплект не входит.'] = 'Toadstool tabs, forest panels and a mushroom cursor. 100% mushroom. Skill not included.'
$script:English['• Для грибных вкладок и командира выбери скин HUD «По умолчанию» в настройках Forts.'] = '• Choose the Default HUD skin in Forts settings for the mushroom tabs and commander.'
$script:English['Прицел можно выбрать отдельно. В галерее — скриншот из игры.'] = 'Select the cursor independently. The gallery shows a gameplay screenshot.'
$script:English['В игре'] = 'Gameplay'

$script:English['PNG, JPG или BMP · без растягивания и потери краёв. Прозрачные области станут чёрными.'] = 'PNG, JPG or BMP · no stretching or lost edges. Transparent areas become black.'

# cursor page and the redesigned window
$script:English['HUD, прицел и курсор'] = 'HUD, crosshair and cursor'
$script:English['Русский'] = 'Russian'
$script:English['Проверить обновления'] = 'Check for updates'
$script:English['Сообщить об ошибке'] = 'Report a bug'
$script:English['Выбери вид интерфейса. Без модов: меняются только файлы интерфейса, оригиналы сохраняются.'] = 'Pick an interface. No mods: only interface files change and the originals are kept.'
$script:English['Перед первой установкой файлы игры сохраняются. Кнопка «Вернуть оригинал» кладёт их обратно.'] = 'The game files are saved before the first install. "Restore original" puts them back.'
$script:English['Starkoff · наш'] = 'Starkoff · ours'
$script:English['Тема по HUD RobberFox. Скриншоты из игры.'] = 'A theme based on the RobberFox HUD. Gameplay screenshots.'
$script:English['• Нужен скин HUD «По умолчанию» (Настройки → Игра → Скин HUD).'] = '• Needs the Default HUD skin (Settings → Game → HUD Skin).'
$script:English['• Скин HUD «По умолчанию» — как нужно: вкладки, командир и реактор будут фиолетовыми.'] = '• The Default HUD skin is set: tabs, commander and reactor will be purple.'
$script:English['Изображение не выбрано.'] = 'No image selected.'
$script:English['Курсор'] = 'Cursor'
$script:English['курсор игры назад'] = 'restore the game''s cursor'
$script:English['Вернуть'] = 'Restore'
$script:English['Стрелка, рука на ссылках и рука камеры. Прицел настраивается на своей странице.'] = 'The arrow, the link hand and the camera hand. The crosshair has its own page.'
$script:English['Курсор игры'] = 'Game''s cursor'
$script:English['Новый курсор'] = 'New cursor'
$script:English['Наведи мышь на «Станет», чтобы попробовать'] = 'Hover "After" to try it'
$script:English['Набор курсоров'] = 'Cursor set'
$script:English['Курсоры игры не меняются'] = 'The game''s cursors stay as they are'
$script:English['Размер курсора в процентах'] = 'Cursor size in percent'
$script:English['От 10 до 100% исходного размера курсора.'] = 'From 10 to 100% of the original cursor size.'
$script:English['Вернуть курсор игры'] = 'Restore the game''s cursor'
$script:English['Свои файлы'] = 'Own files'
$script:English['Выбранный курсор заменяет и курсоры HUD Zors.o и Minimalist. Крупнее, чем в игре, сделать нельзя: она берёт курсор из картинки 64×64.'] = 'The chosen cursor also replaces the Zors.o and Minimalist HUD cursors. It cannot be larger than the original: the game reads it from a 64×64 picture.'
$script:English['Указатель'] = 'Pointer'
$script:English['Ссылка'] = 'Link'
$script:English['Камера'] = 'Camera'
$script:English['Меню, стройка, ремонт и перезарядка'] = 'Menus, building, repair and reload'
$script:English['Рука на ссылках в меню'] = 'The hand over links in menus'
$script:English['Рука при перемещении камеры и на балках'] = 'The hand for moving the camera and grabbing beams'
$script:English['Чёрный'] = 'Black'
$script:English['Синий'] = 'Blue'
$script:English['Фиолетовый'] = 'Purple'
$script:English['Розовый'] = 'Pink'
$script:English['Оранжевый'] = 'Orange'
$script:English['Не менять'] = 'Keep'
$script:English['Из Windows'] = 'Windows'
$script:English['Свой'] = 'My own'
$script:English['Контрастный'] = 'High contrast'
$script:English['Неон'] = 'Neon'
$script:English['Стекло'] = 'Glass'
$script:English['Пиксели'] = 'Pixel'
$script:English['Мухомор'] = 'Toadstool'
$script:English['Не удалось открыть курсор. '] = 'Could not open the cursor. '
$script:English['Вернутся курсоры, что были до установки'] = 'The cursors from before the install come back'
$script:English['Те же, что сейчас в Windows'] = 'The same ones Windows uses now'
$script:English['Выбери картинку хотя бы для указателя'] = 'Choose a picture at least for the pointer'
$script:English['Свои картинки; пустые роли останутся из игры'] = 'Your pictures; empty roles keep the game''s cursor'
$script:English['Указатель, ссылка и камера в одном стиле'] = 'Pointer, link and camera in one style'
$script:English['Из схемы Windows'] = 'From the Windows scheme'
$script:English['Берётся то, что выбрано в Windows сейчас. Анимированные курсоры попадут в игру первым кадром.'] = 'Uses what Windows has selected now. Animated cursors go into the game as their first frame.'
$script:English['Перетащи PNG, DDS, CUR, ANI или ICO в окно. Точка клика — место, которым ты целишься.'] = 'Drop a PNG, DDS, CUR, ANI or ICO here. The click point is where you aim.'
$script:English['Сохранённая картинка'] = 'Saved picture'
$script:English['Не выбрано — останется из игры'] = 'Not chosen — keeps the game''s cursor'
$script:English['Выбрать файл…'] = 'Choose file…'
$script:English['Точка клика'] = 'Click point'
$script:English['Недопустимый размер превью курсора.'] = 'Invalid cursor preview size.'
$script:English['Неизвестный набор курсоров.'] = 'Unknown cursor set.'
$script:English['Неизвестный цвет курсора.'] = 'Unknown cursor colour.'
$script:English['Файл курсора не найден.'] = 'Cursor file not found.'
$script:English['Этот анимированный курсор не поддерживается.'] = 'This animated cursor is not supported.'
$script:English['Поддерживаются только PNG, DDS, ICO, CUR и ANI.'] = 'Only PNG, DDS, ICO, CUR and ANI are supported.'
$script:English['Изображение курсора полностью прозрачное.'] = 'The cursor picture is completely transparent.'
$script:English['Не удалось прочитать курсор: файл повреждён.'] = 'Could not read the cursor: the file is damaged.'
$script:English['Файл курсора слишком большой: максимум 4 МБ.'] = 'The cursor file is too large: 4 MB at most.'
$script:English['Не удалось прочитать файл курсора.'] = 'Could not read the cursor file.'
$script:English['Нет доступа к файлу курсора.'] = 'No access to the cursor file.'
$script:English['Изображение курсора слишком большое: максимум 1024×1024.'] = 'The cursor picture is too large: 1024×1024 at most.'
$script:English['Не удалось прочитать курсор: в файле нет подходящего изображения.'] = 'Could not read the cursor: no usable image in the file.'
$script:English['Повреждён заголовок изображения курсора.'] = 'The cursor image header is damaged.'
$script:English['Не поддерживается глубина цвета курсора.'] = 'This cursor colour depth is not supported.'
$script:English['Сжатые изображения в курсоре не поддерживаются.'] = 'Compressed images inside cursors are not supported.'
$script:English['Повреждено изображение курсора.'] = 'The cursor image is damaged.'
$script:English['В анимированном курсоре нет кадров.'] = 'The animated cursor has no frames.'
$script:English['Размер курсора: от 10 до 100%.'] = 'Cursor size: 10 to 100%.'
$script:English['Точка клика за пределами изображения.'] = 'The click point is outside the picture.'
$script:English['Текстура курсора должна быть 64×64.'] = 'A cursor texture must be 64×64.'
$script:English['Нужна 2D-текстура DDS в формате RGB, RGBA, BC1, BC2, BC3 или BC7.'] = 'A 2D DDS texture in RGB, RGBA, BC1, BC2, BC3 or BC7 format is required.'
$script:English['Повреждена текстура DDS.'] = 'The DDS texture is damaged.'
$script:English['Некорректная текстура курсора.'] = 'Invalid cursor texture.'
$script:English['Некорректный список текстур курсора.'] = 'Invalid list of cursor textures.'
$script:English['Недопустимые цвет или размер курсора.'] = 'Invalid cursor colour or size.'

$script:English['новый фон'] = 'new image'
$script:English['как есть'] = 'as is'
$script:English['восстановить'] = 'restore'
$script:English['не ставить'] = 'skip'
$script:English['Фоны'] = 'Backgrounds'
$script:English['Установить фон'] = 'Install background'
$script:English['Игра'] = 'Game'
$script:English['Игра и резервная копия'] = 'Game and backup'
$script:English['Установщик'] = 'Installer'
$script:English['Обновления'] = 'Updates'
$script:English['Нашёл ошибку?'] = 'Found a bug?'
$script:English['Наведи мышь на картинку, чтобы попробовать'] = 'Hover the picture to try it'

$script:English['Forts не найден: открой вкладку «Игра» и выбери папку, где лежит Forts.exe.'] = 'Forts not found: open the Game tab and choose the folder with Forts.exe.'

$script:English['Выбрать…'] = 'Choose…'

$script:English['HUD «{0}» поставит свои курсоры'] = 'The "{0}" HUD brings its own cursors'
$script:English['От HUD «{0}»'] = 'From the "{0}" HUD'
$script:English['от HUD'] = 'from the HUD'
$script:English['Курсор получился бы невидимым: выбери другую точку клика.'] = 'The cursor would be invisible: choose another click point.'

$script:English['Останется курсор, который уже стоит в игре'] = 'The cursor already in the game stays'
$script:English['Уже стоит в игре'] = 'Already in the game'
$script:English['Не выбрано — будет от HUD'] = 'Not chosen — comes from the HUD'

$script:English['Позже'] = 'Later'
$script:English['Установить обновление сейчас?'] = 'Install the update now?'
$script:English['Доступно обновление'] = 'Update available'

$script:English['сейчас в игре'] = 'in the game now'

function Lower-First([string]$s) { $s.Substring(0, 1).ToLower() + $s.Substring(1) }

function L([string]$s) {
    if ($script:Lang -eq "en" -and $script:English.ContainsKey($s)) { $script:English[$s] } else { $s }
}

function Get-DefaultLang([string]$Game) {
    # The game's own language first, then Windows.
    if ($Game) {
        $file = Get-ChildItem -LiteralPath (Join-Path $Game "users") -Filter "settings.lua" -Recurse -Depth 1 -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if ($file) {
            $m = [regex]::Match([IO.File]::ReadAllText($file.FullName), 'Language2\s*=\s*"([^"]+)"')
            if ($m.Success) { return $(if ($m.Groups[1].Value -in "Russian", "Ukrainian") { "ru" } else { "en" }) }
        }
    }
    if ((Get-UICulture).TwoLetterISOLanguageName -in "ru", "uk", "be", "kk") { "ru" } else { "en" }
}
