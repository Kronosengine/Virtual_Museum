using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;

// Четвёртая часть RoomEditor: UI встроенного параметрического конструктора пустых комнат.
// Позволяет создать комнату W × L × H без Blender, отдельно покрасить или затекстурировать каждую из 4 стен,
// пол и потолок, добавить/переместить/изменить окна на любой стене и заменить пейзаж за каждым окном!
public partial class RoomEditor
{
    private static readonly (string name, string hex)[] PaintSwatches =
    {
        ("Алебастр", "#EAE5DC"),
        ("Белый",    "#F7F5F0"),
        ("Графит",   "#2B303A"),
        ("Терракота","#B56248"),
        ("Шалфей",   "#6E8677"),
        ("Бордо",    "#6C2930"),
        ("Дуб",      "#8C6F52"),
        ("Индиго",   "#344966"),
    };

    void DrawCreateParametricRoomForm()
    {
        GUILayout.Label("ПУСТАЯ КОМНАТА (ВСТРОЕННЫЙ КОНСТРУКТОР)", headerStyle);
        GUILayout.Label("После создания вы сможете отдельно красить каждую стену, пол, потолок, ставить окна и менять картинки за окнами.", smallStyle);
        GUILayout.Space(4f);

        GUILayout.Label("Название комнаты:", smallStyle);
        newRoomTitle = GUILayout.TextField(newRoomTitle, 60, fieldStyle, GUILayout.Height(32f));
        GUILayout.Label("ID комнаты (латиница, цифры, _):", smallStyle);
        newRoomId = GUILayout.TextField(newRoomId, 40, fieldStyle, GUILayout.Height(32f));

        GUILayout.Space(4f);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Ширина (м):", smallStyle, GUILayout.Width(84f));
        paramWText = GUILayout.TextField(paramWText, 6, fieldStyle, GUILayout.Width(58f), GUILayout.Height(28f));
        GUILayout.Label("Глубина (м):", smallStyle, GUILayout.Width(86f));
        paramLText = GUILayout.TextField(paramLText, 6, fieldStyle, GUILayout.Width(58f), GUILayout.Height(28f));
        GUILayout.Label("Высота (м):", smallStyle, GUILayout.Width(80f));
        paramHText = GUILayout.TextField(paramHText, 6, fieldStyle, GUILayout.Width(58f), GUILayout.Height(28f));
        GUILayout.EndHorizontal();

        GUILayout.Space(6f);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Создать зал и войти", MuseumUITheme.PrimaryCtaButton, GUILayout.Height(36f)))
            Defer(() => _ = CreateParametricRoomAsync());
        GUILayout.Space(6f);
        if (GUILayout.Button("Назад", buttonStyle, GUILayout.Width(96f), GUILayout.Height(36f)))
            Defer(() => { creatingParametricRoom = false; menuMessage = ""; });
        GUILayout.EndHorizontal();
    }

