using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;

// Каталог редактора (вторая половина RoomEditor): панель справа с плитками-превью.
// Открывается кнопкой «Инструменты» или клавишей Tab, пока включён режим правки. Курсор в это время свободен.
//
// Вкладка «Предметы»: 3D-столы (Models/Furniture), награды и кубки (Models/Awards), загруженные модели (Models/load_models),
//   базовая мебель, экспозиция и фигуры. Нажали на плитку -> панель закрывается, предмет «в руке», ЛКМ ставит, ПКМ отменяет.
// Вкладка «Комнаты»: доступ по ключам, размер и вход текущей комнаты, создание новой из модели, переход, привязка к картине-порталу, удаление.
public partial class RoomEditor
{
    private enum MenuTab { Items, Rooms, Files }
    private enum ItemFilter { All, Special, Furniture3D, Awards3D, Uploaded, Basic }

    private class Entry
    {
        public string category = "";
        public ItemFilter filterGroup = ItemFilter.Basic;
        public string title;
        public string baseId;
        public string type = "furniture";
        public string shape = "cube";
        public string model;
        public string specialType = "";
        public string label;
        public string info;
        public Color color = Color.white;
        public Vector3 scale = Vector3.one;
        public Vector3 rot = Vector3.zero;
    }

    private bool menuOpen;
    private MenuTab tab = MenuTab.Items;
    private ItemFilter itemFilter = ItemFilter.All;
    private Vector2 scrollItems, scrollRooms, scrollFiles;
    private readonly List<Entry> allItems = new List<Entry>();         // предметы всех категорий в порядке показа
    private readonly List<Entry> roomModelEntries = new List<Entry>();
    private List<RoomInfo> roomList = new List<RoomInfo>();

    private PreviewRenderer previews;
    private bool previewing;
    private bool refreshingCatalog;

    private Entry newRoomModel;                 // выбранная модель для новой комнаты
    private bool creatingParametricRoom;        // режим создания пустой параметрической комнаты
    private string paramWText = "28", paramLText = "28", paramHText = "14";
    private string paramSurfaceKey = "N";       // выбранная поверхность в конструкторе ("FLOOR","CEILING","N","S","E","W")
    private bool paramShowSurfaceTexPicker;
    private int paramWindowTexPickerIdx = -1;
    private bool paramUploadingMedia;
    private string newRoomTitle = "", newRoomId = "";
    private string confirmDeleteId;             // комната, у которой нажали «Удалить» один раз
    private string menuMessage = "";
    private string heightText = "16.0";         // желаемая высота комнаты в метрах (под персонажа ростом ~5 м)
    private bool uploadingRoom;
    private bool uploadingModel;
    private string uploadModelFolder = "Awards";

    private float menuInnerWidth = 500f;
    private GUIStyle tileTitleStyle, tileBigStyle, headerStyle, filterStyle, tileDeleteStyle, tileDeleteConfirmStyle;

    // ---------- открытие и закрытие ----------

    async void OpenMenu()
    {
        menuOpen = true;
        menuMessage = "";
        confirmDeleteId = null;
        newRoomModel = null;
        creatingParametricRoom = false;
        paramShowSurfaceTexPicker = false;
        paramWindowTexPickerIdx = -1;
        if (movement != null) movement.enabled = false;   // иначе клик по панели снова захватит курсор
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        RefreshCatalog();

        await Session.RefreshPermissionsAsync();
        if (!ModelStore.ManifestLoaded) await ModelStore.LoadManifest();   // список моделей с сервера
        await ContentStore.SyncRooms();                                    // актуальные JSON комнат с сервера
        if (this == null || !menuOpen) return;

        RefreshCatalog();
        BuildPreviews();
    }

    async void RefreshFromServer()
    {
        if (refreshingCatalog) return;
        refreshingCatalog = true;
        menuMessage = "Обновляю список моделей, комнат и ключей с сервера...";
        try
        {
            await Session.RefreshPermissionsAsync();
            await ModelStore.ReloadManifest();
            await ContentStore.SyncRooms();
            if (this == null) return;
            RefreshCatalog();
            BuildPreviews();
            menuMessage = "Каталог обновлён.";
        }
        finally
        {
            refreshingCatalog = false;
        }
    }

