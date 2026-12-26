using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

// Универсальная панель настройки выбранного объекта (третья часть RoomEditor):
// Открывается клавишей I (или кнопкой «Свойства» в каталоге), когда выбран объект.
// - Если у объекта задан specialType (бильярд / ТВ / мольберт / холст) -> открывает спец-меню, не смешивая с E/F/C.
// - Для всех обычных объектов (specialType == "") -> сверху вниз:
//   1) Основное (Название, Автор, картинка на объекте если примитив)
//   2) Кнопка E — Телепорт [вкл/выкл] («Перейти в комнату X» с проверкой наличия выхода ИЛИ «Вернуться назад»)
//   3) Кнопка F — Контент [вкл/выкл] (1 из 3: редактируемый Текст / Картинка с сервера/ПК / Видео .mp4 с сервера/ПК)
//   4) Кнопка C — 3D-осмотр предмета [вкл/выкл]
public partial class RoomEditor
{
    private bool inspectorOpen;
    private Vector2 inspectorScroll;
    private Vector2 inspectorSubScroll;
    private string inspectorStatus = "";
    private bool inspectorStatusIsError;
    private bool inspectorUploading;
    private bool inspectorShowImagePicker;

    public bool IsInspectorOpen => inspectorOpen;

    public void OpenInspector()
    {
        if (selected == null || selected.data == null)
        {
            ShowToast("Сначала выберите объект (ЛКМ)");
            return;
        }
        if (!RequireRoomAccess()) return;

        if (grabbing) CancelGrab();
        if (menuOpen) CloseMenu(false);

        ObjectData d = selected.data;
        d.EnsureInteractionDefaults();

        // Если это старый объект КГУ с текстом в infoFile, подгружаем его в редактируемое поле info
        if (string.IsNullOrWhiteSpace(d.info) && !string.IsNullOrWhiteSpace(d.infoFile))
        {
            try
            {
                string loaded = ContentStore.ReadText(d.infoFile);
                if (!string.IsNullOrEmpty(loaded)) d.info = loaded;
            }
            catch { }
        }

        inspectorOpen = true;
        inspectorStatus = "";
        inspectorStatusIsError = false;
        inspectorShowImagePicker = false;
        inspectorScroll = Vector2.zero;

        if (movement != null) movement.enabled = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        roomList = ContentStore.ListRooms();
        _ = MediaStore.LoadMediaListAsync();
    }

