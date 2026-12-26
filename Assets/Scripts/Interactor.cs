using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

// Универсальное взаимодействие посетителя с объектами:
// - Кнопка E: Телепорт (переход в комнату / возврат назад по стеку) / взять-поставить бильярдный кий
// - Кнопка F: Контент (текстовое описание / картинка / видеоролик / полноэкранный просмотр ТВ и холста)
// - Кнопка C: 3D-осмотр предмета в солнечной студии (вращение 360° + зум)
// - Кнопки Q / ← и →: переключение слайдов у спецобъектов-галерей (мольберт / картина в режиме «Карусель»)
// Подсказки управления отображаются справа снизу в стиле минималистичного Cassette Futurism.
public class Interactor : MonoBehaviour
{
    [Header("Настройки")]
    [Tooltip("Максимальное расстояние ПО ПОЛУ от игрока до объекта.")]
    public float reach = 6f;
    public float fadeTime = 0.32f;

    private const float MaxRayLength = 40f;

    private Transform cam;
    private RoomLoader loader;
    private FirstPersonController movement;
    private RoomObject looked;       // объект, на который смотрим
    private RoomObject opened;       // объект, чью текстовую панель сейчас читаем
    public static bool IsReadingPanelOpen { get; private set; }
    public static bool IsRouteMenuOpen { get; private set; }
    public static int LastClosedAtFrame { get; private set; } = -1;

    public static bool IsAnyOverlayOpen => IsReadingPanelOpen || IsRouteMenuOpen || ExhibitViewer3D.IsOpen || MediaViewerUI.IsOpen;
    public static int AnyLastClosedAtFrame => Mathf.Max(LastClosedAtFrame, Mathf.Max(ExhibitViewer3D.LastClosedAtFrame, MediaViewerUI.LastClosedAtFrame));

    private bool busy;
    private string toast;
    private float toastUntil;

    private string openedText = "";
    private float scroll;
    private float maxScroll;
    private int infoOpenedAtFrame = -1;
    private int routeOpenedAtFrame = -1;
    private Vector2 routeScroll;
    private int enableMovementAtFrame;
    private bool relockCursorAfterClose;
    private readonly Dictionary<string, string> textCache = new Dictionary<string, string>();
    private readonly List<MuseumUITheme.ControlHint> activeHints = new List<MuseumUITheme.ControlHint>(6);
    private readonly List<MuseumUITheme.ControlHint> leftRouteHints = new List<MuseumUITheme.ControlHint>(1);

    private GUIStyle titleStyle, textStyle, hintStyle, routeRowStyle, routeRowBoldStyle, routeNumStyle;

    void Start()
    {
        cam = Camera.main.transform;
        loader = FindObjectOfType<RoomLoader>();
        movement = GetComponent<FirstPersonController>();
        if (loader == null) Debug.LogError("Interactor: в сцене нет объекта с RoomLoader");
    }

    void Update()
    {
        if (enableMovementAtFrame != 0 && Time.frameCount >= enableMovementAtFrame)
        {
            enableMovementAtFrame = 0;
            if (relockCursorAfterClose && !MuseumAppUI.BlocksGameplayInput && !IsAnyOverlayOpen)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            if (movement != null) movement.enabled = true;
        }

        // Режим чтения текстовой панели (кнопка F или Esc закрывает)
        if (opened != null)
        {
            float keys = (Input.GetKey(KeyCode.DownArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.UpArrow) ? 1f : 0f);
            scroll -= Input.mouseScrollDelta.y * 70f;
            scroll += keys * 500f * Time.unscaledDeltaTime;
            scroll = Mathf.Clamp(scroll, 0f, maxScroll);

            if (Time.frameCount > infoOpenedAtFrame && (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.Escape)))
                CloseInfo(true);
            return;
        }

