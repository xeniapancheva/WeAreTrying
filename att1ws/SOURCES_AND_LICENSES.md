# ASHGROVE — Источники, лицензии и разделение вклада (DCMMI)

Документ подготовлен для защиты командного проекта по курсу **DCMMI** (*Dezvoltarea caracterului și a mediului înconjurător în motoarele de joc*, Testul № 2, Задание 7b).

## 1. Собственные ресурсы команды (оригинальная разработка и адаптация)

| Категория | Ресурсы / пути в проекте | Инструменты и пайплайн | Кто отвечает / вклад |
| --- | --- | --- | --- |
| **3D-персонаж и риг** | `Assets/Models/Village/Characters/Drowned.fbx` (5 501 вершин, 6 702 треугольника, 22 кости), `Drowned_Idle.controller`, `Drowned_Chase.controller` | Blender 4.3 (`Tools/VillageSource/Blender/gen_models.py`, `gen_faces.py`), Smart UV Unwrap, запекание AO/атласов, экспорт FBX → Unity Mecanim | Славгородская Яна (внедрение, риг, анимации, настройка NavMesh) |
| **3D-пропсы и архитектура** | `Doll.fbx`, `Key.fbx`, `KeyCap.fbx`, `KeypadBody.fbx`, `Telephone.fbx`; 8 сценических префабов в `Assets/Prefabs/Village/Story/` (`PF_WellHatch`, `PF_WarningBellPost`, `PF_RustedCrowbar`, `PF_RustedWellKey`, `PF_StoryNotePaper`, `PF_CandleLight`, `PF_UnmarkedGraveLandmark`, `PF_WoodenChair`); 9 запечённых мешей в `Assets/Models/Village/Props/Generated/` | Blender 4.3 + Unity 6 Prefab workflow, проверка масштаба (1 юнит = 1 м), pivot и UV | Белиеско Игнат (террейн, здания, префабы, set dressing), Славгородская Яна (пропсы и блокаут) |
| **Шейдеры и визуальный стиль PS1** | `PS1/Lit` (квантование вершин + аффинный маппинг), `PS1/GameView` (320×180, 15-бит, матричный дизеринг 4×4, сканлайны, яркость), `PS1/WellDepth` (иллюзия глубокой шахты), `PS1/GhostDissolve` (попиксельное растворение), VHS/глитчи | HLSL / URP Shader (`Assets/Rendering/`) | Зайчук Руслан (шейдеры, UI, VFX, постобработка) |
| **Текстуры окружения и дневник** | 47 текстур в `Assets/Textures/Village/` (64–128 px квантованные текстуры окружения, листовки *MISSING MIRA* / *NOTICE*, рукописный дневник, ключевой арт `T_MenuBackground.png`) | Python/Pillow (`Tools/VillageSource/Textures/gen_textures.py`, `gen_diary.py`, `keyart_post.py`) | Зайчук Руслан (арт и текстуры), Панчева Ксения (тексты документов и концепт) |
| **Сцена, освещение, атмосфера и планировка** | `Assets/Scenes/Village.unity`, `Assets/Scenes/MainMenu.unity` — хабовая композиция вокруг колодца, 1 Directional (луна), 30 Point (окна, фонари, свечи), 2 Spot (фары), линейный туман, NavMesh + `NavMeshObstacle (Carve)` на воротах | Unity 6 URP, Cinemachine 3, AI Navigation | Командная интеграция: Панчева Ксения (дизайн маршрута, палитра, нарративный set dressing, QA), Белиеско Игнат, Славгородская Яна, Стовпец Дмитрий |
| **Скрипты и игровая логика** | `Assets/Scripts/Universal/`, `Assets/Scripts/Village/` (`PlayerController`, `Interactable`, `VillageStoryController`, `VillageAmbienceController`, `WellHatchController`, `Ashgrove.Adaptive.*`) | C# / Unity 6 | Стовпец Дмитрий (программирование систем и интеграция) |

## 2. Сторонние пакеты и лицензии

| Ресурс / пакет | Источник | Лицензия | Использование в проекте |
| --- | --- | --- | --- |
| **Unity Engine 6000.3.8f1** + официальные пакеты (`URP 17.3.0`, `Cinemachine 3.1.7`, `AI Navigation 2.0.10`, `Input System 1.18.0`, `Localization 1.5.13`, `UGUI 2.0.0`, `TextMesh Pro`) | Unity Technologies (Unity Package Manager) | Unity Companion / Unity Terms of Service | Рендеринг URP, камера от 1-го лица, навигация ИИ, ввод, интерфейс |
| **Шрифт Liberation Sans** (`Assets/TextMesh Pro/Fonts/LiberationSans - OFL.txt`) | Red Hat / TextMesh Pro (встроенный ресурс) | SIL Open Font License (OFL) | Резервный шрифт интерфейса |
| **EmojiOne Attribution** (`Assets/TextMesh Pro/Sprites/EmojiOne Attribution.txt`) | TextMesh Pro (встроенный пакет) | CC-BY 4.0 (в составе TMP) | Встроенный ассет пакета TextMesh Pro |
| **MCP for Unity (`com.coplaydev.unity-mcp`)** | GitHub (`CoplayDev/unity-mcp`) | MIT License (Editor-only tool) | Инструмент инспекции сцены, валидации и рефакторинга в редакторе (не входит в финальный билд) |
| **Референсы (для исследования)** | *Fears to Fathom*, *Silent Hill*, *Chilla's Art*, *Puppet Combo* | Только как визуальные референсы в Геймдоке/мудборде (не используются как игровые ассеты) | Ориентиры атмосферы, тумана, ночного освещения и эстетики PS1 |

## 3. Инструменты и ресурсы, созданные с помощью ИИ (обязательное раскрытие)

| Область | Инструмент ИИ | Что именно создано / доработано | Контроль и интеграция команды |
| --- | --- | --- | --- |
| **Озвучка Миры и часть SFX** | ElevenLabs Voice Design & Sound Effects (`Tools/VillageSource/Audio/gen_audio.py`) | Базовые реплики голоса Миры (`Mira_Phone_01..05`, `Mira_Ghost_01, 06, 07`) и часть атмосферных SFX | Нарезка, телефонный полосовой фильтр, подводная реверберация и нормализация громкости выполнены в `process_voice.py` / `process_sfx.py`; маршрутизация настроена в `GameAudioMixer` |
| **Генераторы и ассистирование в Unity** | LLM / AI Coding Assistant (с поддержкой Unity MCP) | Помощь в написании Python-генераторов (`Tools/VillageSource/`), рефакторинге сценической сериализации (`VillageStoryController`, `VillageAmbienceController`), исправлении аффинного искажения потолков (`WardenCeilingMesh`, `CouncilCeilingMesh`), отладке коллизий и документации | Все изменения проверены командой в Unity 6, протестированы в Play Mode (обе концовки, 0 ошибок в консоли) и оформлены как сценические префабы |
