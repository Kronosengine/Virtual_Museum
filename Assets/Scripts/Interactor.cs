using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

// Взаимодействие игрока с объектами: смотришь на картину/кафедру/награду и жмёшь E.
// - portal (с target): затемнение, загрузка другой комнаты, появление
// - info / interactive: открывается панель с текстом (label и info или infoFile из JSON).
//   Пока панель открыта, игрок стоит на месте; текст листается колесом мыши (или стрелками вверх/вниз),
//   закрывается по E или Esc.
// Весь интерфейс рисуется кодом (OnGUI), настраивать Canvas не нужно.
// Повесить на объект Player.
public class Interactor : MonoBehaviour
{
    [Header("Настройки")]
    [Tooltip("Максимальное расстояние ПО ПОЛУ от игрока до объекта. Высоту не учитываем, чтобы можно было взаимодействовать с картинами под потолком.")]
    public float reach = 6f;
    public float fadeTime = 0.35f;   // длительность затемнения при переходе

    private const float MaxRayLength = 40f;   // как далеко вообще смотрит луч

    private Transform cam;
    private RoomLoader loader;
    private FirstPersonController movement;
    private RoomObject looked;       // объект, на который смотрим
    private RoomObject opened;       // объект, чью панель сейчас читаем
    public static bool IsReadingPanelOpen { get; private set; }
    public static int LastClosedAtFrame { get; private set; } = -1;
    private bool busy;               // идёт переход между комнатами
    private string toast;
    private float toastUntil;

    private string openedText = "";
    private float scroll;            // на сколько пикселей прокручен текст
    private float maxScroll;         // максимум прокрутки (считается в OnGUI)
    private int enableMovementAtFrame;   // кадр, на котором вернуть управление (0 = не нужно)
    private bool relockCursorAfterClose; // true = закрыли по E (продолжаем ходить), false = закрыли по Esc (отпускаем курсор)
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
        // Управление возвращаем не в тот же кадр, когда закрыли панель
        if (enableMovementAtFrame != 0 && Time.frameCount >= enableMovementAtFrame)
        {
            enableMovementAtFrame = 0;
            if (relockCursorAfterClose)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            if (movement != null) movement.enabled = true;
        }

        // Режим чтения: игрок заморожен, панель не закрывается, если отвести взгляд
        if (opened != null)
        {
            float keys = (Input.GetKey(KeyCode.DownArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.UpArrow) ? 1f : 0f);
            scroll -= Input.mouseScrollDelta.y * 70f;
            scroll += keys * 500f * Time.unscaledDeltaTime;
            scroll = Mathf.Clamp(scroll, 0f, maxScroll);

            if (Input.GetKeyDown(KeyCode.E)) CloseInfo(true);
            else if (Input.GetKeyDown(KeyCode.Escape)) CloseInfo(false);
            return;
        }

        looked = null;

        if (busy || ServerLoadingUI.IsFullCoverActive || RoomEditor.Active || Cursor.lockState != CursorLockMode.Locked) return;