        // Окно истории маршрута (H / Esc закрывает)
        if (IsRouteMenuOpen)
        {
            if (Time.frameCount > routeOpenedAtFrame && (Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.Escape)))
                CloseRouteMenu(true);
            return;
        }

        looked = null;

        if (busy || ServerLoadingUI.IsFullCoverActive || RoomEditor.Active
            || MuseumAppUI.BlocksGameplayInput || ExhibitViewer3D.IsOpen || MediaViewerUI.IsOpen
            || Cursor.lockState != CursorLockMode.Locked)
            return;

        // Быстрый возврат по истории маршрута (кнопка H), когда перешли на 2 и более комнат вглубь
        if (RoomNavigation.Depth >= 2 && Input.GetKeyDown(KeyCode.H))
        {
            OpenRouteMenu();
            return;
        }

        if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, MaxRayLength, ~0, QueryTriggerInteraction.Ignore))
        {
            Vector3 flat = hit.point - transform.position;
            flat.y = 0f;

            if (flat.magnitude <= reach)
            {
                RoomObject ro = hit.collider.GetComponentInParent<RoomObject>();
                if (ro != null && ro.data != null && IsInteractableObject(ro))
                    looked = ro;
            }
        }

        if (looked == null) return;

        // 1. Спецобъект: стойка бильярдных киев
        BilliardCueRack rack = looked.GetComponentInChildren<BilliardCueRack>();
        if (rack != null && BilliardPlayerController.Instance != null)
        {
            if (Input.GetKeyDown(KeyCode.E))
                BilliardPlayerController.Instance.ToggleCue(rack);
            return;
        }

        // 2. Спецобъект: ТВ-экран (F — на весь экран, E — пауза/воспроизведение)
        TVScreenController tv = looked.GetComponentInChildren<TVScreenController>();
        if (tv != null)
        {
            if (Input.GetKeyDown(KeyCode.F))
                tv.OpenFullscreen();
            else if (Input.GetKeyDown(KeyCode.E))
                tv.TogglePlayPause();
            return;
        }

        // 3. Спецобъект: Галерея — Картина в раме / Мольберт (карусель Q/← →, F — во весь экран, опциональный телепорт E)
        GalleryPropController gallery = looked.GetComponentInChildren<GalleryPropController>();
        if (gallery != null)
        {
            if (gallery.HasCarousel)
            {
                if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.LeftArrow))
                {
                    gallery.PrevSlide();
                    return;
                }
                if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.RightArrow))
                {
                    gallery.NextSlide();
                    return;
                }
            }

            if (gallery.HasTeleport && Input.GetKeyDown(KeyCode.E))
            {
                if (string.Equals(looked.data.eMode, "back", System.StringComparison.OrdinalIgnoreCase))
                    UsePortalBack();
                else if (!string.IsNullOrEmpty(looked.data.target))
                    UsePortalForward(looked.data.target);
                return;
            }

            if (gallery.CanOpenFullscreen && Input.GetKeyDown(KeyCode.F))
            {
                gallery.OpenFullscreen();
                return;
            }
            return;
        }

        ObjectData d = looked.data;
        if (!string.IsNullOrEmpty(d.GetSpecialType()))
            return;

        d.EnsureInteractionDefaults();

        // 4. Кнопка E — Телепорт (вперёд в комнату или вернуться назад по стеку)
        if (d.eEnabled && Input.GetKeyDown(KeyCode.E))
        {
            if (string.Equals(d.eMode, "back", System.StringComparison.OrdinalIgnoreCase))
                UsePortalBack();
            else if (!string.IsNullOrEmpty(d.target))
                UsePortalForward(d.target);
            return;
        }

        // 5. Кнопка F — Контент (текст / картинка / видео)
        if (d.fEnabled && Input.GetKeyDown(KeyCode.F))
        {
            string ft = (d.fType ?? "text").ToLowerInvariant();
            string title = !string.IsNullOrEmpty(d.label) ? d.label : d.id;
            if (ft == "video" && !string.IsNullOrEmpty(d.fMediaPath))
                MediaViewerUI.OpenVideo(d.fMediaPath, title, d.author);
            else if (ft == "image" && !string.IsNullOrEmpty(d.fMediaPath))
                MediaViewerUI.OpenImage(d.fMediaPath, title, d.author, d.info);
            else
                OpenInfo(looked);
            return;
        }

        // 6. Кнопка C — 3D-осмотр предмета в солнечной студии
        if (d.cEnabled && Input.GetKeyDown(KeyCode.C))
        {
            ExhibitViewer3D.Open(looked);
        }
    }

    static bool IsInteractableObject(RoomObject ro)
    {
        if (ro == null || ro.data == null) return false;
        if (ro.GetComponentInChildren<BilliardCueRack>() != null) return true;
        if (ro.GetComponentInChildren<TVScreenController>() != null) return true;
        GalleryPropController gal = ro.GetComponentInChildren<GalleryPropController>();
        if (gal != null) return gal.HasAnyInteraction;
        return IsUsableStandard(ro.data);
    }

    static bool IsUsableStandard(ObjectData d)
    {
        if (d == null) return false;
        if (!string.IsNullOrEmpty(d.GetSpecialType())) return false;
        d.EnsureInteractionDefaults();
        bool hasE = d.eEnabled && (string.Equals(d.eMode, "back", System.StringComparison.OrdinalIgnoreCase) || !string.IsNullOrEmpty(d.target));
        return hasE || d.fEnabled || d.cEnabled;
    }

    // ---------- текстовая панель (F) ----------

    void OpenInfo(RoomObject ro)
    {
        opened = ro;
        infoOpenedAtFrame = Time.frameCount;
        IsReadingPanelOpen = true;
        openedText = GetInfoText(ro.data);
        scroll = 0f;
        maxScroll = 0f;
        enableMovementAtFrame = 0;
        if (movement != null) movement.enabled = false;
    }

    void CloseInfo(bool relockCursor)
    {
        opened = null;
        IsReadingPanelOpen = false;
        LastClosedAtFrame = Time.frameCount;
        relockCursorAfterClose = relockCursor;
        enableMovementAtFrame = Time.frameCount + 1;
    }

    // ---------- история маршрута (H) — быстрый возврат в любую пройденную комнату ----------

    void OpenRouteMenu()
    {
        IsRouteMenuOpen = true;
        routeOpenedAtFrame = Time.frameCount;
        routeScroll = Vector2.zero;
        enableMovementAtFrame = 0;
        if (movement != null) movement.enabled = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void CloseRouteMenu(bool relockCursor)
    {
        IsRouteMenuOpen = false;
        LastClosedAtFrame = Time.frameCount;
        relockCursorAfterClose = relockCursor;
        enableMovementAtFrame = Time.frameCount + 1;
    }

    async void UseRouteJump(int trailIndex)
    {
        CloseRouteMenu(true);
        if (loader == null) return;

        string target = RoomNavigation.JumpToIndex(trailIndex);
        if (string.IsNullOrEmpty(target)) return;

        busy = true;
        string targetTitle = ResolveRoomTitle(target);
        await ServerLoadingUI.FadeInCoverAsync(targetTitle, "Быстрый возврат по маршруту...", fadeTime);
        bool ok = await loader.LoadRoom(target);
        if (!ok) ShowToast("Не удалось вернуться в комнату: " + targetTitle);
        await ServerLoadingUI.FadeOutCoverAsync(fadeTime);
        busy = false;
    }

    string GetInfoText(ObjectData d)
    {
        if (d == null) return "";
        if (!string.IsNullOrWhiteSpace(d.info))
            return d.info;

        if (string.IsNullOrEmpty(d.infoFile)) return "";
        if (textCache.TryGetValue(d.infoFile, out string cached)) return cached;

        string text;
        try
        {
            text = ContentStore.ReadText(d.infoFile);
            if (text == null) throw new System.IO.FileNotFoundException(d.infoFile);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Не удалось прочитать текст '" + d.infoFile + "': " + e.Message);
            text = "";
        }

        textCache[d.infoFile] = text;
        return text;
    }

    // ---------- многоуровневые телепорты (E) с обрезанием циклов ----------

    async void UsePortalForward(string target)
    {
        if (loader == null) return;
        busy = true;

        string fromRoom = loader.CurrentRoomId;
        string targetTitle = ResolveRoomTitle(target);
        await ServerLoadingUI.FadeInCoverAsync(targetTitle, "Переход в зал...", fadeTime);
        bool ok = await loader.LoadRoom(target);
        if (ok)
            RoomNavigation.RecordTeleportForward(fromRoom, loader.CurrentRoomId);
        else
            ShowToast("Не удалось открыть комнату: " + target);
        await ServerLoadingUI.FadeOutCoverAsync(fadeTime);

        busy = false;
    }

    async void UsePortalBack()
    {
        if (loader == null) return;
        string backTarget = RoomNavigation.PopBackTarget(loader.CurrentRoomId);
        if (string.IsNullOrEmpty(backTarget))
        {
            ShowToast("Вы уже находитесь в стартовом зале.");
            return;
        }

        busy = true;
        string targetTitle = ResolveRoomTitle(backTarget);
        await ServerLoadingUI.FadeInCoverAsync(targetTitle, "Возврат назад...", fadeTime);
        bool ok = await loader.LoadRoom(backTarget);
        if (!ok) ShowToast("Не удалось вернуться в комнату: " + backTarget);
        await ServerLoadingUI.FadeOutCoverAsync(fadeTime);
        busy = false;
    }

    static string ResolveRoomTitle(string targetId)
    {
        if (string.IsNullOrWhiteSpace(targetId)) return "Загрузка зала";
        List<RoomInfo> rooms = ContentStore.ListRooms();
        foreach (RoomInfo r in rooms)
        {
            if (r == null) continue;
            if (string.Equals(r.id, targetId, System.StringComparison.OrdinalIgnoreCase) ||
                Session.MatchesRoomAlias(targetId, r.id, r.title))
                return string.IsNullOrEmpty(r.title) ? r.id : r.title;
        }
        return targetId;
    }

    void ShowToast(string text)
    {
        toast = text;
        toastUntil = Time.unscaledTime + 3f;
    }

    // ---------- интерфейс ----------

    void EnsureStyles()
    {
        MuseumUITheme.EnsureInitialized();
        if (titleStyle != null) return;

        hintStyle = MuseumUITheme.ParchmentHint;
        titleStyle = MuseumUITheme.ParchmentTitle;
        textStyle = MuseumUITheme.ParchmentBody;

        routeRowStyle = new GUIStyle(MuseumUITheme.BodyCream)
        {
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            clipping = TextClipping.Clip
        };
        routeRowBoldStyle = new GUIStyle(MuseumUITheme.TitleGold)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            clipping = TextClipping.Clip
        };
        routeNumStyle = new GUIStyle(MuseumUITheme.HeaderBrass)
        {
            font = MuseumUITheme.MonoBoldFont ?? MuseumUITheme.SansBoldFont,
            fontSize = 13,
            alignment = TextAnchor.MiddleCenter
        };
    }

    string PopulateControlHints(RoomObject ro)
    {
        activeHints.Clear();
        if (ro == null || ro.data == null) return "";

        ObjectData d = ro.data;
        string headerName = !string.IsNullOrEmpty(d.label) ? d.label : (!string.IsNullOrEmpty(d.id) ? d.id : ro.name);

        // 1. Стойка с бильярдными киями
        BilliardCueRack rack = ro.GetComponentInChildren<BilliardCueRack>();
        if (rack != null && BilliardPlayerController.Instance != null)
        {
            bool hasCue = BilliardPlayerController.Instance.HasCue;
            activeHints.Add(new MuseumUITheme.ControlHint("E", hasCue ? "Поставить кий" : "Взять бильярдный кий", MuseumUITheme.HudPastelMint));
            return "БИЛЬЯРД // СТОЙКА";
        }

        // 2. ТВ-экран
        TVScreenController tv = ro.GetComponentInChildren<TVScreenController>();
        if (tv != null)
        {
            activeHints.Add(new MuseumUITheme.ControlHint("E", tv.IsPlaying ? "Пауза видео" : "Воспроизвести", MuseumUITheme.HudPastelMint));
            activeHints.Add(new MuseumUITheme.ControlHint("F", "Открыть во весь экран", MuseumUITheme.HudPastelCoral));
            return "ТВ-ЭКРАН // " + headerName;
        }

        // 3. Картина в раме / Мольберт (галерея)
        GalleryPropController gal = ro.GetComponentInChildren<GalleryPropController>();
        if (gal != null)
        {
            if (gal.HasTeleport)
            {
                if (string.Equals(d.eMode, "back", System.StringComparison.OrdinalIgnoreCase))
                {
                    string prev = RoomNavigation.PeekBackTarget(loader != null ? loader.CurrentRoomId : null);
                    string backName = !string.IsNullOrEmpty(prev) ? ResolveRoomTitle(prev) : "назад";
                    activeHints.Add(new MuseumUITheme.ControlHint("E", "Вернуться: " + backName, MuseumUITheme.HudPastelMint));
                }
                else
                {
                    string dest = !string.IsNullOrEmpty(d.label) ? d.label : ResolveRoomTitle(d.target);
                    activeHints.Add(new MuseumUITheme.ControlHint("E", "Перейти: " + dest, MuseumUITheme.HudPastelMint));
                }
            }
            if (gal.HasCarousel)
            {
                activeHints.Add(new MuseumUITheme.ControlHint("Q", "Предыдущий слайд", MuseumUITheme.HudPastelCyan));
                activeHints.Add(new MuseumUITheme.ControlHint("R", $"Следующий ({gal.CurrentSlideIndex + 1}/{gal.SlideCount})", MuseumUITheme.HudPastelCyan));
            }
            if (gal.CanOpenFullscreen)
            {
                activeHints.Add(new MuseumUITheme.ControlHint("F", "Открыть картину крупно", MuseumUITheme.HudPastelCoral));
            }
            string kindTag = gal.IsEasel ? "МОЛЬБЕРТ" : "КАРТИНА";
            return kindTag + " // " + headerName;
        }

        // 4. Обычный объект (E / F / C)
        d.EnsureInteractionDefaults();

        if (d.eEnabled)
        {
            if (string.Equals(d.eMode, "back", System.StringComparison.OrdinalIgnoreCase))
            {
                string prev = RoomNavigation.PeekBackTarget(loader != null ? loader.CurrentRoomId : null);
                string backName = !string.IsNullOrEmpty(prev) ? ResolveRoomTitle(prev) : "назад";
                activeHints.Add(new MuseumUITheme.ControlHint("E", "Вернуться: " + backName, MuseumUITheme.HudPastelMint));
            }
            else if (!string.IsNullOrEmpty(d.target))
            {
                string dest = !string.IsNullOrEmpty(d.label) ? d.label : ResolveRoomTitle(d.target);
                activeHints.Add(new MuseumUITheme.ControlHint("E", "Перейти: " + dest, MuseumUITheme.HudPastelMint));
            }
        }

        if (d.fEnabled)
        {
            string ft = (d.fType ?? "text").ToLowerInvariant();
            string fLbl = ft == "video" ? "Смотреть видео" : (ft == "image" ? "Открыть фото" : "Читать описание");
            activeHints.Add(new MuseumUITheme.ControlHint("F", fLbl, MuseumUITheme.HudPastelCoral));
        }

        if (d.cEnabled)
        {
            activeHints.Add(new MuseumUITheme.ControlHint("C", "Осмотреть в 3D", MuseumUITheme.HudPastelCyan));
        }

        return headerName;
    }

    void OnGUI()
    {
        if (ServerLoadingUI.IsFullCoverActive) return;

        EnsureStyles();
        float w = Screen.width, h = Screen.height;
        Texture2D white = Texture2D.whiteTexture;

        // Точка-прицел в центре (подсвечивается зелёным Sony, когда наведена на активный объект)
        if (!IsAnyOverlayOpen && Cursor.lockState == CursorLockMode.Locked && !Cursor.visible)
        {
            bool activeTarget = looked != null && !busy;
            GUI.color = new Color(0.08f, 0.09f, 0.12f, 0.85f);
            GUI.DrawTexture(new Rect(w / 2f - 3f, h / 2f - 3f, 6f, 6f), white);
            GUI.color = activeTarget ? MuseumUITheme.TapeGreen : new Color(0.98f, 0.97f, 0.95f, 0.96f);
            GUI.DrawTexture(new Rect(w / 2f - 2f, h / 2f - 2f, 4f, 4f), white);
            GUI.color = Color.white;
        }

        // Кнопка истории маршрута слева снизу (появляется, когда перешли на 2 и более комнат вглубь)
        if (RoomNavigation.Depth >= 2 && !IsAnyOverlayOpen && !busy && !RoomEditor.Active && !MuseumAppUI.BlocksGameplayInput)
        {
            leftRouteHints.Clear();
            leftRouteHints.Add(new MuseumUITheme.ControlHint("H", $"Маршрут ({RoomNavigation.RouteStack.Count})", MuseumUITheme.HudPastelCyan));
            MuseumUITheme.DrawBottomLeftControls(w, h, "ИСТОРИЯ ПЕРЕХОДОВ", leftRouteHints, false, false);
        }

        // Стек подсказок управления E / F / C справа снизу (в стиле Cyberpunk Beta + палитра Cassette Futurism!)
        if (looked != null && !IsAnyOverlayOpen && !busy)
        {
            string header = PopulateControlHints(looked);
            if (activeHints.Count > 0)
                MuseumUITheme.DrawBottomRightControls(w, h, header, activeHints, false, false);
        }

        // Окно последовательности пройденных комнат (кнопка H)
        if (IsRouteMenuOpen)
            DrawRouteMenu(w, h, white);

        // Текстовое окно (кнопка F)
        if (opened != null)
        {
            ObjectData d = opened.data;

            GUI.color = new Color(0.08f, 0.09f, 0.12f, 0.36f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), white);
            GUI.color = Color.white;

            float panelW = Mathf.Clamp(w * 0.58f, 520f, 920f);
            float panelH = Mathf.Clamp(h * 0.72f, 380f, h - 120f);
            Rect panel = new Rect((w - panelW) * 0.5f, Mathf.Max(68f, (h - panelH) * 0.5f + 12f), panelW, panelH);

            string title = !string.IsNullOrEmpty(d.label) ? d.label : d.id;
            if (!string.IsNullOrEmpty(d.author)) title += "  —  " + d.author;

            Rect footerRect;
            Rect contentArea = MuseumUITheme.DrawParchmentDialog(panel, title, out footerRect);

            Rect view = new Rect(contentArea.x, contentArea.y, contentArea.width - 22f, contentArea.height);
            string displayBody = string.IsNullOrWhiteSpace(openedText) ? "Описание экспоната пока не заполнено." : openedText;
            float contentH = textStyle.CalcHeight(new GUIContent(displayBody), view.width);
            maxScroll = Mathf.Max(0f, contentH - view.height);

            GUI.BeginGroup(view);
            GUI.Label(new Rect(0f, -scroll, view.width, contentH), displayBody, textStyle);
            GUI.EndGroup();

            if (maxScroll > 0f)
            {
                Rect track = new Rect(view.xMax + 10f, view.y, 10f, view.height);
                MuseumUITheme.DrawScrollbar(track, scroll, maxScroll, view.height, contentH);
            }

            string hint = maxScroll > 0f ? "F / Esc — закрыть   ·   колёсико мыши — прокрутка" : "F / Esc — закрыть";
            GUI.Label(footerRect, hint, hintStyle);
        }

        if (Time.unscaledTime < toastUntil)
            MuseumUITheme.DrawToastPill(w, h * 0.16f, toast);

        GUI.color = Color.white;
    }

    void DrawRouteMenu(float w, float h, Texture2D white)
    {
        GUI.color = new Color(0.08f, 0.09f, 0.12f, 0.36f);
        GUI.DrawTexture(new Rect(0f, 0f, w, h), white);
        GUI.color = Color.white;

        IReadOnlyList<string> trail = RoomNavigation.RouteStack;
        float panelW = Mathf.Clamp(w * 0.44f, 440f, 640f);
        float desiredH = Mathf.Clamp(165f + trail.Count * 62f, 260f, h - 130f);
        Rect panel = new Rect((w - panelW) * 0.5f, Mathf.Max(68f, (h - desiredH) * 0.5f + 10f), panelW, desiredH);

        Rect footerRect;
        Rect contentArea = MuseumUITheme.DrawParchmentDialog(panel, "МАРШРУТ ПОСЕЩЕНИЯ // БЫСТРЫЙ ВОЗВРАТ", out footerRect);

        int jumpTarget = -1;
        GUILayout.BeginArea(contentArea);
        GUILayout.Label("Последовательность пройденных залов. Выберите любой зал для мгновенного возврата:", MuseumUITheme.SmallCream);
        GUILayout.Space(8f);

        routeScroll = GUILayout.BeginScrollView(routeScroll, GUILayout.ExpandHeight(true));
        for (int i = 0; i < trail.Count; i++)
        {
            string roomId = trail[i];
            string roomTitle = ResolveRoomTitle(roomId);
            bool isStart = i == 0 || RoomNavigation.IsStartRoom(roomId);
            bool isCurrent = i == trail.Count - 1;

            if (i > 0)
            {
                Color prevArrow = GUI.contentColor;
                GUI.contentColor = MuseumUITheme.SlateMuted;
                GUILayout.Label("      ↓", MuseumUITheme.SmallCream, GUILayout.Height(16f));
                GUI.contentColor = prevArrow;
            }

            GUILayout.BeginHorizontal();

            // Номер шага (01, 02, 03...)
            Color prevC = GUI.contentColor;
            GUI.contentColor = isStart ? MuseumUITheme.NasaRed : (isCurrent ? MuseumUITheme.TapeGreen : MuseumUITheme.InkGraphite);
            GUILayout.Label($"{i + 1:00}", routeNumStyle, GUILayout.Width(32f), GUILayout.Height(34f));

            string badge = isStart ? "  ★ старт" : "";
            GUI.contentColor = Color.white;
            GUILayout.Label(roomTitle + badge, isCurrent ? routeRowBoldStyle : routeRowStyle, GUILayout.ExpandWidth(true), GUILayout.Height(34f));
            GUI.contentColor = prevC;

            if (isCurrent)
            {
                GUI.enabled = false;
                GUILayout.Button("● Вы здесь", MuseumUITheme.ButtonFilterActive, GUILayout.Width(118f), GUILayout.Height(32f));
                GUI.enabled = true;
            }
            else
            {
                if (GUILayout.Button("Вернуться", MuseumUITheme.PrimaryCtaButton, GUILayout.Width(118f), GUILayout.Height(32f)))
                    jumpTarget = i;
            }

            GUILayout.EndHorizontal();
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();

        // Кнопка закрытия + подсказка в футере
        GUI.Label(new Rect(footerRect.x, footerRect.y, footerRect.width - 110f, footerRect.height), "H / Esc — закрыть", hintStyle);
        if (GUI.Button(new Rect(footerRect.xMax - 102f, footerRect.y - 2f, 102f, 28f), "Закрыть", MuseumUITheme.ButtonSmall))
            CloseRouteMenu(true);

        if (jumpTarget >= 0)
            UseRouteJump(jumpTarget);
    }
}
