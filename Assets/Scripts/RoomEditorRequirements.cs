using UnityEngine;

// Шестая часть RoomEditor: встроенная справка «(?) Требования к загружаемым файлам».
// Открывается прямо из окон загрузки комнат (.blend/.glb), экспонатов (.glb), фото и видео (.mp4).
public partial class RoomEditor
{
    private bool requirementsOpen;
    private int requirementsTab; // 0 = Комнаты, 1 = Экспонаты, 2 = Фото и видео, 3 = Навигация и выходы
    private Vector2 requirementsScroll;

    public void OpenRequirements(int tabIndex = 0)
    {
        requirementsTab = Mathf.Clamp(tabIndex, 0, 3);
        requirementsScroll = Vector2.zero;
        requirementsOpen = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void CloseRequirements()
    {
        requirementsOpen = false;
    }

    void DrawRequirementsModal(float w, float h)
    {
        EnsureMenuStyles();
        Texture2D white = Texture2D.whiteTexture;

        GUI.color = new Color(0.08f, 0.09f, 0.12f, 0.42f);
        GUI.DrawTexture(new Rect(0f, 0f, w, h), white);
        GUI.color = Color.white;

        float pw = Mathf.Clamp(w * 0.58f, 540f, 780f);
        float ph = Mathf.Clamp(h * 0.76f, 430f, h - 100f);
        Rect panel = new Rect((w - pw) * 0.5f, Mathf.Max(60f, (h - ph) * 0.5f + 8f), pw, ph);

        Rect footerRect;
        Rect contentArea = MuseumUITheme.DrawParchmentDialog(panel, "ТЕХНИЧЕСКИЕ ТРЕБОВАНИЯ К ФАЙЛАМ МУЗЕЯ", out footerRect);

        GUILayout.BeginArea(contentArea);

        // Вкладки категорий требований
        GUILayout.BeginHorizontal();
        ReqTabBtn("Комнаты (.blend/.glb)", 0);
        GUILayout.Space(4f);
        ReqTabBtn("Экспонаты (.glb)", 1);
        GUILayout.Space(4f);
        ReqTabBtn("Фото и видео", 2);
        GUILayout.Space(4f);
        ReqTabBtn("Навигация и выходы", 3);
        GUILayout.EndHorizontal();

        GUILayout.Space(10f);
        requirementsScroll = GUILayout.BeginScrollView(requirementsScroll, GUILayout.ExpandHeight(true));

        if (requirementsTab == 0) DrawRoomRequirementsBody();
        else if (requirementsTab == 1) DrawExhibitRequirementsBody();
        else if (requirementsTab == 2) DrawMediaRequirementsBody();
        else DrawNavigationRequirementsBody();

        GUILayout.EndScrollView();
        GUILayout.EndArea();

        GUI.Label(new Rect(footerRect.x, footerRect.y, footerRect.width - 120f, footerRect.height), "Esc — закрыть справку", MuseumUITheme.ParchmentHint);
        if (GUI.Button(new Rect(footerRect.xMax - 112f, footerRect.y - 2f, 112f, 28f), "Закрыть", MuseumUITheme.PrimaryCtaButton))
            Defer(CloseRequirements);
    }

    void ReqTabBtn(string title, int idx)
    {
        if (GUILayout.Button(title, requirementsTab == idx ? MuseumUITheme.ButtonTabActive : filterStyle, GUILayout.Height(30f)))
            Defer(() => { requirementsTab = idx; requirementsScroll = Vector2.zero; });
    }

    void DrawRoomRequirementsBody()
    {
        GUILayout.Label("1. ФОРМАТЫ ЗАГРУЗКИ 3D-ЗАЛОВ (включая замки и открытые сцены)", headerStyle);
        GUILayout.Label(
            "• .blend (Blender 3.x / 4.x) — РЕКОМЕНДУЕТСЯ: сервер автоматически конвертирует сцену в .glb " +
            "и извлекает все источники света (AREA, SPOT, POINT, SUN) и окружение в lighting_presets.json.\n" +
            "• .glb (glTF 2.0 Binary) — прямой импорт 3D-сцены. Сервер автоматически распаковывает сжатие " +
            "Meshopt (EXT_meshopt_compression), Draco и KHR_mesh_quantization (например, модели из Tripo3D, Meshy, Sketchfab).\n" +
            "• Конструктор «+ Пустая комната» — создание зала без 3D-редактора (размеры, покраска/текстуры каждой стены отдельно, окна и виды за окном).",
            labelStyle);

        GUILayout.Space(8f);
        GUILayout.Label("2. МАСШТАБ, КООРДИНАТЫ И ГЕОМЕТРИЯ", headerStyle);
        GUILayout.Label(
            "• Единицы измерения: 1 единица = 1 метр (рекомендуемая высота потолков 4–12 м; рост посетителя ~2–3 м).\n" +
            "• Автомасштабирование AI-моделей: если у загруженного .glb высота < 2.2 м (как у Tripo3D), сервер автоматически " +
            "масштабирует зал до натуральных размеров, ставит пол на Y = 0 и включает двусторонний рендер стен.\n" +
            "• Точка спавна: после создания комнаты автоматически включается режим «Свободный полёт» (WASD + Space/Ctrl, [ / ] — масштаб, Enter — поставить точку входа).\n" +
            "• Рекомендуемый бюджет: до 300 000 – 500 000 треугольников, текстуры ≤ 2048×2048 (в .blend обязательно File → External Data → Pack Resources).\n" +
            "• Коллайдеры: определяются движком автоматически (точный MeshCollider для комнат, лестниц, арок и замков до 400k треугольников; автоматический BoxCollider для сверхтяжёлых мешей).\n" +
            "• Ключи доступа: при создании новой комнаты её ключ (EDIT_ROOM_<ID>) автоматически появляется на сервере в Кабинете администратора.",
            labelStyle);

        GUILayout.Space(8f);
        GUILayout.Label("3. НИКАКИХ «МАГИЧЕСКИХ ИМЁН» НЕ ТРЕБУЕТСЯ", headerStyle);
        GUILayout.Label(
            "• Не нужно называть дверь или стену специальным именем в Blender — любой объект (дверь, картина, экспонат) " +
            "расставляется внутри редактора, а выход назначается одной галочкой E → «Вернуться назад».",
            labelStyle);
    }

    void DrawExhibitRequirementsBody()
    {
        GUILayout.Label("1. ФОРМАТ И СОВМЕСТИМОСТЬ 3D-ЭКСПОНАТОВ", headerStyle);
        GUILayout.Label(
            "• Формат: .glb (glTF 2.0 Binary) с встроенными PBR-текстурами (BaseColor, Metallic/Roughness, Normal).\n" +
            "• Авто-распаковка на сервере: модели со сжатием Meshopt / Draco / Quantization (Tripo3D, Sketchfab, Blender) " +
            "автоматически приводятся к чистому стандарту glTF 2.0 для Unity glTFast.\n" +
            "• Максимальный размер файла: до 100 МБ (рекомендуется 1–25 МБ для быстрой загрузки посетителями).",
            labelStyle);

        GUILayout.Space(8f);
        GUILayout.Label("2. РЕКОМЕНДАЦИИ ПО МОДЕЛИРОВАНИЮ", headerStyle);
        GUILayout.Label(
            "• Единицы: метры (перед экспортом в Blender примените масштаб: Ctrl+A → All Transforms).\n" +
            "• Точка опоры (Origin): по центру нижней грани (на полу/подставке, Y = 0).\n" +
            "• Полигонаж: оптимально 5 000 – 80 000 треугольников на экспонат, текстуры 1024×1024 или 2048×2048.\n" +
            "• Ориентация: лицевая сторона объекта смотрит по оси +Z (или -Z, при размещении легко повернуть клавишами Q / E с шагом 90°).",
            labelStyle);

        GUILayout.Space(8f);
        GUILayout.Label("3. ИНТЕРАКТИВ ПОСЛЕ ЗАГРУЗКИ", headerStyle);
        GUILayout.Label(
            "• Нажмите I на любом поставленном экспонате, чтобы включить/выключить кнопки E (телепорт), " +
            "F (текст, фото или видео) и C (3D-осмотр на 360° в солнечной студии).",
            labelStyle);
    }

    void DrawMediaRequirementsBody()
    {
        GUILayout.Label("1. ИЗОБРАЖЕНИЯ (КАРТИНЫ, МОЛЬБЕРТЫ, КОЛЛАЖИ, ОБЛОЖКИ, ОКНА)", headerStyle);
        GUILayout.Label(
            "• Форматы: .jpg, .jpeg, .png, .webp.\n" +
            "• Рекомендуемое разрешение: от 1280×720 до 2560×1440 (до 4096 px по длинной стороне).\n" +
            "• Размер файла: рекомендуется до 5–10 МБ (максимум 100 МБ). Пропорции сохраняются автоматически (letterbox / crop-free).\n" +
            "• Где используются: картины в раме и без рамки (одиночная, карусель Q/R, коллаж 2×2 / 3×2 / 1+2), " +
            "мольберты, обложка ТВ-экрана, полноэкранное фото по F, вид за окном в конструкторе комнат.",
            labelStyle);

        GUILayout.Space(8f);
        GUILayout.Label("2. ВИДЕОРОЛИКИ (ТВ-ЭКРАН И КНОПКА F)", headerStyle);
        GUILayout.Label(
            "• Формат: .mp4 (строго рекомендуется кодек видео H.264 / AVC + звук AAC) или .webm (VP8/VP9).\n" +
            "• Разрешение: Full HD 1920×1080 (или HD 1280×720), 25–30 fps, битрейт 4–10 Мбит/с.\n" +
            "• Максимальный размер: до 100 МБ на файл. Сервер поддерживает HTTP Range-запросы для мгновенной потоковой буферизации.\n" +
            "• Режимы ТВ-экрана: «При подходе (≤ 2 м)», «Сразу при входе в зал» или «Вручную (без авто, запуск по E/F)».",
            labelStyle);
    }

    void DrawNavigationRequirementsBody()
    {
        GUILayout.Label("1. ДВУХСТОРОННЕЕ ПРАВИЛО ГАРАНТИРОВАННОГО ВЫХОДА", headerStyle);
        GUILayout.Label(
            "• Чтобы посетитель никогда не оказался заперт в комнате, на любую не-стартовую комнату можно поставить " +
            "телепорт (E) ТОЛЬКО после того, как внутри неё настроен хотя бы один выход (кнопка E → «Вернуться назад»).\n" +
            "• Редактор также не даст сохранить комнату (Ctrl+S), если удалить последний выход из зала, на который уже ведут телепорты.\n" +
            "• Для быстрого старта поставьте объект «Дверь (выход)» из каталога — выход E → «Вернуться назад» включён у неё автоматически.",
            labelStyle);

        GUILayout.Space(8f);
        GUILayout.Label("2. МНОГОУРОВНЕВЫЕ МАРШРУТЫ И ЗАЩИТА ОТ ЦИКЛОВ", headerStyle);
        GUILayout.Label(
            "• Поддерживается неограниченная вложенность: Главный холл → Крыло / Этаж → Зал → Подзал.\n" +
            "• При кольцевых связях (A ↔ B) навигационный стек автоматически обрезает повтор — зацикливание невозможно.\n" +
            "• При переходе на 2 и более комнат вглубь слева снизу появляется кнопка [H] «Маршрут», " +
            "открывающая последовательность пройденных залов для мгновенного возврата в любой из них.",
            labelStyle);
    }
}