        // Луч из центра экрана. Берём первый объект на пути (стена или мебель перекроет картину).
        // Объект доступен, если он в пределах reach по горизонтали от игрока.
        if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, MaxRayLength, ~0, QueryTriggerInteraction.Ignore))
        {
            Vector3 flat = hit.point - transform.position;
            flat.y = 0f;

            if (flat.magnitude <= reach)
            {
                RoomObject ro = hit.collider.GetComponentInParent<RoomObject>();
                if (ro != null && (IsUsable(ro.data) || ro.GetComponentInChildren<BilliardCueRack>() != null))
                    looked = ro;
            }
        }

        if (Input.GetKeyDown(KeyCode.E) && looked != null)
        {
            BilliardCueRack rack = looked.GetComponentInChildren<BilliardCueRack>();
            if (rack != null && BilliardPlayerController.Instance != null)
            {
                BilliardPlayerController.Instance.ToggleCue(rack);
            }
            else if (looked.data.type == "portal") UsePortal(looked.data.target);
            else OpenInfo(looked);
        }
    }

    static bool IsUsable(ObjectData d)
    {
        if (d.type == "portal") return !string.IsNullOrEmpty(d.target);
        return d.type == "interactive" || d.type == "info";
    }

    // ---------- панель с текстом ----------

    void OpenInfo(RoomObject ro)
    {
        opened = ro;
        IsReadingPanelOpen = true;
        openedText = GetInfoText(ro.data);
        scroll = 0f;
        maxScroll = 0f;
        enableMovementAtFrame = 0;
        if (movement != null) movement.enabled = false;   // пока читаем, не ходим и не вертим камерой
    }

    void CloseInfo(bool relockCursor)
    {
        opened = null;
        IsReadingPanelOpen = false;
        LastClosedAtFrame = Time.frameCount;
        relockCursorAfterClose = relockCursor;
        if (!relockCursor)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        enableMovementAtFrame = Time.frameCount + 1;
    }

    // Текст берём из файла (infoFile) или из поля info
    string GetInfoText(ObjectData d)
    {
        if (string.IsNullOrEmpty(d.infoFile)) return d.info ?? "";

        string cached;
        if (textCache.TryGetValue(d.infoFile, out cached)) return cached;

        string text;
        try
        {
            text = ContentStore.ReadText(d.infoFile);   // файл должен быть в кодировке UTF-8
            if (text == null) throw new System.IO.FileNotFoundException(d.infoFile);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Не удалось прочитать текст '" + d.infoFile + "': " + e.Message);
            text = d.info ?? "Текст не найден: " + d.infoFile;
        }

        textCache[d.infoFile] = text;
        return text;
    }

    // ---------- переход ----------

    async void UsePortal(string target)
    {
        busy = true;

        string targetTitle = ResolveRoomTitle(target);
        await ServerLoadingUI.FadeInCoverAsync(targetTitle, "Переход в зал...", fadeTime);
        bool ok = await loader.LoadRoom(target);
        if (!ok) ShowToast("Не удалось открыть комнату: " + target);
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

    static string Verb(ObjectData d)
    {
        if (d.type == "portal") return "E — войти: ";
        if (d.type == "info") return "E — читать: ";
        return "E — осмотреть: ";
    }

    void OnGUI()
    {
        if (ServerLoadingUI.IsFullCoverActive) return;

        EnsureStyles();
        float w = Screen.width, h = Screen.height;
        Texture2D white = Texture2D.whiteTexture;

        // Точка-прицел в центре (с тёмным контуром, чтобы читалась на любом фоне)
        if (opened == null && Cursor.lockState == CursorLockMode.Locked && !Cursor.visible)
        {
            GUI.color = new Color(0.08f, 0.09f, 0.12f, 0.85f);
            GUI.DrawTexture(new Rect(w / 2f - 3f, h / 2f - 3f, 6f, 6f), white);
            GUI.color = new Color(0.98f, 0.97f, 0.95f, 0.96f);
            GUI.DrawTexture(new Rect(w / 2f - 2f, h / 2f - 2f, 4f, 4f), white);
            GUI.color = Color.white;
        }

        // Подсказка «E - ...» в стиле деревянной таблички с латунной рамкой
        if (looked != null && opened == null && !busy)
        {
            ObjectData d = looked.data;
            BilliardCueRack rack = looked.GetComponentInChildren<BilliardCueRack>();
            string text;
            if (rack != null && BilliardPlayerController.Instance != null)
            {
                text = BilliardPlayerController.Instance.HasCue ? "E — поставить кий" : "E — взять кий";
            }
            else
            {
                string name = !string.IsNullOrEmpty(d.label) ? d.label : (d.type == "portal" ? d.target : d.id);
                text = Verb(d) + name;
            }

            float pillW = Mathf.Clamp(promptStyle.CalcSize(new GUIContent(text)).x + 64f, 300f, Mathf.Min(720f, w - 60f));
            Rect pill = new Rect((w - pillW) * 0.5f, h * 0.78f, pillW, 48f);
            MuseumUITheme.DrawPromptPill(pill, text);
        }

        // Панель с текстом (книга на кафедре, награда) в стиле дерева, латуни и пергамента
        if (opened != null)
        {
            ObjectData d = opened.data;

            // Лёгкое затемнение фона за окном описания
            GUI.color = new Color(0.05f, 0.03f, 0.015f, 0.42f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), white);
            GUI.color = Color.white;

            float panelW = Mathf.Clamp(w * 0.58f, 520f, 920f);
            float panelH = Mathf.Clamp(h * 0.72f, 380f, h - 130f);
            Rect panel = new Rect((w - panelW) * 0.5f, Mathf.Max(82f, (h - panelH) * 0.5f + 18f), panelW, panelH);

            string title = !string.IsNullOrEmpty(d.label) ? d.label : d.id;
            Rect footerRect;
            Rect contentArea = MuseumUITheme.DrawParchmentDialog(panel, title, out footerRect);

            // Область текста: всё, что не влезает, обрезается и листается колесом мыши
            Rect view = new Rect(contentArea.x, contentArea.y, contentArea.width - 22f, contentArea.height);
            float contentH = textStyle.CalcHeight(new GUIContent(openedText), view.width);
            maxScroll = Mathf.Max(0f, contentH - view.height);

            GUI.BeginGroup(view);
            GUI.Label(new Rect(0f, -scroll, view.width, contentH), openedText, textStyle);
            GUI.EndGroup();

            // Латунная полоса прокрутки (только если текст длиннее окна)
            if (maxScroll > 0f)
            {
                Rect track = new Rect(view.xMax + 10f, view.y, 10f, view.height);
                MuseumUITheme.DrawScrollbar(track, scroll, maxScroll, view.height, contentH);
            }

            string hint = maxScroll > 0f ? "E — закрыть   ·   колёсико мыши — прокрутка" : "E — закрыть";
            GUI.Label(footerRect, hint, hintStyle);
        }

        // Сообщение об ошибке перехода
        if (Time.unscaledTime < toastUntil)
            MuseumUITheme.DrawToastPill(w, h * 0.16f, toast);

        GUI.color = Color.white;
    }
}