    async Task CreateParametricRoomAsync()
    {
        if (!Session.CanCreateRooms())
        {
            menuMessage = "Создание новых комнат доступно администратору или модератору с ключом CREATE_ROOMS.";
            return;
        }
        if (dirty) { menuMessage = "Сначала сохраните текущую комнату (Ctrl+S) или отмените правки (F5)."; return; }

        string id = (newRoomId ?? "").Trim().ToLowerInvariant();
        string title = (newRoomTitle ?? "").Trim();
        if (title.Length == 0) { menuMessage = "Введите название комнаты."; return; }
        if (!Regex.IsMatch(id, "^[a-z0-9_]{1,40}$")) { menuMessage = "ID: только латинские буквы, цифры и _ (до 40 знаков)."; return; }
        foreach (RoomInfo r in roomList)
            if (r.id == id) { menuMessage = "Комната с таким ID уже есть."; return; }

        float rw = 28f, rl = 28f, rh = 14f;
        TryParseNumber(paramWText, out rw);
        TryParseNumber(paramLText, out rl);
        TryParseNumber(paramHText, out rh);
        rw = Mathf.Clamp(rw, 10f, 120f);
        rl = Mathf.Clamp(rl, 10f, 120f);
        rh = Mathf.Clamp(rh, 6f, 40f);

        ParametricRoomBuilder.ParametricRoomConfig cfg = new ParametricRoomBuilder.ParametricRoomConfig
        {
            width = rw,
            length = rl,
            height = rh
        };
        // Добавим одно стартовое окно на северной стене для примера (модератор сможет двигать, менять фон или удалять)
        cfg.windows.Add(new ParametricRoomBuilder.WindowSpec
        {
            id = "win_1",
            wall = "N",
            offset = 0f,
            sillHeight = Mathf.Min(3.0f, rh * 0.25f),
            width = Mathf.Min(7.0f, rw * 0.30f),
            height = Mathf.Min(6.5f, rh * 0.48f),
            backdropImage = ""
        });

        RoomData d = new RoomData();
        d.id = id;
        d.title = title;
        d.colliders = "mesh";
        d.spawn = new float[] { 0f, 3f, -rl * 0.32f };
        d.spawnYaw = 0f;
        d.lightBrightness = 1f;
        d.lightWarmth = 0f;
        d.outdoorSun = false;
        d.needsSpawnSetup = false;
        ParametricRoomBuilder.SaveToRoomData(d, cfg);

        // Ставим настоящую 3D-дверь выхода (Museum_Door.glb) у южной стены — комнату сразу можно линковать!
        string doorModel = FindServerModelByPredicate(n => n.Equals("Museum_Door", StringComparison.OrdinalIgnoreCase));
        float doorScale = Mathf.Clamp((loader != null ? loader.GetPlayerWorldHeight() : 5f) * 0.64f, 1.0f, Mathf.Min(3.4f, rh * 0.24f));
        ObjectData exitDoor = new ObjectData
        {
            id = "exit_door",
            type = "portal",
            shape = "cube",
            model = doorModel ?? "",
            pos = new float[] { 0f, 0f, -rl * 0.5f + 0.35f },
            rot = new float[] { 0f, 0f, 0f },
            scale = string.IsNullOrEmpty(doorModel) ? new float[] { 4f, 8f, 0.35f } : new float[] { doorScale, doorScale, doorScale },
            color = "#70533A",
            label = "Выход",
            interactionConfigured = true,
            eEnabled = true,
            eMode = "back",
            fEnabled = false,
            cEnabled = false
        };
        d.objects = new ObjectData[] { exitDoor };

        await ContentStore.SaveRoom(id, JsonUtility.ToJson(d, true));

        creatingParametricRoom = false;
        CloseMenu();
        reloading = true;
        grabbing = false;
        bool ok = await loader.LoadRoom(id);
        if (this == null) return;
        if (ok)
        {
            RoomNavigation.ResetToRoom(id);
            dirty = false;
            ShowToast($"Создан зал «{title}» ({rw:0}×{rl:0}×{rh:0} м). Откройте Tab → Комнаты для настройки стен и окон!");
        }
        else
        {
            ShowToast("Не удалось открыть созданную комнату " + id);
        }
        reloading = false;
    }

