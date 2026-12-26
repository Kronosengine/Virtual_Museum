using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

// Универсальная панель настройки выбранного объекта (третья часть RoomEditor):
// Открывается клавишей I (или кнопкой «Настроить выбранный объект» в каталоге), когда выбран объект.
// - Спецобъекты получают собственное специализированное меню вместо стандартного E/F/C:
//   • tv_screen        -> видео (.mp4), обложка-превью, автозапуск «с 2 м» vs «сразу при входе», стойка/стена, повтор, громкость
//   • canvas / easel   -> «Картина в раме» / «Мольберт»: Одиночная / Карусель (←/→) / Коллаж (2×2, 3×2, 1+2),
//                         список слайдов, стиль рамы, 3D-табличка, [F] крупно и опциональный телепорт [E]!
//   • billiard / rack  -> справка по механике бильярда
// - Все обычные объекты -> стандартное меню сверху вниз: Основное -> [E] Телепорт -> [F] Текст/Фото/Видео -> [C] 3D-осмотр.
public partial class RoomEditor
{
    private bool inspectorOpen;
    private Vector2 inspectorScroll;
    private Vector2 inspectorSubScroll;
    private string inspectorStatus = "";
    private bool inspectorStatusIsError;
    private bool inspectorUploading;
    private bool inspectorShowImagePicker;
    private bool inspectorShowTvVideoPicker;
    private bool inspectorShowTvCoverPicker;
    private bool inspectorShowGallerySlidePicker;
    private string inspectorConfirmDeleteMedia;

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
        inspectorShowTvVideoPicker = false;
        inspectorShowTvCoverPicker = false;
        inspectorShowGallerySlidePicker = false;
        inspectorConfirmDeleteMedia = null;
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
        inspectorShowTvVideoPicker = false;
        inspectorShowTvCoverPicker = false;
        inspectorShowGallerySlidePicker = false;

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

