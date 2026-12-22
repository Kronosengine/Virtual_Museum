using UnityEngine;

// Режим редактирования комнаты прямо в игре. Доступен только менеджеру.
//
// F2 - войти в режим правки (первый раз спросит пароль) / выйти из него
// ЛКМ - выбрать объект, на который смотришь
// G - взять объект и носить его (он следует за прицелом); ЛКМ - поставить, ПКМ - вернуть на место
// Q / E - повернуть, R / F - выше / ниже, Z / X - уменьшить / увеличить (Shift = точнее)
// Delete - удалить, Ctrl+S - сохранить, F5 - отменить всё несохранённое
// Tab - каталог (предметы для расстановки, создание и удаление комнат, привязка комнаты к картине)
// H - свернуть / развернуть панель подсказок
//
// Пока режим включён, взаимодействие по E (порталы, кафедры) отключено, чтобы не мешать.
// Повесить на объект Player (рядом с Interactor).
public partial class RoomEditor : MonoBehaviour
{
    public static bool Active { get; private set; }

    [Header("Настройки")]
    public KeyCode toggleKey = KeyCode.F2;
    public float selectDistance = 80f;

    private Transform cam;
    private Camera camComp;
    private RoomLoader loader;
    private FirstPersonController movement;

    private RoomObject hovered, selected;
    private bool grabbing;
    private float heightOffset;
    private Vector3 grabStartPos;
    private Quaternion grabStartRot;
    private bool dirty;
    private bool reloading;
    private bool grabIsNew;          // объект только что взят из каталога (отмена = удалить)
    private bool hintsOpen;          // развёрнута ли панель подсказок
    private bool dragHold;           // объект тащат с зажатой ЛКМ (отпустил, и он встал)
    private RoomObject dragCandidate;
    private float lmbDownAt;
    private System.Action pending;   // действие из интерфейса, выполняется в Update (так OnGUI не ломается)

    private bool loginOpen, focusPassword;
    private string password = "", loginError = "";
    private string toast;
    private float toastUntil;

    private GUIStyle labelStyle, boldStyle, smallStyle, smallCenter, fieldStyle, buttonStyle, toastStyle;

    void Start()
    {
        Active = false;
        previews = new GameObject("PreviewRenderer").AddComponent<PreviewRenderer>();
        camComp = Camera.main;
        cam = camComp.transform;
        movement = GetComponent<FirstPersonController>();
        loader = FindObjectOfType<RoomLoader>();
        if (loader == null) Debug.LogError("RoomEditor: в сцене нет объекта с RoomLoader");
        else loader.RoomChanged += OnRoomChanged;
    }

    void OnDestroy()
    {
        Active = false;
        if (loader != null) loader.RoomChanged -= OnRoomChanged;
        if (previews != null) Destroy(previews.gameObject);
    }

    void OnRoomChanged()
    {
        hovered = null;
        selected = null;
        grabbing = false;
        grabIsNew = false;
        dragHold = false;
        dragCandidate = null;
        dirty = false;
    }

    // ---------- вход и выход ----------

