using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

// Универсальное взаимодействие посетителя с объектами:
// - Кнопка E: Телепорт (переход в конкретную комнату или возврат назад по стеку маршрута) / взять-поставить бильярдный кий
// - Кнопка F: Контент (текстовое описание / картинка / видеоролик с сервера)
// - Кнопка C: 3D-осмотр предмета в студийном окне (вращение 360° + зум)
// В подсказке при наведении показываются ТОЛЬКО включённые у данного объекта кнопки.
// Повесить на объект Player.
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
    public static int LastClosedAtFrame { get; private set; } = -1;

    public static bool IsAnyOverlayOpen => IsReadingPanelOpen || ExhibitViewer3D.IsOpen || MediaViewerUI.IsOpen;
    public static int AnyLastClosedAtFrame => Mathf.Max(LastClosedAtFrame, Mathf.Max(ExhibitViewer3D.LastClosedAtFrame, MediaViewerUI.LastClosedAtFrame));

    private bool busy;
    private string toast;
    private float toastUntil;

    private string openedText = "";
    private float scroll;
    private float maxScroll;
    private int enableMovementAtFrame;
    private bool relockCursorAfterClose;
    private readonly Dictionary<string, string> textCache = new Dictionary<string, string>();

    private GUIStyle promptStyle, titleStyle, textStyle, toastStyle, hintStyle;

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

            if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.Escape))
                CloseInfo(true);
            return;
        }

        looked = null;

        if (busy || ServerLoadingUI.IsFullCoverActive || RoomEditor.Active
            || MuseumAppUI.BlocksGameplayInput || ExhibitViewer3D.IsOpen || MediaViewerUI.IsOpen
            || Cursor.lockState != CursorLockMode.Locked)
            return;

        if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, MaxRayLength, ~0, QueryTriggerInteraction.Ignore))
        {
            Vector3 flat = hit.point - transform.position;
            flat.y = 0f;

            if (flat.magnitude <= reach)
            {
                RoomObject ro = hit.collider.GetComponentInParent<RoomObject>();
                if (ro != null && ro.data != null && (IsUsable(ro.data) || ro.GetComponentInChildren<BilliardCueRack>() != null))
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

        ObjectData d = looked.data;
        if (!string.IsNullOrEmpty(d.GetSpecialType()))
            return;

        d.EnsureInteractionDefaults();

        // 2. Кнопка E — Телепорт (вперёд в комнату или вернуться назад по стеку)
        if (d.eEnabled && Input.GetKeyDown(KeyCode.E))
        {
            if (string.Equals(d.eMode, "back", System.StringComparison.OrdinalIgnoreCase))
                UsePortalBack();
            else if (!string.IsNullOrEmpty(d.target))
                UsePortalForward(d.target);
            return;
        }

        // 3. Кнопка F — Контент (текст / картинка / видео)
        if (d.fEnabled && Input.GetKeyDown(KeyCode.F))
        {
            string ft = (d.fType ?? "text").ToLowerInvariant();
            string title = !string.IsNullOrEmpty(d.label) ? d.label : d.id;
            if (ft == "video" && !string.IsNullOrEmpty(d.fMediaPath))
            {
                MediaViewerUI.OpenVideo(d.fMediaPath, title, d.author);
            }
            else if (ft == "image" && !string.IsNullOrEmpty(d.fMediaPath))
            {
                MediaViewerUI.OpenImage(d.fMediaPath, title, d.author, d.info);
            }
            else
            {
                OpenInfo(looked);
            }
            return;
        }

        // 4. Кнопка C — 3D-осмотр предмета в студийном окне
        if (d.cEnabled && Input.GetKeyDown(KeyCode.C))
        {
            ExhibitViewer3D.Open(looked, GetInfoText(d));
        }
    }

    static bool IsUsable(ObjectData d)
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

    string GetInfoText(ObjectData d)
    {
        if (d == null) return "";
        // Приоритет — редактируемому полю info на сервере; infoFile только если info пустое (обратная совместимость)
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
        if (promptStyle != null) return;

        promptStyle = MuseumUITheme.PromptStyle;
        hintStyle = MuseumUITheme.ParchmentHint;
        toastStyle = MuseumUITheme.ToastStyle;
        titleStyle = MuseumUITheme.ParchmentTitle;
        textStyle = MuseumUITheme.ParchmentBody;
    }

    string BuildPromptText(RoomObject ro)
    {
        BilliardCueRack rack = ro.GetComponentInChildren<BilliardCueRack>();
        if (rack != null && BilliardPlayerController.Instance != null)
            return BilliardPlayerController.Instance.HasCue ? "[E] Поставить кий" : "[E] Взять кий";

        ObjectData d = ro.data;
        if (d == null) return "";
        d.EnsureInteractionDefaults();

        List<string> parts = new List<string>(3);

        if (d.eEnabled)
        {
            if (string.Equals(d.eMode, "back", System.StringComparison.OrdinalIgnoreCase))
            {
                string prev = RoomNavigation.PeekBackTarget(loader != null ? loader.CurrentRoomId : null);
                string backName = !string.IsNullOrEmpty(prev) ? ResolveRoomTitle(prev) : "назад";
                parts.Add($"[E] Вернуться: {backName}");
            }
            else if (!string.IsNullOrEmpty(d.target))
            {
                string dest = !string.IsNullOrEmpty(d.label) ? d.label : ResolveRoomTitle(d.target);
                parts.Add($"[E] Войти: {dest}");
            }
        }

        if (d.fEnabled)
        {
            string ft = (d.fType ?? "text").ToLowerInvariant();
            if (ft == "video") parts.Add("[F] Видео");
            else if (ft == "image") parts.Add("[F] Изображение");
            else parts.Add("[F] Описание");
        }

        if (d.cEnabled)
            parts.Add("[C] 3D-осмотр");

        return string.Join("   ·   ", parts);
    }

    void OnGUI()
    {
        if (ServerLoadingUI.IsFullCoverActive) return;

        EnsureStyles();
        float w = Screen.width, h = Screen.height;
        Texture2D white = Texture2D.whiteTexture;

        // Точка-прицел в центре (с тёмным контуром, чтобы читалась на любом фоне)
        if (!IsAnyOverlayOpen && Cursor.lockState == CursorLockMode.Locked && !Cursor.visible)
        {
            GUI.color = new Color(0.08f, 0.09f, 0.12f, 0.85f);
            GUI.DrawTexture(new Rect(w / 2f - 3f, h / 2f - 3f, 6f, 6f), white);
            GUI.color = new Color(0.98f, 0.97f, 0.95f, 0.96f);
            GUI.DrawTexture(new Rect(w / 2f - 2f, h / 2f - 2f, 4f, 4f), white);
            GUI.color = Color.white;
        }

        // Подсказка с динамическими включёнными кнопками E / F / C
        if (looked != null && !IsAnyOverlayOpen && !busy)
        {
            string text = BuildPromptText(looked);
            if (!string.IsNullOrEmpty(text))
            {
                float pillW = Mathf.Clamp(promptStyle.CalcSize(new GUIContent(text)).x + 56f, 260f, Mathf.Min(820f, w - 60f));
                Rect pill = new Rect((w - pillW) * 0.5f, h * 0.80f, pillW, 44f);
                MuseumUITheme.DrawPromptPill(pill, text);
            }
        }

        // Текстовое окно (кнопка F)
        if (opened != null)
        {
            ObjectData d = opened.data;

            GUI.color = new Color(0.05f, 0.06f, 0.08f, 0.50f);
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
}