    void DrawParametricRoomEditor(bool canEdit)
    {
        ParametricRoomBuilder.ParametricRoomConfig cfg = ParametricRoomBuilder.ParseOrDefault(loader.Data);

        GUILayout.Label($"ПАРАМЕТРИЧЕСКИЙ ЗАЛ: {cfg.width:0.#} × {cfg.length:0.#} × {cfg.height:0.#} м", labelStyle);
        GUI.enabled = canEdit;

        // 1. Размеры комнаты
        GUILayout.BeginHorizontal();
        GUILayout.Label($"Ш:{cfg.width:0}", smallStyle, GUILayout.Width(42f));
        float nw = Mathf.Round(GUILayout.HorizontalSlider(cfg.width, 12f, 80f));
        GUILayout.Label($"Д:{cfg.length:0}", smallStyle, GUILayout.Width(42f));
        float nl = Mathf.Round(GUILayout.HorizontalSlider(cfg.length, 12f, 80f));
        GUILayout.Label($"В:{cfg.height:0}", smallStyle, GUILayout.Width(40f));
        float nh = Mathf.Round(GUILayout.HorizontalSlider(cfg.height, 8f, 30f));
        GUILayout.EndHorizontal();

        if (Mathf.Abs(nw - cfg.width) > 0.5f || Mathf.Abs(nl - cfg.length) > 0.5f || Mathf.Abs(nh - cfg.height) > 0.5f)
        {
            cfg.width = nw; cfg.length = nl; cfg.height = nh;
            ApplyParametricConfigLive(cfg);
        }

        // 2. Покраска и текстуры для каждой из 6 поверхностей отдельно
        GUILayout.Space(8f);
        GUILayout.Label("ПОКРАСКА И ТЕКСТУРЫ (КАЖДАЯ СТЕНА ОТДЕЛЬНО)", headerStyle);
        GUILayout.BeginHorizontal();
        SurfaceTabBtn("Пол", "FLOOR");
        SurfaceTabBtn("Потолок", "CEILING");
        SurfaceTabBtn("Сев (+Z)", "N");
        SurfaceTabBtn("Юг (-Z)", "S");
        SurfaceTabBtn("Вост (+X)", "E");
        SurfaceTabBtn("Зап (-X)", "W");
        GUILayout.EndHorizontal();

        ParametricRoomBuilder.SurfaceStyle surf = ParametricRoomBuilder.GetSurface(cfg, paramSurfaceKey);
        GUILayout.Space(4f);

        // Палитра готовых музейных оттенков (2 ряда по 4 кнопки)
        for (int row = 0; row < 2; row++)
        {
            GUILayout.BeginHorizontal();
            for (int col = 0; col < 4; col++)
            {
                var sw = PaintSwatches[row * 4 + col];
                bool isSel = string.Equals(surf.color, sw.hex, StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(surf.texturePath);
                if (GUILayout.Button(sw.name, isSel ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(25f)))
                {
                    string hex = sw.hex;
                    Defer(() =>
                    {
                        surf.color = hex;
                        surf.texturePath = "";
                        ApplyParametricConfigLive(cfg);
                    });
                }
            }
            GUILayout.EndHorizontal();
        }

        // Свой HEX-цвет + картинка-текстура на выбранную стену
        GUILayout.Space(4f);
        GUILayout.BeginHorizontal();
        GUILayout.Label("HEX:", smallStyle, GUILayout.Width(36f));
        string newHex = GUILayout.TextField(surf.color ?? "#EAE5DC", 9, fieldStyle, GUILayout.Width(86f), GUILayout.Height(26f));
        if (newHex != surf.color && newHex.StartsWith("#") && newHex.Length == 7)
        {
            surf.color = newHex;
            ApplyParametricConfigLive(cfg);
        }
        if (GUILayout.Button(paramShowSurfaceTexPicker ? "Скрыть фото" : "Текстура с сервера", filterStyle, GUILayout.Height(26f)))
            Defer(() => paramShowSurfaceTexPicker = !paramShowSurfaceTexPicker);
        GUI.enabled = canEdit && !paramUploadingMedia;
        if (GUILayout.Button("+ С ПК", MuseumUITheme.PrimaryCtaButton, GUILayout.Width(64f), GUILayout.Height(26f)))
            Defer(() => _ = UploadParametricImageAsync(path =>
            {
                surf.texturePath = path;
                ApplyParametricConfigLive(cfg);
            }));
        GUI.enabled = canEdit;
        GUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(surf.texturePath))
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Текстура: {Path.GetFileName(surf.texturePath)}  ·  Повтор {surf.tileX:0.#}×{surf.tileY:0.#}", smallStyle, GUILayout.ExpandWidth(true));
            if (GUILayout.Button("1×1", filterStyle, GUILayout.Width(38f), GUILayout.Height(24f)))
                Defer(() => { surf.tileX = 1f; surf.tileY = 1f; ApplyParametricConfigLive(cfg); });
            if (GUILayout.Button("3×2", filterStyle, GUILayout.Width(38f), GUILayout.Height(24f)))
                Defer(() => { surf.tileX = 3f; surf.tileY = 2f; ApplyParametricConfigLive(cfg); });
            if (GUILayout.Button("Убрать", MuseumUITheme.ButtonDanger, GUILayout.Width(64f), GUILayout.Height(24f)))
                Defer(() => { surf.texturePath = ""; ApplyParametricConfigLive(cfg); });
            GUILayout.EndHorizontal();
        }

        if (paramShowSurfaceTexPicker)
        {
            List<MediaStore.MediaItem> imgs = MediaStore.GetByType("image");
            if (imgs.Count == 0) GUILayout.Label("На сервере пока нет картинок.", smallStyle);
            foreach (MediaStore.MediaItem it in imgs)
            {
                string p = it.path;
                DrawSelectableMediaRow(it, string.Equals(surf.texturePath, p, StringComparison.OrdinalIgnoreCase), null,
                    () => { surf.texturePath = p; paramShowSurfaceTexPicker = false; ApplyParametricConfigLive(cfg); },
                    () => { if (string.Equals(surf.texturePath, p, StringComparison.OrdinalIgnoreCase)) { surf.texturePath = ""; ApplyParametricConfigLive(cfg); } });
            }
        }

        // 3. Окна на стенах + замена картинки за каждым окном
        GUILayout.Space(10f);
        GUILayout.BeginHorizontal();
        GUILayout.Label($"ОКНА НА СТЕНАХ ({cfg.windows.Count})", headerStyle, GUILayout.ExpandWidth(true));
        if (GUILayout.Button("+ Добавить окно", MuseumUITheme.PrimaryCtaButton, GUILayout.Width(134f), GUILayout.Height(26f)))
            Defer(() =>
            {
                string wall = (paramSurfaceKey == "N" || paramSurfaceKey == "S" || paramSurfaceKey == "E" || paramSurfaceKey == "W") ? paramSurfaceKey : "N";
                cfg.windows.Add(new ParametricRoomBuilder.WindowSpec
                {
                    id = "win_" + (cfg.windows.Count + 1),
                    wall = wall,
                    offset = 0f,
                    sillHeight = Mathf.Min(3.0f, cfg.height * 0.25f),
                    width = 6.0f,
                    height = 6.0f,
                    backdropImage = ""
                });
                ApplyParametricConfigLive(cfg);
            });
        GUILayout.EndHorizontal();

        for (int i = 0; i < cfg.windows.Count; i++)
        {
            ParametricRoomBuilder.WindowSpec win = cfg.windows[i];
            int idx = i;
            GUILayout.Space(5f);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Окно #{i + 1} · Стена:", smallStyle, GUILayout.Width(108f));
            WinWallBtn("С", "N", win, cfg);
            WinWallBtn("Ю", "S", win, cfg);
            WinWallBtn("В", "E", win, cfg);
            WinWallBtn("З", "W", win, cfg);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("×", MuseumUITheme.ButtonDanger, GUILayout.Width(26f), GUILayout.Height(24f)))
            {
                Defer(() => { cfg.windows.RemoveAt(idx); paramWindowTexPickerIdx = -1; ApplyParametricConfigLive(cfg); });
                GUILayout.EndHorizontal();
                break;
            }
            GUILayout.EndHorizontal();

            float wallSpan = (win.wall == "N" || win.wall == "S") ? cfg.width : cfg.length;
            float maxOff = Mathf.Max(1f, (wallSpan - win.width) * 0.5f - 0.6f);

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Позиция:{win.offset:+0.0;-0.0;0}", smallStyle, GUILayout.Width(96f));
            float no = Mathf.Round(GUILayout.HorizontalSlider(win.offset, -maxOff, maxOff) * 2f) * 0.5f;
            GUILayout.Label($"От пола:{win.sillHeight:0.0}", smallStyle, GUILayout.Width(82f));
            float ns = Mathf.Round(GUILayout.HorizontalSlider(win.sillHeight, 0.5f, Mathf.Max(1f, cfg.height - win.height - 0.5f)) * 2f) * 0.5f;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Ширина:{win.width:0.0}м", smallStyle, GUILayout.Width(96f));
            float nww = Mathf.Round(GUILayout.HorizontalSlider(win.width, 2f, Mathf.Max(2.5f, wallSpan - 2f)) * 2f) * 0.5f;
            GUILayout.Label($"Высота:{win.height:0.0}м", smallStyle, GUILayout.Width(82f));
            float nwh = Mathf.Round(GUILayout.HorizontalSlider(win.height, 2f, Mathf.Max(2.5f, cfg.height - 1.5f)) * 2f) * 0.5f;
            GUILayout.EndHorizontal();

            if (Mathf.Abs(no - win.offset) > 0.05f || Mathf.Abs(ns - win.sillHeight) > 0.05f
                || Mathf.Abs(nww - win.width) > 0.05f || Mathf.Abs(nwh - win.height) > 0.05f)
            {
                win.offset = no; win.sillHeight = ns; win.width = nww; win.height = nwh;
                ApplyParametricConfigLive(cfg);
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("Вид за окном: " + (string.IsNullOrEmpty(win.backdropImage) ? "(небо)" : Path.GetFileName(win.backdropImage)), smallStyle, GUILayout.ExpandWidth(true));
            if (GUILayout.Button(paramWindowTexPickerIdx == idx ? "Скрыть" : "Выбрать", filterStyle, GUILayout.Width(72f), GUILayout.Height(24f)))
                Defer(() => paramWindowTexPickerIdx = (paramWindowTexPickerIdx == idx) ? -1 : idx);
            GUI.enabled = canEdit && !paramUploadingMedia;
            if (GUILayout.Button("+ С ПК", filterStyle, GUILayout.Width(58f), GUILayout.Height(24f)))
                Defer(() => _ = UploadParametricImageAsync(path =>
                {
                    win.backdropImage = path;
                    ApplyParametricConfigLive(cfg);
                }));
            GUI.enabled = canEdit;
            GUILayout.EndHorizontal();

            if (paramWindowTexPickerIdx == idx)
            {
                if (GUILayout.Button("  (Стандартное небо)", filterStyle, GUILayout.Height(23f)))
                    Defer(() => { win.backdropImage = ""; paramWindowTexPickerIdx = -1; ApplyParametricConfigLive(cfg); });
                foreach (MediaStore.MediaItem it in MediaStore.GetByType("image"))
                {
                    string p = it.path;
                    DrawSelectableMediaRow(it, string.Equals(win.backdropImage, p, StringComparison.OrdinalIgnoreCase), null,
                        () => { win.backdropImage = p; paramWindowTexPickerIdx = -1; ApplyParametricConfigLive(cfg); },
                        () => { if (string.Equals(win.backdropImage, p, StringComparison.OrdinalIgnoreCase)) { win.backdropImage = ""; ApplyParametricConfigLive(cfg); } });
                }
            }
        }

        GUILayout.Space(4f);
        GUILayout.Label("Изменения стен и окон видны сразу. Нажмите Ctrl+S, чтобы сохранить зал на сервер.", smallStyle);
        GUI.enabled = true;
    }