    public void CloseInspector(bool relockCursor = true)
    {
        if (!inspectorOpen) return;
        inspectorOpen = false;
        inspectorShowImagePicker = false;

        if (relockCursor && !MuseumAppUI.BlocksGameplayInput)
        {
            if (movement != null) movement.enabled = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void SetInspectorStatus(string msg, bool isError = false)
    {
        inspectorStatus = msg ?? "";
        inspectorStatusIsError = isError;
    }

    async Task UploadMediaForObjectAsync(bool isVideo, bool assignToObjectSurface)
    {
        if (inspectorUploading || selected == null || selected.data == null) return;
        string filter = isVideo
            ? "Видео (*.mp4;*.webm)\0*.mp4;*.webm\0Все файлы (*.*)\0*.*\0"
            : "Изображения (*.jpg;*.jpeg;*.png;*.webp)\0*.jpg;*.jpeg;*.png;*.webp\0Все файлы (*.*)\0*.*\0";
        string path = MediaStore.PickFileDialog(isVideo ? "Выберите видеоролик (.mp4)" : "Выберите картинку", filter, isVideo ? "mp4" : "jpg");
        if (string.IsNullOrEmpty(path)) return;

        inspectorUploading = true;
        SetInspectorStatus("Загрузка файла на сервер...");
        try
        {
            MediaStore.UploadResult res = await MediaStore.UploadMediaFileAsync(path);
            if (this == null || selected == null || selected.data == null) return;

            if (res == null || !res.ok || string.IsNullOrEmpty(res.path))
            {
                SetInspectorStatus(res != null && !string.IsNullOrEmpty(res.res) ? res.res : "Ошибка загрузки на сервер.", true);
                return;
            }

            await MediaStore.LoadMediaListAsync();
            if (assignToObjectSurface)
            {
                await loader.ApplyObjectImageAsync(selected, res.path);
                MarkDirty();
                SetInspectorStatus("Картинка загружена и применена к объекту: " + res.name);
            }
            else
            {
                selected.data.fMediaPath = res.path;
                selected.data.fType = isVideo ? "video" : "image";
                selected.data.fEnabled = true;
                selected.data.interactionConfigured = true;
                MarkDirty();
                SetInspectorStatus("Медиафайл загружен и привязан к кнопке F: " + res.name);
            }
        }
        finally
        {
            inspectorUploading = false;
        }
    }

    void DrawInspector(float w, float h)
    {
        EnsureMenuStyles();
        if (selected == null || selected.data == null)
        {
            Defer(() => CloseInspector(true));
            return;
        }

        ObjectData d = selected.data;
        d.EnsureInteractionDefaults();
        string sp = d.GetSpecialType();

        float pw = Mathf.Clamp(w * 0.42f, 440f, 600f);
        float topY = MuseumAppUI.IsTopBarVisible ? 62f : 16f;
        Rect panel = new Rect(w - pw - 16f, topY, pw, h - topY - 16f);

        MuseumUITheme.DrawWoodPanel(panel, 0.99f, false);

        // Тёмная шапка инспектора + 4-цветная полоса
        float hdrH = 42f;
        Rect hdr = new Rect(panel.x + 1.5f, panel.y + 1.5f, panel.width - 3f, hdrH);
        GUI.color = MuseumUITheme.CasingDark;
        GUI.DrawTexture(hdr, Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUIStyle hdrTitle = new GUIStyle(MuseumUITheme.ParchmentTitle) { fontSize = 15 };
        string objName = !string.IsNullOrEmpty(d.label) ? d.label : (!string.IsNullOrEmpty(d.id) ? d.id : selected.name);
        GUI.Label(new Rect(hdr.x + 14f, hdr.y, hdr.width - 110f, hdr.height), "НАСТРОЙКА // " + objName.ToUpperInvariant(), hdrTitle);

        if (GUI.Button(new Rect(panel.xMax - 98f, panel.y + 7f, 86f, 28f), "ГОТОВО (I)", MuseumUITheme.PrimaryCtaButton))
            Defer(() => CloseInspector(true));

        MuseumUITheme.DrawCassetteRibbon(new Rect(hdr.x, hdr.yMax, hdr.width, 3f), 1f);

        GUILayout.BeginArea(new Rect(panel.x + 16f, hdr.yMax + 12f, panel.width - 32f, panel.height - hdrH - 26f));
        inspectorScroll = GUILayout.BeginScrollView(inspectorScroll, GUILayout.ExpandHeight(true));

        // Спецобъекты получают собственное меню вместо стандартного E/F/C
        if (!string.IsNullOrEmpty(sp))
        {
            DrawSpecialObjectInspector(d, sp);
        }
        else
        {
            DrawStandardEFCInspector(d);
        }

        if (!string.IsNullOrEmpty(inspectorStatus))
        {
            GUILayout.Space(8f);
            Color prevC = GUI.contentColor;
            GUI.contentColor = inspectorStatusIsError ? MuseumUITheme.AccentWarn : MuseumUITheme.AccentOk;
            GUILayout.Label(inspectorStatus, labelStyle);
            GUI.contentColor = prevC;
        }

        GUILayout.EndScrollView();

        // Нижняя строка действий
        GUILayout.Space(6f);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Сохранить зал (Ctrl+S)", MuseumUITheme.PrimaryCtaButton, GUILayout.Height(34f)))
            Defer(Save);
        GUILayout.Space(6f);
        if (IsMovable(selected) && GUILayout.Button("Удалить объект", MuseumUITheme.ButtonDanger, GUILayout.Width(138f), GUILayout.Height(34f)))
            Defer(() => { CloseInspector(true); DeleteSelected(); });
        GUILayout.EndHorizontal();

        GUILayout.EndArea();
    }

    void DrawSpecialObjectInspector(ObjectData d, string sp)
    {
        GUILayout.Label("СПЕЦОБЪЕКТ // " + sp.ToUpperInvariant(), headerStyle);
        GUILayout.Space(6f);
        if (sp == "billiard_table" || sp == "cue_rack")
        {
            GUILayout.Label("Интерактивный 3D-бильярд управляется собственной игровой механикой:\n• E на стойке — взять / поставить кий\n• Ctrl — присесть над столом\n• ЛКМ (удерж.) — удар, ПКМ — отмена\n• R — собрать пирамиду\n\nСтандартное меню E / F / C для бильярда автоматически отключено.", labelStyle);
        }
        else
        {
            GUILayout.Label("Специальное меню настройки для типа «" + sp + "» будет подключено на следующем этапе.", labelStyle);
        }
    }

    void DrawStandardEFCInspector(ObjectData d)
    {
        // --- 0. Основные поля ---
        GUILayout.Label("ОСНОВНОЕ", headerStyle);
        GUILayout.Label("Название объекта (показывается в подсказке и заголовке):", smallStyle);
        string newLabel = GUILayout.TextField(d.label ?? "", 100, fieldStyle, GUILayout.Height(32f));
        if (newLabel != (d.label ?? "")) { d.label = newLabel; MarkDirty(); }

        GUILayout.Space(4f);
        GUILayout.Label("Автор / подпись (опционально):", smallStyle);
        string newAuthor = GUILayout.TextField(d.author ?? "", 100, fieldStyle, GUILayout.Height(32f));
        if (newAuthor != (d.author ?? "")) { d.author = newAuthor; MarkDirty(); }

        // Если это примитив/картина (без .glb-модели и не невидимая зона) — даём сменить картинку на поверхности
        if (string.IsNullOrEmpty(d.model) && string.IsNullOrEmpty(d.anchor) && (d.shape ?? "").ToLowerInvariant() != "none")
        {
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Картинка на объекте: " + (string.IsNullOrEmpty(d.image) ? "(нет)" : System.IO.Path.GetFileName(d.image)), smallStyle, GUILayout.ExpandWidth(true));
            if (GUILayout.Button(inspectorShowImagePicker ? "Скрыть" : "Выбрать", filterStyle, GUILayout.Width(86f), GUILayout.Height(28f)))
                Defer(() => inspectorShowImagePicker = !inspectorShowImagePicker);
            GUI.enabled = !inspectorUploading;
            if (GUILayout.Button("+ С ПК", filterStyle, GUILayout.Width(68f), GUILayout.Height(28f)))
                Defer(() => _ = UploadMediaForObjectAsync(false, true));
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            if (inspectorShowImagePicker)
            {
                List<MediaStore.MediaItem> imgs = MediaStore.GetByType("image");
                if (imgs.Count == 0)
                    GUILayout.Label("На сервере пока нет картинок. Нажмите «+ С ПК».", smallStyle);
                else
                {
                    foreach (MediaStore.MediaItem it in imgs)
                    {
                        bool selImg = string.Equals(d.image, it.path, StringComparison.OrdinalIgnoreCase);
                        if (GUILayout.Button((selImg ? "✓ " : "  ") + it.name, selImg ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(26f)))
                        {
                            string captured = it.path;
                            Defer(() =>
                            {
                                _ = loader.ApplyObjectImageAsync(selected, captured);
                                MarkDirty();
                                inspectorShowImagePicker = false;
                            });
                        }
                    }
                }
            }
        }

        GUILayout.Space(12f);

        // --- 1. Кнопка E — Телепорт ---
        GUILayout.BeginHorizontal();
        GUILayout.Label("1. КНОПКА [E] — ТЕЛЕПОРТ", headerStyle, GUILayout.ExpandWidth(true));
        if (GUILayout.Button(d.eEnabled ? "ВКЛЮЧЕНА" : "ВЫКЛЮЧЕНА", d.eEnabled ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Width(116f), GUILayout.Height(28f)))
        {
            Defer(() =>
            {
                d.eEnabled = !d.eEnabled;
                d.interactionConfigured = true;
                if (d.eEnabled && string.IsNullOrEmpty(d.eMode)) d.eMode = "room";
                MarkDirty();
                SetInspectorStatus("");
            });
        }
        GUILayout.EndHorizontal();

        if (d.eEnabled)
        {
            GUILayout.Space(4f);
            bool isBack = string.Equals(d.eMode, "back", StringComparison.OrdinalIgnoreCase);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Перейти в комнату", !isBack ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(30f)))
            {
                Defer(() => { d.eMode = "room"; d.interactionConfigured = true; MarkDirty(); SetInspectorStatus(""); });
            }
            GUILayout.Space(4f);
            if (GUILayout.Button("Вернуться назад (выход)", isBack ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(30f)))
            {
                Defer(() =>
                {
                    d.eMode = "back";
                    d.target = "";
                    d.interactionConfigured = true;
                    MarkDirty();
                    SetInspectorStatus("Объект назначен выходом (E → Вернуться назад). На эту комнату теперь можно ставить телепорты!");
                });
            }
            GUILayout.EndHorizontal();

            if (isBack)
            {
                Color prevC = GUI.contentColor;
                GUI.contentColor = MuseumUITheme.AccentOk;
                GUILayout.Label("✓ Возвращает посетителя на шаг назад по маршруту (или в стартовый зал, если стек пуст).", smallStyle);
                GUI.contentColor = prevC;
            }
            else
            {
                GUILayout.Space(4f);
                GUILayout.Label("Выберите целевую комнату (только комнаты с настроенным выходом):", smallStyle);
                foreach (RoomInfo r in roomList)
                {
                    if (r == null) continue;
                    bool isHere = string.Equals(r.id, loader.CurrentRoomId, StringComparison.OrdinalIgnoreCase);
                    bool isStart = RoomNavigation.IsStartRoom(r.id);
                    bool hasExit = isStart || RoomNavigation.RoomHasExitBack(r.id, loader.Data);
                    bool isTarget = string.Equals(d.target, r.id, StringComparison.OrdinalIgnoreCase);

                    string statusTag = isHere ? " [текущая]" : (isStart ? " [★ старт]" : (hasExit ? " [✓ выход]" : " [✕ нет выхода]"));
                    string btnTxt = (isTarget ? "● " : "  ") + r.title + statusTag;

                    GUI.enabled = !isHere;
                    GUIStyle st = isTarget ? MuseumUITheme.ButtonFilterActive : filterStyle;
                    Color prevBg = GUI.color;
                    if (!hasExit && !isHere) GUI.color = new Color(1f, 0.86f, 0.84f, 1f);
                    if (GUILayout.Button(btnTxt, st, GUILayout.Height(28f)))
                    {
                        RoomInfo captured = r;
                        Defer(() => TryAssignTeleportTarget(d, captured));
                    }
                    GUI.color = prevBg;
                    GUI.enabled = true;
                }
            }
        }

        GUILayout.Space(12f);

        // --- 2. Кнопка F — Контент (Текст / Картинка / Видео) ---
        GUILayout.BeginHorizontal();
        GUILayout.Label("2. КНОПКА [F] — КОНТЕНТ", headerStyle, GUILayout.ExpandWidth(true));
        if (GUILayout.Button(d.fEnabled ? "ВКЛЮЧЕНА" : "ВЫКЛЮЧЕНА", d.fEnabled ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Width(116f), GUILayout.Height(28f)))
        {
            Defer(() =>
            {
                d.fEnabled = !d.fEnabled;
                d.interactionConfigured = true;
                if (d.fEnabled && string.IsNullOrEmpty(d.fType)) d.fType = "text";
                MarkDirty();
            });
        }
        GUILayout.EndHorizontal();

        if (d.fEnabled)
        {
            GUILayout.Space(4f);
            string ft = (d.fType ?? "text").ToLowerInvariant();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Текст", ft == "text" ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(30f)))
                Defer(() => { d.fType = "text"; MarkDirty(); });
            GUILayout.Space(4f);
            if (GUILayout.Button("Картинка", ft == "image" ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(30f)))
                Defer(() => { d.fType = "image"; MarkDirty(); });
            GUILayout.Space(4f);
            if (GUILayout.Button("Видео (.mp4)", ft == "video" ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(30f)))
                Defer(() => { d.fType = "video"; MarkDirty(); });
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            if (ft == "text")
            {
                GUILayout.Label("Текстовое описание (сохраняется на сервер прямо в JSON комнаты):", smallStyle);
                string newInfo = GUILayout.TextArea(d.info ?? "", 4000, MuseumUITheme.TextAreaDark, GUILayout.MinHeight(110f));
                if (newInfo != (d.info ?? ""))
                {
                    d.info = newInfo;
                    d.infoFile = "";
                    MarkDirty();
                }
            }
            else
            {
                bool isVid = ft == "video";
                GUILayout.BeginHorizontal();
                GUILayout.Label("Файл: " + (string.IsNullOrEmpty(d.fMediaPath) ? "(не выбран)" : System.IO.Path.GetFileName(d.fMediaPath)), smallStyle, GUILayout.ExpandWidth(true));
                GUI.enabled = !inspectorUploading;
                if (GUILayout.Button(isVid ? "+ Загрузить .mp4" : "+ Загрузить фото", MuseumUITheme.PrimaryCtaButton, GUILayout.Width(148f), GUILayout.Height(30f)))
                    Defer(() => _ = UploadMediaForObjectAsync(isVid, false));
                GUI.enabled = true;
                GUILayout.EndHorizontal();

                List<MediaStore.MediaItem> items = MediaStore.GetByType(isVid ? "video" : "image");
                if (items.Count == 0)
                {
                    GUILayout.Label(isVid ? "На сервере пока нет видео. Загрузите .mp4 с ПК." : "На сервере пока нет картинок. Загрузите с ПК.", smallStyle);
                }
                else
                {
                    GUILayout.Space(4f);
                    inspectorSubScroll = GUILayout.BeginScrollView(inspectorSubScroll, GUILayout.Height(Mathf.Min(130f, items.Count * 30f + 8f)));
                    foreach (MediaStore.MediaItem it in items)
                    {
                        bool selM = string.Equals(d.fMediaPath, it.path, StringComparison.OrdinalIgnoreCase);
                        if (GUILayout.Button((selM ? "✓ " : "  ") + it.name, selM ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(26f)))
                        {
                            string captured = it.path;
                            Defer(() => { d.fMediaPath = captured; MarkDirty(); });
                        }
                    }
                    GUILayout.EndScrollView();
                }
            }
        }

        GUILayout.Space(12f);

        // --- 3. Кнопка C — 3D-осмотр ---
        GUILayout.BeginHorizontal();
        GUILayout.Label("3. КНОПКА [C] — 3D-ОСМОТР", headerStyle, GUILayout.ExpandWidth(true));
        if (GUILayout.Button(d.cEnabled ? "ВКЛЮЧЕНА" : "ВЫКЛЮЧЕНА", d.cEnabled ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Width(116f), GUILayout.Height(28f)))
        {
            Defer(() =>
            {
                d.cEnabled = !d.cEnabled;
                d.interactionConfigured = true;
                MarkDirty();
            });
        }
        GUILayout.EndHorizontal();
        GUILayout.Label(d.cEnabled
            ? "Посетитель может нажать C и вращать этот 3D-объект на 360° с зумом в студийном окне."
            : "Выключено (подходит для дверей выхода, столов и стен, которые не нужно крутить в 3D).", smallStyle);
    }

    void TryAssignTeleportTarget(ObjectData d, RoomInfo targetRoom)
    {
        if (d == null || targetRoom == null) return;
        if (!RoomNavigation.CanLinkTeleportTo(loader.CurrentRoomId, targetRoom.id, loader.Data, out string err, out string warn))
        {
            SetInspectorStatus(err, true);
            ShowToast(err);
            return;
        }

        d.eEnabled = true;
        d.eMode = "room";
        d.target = targetRoom.id;
        d.interactionConfigured = true;
        if (string.IsNullOrWhiteSpace(d.label) || d.label == "Новая картина")
            d.label = targetRoom.title;
        MarkDirty();

        if (!string.IsNullOrEmpty(warn))
            SetInspectorStatus("Назначено: " + targetRoom.title + ". " + warn, false);
        else
            SetInspectorStatus("Телепорт E назначен → " + targetRoom.title + ". Не забудьте сохранить зал (Ctrl+S).");
    }
}