    void CloseMenu(bool relockCursor = true)
    {
        if (!menuOpen) return;
        menuOpen = false;
        if (relockCursor)
        {
            if (movement != null) movement.enabled = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void Defer(System.Action a)
    {
        pending = a;
    }

    // ---------- наполнение каталога ----------

    static Entry Furniture(string title, string shape, Color color)
    {
        return new Entry { category = "Базовая мебель", filterGroup = ItemFilter.Basic, title = title, baseId = shape, shape = shape, color = color };
    }

    static Entry Shape(string title, string shape, Color color, Vector3 scale)
    {
        return new Entry { category = "Фигуры", filterGroup = ItemFilter.Basic, title = title, baseId = shape, shape = shape, color = color, scale = scale };
    }

    static string FriendlyModelTitle(string fileNameWithoutExt)
    {
        string s = fileNameWithoutExt ?? "";
        if (string.Equals(s, "Billiard_Table", StringComparison.OrdinalIgnoreCase)) return "Бильярдный стол";
        if (string.Equals(s, "Billiard_Cue_Rack", StringComparison.OrdinalIgnoreCase)) return "Стойка с киями";
        if (string.Equals(s, "Museum_Door", StringComparison.OrdinalIgnoreCase)) return "Дверь (выход)";
        if (string.Equals(s, "Lectern_Book", StringComparison.OrdinalIgnoreCase)) return "Кафедра с книгой";
        if (string.Equals(s, "Framed_Painting", StringComparison.OrdinalIgnoreCase)) return "Картина в раме";
        if (s.StartsWith("Table_", StringComparison.OrdinalIgnoreCase)) s = s.Substring(6);
        else if (s.StartsWith("Trophy_", StringComparison.OrdinalIgnoreCase)) s = s.Substring(7);
        else if (s.StartsWith("Example_", StringComparison.OrdinalIgnoreCase)) s = s.Substring(8);
        return s.Replace('_', ' ');
    }

    static bool IsSpecialDedicatedModel(string fileNameWithoutExt)
    {
        string low = (fileNameWithoutExt ?? "").ToLowerInvariant();
        return (low.Contains("billiard") && low.Contains("table"))
            || (low.Contains("cue") && low.Contains("rack"))
            || low == "framed_painting";
    }

    static string FindServerModelByPredicate(Func<string, bool> predicate)
    {
        List<string> dirs = new List<string> { "Models/Furniture", "Models/load_models", "Models/Items" };
        foreach (string extra in ModelStore.ListSubfolders())
        {
            if (!string.Equals(extra, "Models/Rooms", StringComparison.OrdinalIgnoreCase) && !dirs.Contains(extra))
                dirs.Add(extra);
        }
        foreach (string dir in dirs)
        {
            foreach (string rel in ModelStore.ListFiles(dir))
            {
                string raw = Path.GetFileNameWithoutExtension(rel);
                if (predicate(raw)) return rel;
            }
        }
        return null;
    }

    void AddServerModels(string folder, string categoryTitle, ItemFilter group, string objType, Color accent)
    {
        foreach (string rel in ModelStore.ListFiles(folder))
        {
            string rawName = Path.GetFileNameWithoutExtension(rel);
            // Спецобъекты (бильярд, стойка киев, картина в раме) показываем в разделе «Спецобъекты» без дублей
            if (IsSpecialDedicatedModel(rawName)) continue;

            string display = FriendlyModelTitle(rawName);
            allItems.Add(new Entry
            {
                category = categoryTitle,
                filterGroup = group,
                title = display,
                baseId = rawName,
                type = objType,
                model = rel,
                label = objType == "interactive" ? display : null,
                info = objType == "interactive" ? "Описание экспоната появится позже." : null,
                color = accent
            });
        }
    }

    void RefreshCatalog()
    {
        allItems.Clear();
        roomModelEntries.Clear();

        // 0. Спецобъекты (интерактив: Картина-галерея, Мольберт, ТВ-экран, Бильярд)
        string serverFramedPainting = FindServerModelByPredicate(n => n.Equals("Framed_Painting", StringComparison.OrdinalIgnoreCase));
        string serverBilliardTable = FindServerModelByPredicate(n => n.ToLowerInvariant().Contains("billiard") && n.ToLowerInvariant().Contains("table"));
        string serverCueRack = FindServerModelByPredicate(n => n.ToLowerInvariant().Contains("cue") && n.ToLowerInvariant().Contains("rack"));

        allItems.Add(new Entry
        {
            category = "Спецобъекты (интерактив)", filterGroup = ItemFilter.Special, title = "Картина в раме",
            baseId = "Framed_Painting", type = "portal",
            shape = "cube", model = serverFramedPainting, specialType = "canvas",
            label = "Новая картина", color = new Color(0.84f, 0.66f, 0.28f), scale = Vector3.one
        });
        allItems.Add(new Entry
        {
            category = "Спецобъекты (интерактив)", filterGroup = ItemFilter.Special, title = "Картина без рамки",
            baseId = "Frameless_Painting", type = "portal",
            shape = "cube", model = serverFramedPainting, specialType = "canvas",
            label = "Постер / фото", color = new Color(0.32f, 0.58f, 0.78f), scale = Vector3.one
        });
        allItems.Add(new Entry
        {
            category = "Спецобъекты (интерактив)", filterGroup = ItemFilter.Special, title = "Мольберт (галерея)",
            baseId = "Easel_Gallery", type = "interactive",
            shape = "easel", model = null, specialType = "easel",
            label = "Мольберт", color = new Color(0.55f, 0.36f, 0.20f), scale = Vector3.one
        });
        allItems.Add(new Entry
        {
            category = "Спецобъекты (интерактив)", filterGroup = ItemFilter.Special, title = "ТВ-экран (видео)",
            baseId = "TV_Screen", type = "interactive",
            shape = "tv_screen", model = null, specialType = "tv_screen",
            label = "ТВ-экран", color = new Color(0.18f, 0.45f, 0.68f), scale = Vector3.one
        });
        allItems.Add(new Entry
        {
            category = "Спецобъекты (интерактив)", filterGroup = ItemFilter.Special, title = "Бильярдный стол",
            baseId = "Billiard_Table", type = "furniture",
            shape = serverBilliardTable != null ? "cube" : "billiard_table",
            model = serverBilliardTable, specialType = "billiard_table",
            color = new Color(0.10f, 0.45f, 0.28f), scale = Vector3.one
        });
        allItems.Add(new Entry
        {
            category = "Спецобъекты (интерактив)", filterGroup = ItemFilter.Special, title = "Стойка с киями",
            baseId = "Billiard_Cue_Rack", type = "interactive",
            shape = serverCueRack != null ? "cube" : "cue_rack",
            model = serverCueRack, specialType = "cue_rack",
            label = "Стойка с киями", info = "Подойдите и нажмите E, чтобы взять или поставить бильярдный кий.",
            color = new Color(0.45f, 0.28f, 0.14f), scale = Vector3.one
        });

        // 1. 3D-модели с сервера: столы/мебель, награды/кубки, загруженные пользователем и прочие папки
        AddServerModels("Models/Furniture", "Столы и мебель (3D)", ItemFilter.Furniture3D, "furniture", new Color(0.68f, 0.50f, 0.32f));
        AddServerModels("Models/Awards", "Кубки и награды (3D)", ItemFilter.Awards3D, "interactive", new Color(0.92f, 0.74f, 0.28f));
        AddServerModels("Models/load_models", "Загруженные модели", ItemFilter.Uploaded, "furniture", new Color(0.45f, 0.80f, 0.72f));
        AddServerModels("Models/Items", "Модели (Items)", ItemFilter.Uploaded, "furniture", new Color(0.55f, 0.80f, 0.60f));

        // Подхватим любые дополнительные папки с предметами на сервере (кроме Rooms и уже добавленных)
        foreach (string dir in ModelStore.ListSubfolders())
        {
            if (string.Equals(dir, "Models/Rooms", StringComparison.OrdinalIgnoreCase)
                || string.Equals(dir, "Models/Furniture", StringComparison.OrdinalIgnoreCase)
                || string.Equals(dir, "Models/Awards", StringComparison.OrdinalIgnoreCase)
                || string.Equals(dir, "Models/load_models", StringComparison.OrdinalIgnoreCase)
                || string.Equals(dir, "Models/Items", StringComparison.OrdinalIgnoreCase))
                continue;

            string folderName = dir.Substring(dir.LastIndexOf('/') + 1);
            AddServerModels(dir, "Модели (" + folderName + ")", ItemFilter.Uploaded, "furniture", new Color(0.55f, 0.75f, 0.85f));
        }

        // 2. Встроенная базовая мебель, экспозиция и примитивы
        allItems.Add(Furniture("Стол (базовый)", "table", new Color(0.62f, 0.44f, 0.27f)));
        allItems.Add(Furniture("Стул", "chair", new Color(0.66f, 0.48f, 0.30f)));
        allItems.Add(Furniture("Скамья", "bench", new Color(0.55f, 0.38f, 0.24f)));
        allItems.Add(Furniture("Пьедестал", "pedestal", new Color(0.88f, 0.88f, 0.9f)));
        allItems.Add(Furniture("Стеллаж", "shelf", new Color(0.52f, 0.36f, 0.22f)));

        allItems.Add(new Entry
        {
            category = "Экспозиция", filterGroup = ItemFilter.Basic, title = "Картина-портал", baseId = "portal", type = "portal", shape = "cube",
            label = "Новая картина", color = new Color(0.35f, 0.55f, 0.85f),
            scale = new Vector3(3f, 2f, 0.04f), rot = new Vector3(0f, 0f, 180f)
        });
        allItems.Add(new Entry
        {
            category = "Экспозиция", filterGroup = ItemFilter.Basic, title = "Информационный стенд", baseId = "stand", type = "interactive", shape = "cube",
            label = "Информационный стенд", info = "Описание появится позже.",
            color = new Color(0.85f, 0.7f, 0.35f), scale = new Vector3(0.8f, 1.2f, 0.12f)
        });

        allItems.Add(Shape("Куб", "cube", new Color(0.8f, 0.8f, 0.82f), Vector3.one));
        allItems.Add(Shape("Сфера", "sphere", new Color(0.8f, 0.8f, 0.82f), Vector3.one));
        allItems.Add(Shape("Цилиндр", "cylinder", new Color(0.8f, 0.8f, 0.82f), new Vector3(1f, 0.5f, 1f)));
        allItems.Add(Shape("Платформа", "platform", new Color(0.65f, 0.65f, 0.7f), new Vector3(2f, 0.2f, 2f)));
        allItems[allItems.Count - 1].shape = "cube";
        allItems.Add(Shape("Перегородка", "wall", new Color(0.9f, 0.88f, 0.82f), new Vector3(3f, 2.5f, 0.2f)));
        allItems[allItems.Count - 1].shape = "cube";

        // Модели комнат: все .glb в Models и в Models/Rooms
        foreach (string rel in ModelStore.ListFiles("Models"))
            roomModelEntries.Add(new Entry { title = FriendlyModelTitle(Path.GetFileNameWithoutExtension(rel)), model = rel, color = new Color(0.45f, 0.6f, 0.9f) });
        foreach (string rel in ModelStore.ListFiles("Models/Rooms"))
            roomModelEntries.Add(new Entry { title = FriendlyModelTitle(Path.GetFileNameWithoutExtension(rel)), model = rel, color = new Color(0.45f, 0.6f, 0.9f) });

        roomList = ContentStore.ListRooms();
    }

    static string PreviewKey(Entry e)
    {
        return e.model != null ? "m:" + e.model : "s:" + e.shape + ":" + e.scale.x + "x" + e.scale.y + "x" + e.scale.z;
    }

    bool MatchesFilter(Entry e)
    {
        return itemFilter == ItemFilter.All || e.filterGroup == itemFilter;
    }

    // Рисуем превью по очереди, пока открыт каталог: сначала для текущей выбранной вкладки-фильтра
    async void BuildPreviews()
    {
        if (previewing || previews == null) return;
        previewing = true;
        try
        {
            List<Entry> ordered = new List<Entry>();
            foreach (Entry e in allItems)
                if (MatchesFilter(e)) ordered.Add(e);
            foreach (Entry e in allItems)
                if (!MatchesFilter(e)) ordered.Add(e);

            foreach (Entry e in ordered)
            {
                if (previews == null || !menuOpen) return;
                string key = PreviewKey(e);
                if (previews.Has(key)) continue;

                if (e.model != null) await previews.RenderModel(key, e.model);
                else previews.RenderShape(key, e.shape, e.scale, e.color);
            }
        }
        finally
        {
            previewing = false;
        }
    }

    string UniqueObjectId(string baseId)
    {
        for (int n = 1; n < 10000; n++)
        {
            string id = baseId + "_" + n;
            bool used = false;
            if (loader.Data != null && loader.Data.objects != null)
                foreach (ObjectData o in loader.Data.objects)
                    if (o.id == id) { used = true; break; }
            if (!used) return id;
        }
        return baseId + "_x";
    }

    static string Hex(Color c)
    {
        return "#" + ColorUtility.ToHtmlStringRGB(c);
    }

    static float[] V(Vector3 v)
    {
        return new float[] { v.x, v.y, v.z };
    }

    static bool TryParseNumber(string text, out float value)
    {
        return float.TryParse((text ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    // ---------- действия ----------

    async void SpawnEntry(Entry e)
    {
        if (loader == null || loader.Data == null || cam == null) return;
        if (!RequireRoomAccess()) return;
        if (spawning)
        {
            ShowToast("Подождите, предыдущий предмет ещё загружается...");
            return;
        }

        spawning = true;
        try
        {
            if (!string.IsNullOrEmpty(e.model))
                ShowToast("Загружаю модель: " + e.title + "...");

            Vector3 p = cam.position + cam.forward * 3f;
            ObjectData o = new ObjectData();
            o.id = UniqueObjectId(e.baseId);
            o.type = e.type;
            o.shape = e.shape;
            o.model = e.model;
            o.specialType = e.specialType ?? "";
            o.label = e.label;
            o.info = e.info;
            o.color = Hex(e.color);
            o.pos = V(p);
            o.rot = V(e.rot);
            o.scale = V(e.scale);

            // Готовые умные пресеты E/F/C и масштаба для базовых музейных 3D-объектов (дверь, кафедра, картина в раме)
            string baseLow = (e.baseId ?? "").ToLowerInvariant();
            if (baseLow == "museum_door")
            {
                float s = Mathf.Clamp(loader.GetPlayerWorldHeight() * 0.64f, 1.0f, 4.0f);
                o.type = "portal";
                o.label = "Выход";
                o.scale = new float[] { s, s, s };
                o.interactionConfigured = true;
                o.eEnabled = true;
                o.eMode = "back";
                o.fEnabled = false;
                o.cEnabled = false;
            }
            else if (baseLow == "lectern_book")
            {
                o.type = "info";
                o.label = "Кафедра с книгой";
                o.info = "Нажмите I в режиме редактирования, чтобы ввести текст описания.";
                o.interactionConfigured = true;
                o.eEnabled = false;
                o.fEnabled = true;
                o.fType = "text";
                o.cEnabled = false;
            }
            else if (baseLow == "framed_painting" || baseLow == "frameless_painting")
            {
                bool frameless = baseLow == "frameless_painting";
                o.type = "portal";
                o.specialType = "canvas";
                o.label = frameless ? "Постер / фото" : "Новая картина";
                o.interactionConfigured = true;
                o.eEnabled = false;
                o.eMode = "room";
                o.fEnabled = false;
                o.cEnabled = false;
                if (frameless)
                    o.specialJson = "{\"mode\":\"single\",\"collageLayout\":\"2x2\",\"frameStyle\":\"none\",\"showPlaque\":false,\"allowFullscreen\":true,\"slides\":[]}";
            }
            else if (o.specialType == "easel" || o.specialType == "tv_screen")
            {
                o.interactionConfigured = true;
                o.eEnabled = false;
                o.fEnabled = false;
                o.cEnabled = false;
            }

            RoomObject ro = await loader.AddObject(o);
            if (this == null) return;

            if (ro == null)
            {
                ShowToast("Не удалось создать предмет");
                return;
            }

            if (!Active || !CanEditCurrentRoom())
            {
                loader.RemoveObject(ro);
                return;
            }

            selected = ro;
            BeginGrab();            // предмет «в руке»: следует за прицелом, ЛКМ ставит
            grabIsNew = true;
            dragHold = false;
            MarkDirty();
            ShowToast("ЛКМ — поставить, ПКМ — отмена");
        }
        finally
        {
            spawning = false;
        }
    }

    // Переход в другую комнату (несохранённые правки не даём потерять случайно)
    async void GoToRoom(string id)
    {
        if (dirty)
        {
            menuMessage = "Сначала сохраните комнату (Ctrl+S) или отмените правки (F5).";
            return;
        }

        CloseMenu();
        reloading = true;
        grabbing = false;
        bool ok = await loader.LoadRoom(id);
        if (ok) RoomNavigation.ResetToRoom(loader.CurrentRoomId);
        reloading = false;
        ShowToast(ok ? "Вы в комнате: " + (loader.Data != null ? loader.Data.title : id) : "Не удалось открыть комнату " + id);
    }

    async void UploadRoomFileAsync(bool isBlend)
    {
        if (uploadingRoom) return;
        if (!Session.CanCreateRooms())
        {
            menuMessage = "Загрузка комнат доступна администратору или модератору с ключом CREATE_ROOMS.";
            return;
        }

        string filter = isBlend
            ? "Сцена Blender (*.blend)\0*.blend\0Все файлы (*.*)\0*.*\0"
            : "3D-модель GLB (*.glb)\0*.glb\0Все файлы (*.*)\0*.*\0";
        string path = MediaStore.PickFileDialog(isBlend ? "Выберите .blend-сцену комнаты (со светом)" : "Выберите .glb-модель комнаты", filter, isBlend ? "blend" : "glb");
        if (string.IsNullOrEmpty(path)) return;

        uploadingRoom = true;
        menuMessage = isBlend
            ? "Отправляю .blend на сервер (Blender конвертирует в .glb и извлекает свет)..."
            : "Отправляю .glb-комнату на сервер...";

        try
        {
            MediaStore.UploadResult res = isBlend
                ? await MediaStore.UploadBlendRoomAsync(path)
                : await MediaStore.UploadModelFileAsync(path, "Rooms");

            if (this == null) return;
            if (res == null || !res.ok || string.IsNullOrEmpty(res.modelPath))
            {
                menuMessage = res != null && !string.IsNullOrEmpty(res.res) ? res.res : "Ошибка загрузки комнаты на сервер.";
                return;
            }

            if (isBlend)
                await RoomLighting.SyncPresetsFromServerAsync();
            await ModelStore.ReloadManifest();
            if (this == null) return;

            RefreshCatalog();
            string cleanName = Path.GetFileNameWithoutExtension(res.modelPath);
            newRoomModel = new Entry { title = FriendlyModelTitle(cleanName), model = res.modelPath, color = new Color(0.45f, 0.6f, 0.9f) };
            newRoomTitle = FriendlyModelTitle(cleanName);
            string autoId = Regex.Replace(cleanName.ToLowerInvariant(), "[^a-z0-9_]+", "_").Trim('_');
            if (string.IsNullOrEmpty(autoId)) autoId = "room_" + (roomList.Count + 1);
            newRoomId = EnsureUniqueRoomId(autoId);

            menuMessage = isBlend
                ? $"Готово! Сконвертировано: {res.lightsCount} ламп, {res.emissivesCount} эмиссий{(res.hasSun ? ", + SUN" : "")}. Задайте название и нажмите «Создать»."
                : "Модель комнаты загружена на сервер! Задайте название и нажмите «Создать».";
        }
        finally
        {
            uploadingRoom = false;
        }
    }

    async void UploadExhibitModelAsync()
    {
        if (uploadingModel) return;
        string path = MediaStore.PickFileDialog("Выберите 3D-экспонат (.glb)", "3D-модель GLB (*.glb)\0*.glb\0Все файлы (*.*)\0*.*\0", "glb");
        if (string.IsNullOrEmpty(path)) return;

        uploadingModel = true;
        menuMessage = $"Загружаю 3D-экспонат в Models/{uploadModelFolder}...";
        try
        {
            MediaStore.UploadResult res = await MediaStore.UploadModelFileAsync(path, uploadModelFolder);
            if (this == null) return;
            if (res == null || !res.ok)
            {
                menuMessage = res != null && !string.IsNullOrEmpty(res.res) ? res.res : "Ошибка загрузки .glb";
                return;
            }
            await ModelStore.ReloadManifest();
            if (this == null) return;
            RefreshCatalog();
            BuildPreviews();
            menuMessage = "Модель загружена на сервер и появилась в каталоге!";
        }
        finally
        {
            uploadingModel = false;
        }
    }

    string EnsureUniqueRoomId(string baseId)
    {
        string candidate = baseId.Length > 34 ? baseId.Substring(0, 34) : baseId;
        bool exists = false;
        foreach (RoomInfo r in roomList)
            if (string.Equals(r.id, candidate, StringComparison.OrdinalIgnoreCase)) { exists = true; break; }
        if (!exists) return candidate;
        for (int i = 2; i < 999; i++)
        {
            string next = candidate + "_" + i;
            bool clash = false;
            foreach (RoomInfo r in roomList)
                if (string.Equals(r.id, next, StringComparison.OrdinalIgnoreCase)) { clash = true; break; }
            if (!clash) return next;
        }
        return candidate + "_" + UnityEngine.Random.Range(1000, 9999);
    }

    async void CreateRoom()
    {
        if (!Session.CanCreateRooms())
        {
            menuMessage = "Создание новых комнат доступно администратору или модератору с ключом CREATE_ROOMS.";
            return;
        }

        string id = (newRoomId ?? "").Trim().ToLower();
        string title = (newRoomTitle ?? "").Trim();

        if (dirty) { menuMessage = "Сначала сохраните текущую комнату (Ctrl+S) или отмените правки (F5)."; return; }
        if (title.Length == 0) { menuMessage = "Введите название комнаты."; return; }
        if (!Regex.IsMatch(id, "^[a-z0-9_]{1,40}$")) { menuMessage = "ID: только латинские буквы, цифры и _ (до 40 знаков)."; return; }
        foreach (RoomInfo r in roomList)
            if (r.id == id) { menuMessage = "Комната с таким ID уже есть."; return; }

        RoomData d = BuildRoomData(id, title, newRoomModel.model);
        await ContentStore.SaveRoom(id, JsonUtility.ToJson(d, true));

        CloseMenu();
        reloading = true;
        grabbing = false;
        bool ok = await loader.LoadRoom(id);
        if (this == null) return;

        if (ok)
        {
            RoomNavigation.ResetToRoom(id);
            dirty = false;
            // Запускаем удобный режим «Свободный полёт / Призрак» для выбора спавна и масштаба (даже в замках и сценах с пейзажем!)
            StartFreeFlySetup($"Комната «{title}» открыта! Пролетите внутрь, подгоните масштаб ([ / ]) и нажмите Enter для точки появления.");
        }
        else
        {
            ShowToast("Не удалось открыть созданную комнату " + id);
        }
        reloading = false;
    }

    // Создаёт чистые настройки новой комнаты с MeshCollider по умолчанию (для замков/арок/проёмов)
    // и флагом needsSpawnSetup для режима «Свободный полёт» при первом входе.
    RoomData BuildRoomData(string id, string title, string modelPath)
    {
        RoomData d = new RoomData();
        d.id = id;
        d.title = title;
        d.roomModel = modelPath;
        d.roomModelScale = new float[] { 1f, 1f, 1f };
        d.colliders = "mesh";
        d.spawn = new float[] { 0f, 3f, 0f };
        d.spawnYaw = 0f;
        d.modelLightScale = 0.02f;
        d.modelLightRange = 18f;
        d.lightBrightness = 1f;
        d.lightWarmth = 0f;
        d.outdoorSun = false;
        d.needsSpawnSetup = true;
        d.objects = new ObjectData[0];
        return d;
    }

    void BindRoomToSelected(RoomInfo r)
    {
        if (!RequireRoomAccess()) return;
        if (selected == null || selected.data == null) return;
        string selSp = selected.data.GetSpecialType();
        if (!string.IsNullOrEmpty(selSp) && selSp != "canvas" && selSp != "easel")
        {
            menuMessage = "Этот спецобъект нельзя назначить обычным порталом.";
            return;
        }
        if (!RoomNavigation.CanLinkTeleportTo(loader.CurrentRoomId, r.id, loader.Data, out string err, out string warn))
        {
            menuMessage = err;
            ShowToast(err);
            return;
        }

        selected.data.EnsureInteractionDefaults();
        selected.data.eEnabled = true;
        selected.data.eMode = "room";
        selected.data.target = r.id;
        selected.data.interactionConfigured = true;
        if (string.IsNullOrWhiteSpace(selected.data.label) || selected.data.label == "Новая картина")
            selected.data.label = r.title;
        MarkDirty();
        CloseMenu();
        ShowToast(string.IsNullOrEmpty(warn)
            ? $"Объект теперь ведёт в: {r.title} (E). Не забудьте сохранить (Ctrl+S)."
            : $"Назначено: {r.title}. {warn}");
    }

    async void DeleteRoomNow(string id)
    {
        if (!Session.CanDeleteRoom(id))
        {
            menuMessage = "Удалять комнаты может только администратор.";
            confirmDeleteId = null;
            return;
        }
        if (id == loader.CurrentRoomId) { menuMessage = "Нельзя удалить комнату, в которой вы находитесь."; confirmDeleteId = null; return; }
        if (id == loader.startRoomId) { menuMessage = "Стартовую комнату удалять нельзя."; confirmDeleteId = null; return; }

        confirmDeleteId = null;
        menuMessage = "Удаляю комнату на сервере...";
        bool deleted = await ContentStore.DeleteRoom(id);
        menuMessage = deleted ? "Комната удалена." : "Не удалось удалить комнату: сервер не ответил.";
        roomList = ContentStore.ListRooms();
    }

    async void SetStartRoomNow(string id, string title)
    {
        if (!Session.IsAdmin)
        {
            menuMessage = "Назначать стартовую комнату может только администратор.";
            return;
        }
        menuMessage = "Сохраняю стартовую комнату на сервере...";
        bool ok = await ContentStore.SetStartRoomAsync(id);
        if (ok)
        {
            loader.startRoomId = id;
            menuMessage = $"Стартовая комната изменена: «{title}» ({id}).";
            ShowToast($"★ Стартовая комната: {title}");
        }
        else
        {
            menuMessage = "Не удалось сохранить стартовую комнату на сервере.";
        }
    }

    // Меняет масштаб модели комнаты, сохраняет и перезагружает комнату (так пересчитываются зоны кафедр и коллайдеры)
    void ApplyRoomScale(float newScale)
    {
        if (!RequireRoomAccess()) return;
        if (newScale < 0.01f || newScale > 100f) { menuMessage = "Масштаб должен быть от 0.01 до 100."; return; }

        loader.SetRoomModelScale(newScale);
        Save();
        CloseMenu();
        Reload();
    }

    void FitRoomHeight()
    {
        if (!RequireRoomAccess()) return;
        float target;
        if (!TryParseNumber(heightText, out target) || target < 1f || target > 50f) { menuMessage = "Введите высоту комнаты в метрах, например 4.8."; return; }

        Bounds b;
        if (!loader.TryGetRoomModelBounds(out b) || b.size.y < 0.0001f) { menuMessage = "У модели комнаты нет видимой геометрии."; return; }

        ApplyRoomScale(loader.RoomModelScale * target / b.size.y);
    }

    void SetSpawnHere()
    {
        if (!RequireRoomAccess()) return;
        loader.SetSpawnToPlayer();
        MarkDirty();
        menuMessage = "Вход в комнату теперь здесь. Нажмите Ctrl+S, чтобы сохранить.";
    }

    // ---------- рисование ----------

    void EnsureMenuStyles()
    {
        MuseumUITheme.EnsureInitialized();
        if (tileTitleStyle != null) return;

        tileTitleStyle = MuseumUITheme.TileTitle;
        tileBigStyle = MuseumUITheme.TileBig;
        headerStyle = MuseumUITheme.HeaderBrass;
        filterStyle = MuseumUITheme.ButtonSmall;

        tileDeleteStyle = new GUIStyle(MuseumUITheme.ButtonSmall)
        {
            font = MuseumUITheme.SansBoldFont ?? MuseumUITheme.SansFont,
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0),
            contentOffset = new Vector2(0f, -1f)
        };
        MuseumUITheme.SetAllTextStates(tileDeleteStyle, MuseumUITheme.InkGraphite);
        tileDeleteStyle.hover.textColor = MuseumUITheme.NasaRed;
        tileDeleteStyle.active.textColor = MuseumUITheme.NasaRed;

        tileDeleteConfirmStyle = new GUIStyle(MuseumUITheme.ButtonDanger)
        {
            font = MuseumUITheme.SansBoldFont ?? MuseumUITheme.SansFont,
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0),
            contentOffset = new Vector2(0f, -1f)
        };
        MuseumUITheme.SetAllTextStates(tileDeleteConfirmStyle, Color.white);
    }

    void DrawMenu(float w, float h, Texture2D white)
    {
        EnsureMenuStyles();

        float pw = Mathf.Min(640f, w * 0.52f);
        Rect panel = new Rect(w - pw - 16f, 62f, pw, h - 78f);
        menuInnerWidth = panel.width - 36f - 22f;   // минус поля и полоса прокрутки

        MuseumUITheme.DrawWoodPanel(panel, 0.90f, true);

        GUILayout.BeginArea(new Rect(panel.x + 18f, panel.y + 14f, panel.width - 36f, panel.height - 28f));

        GUILayout.BeginHorizontal();
        GUILayout.Label("ИНСТРУМЕНТЫ // " + Session.RoleLabel.ToUpperInvariant(), boldStyle);
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("ОБНОВИТЬ", filterStyle, GUILayout.Width(100f), GUILayout.Height(32f)))
            Defer(RefreshFromServer);
        GUILayout.Space(4f);
        if (GUILayout.Button("ЗАКРЫТЬ (TAB)", filterStyle, GUILayout.Width(128f), GUILayout.Height(32f)))
            Defer(() => CloseMenu());
        GUILayout.EndHorizontal();

        GUILayout.Space(6f);
        GUILayout.BeginHorizontal();
        TabButton("ПРЕДМЕТЫ", MenuTab.Items);
        GUILayout.Space(6f);
        TabButton("КОМНАТЫ", MenuTab.Rooms);
        GUILayout.Space(6f);
        TabButton("ФАЙЛЫ", MenuTab.Files);
        GUILayout.EndHorizontal();
        GUILayout.Space(8f);

        if (tab == MenuTab.Items) DrawItemsTab();
        else if (tab == MenuTab.Rooms) DrawRoomsTab();
        else DrawFilesTab();

        if (!string.IsNullOrEmpty(menuMessage))
        {
            GUILayout.Space(6f);
            Color prevC = GUI.contentColor;
            GUI.contentColor = MuseumUITheme.NasaRed;
            GUILayout.Label(menuMessage, labelStyle);
            GUI.contentColor = prevC;
        }

        GUILayout.EndArea();
    }

    void TabButton(string text, MenuTab t)
    {
        GUIStyle st = tab == t ? MuseumUITheme.ButtonTabActive : buttonStyle;
        if (GUILayout.Button(text, st, GUILayout.Height(38f)))
            Defer(() => { tab = t; menuMessage = ""; confirmDeleteId = null; });
    }

    void FilterButton(string text, ItemFilter f)
    {
        GUIStyle st = itemFilter == f ? MuseumUITheme.ButtonFilterActive : filterStyle;
        if (GUILayout.Button(text, st, GUILayout.Height(30f)))
            Defer(() => { itemFilter = f; scrollItems = Vector2.zero; BuildPreviews(); });
    }

    // ---------- вкладка «Предметы» ----------

    void DrawItemsTab()
    {
        bool canEdit = CanEditCurrentRoom();
        if (!canEdit)
        {
            Color prevC = GUI.contentColor;
            GUI.contentColor = MuseumUITheme.AccentWarn;
            GUILayout.Label("Нет ключа доступа к комнате «" + CurrentRoomTitle() + "». Размещение предметов здесь заблокировано. Перейдите во вкладку «Комнаты» или запросите ключ в личном кабинете.", labelStyle);
            GUI.contentColor = prevC;
            GUILayout.Space(6f);
        }

        if (selected != null && canEdit)
        {
            if (GUILayout.Button("⚙ Настроить выбранный объект: " + Describe(selected) + "  (I)", MuseumUITheme.PrimaryCtaButton, GUILayout.Height(34f)))
                Defer(OpenInspector);
            GUILayout.Space(6f);
        }

        // Загрузка своего 3D-экспоната (.glb) на сервер
        GUILayout.BeginHorizontal();
        GUILayout.Label("Загрузить .glb в:", smallStyle, GUILayout.Width(118f));
        if (GUILayout.Button("Награды", uploadModelFolder == "Awards" ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(26f)))
            uploadModelFolder = "Awards";
        if (GUILayout.Button("Мебель", uploadModelFolder == "Furniture" ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(26f)))
            uploadModelFolder = "Furniture";
        if (GUILayout.Button("Свои", uploadModelFolder == "load_models" ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(26f)))
            uploadModelFolder = "load_models";
        GUI.enabled = !uploadingModel;
        if (GUILayout.Button(uploadingModel ? "Загрузка..." : "+ Выбрать .glb", MuseumUITheme.PrimaryCtaButton, GUILayout.Width(118f), GUILayout.Height(26f)))
            Defer(UploadExhibitModelAsync);
        GUI.enabled = true;
        if (GUILayout.Button("?", filterStyle, GUILayout.Width(28f), GUILayout.Height(26f)))
            Defer(() => OpenRequirements(1));
        GUILayout.EndHorizontal();
        GUILayout.Space(6f);

        GUILayout.BeginHorizontal();
        FilterButton("Все", ItemFilter.All);
        FilterButton("Спец", ItemFilter.Special);
        FilterButton("Мебель", ItemFilter.Furniture3D);
        FilterButton("Награды", ItemFilter.Awards3D);
        FilterButton("Свои", ItemFilter.Uploaded);
        FilterButton("Базовые", ItemFilter.Basic);
        GUILayout.EndHorizontal();
        GUILayout.Space(6f);

        scrollItems = GUILayout.BeginScrollView(scrollItems, false, false, GUILayout.ExpandHeight(true));

        GUILayout.Label("Нажмите на предмет: он окажется «в руке». ЛКМ — поставить, ПКМ — отмена.", smallStyle);
        GUILayout.Space(4f);

        string lastCategory = null;
        List<Entry> group = new List<Entry>();
        int shownCount = 0;

        foreach (Entry e in allItems)
        {
            if (!MatchesFilter(e)) continue;
            shownCount++;
            if (lastCategory != null && e.category != lastCategory)
            {
                DrawGroup(lastCategory, group, canEdit);
                group.Clear();
            }
            lastCategory = e.category;
            group.Add(e);
        }
        if (group.Count > 0) DrawGroup(lastCategory, group, canEdit);

        if (shownCount == 0)
        {
            GUILayout.Space(12f);
            GUILayout.Label("В этой категории пока нет моделей. Нажмите «Обновить» или загрузите .glb на сервер.", smallStyle);
        }

        GUILayout.EndScrollView();
    }

    void DrawGroup(string category, List<Entry> list, bool canEdit)
    {
        GUILayout.Space(8f);
        GUILayout.Label(category.ToUpper() + " (" + list.Count + ")", headerStyle);

        const int cols = 3;
        const float gap = 10f;
        float tile = Mathf.Max(60f, (menuInnerWidth - gap * (cols - 1)) / cols);
        float tileH = tile + 30f;

        for (int i = 0; i < list.Count; i += cols)
        {
            Rect row = GUILayoutUtility.GetRect(menuInnerWidth, tileH + gap);
            for (int k = 0; k < cols && i + k < list.Count; k++)
            {
                Entry e = list[i + k];
                Rect r = new Rect(row.x + k * (tile + gap), row.y, tile, tileH);
                RenderTexture preview = previews != null ? previews.Get(PreviewKey(e)) : null;
                DrawTile(r, e.title, preview, e.color, () =>
                {
                    if (!RequireRoomAccess()) return;
                    CloseMenu();
                    SpawnEntry(e);
                }, canEdit, e.model);
            }
        }
    }

    static bool IsProtectedServerModel(string modelRelPath)
    {
        if (string.IsNullOrEmpty(modelRelPath)) return true;
        string norm = modelRelPath.Replace('\\', '/');
        return norm.EndsWith("/hall.glb", System.StringComparison.OrdinalIgnoreCase)
            || norm.EndsWith("/Framed_Painting.glb", System.StringComparison.OrdinalIgnoreCase)
            || norm.EndsWith("/Lectern_Book.glb", System.StringComparison.OrdinalIgnoreCase)
            || norm.EndsWith("/Museum_Door.glb", System.StringComparison.OrdinalIgnoreCase);
    }

    // Плитка: картинка (или цветной квадрат с буквой, пока превью рисуется) и название под ней.
    // Для серверных .glb моделей у администратора в правом верхнем углу отображается кнопка удаления (× -> ?).
    void DrawTile(Rect r, string title, Texture preview, Color accent, System.Action onClick, bool enabled = true, string deletableModelPath = null)
    {
        Texture2D white = Texture2D.whiteTexture;
        bool showDel = Session.IsAdmin && !filesBusy && !string.IsNullOrEmpty(deletableModelPath) && !IsProtectedServerModel(deletableModelPath);
        string delKey = showDel ? ("tile_model:" + deletableModelPath) : null;
        bool delConfirm = showDel && confirmDeleteFileKey == delKey;
        Rect delRect = new Rect(r.xMax - (delConfirm ? 30f : 26f), r.y + 4f, delConfirm ? 26f : 22f, 22f);
        bool overDel = showDel && delRect.Contains(Event.current.mousePosition);
        bool hover = enabled && !overDel && r.Contains(Event.current.mousePosition);

        MuseumUITheme.DrawTileBackground(r, hover, enabled);

        const float pad = 6f;
        Rect img = new Rect(r.x + pad, r.y + pad, r.width - 2f * pad, r.width - 2f * pad);
        if (preview != null)
        {
            GUI.color = enabled ? Color.white : new Color(0.6f, 0.6f, 0.6f, 0.7f);
            GUI.DrawTexture(img, preview, ScaleMode.ScaleToFit, false);
        }
        else
        {
            GUI.color = Color.Lerp(MuseumUITheme.SurfaceSlate, accent, enabled ? 0.35f : 0.12f);
            GUI.DrawTexture(img, white);
            GUI.color = enabled ? MuseumUITheme.InkBlack : MuseumUITheme.InkMuted;
            string mono = string.IsNullOrEmpty(title) ? "?" : title.Substring(0, 1).ToUpper();
            GUI.Label(img, mono, tileBigStyle);
        }

        GUI.color = enabled ? Color.white : new Color(0.6f, 0.6f, 0.6f, 0.8f);
        GUI.Label(new Rect(r.x + 4f, img.yMax + 2f, r.width - 8f, 24f), title, tileTitleStyle);
        GUI.color = Color.white;

        bool delClicked = false;
        if (showDel)
        {
            if (GUI.Button(delRect, delConfirm ? "?" : "×", delConfirm ? tileDeleteConfirmStyle : tileDeleteStyle))
            {
                delClicked = true;
                string capturedPath = deletableModelPath;
                string capturedTitle = title;
                string capturedKey = delKey;
                Defer(() =>
                {
                    if (confirmDeleteFileKey == capturedKey)
                        _ = DeleteModelNowAsync(capturedPath);
                    else
                    {
                        confirmDeleteFileKey = capturedKey;
                        menuMessage = $"Нажмите «?» на плитке «{capturedTitle}», чтобы удалить файл {Path.GetFileName(capturedPath)} с сервера.";
                    }
                });
            }
        }

        if (!delClicked && !overDel && GUI.Button(r, GUIContent.none, GUIStyle.none))
        {
            if (enabled) Defer(onClick);
            else Defer(() => menuMessage = Session.GetRoomAccessDeniedMessage(CurrentRoomTitle()));
        }
    }

    // ---------- вкладка «Комнаты» ----------

    void DrawRoomsTab()
    {
        scrollRooms = GUILayout.BeginScrollView(scrollRooms, false, false, GUILayout.ExpandHeight(true));

        DrawCurrentRoomCard();

        // --- создание комнаты ---
        GUILayout.Space(14f);
        GUILayout.BeginHorizontal();
        GUILayout.Label("НОВАЯ КОМНАТА (.BLEND / .GLB / КОНСТРУКТОР)", headerStyle, GUILayout.ExpandWidth(true));
        if (GUILayout.Button("? Требования", filterStyle, GUILayout.Width(112f), GUILayout.Height(24f)))
            Defer(() => OpenRequirements(0));
        GUILayout.EndHorizontal();
        if (!Session.CanCreateRooms())
        {
            GUILayout.Label("Создание новых комнат доступно администратору или модератору с ключом CREATE_ROOMS.", smallStyle);
        }
        else if (creatingParametricRoom)
        {
            DrawCreateParametricRoomForm();
        }
        else if (newRoomModel == null)
        {
            GUILayout.BeginHorizontal();
            GUI.enabled = !uploadingRoom;
            if (GUILayout.Button(uploadingRoom ? "Конвертация..." : "+ .blend (со светом)", MuseumUITheme.PrimaryCtaButton, GUILayout.Height(34f)))
                Defer(() => UploadRoomFileAsync(true));
            GUILayout.Space(4f);
            if (GUILayout.Button("+ .glb модель", buttonStyle, GUILayout.Height(34f)))
                Defer(() => UploadRoomFileAsync(false));
            GUILayout.Space(4f);
            if (GUILayout.Button("+ Пустая комната", MuseumUITheme.ButtonTabActive, GUILayout.Height(34f)))
                Defer(() =>
                {
                    creatingParametricRoom = true;
                    newRoomTitle = "Новый зал";
                    newRoomId = EnsureUniqueRoomId("hall_" + (roomList.Count + 1));
                    paramWText = "28"; paramLText = "28"; paramHText = "14";
                    menuMessage = "";
                });
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);

            GUILayout.Label("Или выберите уже загруженную 3D-комнату с сервера:", smallStyle);
            if (roomModelEntries.Count == 0)
                GUILayout.Label("Моделей нет. Положите .glb в models/Rooms на сервере.", smallStyle);

            const int cols = 3;
            const float gap = 10f;
            float tile = Mathf.Max(60f, (menuInnerWidth - gap * (cols - 1)) / cols);
            float tileH = tile + 30f;
            for (int i = 0; i < roomModelEntries.Count; i += cols)
            {
                Rect row = GUILayoutUtility.GetRect(menuInnerWidth, tileH + gap);
                for (int k = 0; k < cols && i + k < roomModelEntries.Count; k++)
                {
                    Entry m = roomModelEntries[i + k];
                    Rect r = new Rect(row.x + k * (tile + gap), row.y, tile, tileH);
                    DrawTile(r, m.title, null, m.color, () =>
                    {
                        newRoomModel = m;
                        newRoomTitle = "";
                        newRoomId = "room_" + (roomList.Count + 1);
                        menuMessage = "";
                    }, true, m.model);
                }
            }
        }
        else
        {
            GUILayout.Label("Модель: " + newRoomModel.model, smallStyle);
            GUILayout.Label("Название (как увидят пользователи):", smallStyle);
            newRoomTitle = GUILayout.TextField(newRoomTitle, 60, fieldStyle, GUILayout.Height(36f));
            GUILayout.Label("ID (латиницей, например ivitsh):", smallStyle);
            newRoomId = GUILayout.TextField(newRoomId, 40, fieldStyle, GUILayout.Height(36f));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Создать и войти", buttonStyle, GUILayout.Height(40f))) Defer(CreateRoom);
            if (GUILayout.Button("Назад", buttonStyle, GUILayout.Height(40f))) Defer(() => { newRoomModel = null; menuMessage = ""; });
            GUILayout.EndHorizontal();
        }

        // --- существующие комнаты ---
        GUILayout.Space(14f);
        GUILayout.Label("ВСЕ КОМНАТЫ", headerStyle);

        bool canEditCurrent = CanEditCurrentRoom();
        string curSelSp = selected != null && selected.data != null ? selected.data.GetSpecialType() : "";
        bool objCanLink = canEditCurrent && selected != null && selected.data != null && (string.IsNullOrEmpty(curSelSp) || curSelSp == "canvas" || curSelSp == "easel");
        GUILayout.Label(objCanLink
            ? "Выбран объект: кнопка «Привязать» назначит на него телепорт [E] в выбранную комнату (или нажмите I для полной настройки E/F/C)."
            : "Выберите любой объект (ЛКМ) и нажмите «Привязать» или клавишу I, чтобы назначить на него телепорт [E].", smallStyle);

        foreach (RoomInfo r in roomList)
        {
            RoomInfo room = r;
            bool here = room.id == loader.CurrentRoomId;
            bool isStart = string.Equals(room.id, ContentStore.StartRoomId, StringComparison.OrdinalIgnoreCase);
            bool hasExit = isStart || RoomNavigation.RoomHasExitBack(room.id, loader.Data);
            bool hasAccess = Session.CanEditRoom(room.id, room.title);
            string accessBadge = Session.IsAdmin ? "  [Админ]" : (hasAccess ? "  [Ключ]" : "  [Нет ключа]");
            string startBadge = isStart ? "  ★ СТАРТОВАЯ" : (hasExit ? "  [✓ Выход]" : "  [⚠ Нет выхода]");

            GUILayout.Space(6f);
            Color prevC = GUI.contentColor;
            GUI.contentColor = isStart ? MuseumUITheme.NasaRed : (!hasExit ? MuseumUITheme.AccentWarn : (hasAccess ? MuseumUITheme.InkBlack : MuseumUITheme.InkMuted));
            GUILayout.Label(room.title + "  [" + room.id + "]" + startBadge + accessBadge + (here ? "  — вы здесь" : ""), labelStyle);
            GUI.contentColor = prevC;

            GUILayout.BeginHorizontal();

            GUI.enabled = !here;
            if (GUILayout.Button("Перейти", buttonStyle, GUILayout.Height(32f))) Defer(() => GoToRoom(room.id));
            GUI.enabled = objCanLink && !here;
            if (GUILayout.Button("Привязать", buttonStyle, GUILayout.Height(32f))) Defer(() => BindRoomToSelected(room));

            if (Session.IsAdmin)
            {
                GUI.enabled = !isStart;
                if (GUILayout.Button(isStart ? "★ Стартовая" : "★ Сделать стартовой", isStart ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(32f)))
                    Defer(() => SetStartRoomNow(room.id, room.title));
            }

            GUI.enabled = Session.CanDeleteRoom(room.id, room.title) && !here && !isStart;
            bool confirming = confirmDeleteId == room.id;
            if (GUILayout.Button(confirming ? "Точно?" : "Удалить", confirming ? MuseumUITheme.ButtonDanger : buttonStyle, GUILayout.Height(32f)))
                Defer(() =>
                {
                    if (confirmDeleteId == room.id) DeleteRoomNow(room.id);
                    else { confirmDeleteId = room.id; menuMessage = "Нажмите «Точно?», чтобы удалить комнату " + room.title + "."; }
                });
            GUI.enabled = true;

            GUILayout.EndHorizontal();
        }

        GUILayout.EndScrollView();
    }

    // Карточка «Эта комната»: статус ключа, размер модели, подгонка масштаба, точка входа
    void DrawCurrentRoomCard()
    {
        GUILayout.Label("ЭТА КОМНАТА", headerStyle);
        string title = CurrentRoomTitle();
        bool canEdit = CanEditCurrentRoom();
        bool isStart = string.Equals(loader.CurrentRoomId, ContentStore.StartRoomId, StringComparison.OrdinalIgnoreCase);

        Color prevC = GUI.contentColor;
        GUI.contentColor = canEdit ? MuseumUITheme.AccentOk : MuseumUITheme.AccentWarn;
        GUILayout.Label(Session.IsAdmin
            ? "Доступ: администратор (полный доступ)" + (isStart ? "  ·  ★ СТАРТОВАЯ КОМНАТА" : "")
            : (canEdit ? "Доступ: есть ключ к комнате «" + title + "»" : "Доступ: нет ключа к комнате «" + title + "» (только просмотр)"), smallStyle);
        GUI.contentColor = prevC;

        Bounds b;
        bool hasBounds = loader.TryGetRoomModelBounds(out b);
        if (loader.Data != null && loader.Data.isParametric)
        {
            DrawParametricRoomEditor(canEdit);
        }
        else if (!hasBounds)
        {
            GUILayout.Label(title + ": у комнаты нет модели .glb (стены строятся из простых блоков).", smallStyle);
        }
        else
        {
            GUILayout.Label(title + "\nРазмер модели: "
                + b.size.x.ToString("0.0") + " × " + b.size.y.ToString("0.0") + " × " + b.size.z.ToString("0.0")
                + " м, масштаб ×" + loader.RoomModelScale.ToString("0.###"), labelStyle);

            float playerH = loader.GetPlayerWorldHeight();
            if (b.size.y < playerH + 1.5f)
                GUILayout.Label("Потолок ниже " + (playerH + 1.5f).ToString("0.0") + " м: персонаж слишком большой для этой комнаты. Увеличьте масштаб.", smallStyle);
            else if (b.size.y > 35f)
                GUILayout.Label("Потолок выше 35 м: персонаж будет казаться крошечным. Возможно, комнату нужно уменьшить.", smallStyle);

            GUI.enabled = canEdit;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Высота комнаты, м:", smallStyle, GUILayout.Width(150f));
            heightText = GUILayout.TextField(heightText, 6, fieldStyle, GUILayout.Width(80f), GUILayout.Height(34f));
            if (GUILayout.Button("Подогнать", buttonStyle, GUILayout.Height(34f))) Defer(FitRoomHeight);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Масштаб:", smallStyle, GUILayout.Width(80f));
            if (GUILayout.Button("×0.5", buttonStyle, GUILayout.Height(32f))) Defer(() => ApplyRoomScale(loader.RoomModelScale * 0.5f));
            if (GUILayout.Button("×0.8", buttonStyle, GUILayout.Height(32f))) Defer(() => ApplyRoomScale(loader.RoomModelScale * 0.8f));
            if (GUILayout.Button("×1.25", buttonStyle, GUILayout.Height(32f))) Defer(() => ApplyRoomScale(loader.RoomModelScale * 1.25f));
            if (GUILayout.Button("×2", buttonStyle, GUILayout.Height(32f))) Defer(() => ApplyRoomScale(loader.RoomModelScale * 2f));
            if (GUILayout.Button("×10", buttonStyle, GUILayout.Height(32f))) Defer(() => ApplyRoomScale(loader.RoomModelScale * 10f));
            GUILayout.EndHorizontal();
            GUILayout.Label("Масштаб сразу сохраняется, комната перезагрузится.", smallStyle);
            GUI.enabled = true;
        }

        GUI.enabled = canEdit;
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Вход здесь", buttonStyle, GUILayout.Height(34f))) Defer(SetSpawnHere);
        GUILayout.Space(6f);
        if (GUILayout.Button("✈ Свободный полёт (спавн)", MuseumUITheme.PrimaryCtaButton, GUILayout.Height(34f)))
            Defer(() => StartFreeFlySetup());
        GUILayout.EndHorizontal();

        // Статус выхода комнаты (E -> Вернуться назад)
        if (!isStart && loader.Data != null)
        {
            bool curHasExit = RoomNavigation.HasExitBack(loader.Data);
            Color prevEx = GUI.contentColor;
            GUI.contentColor = curHasExit ? MuseumUITheme.AccentOk : MuseumUITheme.AccentWarn;
            GUILayout.Label(curHasExit
                ? "✓ В комнате настроен выход (E → Вернуться назад) — можно ставить телепорты сюда."
                : "⚠ В комнате нет выхода! Выберите любой объект -> нажмите I -> включите E «Вернуться назад».", smallStyle);
            GUI.contentColor = prevEx;
        }

        // Переключатель коллайдеров Mesh / Box и индивидуальные настройки света комнаты
        if (loader.Data != null)
        {
            GUILayout.Space(6f);
            bool isMesh = !string.Equals(loader.Data.colliders, "box", StringComparison.OrdinalIgnoreCase);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Коллайдеры:", smallStyle, GUILayout.Width(94f));
            if (GUILayout.Button("Mesh (точные, для замков)", isMesh ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(28f)))
                if (!isMesh) Defer(() => { loader.Data.colliders = "mesh"; Save(); CloseMenu(); Reload(); });
            if (GUILayout.Button("Box (лёгкие)", !isMesh ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Width(104f), GUILayout.Height(28f)))
                if (isMesh) Defer(() => { loader.Data.colliders = "box"; Save(); CloseMenu(); Reload(); });
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            if (loader.Data.lightBrightness <= 0.05f) loader.Data.lightBrightness = 1f;
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Яркость: {loader.Data.lightBrightness:0.00}", smallStyle, GUILayout.Width(104f));
            float nb = GUILayout.HorizontalSlider(loader.Data.lightBrightness, 0.4f, 2.0f);
            if (Mathf.Abs(nb - loader.Data.lightBrightness) > 0.01f) { loader.Data.lightBrightness = nb; MarkDirty(); }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Теплота: {loader.Data.lightWarmth:+0.0;-0.0;0.0}", smallStyle, GUILayout.Width(104f));
            float nw = GUILayout.HorizontalSlider(loader.Data.lightWarmth, -1f, 1f);
            if (Mathf.Abs(nw - loader.Data.lightWarmth) > 0.02f) { loader.Data.lightWarmth = nw; MarkDirty(); }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(loader.Data.outdoorSun ? "Уличное солнце: ВКЛ" : "Уличное солнце: ВЫКЛ", loader.Data.outdoorSun ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(28f)))
                Defer(() => { loader.Data.outdoorSun = !loader.Data.outdoorSun; MarkDirty(); });
            GUILayout.Space(6f);
            if (GUILayout.Button("Применить свет", buttonStyle, GUILayout.Width(134f), GUILayout.Height(28f)))
                Defer(() => { Save(); CloseMenu(); Reload(); });
            GUILayout.EndHorizontal();
        }
        GUI.enabled = true;

        if (Session.IsAdmin)
        {
            GUILayout.Space(6f);
            GUI.enabled = !isStart;
            if (GUILayout.Button(isStart ? "★ Эта комната уже назначена стартовой" : "★ Сделать эту комнату стартовой (Главным холлом)", isStart ? MuseumUITheme.ButtonFilterActive : MuseumUITheme.PrimaryCtaButton, GUILayout.Height(34f)))
                Defer(() => SetStartRoomNow(loader.CurrentRoomId, title));
            GUI.enabled = true;
        }
    }
}