    // Строка выбора картинки/видео с кнопкой удаления «×» прямо справа (2 клика: «×» -> «?»)
    void DrawSelectableMediaRow(MediaStore.MediaItem it, bool isSelected, string prefixOverride, Action onSelect, Action onAfterDeleted = null)
    {
        if (it == null) return;
        bool confirming = inspectorConfirmDeleteMedia == it.path;
        string lbl = prefixOverride != null ? (prefixOverride + it.name) : ((isSelected ? "✓ " : "  ") + it.name);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button(lbl, isSelected ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(26f)))
            Defer(onSelect);
        GUI.enabled = !inspectorUploading;
        if (GUILayout.Button(confirming ? "?" : "×", confirming ? MuseumUITheme.ButtonDanger : filterStyle, GUILayout.Width(28f), GUILayout.Height(26f)))
        {
            string delPath = it.path;
            string delName = it.name;
            Defer(() =>
            {
                if (inspectorConfirmDeleteMedia == delPath)
                {
                    inspectorConfirmDeleteMedia = null;
                    _ = DeleteMediaFromInspectorAsync(delPath, delName, onAfterDeleted);
                }
                else
                {
                    inspectorConfirmDeleteMedia = delPath;
                    SetInspectorStatus($"Нажмите красную «?» ещё раз, чтобы удалить «{delName}» с сервера.");
                }
            });
        }
        GUI.enabled = true;
        GUILayout.EndHorizontal();
    }

    async Task DeleteMediaFromInspectorAsync(string path, string name, Action onAfterDeleted)
    {
        if (inspectorUploading) return;
        inspectorUploading = true;
        SetInspectorStatus("Удаляю «" + name + "» с сервера...");
        try
        {
            MediaStore.UploadResult res = await MediaStore.DeleteMediaFileAsync(path);
            if (this == null) return;
            if (res != null && res.ok)
            {
                onAfterDeleted?.Invoke();
                SetInspectorStatus("Файл удалён с сервера: " + name);
            }
            else
            {
                SetInspectorStatus(res != null && !string.IsNullOrEmpty(res.res) ? res.res : "Не удалось удалить файл.", true);
            }
        }
        finally
        {
            inspectorUploading = false;
        }
    }

    async Task UploadMediaWithCallbackAsync(bool isVideo, Action<MediaStore.UploadResult> onSuccess)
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
            onSuccess?.Invoke(res);
            MarkDirty();
        }
        finally
        {
            inspectorUploading = false;
        }
    }

    async Task UploadMediaForObjectAsync(bool isVideo, bool assignToObjectSurface)
    {
        await UploadMediaWithCallbackAsync(isVideo, res =>
        {
            if (assignToObjectSurface)
            {
                _ = loader.ApplyObjectImageAsync(selected, res.path);
                SetInspectorStatus("Картинка загружена и применена к объекту: " + res.name);
            }
            else
            {
                selected.data.fMediaPath = res.path;
                selected.data.fType = isVideo ? "video" : "image";
                selected.data.fEnabled = true;
                selected.data.interactionConfigured = true;
                SetInspectorStatus("Медиафайл загружен и привязан к кнопке F: " + res.name);
            }
        });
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

        float pw = Mathf.Clamp(w * 0.43f, 450f, 620f);
        float topY = MuseumAppUI.IsTopBarVisible ? 62f : 16f;
        Rect panel = new Rect(w - pw - 16f, topY, pw, h - topY - 16f);

        MuseumUITheme.DrawWoodPanel(panel, 0.94f, false);

        // Светлая шапка инспектора + 4-цветная полоса
        float hdrH = 42f;
        Rect hdr = new Rect(panel.x + 1f, panel.y + 1f, panel.width - 2f, hdrH);
        GUI.color = MuseumUITheme.FrostedHeader;
        GUI.DrawTexture(hdr, Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUIStyle hdrTitle = new GUIStyle(MuseumUITheme.ParchmentTitle) { fontSize = 15 };
        MuseumUITheme.SetAllTextStates(hdrTitle, MuseumUITheme.InkGraphite);
        string objName = !string.IsNullOrEmpty(d.label) ? d.label : (!string.IsNullOrEmpty(d.id) ? d.id : selected.name);
        GUI.Label(new Rect(hdr.x + 14f, hdr.y, hdr.width - 140f, hdr.height), "НАСТРОЙКА // " + objName.ToUpperInvariant(), hdrTitle);

        if (GUI.Button(new Rect(panel.xMax - 128f, panel.y + 7f, 116f, 28f), "ГОТОВО (I)", MuseumUITheme.PrimaryCtaButton))
            Defer(() => CloseInspector(true));

        MuseumUITheme.DrawCassetteRibbon(new Rect(hdr.x, hdr.yMax, hdr.width, 2.5f), 1f);

        GUILayout.BeginArea(new Rect(panel.x + 16f, hdr.yMax + 12f, panel.width - 32f, panel.height - hdrH - 26f));
        inspectorScroll = GUILayout.BeginScrollView(inspectorScroll, GUILayout.ExpandHeight(true));

        if (!string.IsNullOrEmpty(sp))
            DrawSpecialObjectInspector(d, sp);
        else
            DrawStandardEFCInspector(d);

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

    // ---------- СПЕЦМЕНЮ ДЛЯ ИНТЕРАКТИВНЫХ ОБЪЕКТОВ (ТВ, Картина/Мольберт, Бильярд) ----------

    void DrawSpecialObjectInspector(ObjectData d, string sp)
    {
        if (sp == "billiard_table" || sp == "cue_rack")
        {
            GUILayout.Label("СПЕЦОБЪЕКТ // БИЛЬЯРД", headerStyle);
            GUILayout.Space(6f);
            GUILayout.Label("Интерактивный 3D-бильярд управляется собственной игровой механикой:\n• E на стойке — взять / поставить кий\n• Ctrl — присесть над столом\n• ЛКМ (удерж.) — удар, ПКМ — отмена\n• R — собрать пирамиду\n\nСтандартное меню E / F / C для бильярда автоматически отключено.", labelStyle);
        }
        else if (sp == "tv_screen")
        {
            DrawTVScreenInspector(d);
        }
        else if (sp == "canvas" || sp == "easel")
        {
            DrawGalleryPropInspector(d, sp == "easel");
        }
        else
        {
            GUILayout.Label("СПЕЦОБЪЕКТ // " + sp.ToUpperInvariant(), headerStyle);
            GUILayout.Label("Настройка этого спецобъекта пока не поддерживается.", labelStyle);
        }
    }

    void DrawTVScreenInspector(ObjectData d)
    {
        TVScreenController tv = selected.GetComponentInChildren<TVScreenController>();
        if (tv == null)
        {
            tv = selected.gameObject.AddComponent<TVScreenController>();
            tv.Initialize(d);
        }
        TVScreenController.TVConfig cfg = tv.Config;

        GUILayout.Label("СПЕЦОБЪЕКТ // ТВ-ЭКРАН (ВИДЕО)", headerStyle);
        GUILayout.Space(4f);

        GUILayout.Label("Название экрана:", smallStyle);
        string nl = GUILayout.TextField(d.label ?? "", 80, fieldStyle, GUILayout.Height(30f));
        if (nl != (d.label ?? "")) { d.label = nl; MarkDirty(); }

        GUILayout.Space(8f);
        GUILayout.Label("1. ВИДЕОРОЛИК (.MP4 / .WEBM)", headerStyle);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Файл: " + (string.IsNullOrEmpty(cfg.videoPath) ? "(не выбран)" : Path.GetFileName(cfg.videoPath)), smallStyle, GUILayout.ExpandWidth(true));
        if (GUILayout.Button(inspectorShowTvVideoPicker ? "Скрыть" : "Выбрать", filterStyle, GUILayout.Width(82f), GUILayout.Height(28f)))
            Defer(() => inspectorShowTvVideoPicker = !inspectorShowTvVideoPicker);
        GUI.enabled = !inspectorUploading;
        if (GUILayout.Button("+ .mp4", MuseumUITheme.PrimaryCtaButton, GUILayout.Width(66f), GUILayout.Height(28f)))
            Defer(() => _ = UploadMediaWithCallbackAsync(true, res =>
            {
                cfg.videoPath = res.path;
                tv.SaveConfigToData();
                SetInspectorStatus("Видео загружено и назначено на ТВ: " + res.name);
            }));
        GUI.enabled = true;
        if (GUILayout.Button("?", filterStyle, GUILayout.Width(28f), GUILayout.Height(28f)))
            Defer(() => OpenRequirements(2));
        GUILayout.EndHorizontal();

        if (inspectorShowTvVideoPicker)
        {
            List<MediaStore.MediaItem> vids = MediaStore.GetByType("video");
            if (vids.Count == 0) GUILayout.Label("На сервере пока нет видео. Нажмите «+ .mp4».", smallStyle);
            foreach (MediaStore.MediaItem it in vids)
            {
                bool selV = string.Equals(cfg.videoPath, it.path, StringComparison.OrdinalIgnoreCase);
                string captured = it.path;
                DrawSelectableMediaRow(it, selV, null,
                    () => { cfg.videoPath = captured; tv.SaveConfigToData(); MarkDirty(); inspectorShowTvVideoPicker = false; },
                    () => { if (string.Equals(cfg.videoPath, captured, StringComparison.OrdinalIgnoreCase)) { cfg.videoPath = ""; tv.SaveConfigToData(); MarkDirty(); } });
            }
        }

        GUILayout.Space(8f);
        GUILayout.Label("2. ПРЕВЬЮ-ОБЛОЖКА (ПОКА ЗРИТЕЛЬ ДАЛЕКО)", headerStyle);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Обложка: " + (string.IsNullOrEmpty(cfg.previewImagePath) ? "(заставка)" : Path.GetFileName(cfg.previewImagePath)), smallStyle, GUILayout.ExpandWidth(true));
        if (GUILayout.Button(inspectorShowTvCoverPicker ? "Скрыть" : "Выбрать", filterStyle, GUILayout.Width(82f), GUILayout.Height(28f)))
            Defer(() => inspectorShowTvCoverPicker = !inspectorShowTvCoverPicker);
        GUI.enabled = !inspectorUploading;
        if (GUILayout.Button("+ Фото", filterStyle, GUILayout.Width(72f), GUILayout.Height(28f)))
            Defer(() => _ = UploadMediaWithCallbackAsync(false, res =>
            {
                cfg.previewImagePath = res.path;
                tv.SaveConfigToData();
                SetInspectorStatus("Превью-обложка установлена: " + res.name);
            }));
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        if (inspectorShowTvCoverPicker)
        {
            List<MediaStore.MediaItem> imgs = MediaStore.GetByType("image");
            if (imgs.Count == 0) GUILayout.Label("На сервере пока нет картинок.", smallStyle);
            foreach (MediaStore.MediaItem it in imgs)
            {
                bool selI = string.Equals(cfg.previewImagePath, it.path, StringComparison.OrdinalIgnoreCase);
                string captured = it.path;
                DrawSelectableMediaRow(it, selI, null,
                    () => { cfg.previewImagePath = captured; tv.SaveConfigToData(); MarkDirty(); inspectorShowTvCoverPicker = false; },
                    () => { if (string.Equals(cfg.previewImagePath, captured, StringComparison.OrdinalIgnoreCase)) { cfg.previewImagePath = ""; tv.SaveConfigToData(); MarkDirty(); } });
            }
        }

        GUILayout.Space(10f);
        GUILayout.Label("3. РЕЖИМ ВОСПРОИЗВЕДЕНИЯ", headerStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("При подходе (≤ 2 м)", cfg.proximityMode && !cfg.manualOnly ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(30f)))
            Defer(() => { cfg.proximityMode = true; cfg.manualOnly = false; tv.SaveConfigToData(); MarkDirty(); });
        GUILayout.Space(4f);
        if (GUILayout.Button("Сразу при входе", !cfg.proximityMode && !cfg.manualOnly ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(30f)))
            Defer(() => { cfg.proximityMode = false; cfg.manualOnly = false; tv.SaveConfigToData(); MarkDirty(); });
        GUILayout.Space(4f);
        if (GUILayout.Button("Вручную (без авто)", cfg.manualOnly ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(30f)))
            Defer(() => { cfg.manualOnly = true; tv.SaveConfigToData(); MarkDirty(); });
        GUILayout.EndHorizontal();

        if (cfg.manualOnly)
        {
            GUILayout.Label("Автовоспроизведение выключено: на экране висит обложка, видео включается вручную кнопкой E (или во весь экран по F).", smallStyle);
        }
        else if (cfg.proximityMode)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Дистанция запуска: {cfg.triggerDistance:0.0} м", smallStyle, GUILayout.Width(165f));
            float nd = GUILayout.HorizontalSlider(cfg.triggerDistance, 1.5f, 10.0f);
            if (Mathf.Abs(nd - cfg.triggerDistance) > 0.1f)
            {
                cfg.triggerDistance = Mathf.Round(nd * 2f) * 0.5f;
                tv.SaveConfigToData();
                MarkDirty();
            }
            GUILayout.EndHorizontal();
            GUILayout.Label("Издалека на экране висит обложка; при подходе видео мгновенно запускается, при отходе ставится на паузу.", smallStyle);
        }

        GUILayout.Space(8f);
        GUILayout.Label("4. КОРПУС И ЗВУК", headerStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(cfg.floorStand ? "Корпус: Напольная стойка" : "Корпус: Настенный экран", filterStyle, GUILayout.Height(28f)))
            Defer(() => { cfg.floorStand = !cfg.floorStand; tv.SaveConfigToData(); MarkDirty(); });
        GUILayout.Space(4f);
        if (GUILayout.Button(cfg.loop ? "Повтор: ВКЛ" : "Повтор: ВЫКЛ", cfg.loop ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Width(120f), GUILayout.Height(28f)))
            Defer(() => { cfg.loop = !cfg.loop; tv.SaveConfigToData(); MarkDirty(); });
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        GUILayout.Label($"Громкость: {Mathf.RoundToInt(cfg.volume * 100)}%", smallStyle, GUILayout.Width(120f));
        float nv = GUILayout.HorizontalSlider(cfg.volume, 0f, 1f);
        if (Mathf.Abs(nv - cfg.volume) > 0.02f)
        {
            cfg.volume = nv;
            tv.SaveConfigToData();
            MarkDirty();
        }
        GUILayout.EndHorizontal();
        GUILayout.Label("Управление для посетителя: E — пауза/пуск, F — открыть видео во весь экран.", smallStyle);
    }

    void DrawGalleryPropInspector(ObjectData d, bool isEasel)
    {
        GalleryPropController gal = selected.GetComponentInChildren<GalleryPropController>();
        if (gal == null)
        {
            gal = selected.gameObject.AddComponent<GalleryPropController>();
            gal.Initialize(d, isEasel);
        }
        GalleryPropController.GalleryConfig cfg = gal.Config;

        GUILayout.Label(isEasel ? "СПЕЦОБЪЕКТ // МОЛЬБЕРТ (ГАЛЕРЕЯ)" : "СПЕЦОБЪЕКТ // КАРТИНА В РАМЕ (ГАЛЕРЕЯ)", headerStyle);
        GUILayout.Space(4f);

        GUILayout.Label("Название работы / портала:", smallStyle);
        string nl = GUILayout.TextField(d.label ?? "", 90, fieldStyle, GUILayout.Height(30f));
        if (nl != (d.label ?? "")) { d.label = nl; gal.SaveConfigToData(); MarkDirty(); }

        GUILayout.Label("Автор / подпись:", smallStyle);
        string na = GUILayout.TextField(d.author ?? "", 90, fieldStyle, GUILayout.Height(30f));
        if (na != (d.author ?? "")) { d.author = na; gal.SaveConfigToData(); MarkDirty(); }

        GUILayout.Space(6f);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(cfg.showPlaque ? "3D-табличка под рамой: ВКЛ" : "3D-табличка под рамой: ВЫКЛ", cfg.showPlaque ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(28f)))
            Defer(() => { cfg.showPlaque = !cfg.showPlaque; gal.SaveConfigToData(); MarkDirty(); });
        GUILayout.Space(4f);
        if (GUILayout.Button(cfg.allowFullscreen ? "[F] Крупно: ВКЛ" : "[F] Крупно: ВЫКЛ", cfg.allowFullscreen ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Width(138f), GUILayout.Height(28f)))
            Defer(() => { cfg.allowFullscreen = !cfg.allowFullscreen; gal.SaveConfigToData(); MarkDirty(); });
        GUILayout.EndHorizontal();

        GUILayout.Space(8f);
        GUILayout.Label("1. СТИЛЬ РАМЫ", headerStyle);
        GUILayout.BeginHorizontal();
        FrameStyleButton("Золото", "gold", cfg, gal);
        FrameStyleButton("Дерево", "wood", cfg, gal);
        FrameStyleButton("Графит", "graphite", cfg, gal);
        FrameStyleButton("Белая", "white", cfg, gal);
        FrameStyleButton("Без рамки", "none", cfg, gal);
        GUILayout.EndHorizontal();

        GUILayout.Space(10f);
        GUILayout.Label("2. РЕЖИМ ПОКАЗА НА ПОЛОТНЕ", headerStyle);
        string mode = (cfg.mode ?? "single").ToLowerInvariant();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Одиночная", mode == "single" ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(30f)))
            Defer(() => { cfg.mode = "single"; gal.SaveConfigToData(); MarkDirty(); });
        if (GUILayout.Button("Карусель (←/→)", mode == "carousel" ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(30f)))
            Defer(() => { cfg.mode = "carousel"; gal.SaveConfigToData(); MarkDirty(); });
        if (GUILayout.Button("Коллаж", mode == "collage" ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(30f)))
            Defer(() => { cfg.mode = "collage"; gal.SaveConfigToData(); MarkDirty(); });
        GUILayout.EndHorizontal();

        if (mode == "collage")
        {
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Сетка:", smallStyle, GUILayout.Width(52f));
            if (GUILayout.Button("2×2 (4 фото)", cfg.collageLayout == "2x2" ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(26f)))
                Defer(() => { cfg.collageLayout = "2x2"; gal.SaveConfigToData(); MarkDirty(); });
            if (GUILayout.Button("3×2 (6 фото)", cfg.collageLayout == "3x2" ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(26f)))
                Defer(() => { cfg.collageLayout = "3x2"; gal.SaveConfigToData(); MarkDirty(); });
            if (GUILayout.Button("1+2", cfg.collageLayout == "1+2" ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Width(58f), GUILayout.Height(26f)))
                Defer(() => { cfg.collageLayout = "1+2"; gal.SaveConfigToData(); MarkDirty(); });
            GUILayout.EndHorizontal();
        }

        GUILayout.Space(8f);
        GUILayout.BeginHorizontal();
        GUILayout.Label($"3. ИЗОБРАЖЕНИЯ ({cfg.slides.Count})", headerStyle, GUILayout.ExpandWidth(true));
        if (GUILayout.Button(inspectorShowGallerySlidePicker ? "Скрыть список" : "+ С сервера", filterStyle, GUILayout.Width(104f), GUILayout.Height(26f)))
            Defer(() => inspectorShowGallerySlidePicker = !inspectorShowGallerySlidePicker);
        GUI.enabled = !inspectorUploading;
        if (GUILayout.Button("+ С ПК", MuseumUITheme.PrimaryCtaButton, GUILayout.Width(68f), GUILayout.Height(26f)))
            Defer(() => _ = UploadMediaWithCallbackAsync(false, res =>
            {
                AddOrReplaceGallerySlide(cfg, mode, res.path, Path.GetFileNameWithoutExtension(res.name));
                gal.SaveConfigToData();
                SetInspectorStatus("Фото добавлено в галерею: " + res.name);
            }));
        GUI.enabled = true;
        if (GUILayout.Button("?", filterStyle, GUILayout.Width(26f), GUILayout.Height(26f)))
            Defer(() => OpenRequirements(2));
        GUILayout.EndHorizontal();

        if (inspectorShowGallerySlidePicker)
        {
            List<MediaStore.MediaItem> imgs = MediaStore.GetByType("image");
            if (imgs.Count == 0) GUILayout.Label("На сервере нет картинок. Нажмите «+ С ПК».", smallStyle);
            else
            {
                inspectorSubScroll = GUILayout.BeginScrollView(inspectorSubScroll, GUILayout.Height(Mathf.Min(130f, imgs.Count * 28f + 8f)));
                foreach (MediaStore.MediaItem it in imgs)
                {
                    string capPath = it.path;
                    string capName = Path.GetFileNameWithoutExtension(it.name);
                    DrawSelectableMediaRow(it, false, "+ ", () =>
                    {
                        AddOrReplaceGallerySlide(cfg, mode, capPath, capName);
                        gal.SaveConfigToData();
                        MarkDirty();
                        if (mode == "single") inspectorShowGallerySlidePicker = false;
                    });
                }
                GUILayout.EndScrollView();
            }
        }

        // Список добавленных слайдов с подписями и сортировкой
        for (int i = 0; i < cfg.slides.Count; i++)
        {
            GalleryPropController.GallerySlide sl = cfg.slides[i];
            int idx = i;
            GUILayout.Space(3f);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{i + 1}. {Path.GetFileName(sl.imagePath ?? "")}", smallStyle, GUILayout.Width(150f));
            string ncap = GUILayout.TextField(sl.caption ?? "", 60, fieldStyle, GUILayout.Height(26f));
            if (ncap != (sl.caption ?? "")) { sl.caption = ncap; gal.SaveConfigToData(); MarkDirty(); }
            if (i > 0 && GUILayout.Button("↑", filterStyle, GUILayout.Width(24f), GUILayout.Height(26f)))
                Defer(() => { var tmp = cfg.slides[idx - 1]; cfg.slides[idx - 1] = cfg.slides[idx]; cfg.slides[idx] = tmp; gal.SaveConfigToData(); MarkDirty(); });
            if (GUILayout.Button("×", MuseumUITheme.ButtonDanger, GUILayout.Width(26f), GUILayout.Height(26f)))
                Defer(() => { cfg.slides.RemoveAt(idx); gal.SaveConfigToData(); MarkDirty(); });
            GUILayout.EndHorizontal();
        }

        GUILayout.Space(12f);
        // 4. Опциональный телепорт [E] (чтобы любая картина в раме / мольберт могла также вести в другую комнату!)
        DrawTeleportBlock(d, "4. ОПЦИОНАЛЬНЫЙ ТЕЛЕПОРТ [E]");
    }

    void FrameStyleButton(string title, string styleId, GalleryPropController.GalleryConfig cfg, GalleryPropController gal)
    {
        bool act = string.Equals(cfg.frameStyle, styleId, StringComparison.OrdinalIgnoreCase);
        if (GUILayout.Button(title, act ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(28f)))
            Defer(() => { cfg.frameStyle = styleId; gal.SaveConfigToData(); MarkDirty(); });
    }

    static void AddOrReplaceGallerySlide(GalleryPropController.GalleryConfig cfg, string mode, string path, string defaultCaption)
    {
        if (mode == "single")
        {
            if (cfg.slides.Count == 0) cfg.slides.Add(new GalleryPropController.GallerySlide { imagePath = path, caption = defaultCaption });
            else cfg.slides[0].imagePath = path;
        }
        else
        {
            cfg.slides.Add(new GalleryPropController.GallerySlide { imagePath = path, caption = defaultCaption });
        }
    }

    // ---------- СТАНДАРТНЫЙ ИНСПЕКТОР E / F / C ----------

    void DrawStandardEFCInspector(ObjectData d)
    {
        GUILayout.Label("ОСНОВНОЕ", headerStyle);
        GUILayout.Label("Название объекта (показывается в подсказке и заголовке):", smallStyle);
        string newLabel = GUILayout.TextField(d.label ?? "", 100, fieldStyle, GUILayout.Height(32f));
        if (newLabel != (d.label ?? "")) { d.label = newLabel; MarkDirty(); }

        GUILayout.Space(4f);
        GUILayout.Label("Автор / подпись (опционально):", smallStyle);
        string newAuthor = GUILayout.TextField(d.author ?? "", 100, fieldStyle, GUILayout.Height(32f));
        if (newAuthor != (d.author ?? "")) { d.author = newAuthor; MarkDirty(); }

        if (RoomLoader.HasEditableImageSurface(selected))
        {
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Картинка на объекте: " + (string.IsNullOrEmpty(d.image) ? "(нет)" : Path.GetFileName(d.image)), smallStyle, GUILayout.ExpandWidth(true));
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
                        string captured = it.path;
                        DrawSelectableMediaRow(it, selImg, null,
                            () => { _ = loader.ApplyObjectImageAsync(selected, captured); MarkDirty(); inspectorShowImagePicker = false; },
                            () => { if (string.Equals(d.image, captured, StringComparison.OrdinalIgnoreCase)) { _ = loader.ApplyObjectImageAsync(selected, ""); MarkDirty(); } });
                    }
                }
            }
        }

        GUILayout.Space(12f);
        DrawTeleportBlock(d, "1. КНОПКА [E] — ТЕЛЕПОРТ");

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
                GUILayout.Label("Файл: " + (string.IsNullOrEmpty(d.fMediaPath) ? "(не выбран)" : Path.GetFileName(d.fMediaPath)), smallStyle, GUILayout.ExpandWidth(true));
                GUI.enabled = !inspectorUploading;
                if (GUILayout.Button(isVid ? "+ Загрузить .mp4" : "+ Загрузить фото", MuseumUITheme.PrimaryCtaButton, GUILayout.Width(142f), GUILayout.Height(30f)))
                    Defer(() => _ = UploadMediaForObjectAsync(isVid, false));
                GUI.enabled = true;
                if (GUILayout.Button("?", filterStyle, GUILayout.Width(28f), GUILayout.Height(30f)))
                    Defer(() => OpenRequirements(2));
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
                        string captured = it.path;
                        DrawSelectableMediaRow(it, selM, null,
                            () => { d.fMediaPath = captured; MarkDirty(); },
                            () => { if (string.Equals(d.fMediaPath, captured, StringComparison.OrdinalIgnoreCase)) { d.fMediaPath = ""; MarkDirty(); } });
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
            ? "Посетитель может нажать C и вращать этот 3D-объект на 360° в солнечной студии."
            : "Выключено (подходит для дверей выхода, столов и стен, которые не нужно крутить в 3D).", smallStyle);
    }

    void DrawTeleportBlock(ObjectData d, string blockTitle)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(blockTitle, headerStyle, GUILayout.ExpandWidth(true));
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

        if (!d.eEnabled) return;

        GUILayout.Space(4f);
        bool isBack = string.Equals(d.eMode, "back", StringComparison.OrdinalIgnoreCase);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Перейти в комнату", !isBack ? MuseumUITheme.ButtonFilterActive : filterStyle, GUILayout.Height(30f)))
            Defer(() => { d.eMode = "room"; d.interactionConfigured = true; MarkDirty(); SetInspectorStatus(""); });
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
                if (!hasExit && !isHere) GUI.color = new Color(1f, 0.85f, 0.82f, 1f);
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
        if (string.IsNullOrWhiteSpace(d.label) || d.label == "Новая картина" || d.label == "Картина")
            d.label = targetRoom.title;
        MarkDirty();

        if (!string.IsNullOrEmpty(warn))
            SetInspectorStatus("Назначено: " + targetRoom.title + ". " + warn, false);
        else
            SetInspectorStatus("Телепорт E назначен → " + targetRoom.title + ". Не забудьте сохранить зал (Ctrl+S).");
    }
}
