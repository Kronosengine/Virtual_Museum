using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;

// Каталог редактора (вторая половина RoomEditor): панель справа с плитками-превью, как в играх про расстановку.
// Открывается клавишей Tab, пока включён режим правки. Курсор в это время свободен, управляется мышкой.
//
// Вкладка «Предметы»: мебель, экспозиция, фигуры и все модели из папки Models/Items, у каждого картинка-превью.
//   Нажали на плитку -> панель закрывается, предмет «в руке», ЛКМ ставит, ПКМ отменяет.
// Вкладка «Комнаты»: размер и вход текущей комнаты, создание новой из модели, переход, привязка к картине-порталу, удаление.
public partial class RoomEditor
{
    private enum MenuTab { Items, Rooms }

    private class Entry
    {
        public string category = "";
        public string title;
        public string baseId;
        public string type = "furniture";
        public string shape = "cube";
        public string model;
        public string label;
        public string info;
        public Color color = Color.white;
        public Vector3 scale = Vector3.one;
        public Vector3 rot = Vector3.zero;
    }

    private bool menuOpen;
    private MenuTab tab = MenuTab.Items;
    private Vector2 scrollItems, scrollRooms;
    private readonly List<Entry> allItems = new List<Entry>();         // предметы всех категорий в порядке показа
    private readonly List<Entry> roomModelEntries = new List<Entry>();
    private List<RoomInfo> roomList = new List<RoomInfo>();

    private PreviewRenderer previews;
    private bool previewing;

    private Entry newRoomModel;                 // выбранная модель для новой комнаты
    private string newRoomTitle = "", newRoomId = "";
    private string confirmDeleteId;             // комната, у которой нажали «Удалить» один раз
    private string menuMessage = "";
    private string heightText = "3";            // желаемая высота комнаты в метрах

    private float menuInnerWidth = 500f;

    // ---------- открытие и закрытие ----------