    void SurfaceTabBtn(string label, string key)
    {
        bool act = paramSurfaceKey == key;
        if (GUILayout.Button(label, act ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(26f)))
            Defer(() => { paramSurfaceKey = key; paramShowSurfaceTexPicker = false; });
    }

    void WinWallBtn(string shortLabel, string wallKey, ParametricRoomBuilder.WindowSpec win, ParametricRoomBuilder.ParametricRoomConfig cfg)
    {
        bool act = string.Equals(win.wall, wallKey, StringComparison.OrdinalIgnoreCase);
        if (GUILayout.Button(shortLabel, act ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Width(28f), GUILayout.Height(24f)))
            Defer(() => { win.wall = wallKey; ApplyParametricConfigLive(cfg); });
    }

    void ApplyParametricConfigLive(ParametricRoomBuilder.ParametricRoomConfig cfg)
    {
        if (loader == null || loader.Data == null) return;
        ParametricRoomBuilder.SaveToRoomData(loader.Data, cfg);
        MarkDirty();
        _ = loader.RebuildParametricEnvironmentAsync();
    }

    async Task UploadParametricImageAsync(Action<string> onSuccess)
    {
        if (paramUploadingMedia) return;
        string path = MediaStore.PickFileDialog("Выберите картинку (текстура стены / вид за окном)", "Изображения (*.jpg;*.jpeg;*.png;*.webp)\0*.jpg;*.jpeg;*.png;*.webp\0Все файлы (*.*)\0*.*\0", "jpg");
        if (string.IsNullOrEmpty(path)) return;

        paramUploadingMedia = true;
        menuMessage = "Загружаю изображение на сервер...";
        try
        {
            MediaStore.UploadResult res = await MediaStore.UploadMediaFileAsync(path);
            if (this == null) return;
            if (res == null || !res.ok || string.IsNullOrEmpty(res.path))
            {
                menuMessage = res != null && !string.IsNullOrEmpty(res.res) ? res.res : "Ошибка загрузки картинки.";
                return;
            }
            await MediaStore.LoadMediaListAsync();
            onSuccess?.Invoke(res.path);
            menuMessage = "Изображение загружено и применено: " + res.name;
        }
        finally
        {
            paramUploadingMedia = false;
        }
    }
}