    void Update()
    {
        if (pending != null)
        {
            System.Action a = pending;
            pending = null;
            a();
        }

        if (Input.GetKeyDown(toggleKey))
        {
            if (loginOpen) CloseLogin();
            else if (menuOpen) { CloseMenu(); Exit(); }
            else Toggle();
            return;
        }

        if (loginOpen || !Active || loader == null) return;

        // Каталог открыт: курсор свободен, управляем мышкой
        if (menuOpen)
        {
            if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.Escape)) CloseMenu();
            return;
        }

        if (Cursor.lockState != CursorLockMode.Locked || reloading) return;

        if (Input.GetKeyDown(KeyCode.H)) hintsOpen = !hintsOpen;
        if (Input.GetKeyDown(KeyCode.Tab) && !grabbing) { OpenMenu(); return; }

        bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        if (ctrl && Input.GetKeyDown(KeyCode.S)) { Save(); return; }
        if (Input.GetKeyDown(KeyCode.F5)) { Reload(); return; }

        if (selected == null) { selected = null; grabbing = false; }

        hovered = grabbing ? null : Pick();

        if (grabbing)
        {
            UpdateGrab();
        }
        else
        {
            // Клик выбирает объект. Если ЛКМ держать дольше 0.2 с, объект перетаскивается вслед за прицелом
            if (Input.GetMouseButtonDown(0))
            {
                selected = hovered;
                dragCandidate = (selected != null && IsMovable(selected)) ? selected : null;
                lmbDownAt = Time.unscaledTime;
            }
            if (dragCandidate != null && Input.GetMouseButton(0) && Time.unscaledTime - lmbDownAt > 0.2f)
            {
                selected = dragCandidate;
                dragCandidate = null;
                BeginGrab();
                dragHold = true;
            }
            if (Input.GetMouseButtonUp(0)) dragCandidate = null;
        }

        if (selected != null) HandleObjectKeys();
    }

    void Toggle()
    {
        // Пока игрок заморожен (читает книгу или грузится комната), режим не переключаем
        if (movement != null && !movement.enabled) return;

        if (Active) { Exit(); return; }
        if (!Session.IsManager) { OpenLogin(); return; }
        Enter();
    }

    void Enter()
    {
        Active = true;
        ShowToast("Режим редактирования включён");
    }

    void Exit()
    {
        if (menuOpen) CloseMenu();
        if (grabbing) CancelGrab();
        selected = null;
        hovered = null;
        Active = false;
        ShowToast(dirty ? "Вышли из правки. Есть несохранённые изменения!" : "Режим редактирования выключен");
    }

    void OpenLogin()
    {
        loginOpen = true;
        focusPassword = true;
        password = "";
        loginError = "";
        if (movement != null) movement.enabled = false;   // иначе клик по полю снова захватит курсор
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void CloseLogin()
    {
        loginOpen = false;
        if (movement != null) movement.enabled = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void TryLogin()
    {
        if (Session.Login(password))
        {
            CloseLogin();
            Enter();
        }
        else
        {
            loginError = "Неверный пароль";
            password = "";
        }
    }

    // ---------- выбор и перенос ----------

    RoomObject Pick()
    {
        if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, selectDistance, ~0, QueryTriggerInteraction.Ignore))
            return hit.collider.GetComponentInParent<RoomObject>();
        return null;
    }

    static bool IsMovable(RoomObject ro)
    {
        return ro != null && ro.data != null && string.IsNullOrEmpty(ro.data.anchor);
    }

    void BeginGrab()
    {
        grabbing = true;
        heightOffset = 0f;
        grabStartPos = selected.transform.position;
        grabStartRot = selected.transform.rotation;
    }

    void CancelGrab()
    {
        grabbing = false;
        dragHold = false;
        if (grabIsNew)
        {
            // новый предмет из каталога: отмена = не ставить его вовсе
            grabIsNew = false;
            if (selected != null) loader.RemoveObject(selected);
            selected = null;
            return;
        }
        if (selected != null)
        {
            selected.transform.position = grabStartPos;
            selected.transform.rotation = grabStartRot;
        }
    }

    void UpdateGrab()
    {
        if (Input.GetMouseButtonDown(1)) { CancelGrab(); return; }                    // отмена

        // Поставить: если тащили с зажатой ЛКМ, то отпустили; если несём (G или из каталога), то клик
        bool drop = dragHold ? Input.GetMouseButtonUp(0) : Input.GetMouseButtonDown(0);
        if (drop)
        {
            bool wasNew = grabIsNew;
            grabbing = false;
            grabIsNew = false;
            dragHold = false;
            // Просто клик по объекту без сдвига не считается правкой
            if (wasNew || (selected != null && (selected.transform.position - grabStartPos).sqrMagnitude > 1e-6f)) MarkDirty();
            return;
        }

        // Ищем поверхность, на которую смотрит прицел (сам объект и невидимые зоны пропускаем)
        RaycastHit[] hits = Physics.RaycastAll(cam.position, cam.forward, selectDistance, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        RaycastHit found = default(RaycastHit);
        bool ok = false;
        foreach (RaycastHit h in hits)
        {
            if (h.collider.transform.IsChildOf(selected.transform)) continue;
            RoomObject ro = h.collider.GetComponentInParent<RoomObject>();
            if (ro != null && (!string.IsNullOrEmpty(ro.data.anchor) || (ro.data.shape ?? "").ToLower() == "none")) continue;
            found = h;
            ok = true;
            break;
        }
        if (!ok) return;

        Bounds b0;
        if (!TryGetBounds(selected, out b0)) return;

        // Ставим объект так, чтобы он касался поверхности (пол, стена, потолок), а не врастал в неё
        Transform t = selected.transform;
        Vector3 delta = b0.center - t.position;
        Vector3 n = found.normal;
        float d = Mathf.Abs(n.x) * b0.extents.x + Mathf.Abs(n.y) * b0.extents.y + Mathf.Abs(n.z) * b0.extents.z;
        Vector3 center = found.point + n * (d + 0.005f);
        t.position = center - delta + Vector3.up * heightOffset;
    }

    void HandleObjectKeys()
    {
        if (Input.GetKeyDown(KeyCode.Delete)) { DeleteSelected(); return; }

        if (!IsMovable(selected))
        {
            if (Input.GetKeyDown(KeyCode.G)) ShowToast("Это часть модели комнаты, её двигать нельзя");
            return;
        }

        float dt = Time.deltaTime;
        bool fine = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        Transform t = selected.transform;

        if (Input.GetKeyDown(KeyCode.G))
        {
            if (grabbing) { grabbing = false; grabIsNew = false; dragHold = false; MarkDirty(); }
            else BeginGrab();
        }

        float rot = (Input.GetKey(KeyCode.E) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f);
        if (rot != 0f)
        {
            t.Rotate(0f, rot * (fine ? 20f : 90f) * dt, 0f, Space.World);
            MarkDirty();
        }

        float up = (Input.GetKey(KeyCode.R) ? 1f : 0f) - (Input.GetKey(KeyCode.F) ? 1f : 0f);
        if (up != 0f)
        {
            float step = up * (fine ? 0.3f : 1.5f) * dt;
            if (grabbing) heightOffset += step;
            else t.position += Vector3.up * step;
            MarkDirty();
        }

        float sc = (Input.GetKey(KeyCode.X) ? 1f : 0f) - (Input.GetKey(KeyCode.Z) ? 1f : 0f);
        if (sc != 0f)
        {
            float f = 1f + sc * (fine ? 0.2f : 0.8f) * dt;
            Vector3 s = t.localScale;
            s.x *= f;
            s.y *= f;
            if (selected.data.type != "portal") s.z *= f;   // у картины толщину не меняем
            t.localScale = s;
            MarkDirty();
        }
    }

    void DeleteSelected()
    {
        if (!IsMovable(selected))
        {
            ShowToast("Это часть модели комнаты, её удалить нельзя");
            return;
        }

        grabbing = false;
        grabIsNew = false;
        loader.RemoveObject(selected);
        selected = null;
        MarkDirty();
        ShowToast("Объект удалён. F5 вернёт его, если вы ещё не сохраняли");
    }

    // ---------- сохранение ----------

    async void Save()
    {
        try
        {
            if (loader.SaveRoom())
            {
                dirty = false;
                ShowToast("Сохранено, отправляю на сервер...");
                bool sent = loader.LastPush != null && await loader.LastPush;
                ShowToast(sent
                    ? "Сохранено и отправлено на сервер"
                    : "Сохранено локально, на сервер отправить не удалось. Повторится при следующей синхронизации");
            }
            else ShowToast("Не удалось сохранить комнату");
        }
        catch (System.Exception e)
        {
            Debug.LogError("Ошибка сохранения комнаты: " + e);
            ShowToast("Ошибка сохранения: " + e.Message);
        }
    }

    async void Reload()
    {
        reloading = true;
        grabbing = false;
        grabIsNew = false;
        bool ok = await loader.LoadRoom(loader.CurrentRoomId);
        reloading = false;
        ShowToast(ok ? "Комната загружена заново (несохранённое отменено)" : "Не удалось перезагрузить комнату");
    }

    void MarkDirty() { dirty = true; }

    void ShowToast(string text)
    {
        toast = text;
        toastUntil = Time.unscaledTime + 3.5f;
    }

    // ---------- интерфейс ----------

    static bool TryGetBounds(RoomObject ro, out Bounds b)
    {
        b = new Bounds();
        if (ro == null) return false;
        Collider[] cols = ro.GetComponentsInChildren<Collider>();
        if (cols.Length == 0) return false;
        b = cols[0].bounds;
        for (int i = 1; i < cols.Length; i++) b.Encapsulate(cols[i].bounds);
        return true;
    }

    void EnsureStyles()
    {
        if (labelStyle != null) return;

        labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true };
        labelStyle.normal.textColor = Color.white;

        boldStyle = new GUIStyle(labelStyle) { fontStyle = FontStyle.Bold, fontSize = 20 };
        boldStyle.normal.textColor = new Color(1f, 0.85f, 0.3f);

        smallStyle = new GUIStyle(labelStyle) { fontSize = 16 };
        smallStyle.normal.textColor = new Color(0.85f, 0.85f, 0.85f);

        smallCenter = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleCenter };

        toastStyle = new GUIStyle(labelStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 20 };
        toastStyle.normal.textColor = new Color(1f, 0.85f, 0.5f);

        fieldStyle = new GUIStyle(GUI.skin.textField) { fontSize = 22 };
        buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 20 };
    }

    static void DrawLine(Vector2 a, Vector2 b, float width, Color c)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 0.5f) return;

        Matrix4x4 m = GUI.matrix;
        Color old = GUI.color;
        GUI.color = c;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
        GUI.DrawTexture(new Rect(a.x, a.y - width / 2f, len, width), Texture2D.whiteTexture);
        GUI.matrix = m;
        GUI.color = old;
    }

    // Рамка вокруг объекта (рисуем в экранных координатах)
    void DrawBox(Bounds b, Color c, float width)
    {
        Vector3[] corner = new Vector3[8];
        for (int i = 0; i < 8; i++)
            corner[i] = new Vector3((i & 1) != 0 ? b.max.x : b.min.x, (i & 2) != 0 ? b.max.y : b.min.y, (i & 4) != 0 ? b.max.z : b.min.z);

        for (int i = 0; i < 8; i++)
        {
            for (int bit = 1; bit <= 4; bit <<= 1)
            {
                if ((i & bit) != 0) continue;
                Vector3 pa = camComp.WorldToScreenPoint(corner[i]);
                Vector3 pb = camComp.WorldToScreenPoint(corner[i | bit]);
                if (pa.z <= 0.05f || pb.z <= 0.05f) continue;   // за спиной не рисуем
                DrawLine(new Vector2(pa.x, Screen.height - pa.y), new Vector2(pb.x, Screen.height - pb.y), width, c);
            }
        }
    }

    static string Describe(RoomObject ro)
    {
        string name = !string.IsNullOrEmpty(ro.data.id) ? ro.data.id : ro.name;
        return name + "  (" + ro.data.type + ")";
    }

    void OnGUI()
    {
        EnsureStyles();
        float w = Screen.width, h = Screen.height;
        Texture2D white = Texture2D.whiteTexture;

        if (loginOpen)
        {
            DrawLogin(w, h, white);
            return;
        }

        if (Active)
        {
            if (Event.current.type == EventType.Repaint)
            {
                Bounds b;
                if (hovered != null && hovered != selected && TryGetBounds(hovered, out b)) DrawBox(b, new Color(1f, 1f, 1f, 0.7f), 2f);
                if (selected != null && TryGetBounds(selected, out b))
                    DrawBox(b, grabbing ? new Color(0.4f, 1f, 0.5f, 1f) : new Color(1f, 0.85f, 0.2f, 1f), 3f);
            }

            DrawPanel(white);
            if (menuOpen) DrawMenu(w, h, white);

            // Название объекта под прицелом
            if (hovered != null && !grabbing)
            {
                GUI.Label(new Rect(w / 2f - 300f, h / 2f + 24f, 600f, 30f), Describe(hovered), toastStyle);
                if (IsMovable(hovered))
                    GUI.Label(new Rect(w / 2f - 300f, h / 2f + 52f, 600f, 26f), "клик — выбрать, держать ЛКМ — перетащить", smallCenter);
            }
        }

        if (Time.unscaledTime < toastUntil && !string.IsNullOrEmpty(toast))
            GUI.Label(new Rect(0f, h * 0.88f, w, 40f), toast, toastStyle);

        GUI.color = Color.white;
    }

    void DrawPanel(Texture2D white)
    {
        string title = loader != null && loader.Data != null && !string.IsNullOrEmpty(loader.Data.title) ? loader.Data.title : "";
        string selShort = selected == null ? "" : "   |   выбрано: " + Describe(selected);
        float pw = 520f;

        // Свёрнутая панель: одна узкая строка
        if (!hintsOpen)
        {
            string line = "РЕДАКТИРОВАНИЕ  " + title + (dirty ? "   [не сохранено]" : "") + selShort
                        + "\nTab — каталог   H — подсказки   F2 — выход";
            float lh = smallStyle.CalcHeight(new GUIContent(line), pw - 24f);
            Rect small = new Rect(16f, 16f, pw, lh + 14f);
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(small, white);
            GUI.color = dirty ? new Color(1f, 0.75f, 0.7f) : Color.white;
            GUI.Label(new Rect(small.x + 12f, small.y + 6f, pw - 24f, lh), line, smallStyle);
            GUI.color = Color.white;
            return;
        }

        string hints =
            "ЛКМ — выбрать объект; держать ЛКМ — перетащить\n" +
            "G — взять и носить (ЛКМ — поставить, ПКМ — отмена)\n" +
            "Q / E — повернуть     R / F — выше / ниже\n" +
            "Z / X — уменьшить / увеличить  (Shift — точнее)\n" +
            "Delete — удалить\n" +
            "Tab — каталог (предметы, комнаты)\n" +
            "Ctrl+S — сохранить     F5 — отменить несохранённое\n" +
            "H — свернуть это окно     F2 — выйти из режима";

        string sel = selected == null ? "Выбранного объекта нет" : "Выбрано: " + Describe(selected) + (IsMovable(selected) ? "" : "\n(часть модели комнаты, двигать нельзя)");

        Rect panel = new Rect(16f, 16f, pw, 0f);
        float hHints = smallStyle.CalcHeight(new GUIContent(hints), panel.width - 32f);
        float hSel = labelStyle.CalcHeight(new GUIContent(sel), panel.width - 32f);
        panel.height = 14f + 30f + 28f + (dirty ? 28f : 0f) + hHints + 10f + hSel + 14f;

        GUI.color = new Color(0f, 0f, 0f, 0.72f);
        GUI.DrawTexture(panel, white);
        GUI.color = Color.white;

        float y = panel.y + 12f;
        GUI.Label(new Rect(panel.x + 16f, y, panel.width - 32f, 30f), "РЕДАКТИРОВАНИЕ", boldStyle);
        y += 30f;
        GUI.Label(new Rect(panel.x + 16f, y, panel.width - 32f, 28f), title, labelStyle);
        y += 28f;
        if (dirty)
        {
            GUI.color = new Color(1f, 0.5f, 0.45f);
            GUI.Label(new Rect(panel.x + 16f, y, panel.width - 32f, 28f), "есть несохранённые изменения", labelStyle);
            GUI.color = Color.white;
            y += 28f;
        }
        GUI.Label(new Rect(panel.x + 16f, y, panel.width - 32f, hHints), hints, smallStyle);
        y += hHints + 10f;
        GUI.Label(new Rect(panel.x + 16f, y, panel.width - 32f, hSel), sel, labelStyle);
    }

    void DrawLogin(float w, float h, Texture2D white)
    {
        Rect r = new Rect(w / 2f - 230f, h / 2f - 130f, 460f, 260f);
        GUI.color = new Color(0f, 0f, 0f, 0.9f);
        GUI.DrawTexture(r, white);
        GUI.color = Color.white;

        GUI.Label(new Rect(r.x + 24f, r.y + 18f, r.width - 48f, 34f), "Вход менеджера", boldStyle);
        GUI.Label(new Rect(r.x + 24f, r.y + 56f, r.width - 48f, 30f), "Пароль:", labelStyle);

        Event e = Event.current;
        if (e.type == EventType.KeyDown)
        {
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { TryLogin(); e.Use(); return; }
            if (e.keyCode == KeyCode.Escape) { CloseLogin(); e.Use(); return; }
        }

        GUI.SetNextControlName("pw");
        password = GUI.PasswordField(new Rect(r.x + 24f, r.y + 90f, r.width - 48f, 40f), password, '*', fieldStyle);
        if (focusPassword && e.type == EventType.Repaint)
        {
            GUI.FocusControl("pw");
            focusPassword = false;
        }

        if (!string.IsNullOrEmpty(loginError))
        {
            GUI.color = new Color(1f, 0.5f, 0.45f);
            GUI.Label(new Rect(r.x + 24f, r.y + 138f, r.width - 48f, 28f), loginError, labelStyle);
            GUI.color = Color.white;
        }

        if (GUI.Button(new Rect(r.x + 24f, r.y + 190f, 190f, 44f), "Войти", buttonStyle)) TryLogin();
        if (GUI.Button(new Rect(r.x + r.width - 214f, r.y + 190f, 190f, 44f), "Отмена", buttonStyle)) CloseLogin();
    }
}