    void OpenMenu()
    {
        RefreshCatalog();
        BuildPreviews();
        menuOpen = true;
        menuMessage = "";
        confirmDeleteId = null;
        newRoomModel = null;
        if (movement != null) movement.enabled = false;   // иначе клик по панели снова захватит курсор
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void CloseMenu()
    {
        if (!menuOpen) return;
        menuOpen = false;
        if (movement != null) movement.enabled = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Defer(System.Action a)
    {
        pending = a;
    }

    // ---------- наполнение каталога ----------

    static Entry Furniture(string title, string shape, Color color)
    {
        return new Entry { category = "Мебель", title = title, baseId = shape, shape = shape, color = color };
    }

    static Entry Shape(string title, string shape, Color color, Vector3 scale)
    {
        return new Entry { category = "Фигуры", title = title, baseId = shape, shape = shape, color = color, scale = scale };
    }

    void RefreshCatalog()
    {
        allItems.Clear();
        roomModelEntries.Clear();

        allItems.Add(Furniture("Стол", "table", new Color(0.62f, 0.44f, 0.27f)));
        allItems.Add(Furniture("Стул", "chair", new Color(0.66f, 0.48f, 0.30f)));
        allItems.Add(Furniture("Скамья", "bench", new Color(0.55f, 0.38f, 0.24f)));
        allItems.Add(Furniture("Пьедестал", "pedestal", new Color(0.88f, 0.88f, 0.9f)));
        allItems.Add(Furniture("Стеллаж", "shelf", new Color(0.52f, 0.36f, 0.22f)));

        allItems.Add(new Entry
        {
            category = "Экспозиция", title = "Картина-портал", baseId = "portal", type = "portal", shape = "cube",
            label = "Новая картина", color = new Color(0.35f, 0.55f, 0.85f),
            scale = new Vector3(3f, 2f, 0.04f), rot = new Vector3(0f, 0f, 180f)
        });
        allItems.Add(new Entry
        {
            category = "Экспозиция", title = "Информационный стенд", baseId = "stand", type = "interactive", shape = "cube",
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

        foreach (string rel in ContentStore.ListFiles("Models/Items", "*.glb"))
        {
            string name = Path.GetFileNameWithoutExtension(rel);
            allItems.Add(new Entry { category = "Модели из папки Models/Items", title = name, baseId = name, model = rel, color = new Color(0.55f, 0.8f, 0.6f) });
        }

        // Модели комнат: все .glb в Models и в Models/Rooms
        foreach (string rel in ContentStore.ListFiles("Models", "*.glb"))
            roomModelEntries.Add(new Entry { title = Path.GetFileNameWithoutExtension(rel), model = rel, color = new Color(0.45f, 0.6f, 0.9f) });
        foreach (string rel in ContentStore.ListFiles("Models/Rooms", "*.glb"))
            roomModelEntries.Add(new Entry { title = Path.GetFileNameWithoutExtension(rel), model = rel, color = new Color(0.45f, 0.6f, 0.9f) });

        roomList = ContentStore.ListRooms();
    }

    static string PreviewKey(Entry e)
    {
        return e.model != null ? "m:" + e.model : "s:" + e.shape + ":" + e.scale.x + "x" + e.scale.y + "x" + e.scale.z;
    }

    // Рисуем превью по очереди, пока открыт каталог: плитки заполняются картинками одна за другой
    async void BuildPreviews()
    {
        if (previewing || previews == null) return;
        previewing = true;
        try
        {
            foreach (Entry e in new List<Entry>(allItems))
            {
                if (previews == null) return;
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
        if (loader == null || loader.Data == null) return;

        Vector3 p = cam.position + cam.forward * 3f;
        ObjectData o = new ObjectData();
        o.id = UniqueObjectId(e.baseId);
        o.type = e.type;
        o.shape = e.shape;
        o.model = e.model;
        o.label = e.label;
        o.info = e.info;
        o.color = Hex(e.color);
        o.pos = V(p);
        o.rot = V(e.rot);
        o.scale = V(e.scale);

        RoomObject ro = await loader.AddObject(o);
        if (ro == null)
        {
            ShowToast("Не удалось создать предмет");
            return;
        }

        selected = ro;
        BeginGrab();            // предмет «в руке»: следует за прицелом, ЛКМ ставит
        grabIsNew = true;
        dragHold = false;
        MarkDirty();
        ShowToast("ЛКМ — поставить, ПКМ — отмена");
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
        reloading = false;
        ShowToast(ok ? "Вы в комнате: " + (loader.Data != null ? loader.Data.title : id) : "Не удалось открыть комнату " + id);
    }

    void CreateRoom()
    {
        string id = (newRoomId ?? "").Trim().ToLower();
        string title = (newRoomTitle ?? "").Trim();

        if (dirty) { menuMessage = "Сначала сохраните текущую комнату (Ctrl+S) или отмените правки (F5)."; return; }
        if (title.Length == 0) { menuMessage = "Введите название комнаты."; return; }
        if (!Regex.IsMatch(id, "^[a-z0-9_]{1,40}$")) { menuMessage = "ID: только латинские буквы, цифры и _ (до 40 знаков)."; return; }
        foreach (RoomInfo r in roomList)
            if (r.id == id) { menuMessage = "Комната с таким ID уже есть."; return; }

        RoomData d = BuildRoomData(id, title, newRoomModel.model);
        ContentStore.SaveRoom(id, JsonUtility.ToJson(d, true));
        ShowToast("Комната создана: " + title + ". Если она кажется огромной или крошечной, настройте размер в каталоге.");
        GoToRoom(id);
    }

    // Если какая-то комната уже использует эту же модель, берём её настройки (свет, спавн, масштаб, выход) как образец.
    RoomData BuildRoomData(string id, string title, string modelPath)
    {
        RoomData d = null;
        foreach (RoomInfo r in ContentStore.ListRooms())
        {
            try
            {
                RoomData other = JsonUtility.FromJson<RoomData>(ContentStore.ReadText("Rooms/" + r.id + ".json"));
                if (other != null && other.roomModel == modelPath)
                {
                    d = JsonUtility.FromJson<RoomData>(JsonUtility.ToJson(other));   // глубокая копия
                    break;
                }
            }
            catch (System.Exception) { }
        }

        if (d != null)
        {
            d.id = id;
            d.title = title;
            return d;
        }

        // Образца нет: безопасные настройки по умолчанию
        d = new RoomData();
        d.id = id;
        d.title = title;
        d.roomModel = modelPath;
        d.colliders = "box";
        d.spawn = new float[] { 0f, 1.5f, 0f };
        d.spawnYaw = 0f;
        d.modelLightScale = 0.001f;
        d.modelLightRange = 10f;
        d.ambientColor = "#6E6E78";

        ObjectData exit = new ObjectData();
        exit.id = "exit";
        exit.type = "portal";
        exit.shape = "cube";
        exit.label = "Выход";
        exit.target = loader.startRoomId;
        exit.color = "#3AA56B";
        exit.pos = new float[] { 0f, 1.2f, 2f };
        exit.scale = new float[] { 1.4f, 2.2f, 0.1f };
        d.objects = new ObjectData[] { exit };
        return d;
    }

    void BindRoomToSelected(RoomInfo r)
    {
        if (selected == null || selected.data == null || selected.data.type != "portal") return;
        selected.data.target = r.id;
        selected.data.label = r.title;
        MarkDirty();
        CloseMenu();
        ShowToast("Картина теперь ведёт в: " + r.title + ". Не забудьте сохранить (Ctrl+S).");
    }

    void DeleteRoomNow(string id)
    {
        if (id == loader.CurrentRoomId) { menuMessage = "Нельзя удалить комнату, в которой вы находитесь."; confirmDeleteId = null; return; }
        if (id == loader.startRoomId) { menuMessage = "Стартовую комнату удалять нельзя."; confirmDeleteId = null; return; }

        ContentStore.DeleteRoom(id);
        confirmDeleteId = null;
        menuMessage = "Комната удалена.";
        roomList = ContentStore.ListRooms();
    }

    // Меняет масштаб модели комнаты, сохраняет и перезагружает комнату (так пересчитываются зоны кафедр и коллайдеры)
    void ApplyRoomScale(float newScale)
    {
        if (newScale < 0.01f || newScale > 100f) { menuMessage = "Масштаб должен быть от 0.01 до 100."; return; }

        loader.SetRoomModelScale(newScale);
        Save();
        CloseMenu();
        Reload();
    }

    void FitRoomHeight()
    {
        float target;
        if (!TryParseNumber(heightText, out target) || target < 1f || target > 50f) { menuMessage = "Введите высоту комнаты в метрах, например 3."; return; }

        Bounds b;
        if (!loader.TryGetRoomModelBounds(out b) || b.size.y < 0.0001f) { menuMessage = "У модели комнаты нет видимой геометрии."; return; }

        ApplyRoomScale(loader.RoomModelScale * target / b.size.y);
    }

    void SetSpawnHere()
    {
        loader.SetSpawnToPlayer();
        MarkDirty();
        menuMessage = "Вход в комнату теперь здесь. Нажмите Ctrl+S, чтобы сохранить.";
    }

    // ---------- рисование ----------

    void DrawMenu(float w, float h)
    {
        float pw = Mathf.Min(610f, w * 0.48f);
        Rect panel = new Rect(w - pw - 16f, 16f, pw, h - 32f);
        menuInnerWidth = panel.width - 36f - 20f;   // минус поля и полоса прокрутки

        MuseumGUIStyle.DrawPanelBox(panel);

        GUILayout.BeginArea(new Rect(panel.x + 18f, panel.y + 14f, panel.width - 36f, panel.height - 28f));

        GUILayout.BeginHorizontal();
        GUILayout.Label("КАТАЛОГ ИНСТРУМЕНТОВ", MuseumGUIStyle.Title, GUILayout.Height(36f));
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Закрыть [Tab]", MuseumGUIStyle.Button, GUILayout.Width(156f), GUILayout.Height(34f)))
            Defer(CloseMenu);
        GUILayout.EndHorizontal();

        GUILayout.Space(4f);
        MuseumGUIStyle.DrawLayoutDivider();
        GUILayout.Space(8f);

        GUILayout.BeginHorizontal();
        TabButton("Предметы и модели", MenuTab.Items);
        GUILayout.Space(6f);
        TabButton("Залы и комнаты", MenuTab.Rooms);
        GUILayout.EndHorizontal();
        GUILayout.Space(10f);

        if (tab == MenuTab.Items) DrawItemsTab();
        else DrawRoomsTab();

        if (!string.IsNullOrEmpty(menuMessage))
        {
            GUILayout.Space(8f);
            GUILayout.BeginVertical(MuseumGUIStyle.Card);
            GUI.color = MuseumGUIStyle.BrassBright;
            GUILayout.Label(menuMessage, MuseumGUIStyle.Label);
            GUI.color = Color.white;
            GUILayout.EndVertical();
        }

        GUILayout.EndArea();
    }

    void TabButton(string text, MenuTab t)
    {
        GUIStyle style = tab == t ? MuseumGUIStyle.PrimaryButton : MuseumGUIStyle.Button;
        if (GUILayout.Button(text, style, GUILayout.Height(38f)))
            Defer(() => { tab = t; menuMessage = ""; confirmDeleteId = null; });
    }

    // ---------- вкладка «Предметы» ----------

    void DrawItemsTab()
    {
        scrollItems = GUILayout.BeginScrollView(scrollItems, false, false, GUILayout.ExpandHeight(true));

        GUILayout.Label("Нажмите на предмет — он окажется «в руке». ЛКМ — поставить, ПКМ — отмена.", MuseumGUIStyle.Small);
        GUILayout.Space(4f);

        string lastCategory = null;
        List<Entry> group = new List<Entry>();
        foreach (Entry e in allItems)
        {
            if (lastCategory != null && e.category != lastCategory)
            {
                DrawGroup(lastCategory, group);
                group.Clear();
            }
            lastCategory = e.category;
            group.Add(e);
        }
        if (group.Count > 0) DrawGroup(lastCategory, group);

        bool hasModels = false;
        foreach (Entry e in allItems) if (e.model != null) { hasModels = true; break; }
        if (!hasModels)
        {
            GUILayout.Space(10f);
            GUILayout.BeginVertical(MuseumGUIStyle.Card);
            GUILayout.Label("МОДЕЛИ ИЗ ПАПКИ MODELS/ITEMS", MuseumGUIStyle.SectionHeader);
            GUILayout.Space(4f);
            GUILayout.Label("Пока пусто. Положите файлы .glb в папку StreamingAssets/Models/Items (или в папку контента), и они появятся здесь с превью.", MuseumGUIStyle.Small);
            GUILayout.EndVertical();
        }

        GUILayout.EndScrollView();
    }

    void DrawGroup(string category, List<Entry> list)
    {
        GUILayout.Space(10f);
        GUILayout.Label("» " + category.ToUpper(), MuseumGUIStyle.SectionHeader);
        GUILayout.Space(3f);

        const int cols = 3;
        const float gap = 10f;
        float tile = Mathf.Max(64f, (menuInnerWidth - gap * (cols - 1)) / cols);
        float tileH = tile + 32f;

        for (int i = 0; i < list.Count; i += cols)
        {
            Rect row = GUILayoutUtility.GetRect(menuInnerWidth, tileH + gap);
            for (int k = 0; k < cols && i + k < list.Count; k++)
            {
                Entry e = list[i + k];
                Rect r = new Rect(row.x + k * (tile + gap), row.y, tile, tileH);
                RenderTexture preview = previews != null ? previews.Get(PreviewKey(e)) : null;
                DrawTile(r, e.title, preview, e.color, () => { CloseMenu(); SpawnEntry(e); });
            }
        }
    }

    // Плитка: орехово-латунная рамка с состояниями Normal / Hover / Pressed + 3D-превью + подпись
    void DrawTile(Rect r, string title, Texture preview, Color accent, System.Action onClick)
    {
        Texture2D white = Texture2D.whiteTexture;
        bool hover = r.Contains(Event.current.mousePosition);
        bool pressed = hover && Input.GetMouseButton(0);

        MuseumGUIStyle.DrawTileFrame(r, hover, pressed);

        const float pad = 7f;
        float pressShift = pressed ? 1.5f : 0f;
        Rect img = new Rect(r.x + pad, r.y + pad + pressShift, r.width - 2f * pad, r.width - 2f * pad);

        // Тонкий латунный кант вокруг окошка превью
        GUI.color = hover ? MuseumGUIStyle.BrassBright : new Color(0.45f, 0.32f, 0.16f, 0.85f);
        GUI.DrawTexture(new Rect(img.x - 1f, img.y - 1f, img.width + 2f, img.height + 2f), white);

        if (preview != null)
        {
            GUI.color = pressed ? new Color(0.82f, 0.78f, 0.74f, 1f) : Color.white;
            GUI.DrawTexture(img, preview, ScaleMode.ScaleToFit, false);
        }
        else
        {
            GUI.color = Color.Lerp(new Color(0.16f, 0.10f, 0.06f, 1f), accent, 0.36f);
            GUI.DrawTexture(img, white);
            GUI.color = Color.white;
            string mono = string.IsNullOrEmpty(title) ? "?" : title.Substring(0, 1).ToUpper();
            GUI.Label(img, mono, MuseumGUIStyle.TileMonogram);
        }

        GUI.color = hover ? MuseumGUIStyle.BrassBright : Color.white;
        GUI.Label(new Rect(r.x + 5f, img.yMax + 3f, r.width - 10f, 24f), title, MuseumGUIStyle.TileTitle);
        GUI.color = Color.white;

        if (GUI.Button(r, GUIContent.none, GUIStyle.none)) Defer(onClick);
    }

    // ---------- вкладка «Комнаты» ----------

    void DrawRoomsTab()
    {
        scrollRooms = GUILayout.BeginScrollView(scrollRooms, false, false, GUILayout.ExpandHeight(true));

        DrawCurrentRoomCard();

        // --- создание комнаты ---
        GUILayout.Space(12f);
        GUILayout.BeginVertical(MuseumGUIStyle.Card);
        GUILayout.Label("» НОВАЯ КОМНАТА", MuseumGUIStyle.SectionHeader);
        GUILayout.Space(4f);
        if (newRoomModel == null)
        {
            GUILayout.Label("Выберите модель комнаты (файлы .glb из папок Models и Models/Rooms):", MuseumGUIStyle.Small);
            if (roomModelEntries.Count == 0)
                GUILayout.Label("Моделей нет. Положите .glb в StreamingAssets/Models/Rooms.", MuseumGUIStyle.Small);

            const int cols = 3;
            const float gap = 10f;
            float innerCardW = menuInnerWidth - 26f;
            float tile = Mathf.Max(60f, (innerCardW - gap * (cols - 1)) / cols);
            float tileH = tile + 32f;
            for (int i = 0; i < roomModelEntries.Count; i += cols)
            {
                Rect row = GUILayoutUtility.GetRect(innerCardW, tileH + gap);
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
                    });
                }
            }
        }
        else
        {
            GUILayout.Label("Модель: " + newRoomModel.model, MuseumGUIStyle.Small);
            GUILayout.Space(4f);
            GUILayout.Label("Название (как увидят посетители):", MuseumGUIStyle.Small);
            newRoomTitle = GUILayout.TextField(newRoomTitle, 60, MuseumGUIStyle.Field, GUILayout.Height(36f));
            GUILayout.Space(4f);
            GUILayout.Label("ID (латиницей, например ivitsh):", MuseumGUIStyle.Small);
            newRoomId = GUILayout.TextField(newRoomId, 40, MuseumGUIStyle.Field, GUILayout.Height(36f));
            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Создать и войти", MuseumGUIStyle.PrimaryButton, GUILayout.Height(38f))) Defer(CreateRoom);
            if (GUILayout.Button("Назад", MuseumGUIStyle.Button, GUILayout.Height(38f))) Defer(() => { newRoomModel = null; menuMessage = ""; });
            GUILayout.EndHorizontal();
        }
        GUILayout.EndVertical();

        // --- существующие комнаты ---
        GUILayout.Space(12f);
        GUILayout.Label("» ВСЕ КОМНАТЫ", MuseumGUIStyle.SectionHeader);
        GUILayout.Space(2f);

        bool portalSelected = selected != null && selected.data != null && selected.data.type == "portal";
        GUILayout.Label(portalSelected
            ? "Выбрана картина-портал: кнопка «Привязать» направит её в нужную комнату."
            : "Чтобы привязать комнату к картине, закройте каталог (Tab), выберите картину (ЛКМ) и откройте каталог снова.", MuseumGUIStyle.Small);
        GUILayout.Space(4f);

        foreach (RoomInfo r in roomList)
        {
            RoomInfo room = r;
            bool here = room.id == loader.CurrentRoomId;

            GUILayout.BeginVertical(MuseumGUIStyle.Card);
            GUI.color = here ? MuseumGUIStyle.BrassBright : Color.white;
            GUILayout.Label(room.title + "   [" + room.id + "]" + (here ? "   — вы здесь" : ""), MuseumGUIStyle.Label);
            GUI.color = Color.white;
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();

            GUI.enabled = !here;
            if (GUILayout.Button("Перейти", MuseumGUIStyle.Button, GUILayout.Height(34f))) Defer(() => GoToRoom(room.id));
            GUI.enabled = portalSelected;
            if (GUILayout.Button("Привязать", portalSelected ? MuseumGUIStyle.PrimaryButton : MuseumGUIStyle.Button, GUILayout.Height(34f))) Defer(() => BindRoomToSelected(room));
            GUI.enabled = true;

            bool confirming = confirmDeleteId == room.id;
            if (GUILayout.Button(confirming ? "Точно удалить?" : "Удалить", MuseumGUIStyle.DangerButton, GUILayout.Height(34f)))
                Defer(() =>
                {
                    if (confirmDeleteId == room.id) DeleteRoomNow(room.id);
                    else { confirmDeleteId = room.id; menuMessage = "Нажмите «Точно удалить?», чтобы удалить комнату " + room.title + "."; }
                });

            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.Space(6f);
        }

        GUILayout.EndScrollView();
    }

    // Карточка «Эта комната»: размер модели, подгонка масштаба, точка входа
    void DrawCurrentRoomCard()
    {
        GUILayout.BeginVertical(MuseumGUIStyle.Card);
        GUILayout.Label("» ЭТА КОМНАТА", MuseumGUIStyle.SectionHeader);
        GUILayout.Space(4f);
        string title = loader.Data != null && !string.IsNullOrEmpty(loader.Data.title) ? loader.Data.title : loader.CurrentRoomId;

        Bounds b;
        bool hasBounds = loader.TryGetRoomModelBounds(out b);
        if (!hasBounds)
        {
            GUILayout.Label(title + ": у комнаты нет модели .glb (стены строятся из простых блоков).", MuseumGUIStyle.Small);
        }
        else
        {
            GUILayout.Label(title + "\nРазмер модели: "
                + b.size.x.ToString("0.0") + " × " + b.size.y.ToString("0.0") + " × " + b.size.z.ToString("0.0")
                + " м   ·   масштаб ×" + loader.RoomModelScale.ToString("0.###"), MuseumGUIStyle.Label);

            if (b.size.y < 2.3f)
            {
                GUI.color = MuseumGUIStyle.WarnCoral;
                GUILayout.Label("Потолок ниже 2.3 м: рядом с ним игрок кажется огромным. Увеличьте комнату ниже.", MuseumGUIStyle.Small);
                GUI.color = Color.white;
            }
            else if (b.size.y > 15f)
            {
                GUI.color = MuseumGUIStyle.WarnCoral;
                GUILayout.Label("Потолок выше 15 м: игрок будет казаться крошечным. Возможно, комнату нужно уменьшить.", MuseumGUIStyle.Small);
                GUI.color = Color.white;
            }

            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Высота, м:", MuseumGUIStyle.Small, GUILayout.Width(92f), GUILayout.Height(34f));
            heightText = GUILayout.TextField(heightText, 6, MuseumGUIStyle.Field, GUILayout.Width(84f), GUILayout.Height(34f));
            if (GUILayout.Button("Подогнать", MuseumGUIStyle.PrimaryButton, GUILayout.Height(34f))) Defer(FitRoomHeight);
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Масштаб:", MuseumGUIStyle.Small, GUILayout.Width(82f), GUILayout.Height(32f));
            if (GUILayout.Button("×0.5", MuseumGUIStyle.ToolButton, GUILayout.Height(32f))) Defer(() => ApplyRoomScale(loader.RoomModelScale * 0.5f));
            if (GUILayout.Button("×0.8", MuseumGUIStyle.ToolButton, GUILayout.Height(32f))) Defer(() => ApplyRoomScale(loader.RoomModelScale * 0.8f));
            if (GUILayout.Button("×1.25", MuseumGUIStyle.ToolButton, GUILayout.Height(32f))) Defer(() => ApplyRoomScale(loader.RoomModelScale * 1.25f));
            if (GUILayout.Button("×2", MuseumGUIStyle.ToolButton, GUILayout.Height(32f))) Defer(() => ApplyRoomScale(loader.RoomModelScale * 2f));
            if (GUILayout.Button("×10", MuseumGUIStyle.ToolButton, GUILayout.Height(32f))) Defer(() => ApplyRoomScale(loader.RoomModelScale * 10f));
            GUILayout.EndHorizontal();
            GUILayout.Space(2f);
            GUILayout.Label("Масштаб сразу сохраняется, комната перезагрузится.", MuseumGUIStyle.Small);
        }

        GUILayout.Space(6f);
        if (GUILayout.Button("Задать вход в комнату здесь", MuseumGUIStyle.Button, GUILayout.Height(36f))) Defer(SetSpawnHere);
        GUILayout.EndVertical();
    }
}
