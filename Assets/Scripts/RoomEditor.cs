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

    void Save()
    {
        try
        {
            if (loader.SaveRoom())
            {
                dirty = false;
                ShowToast("Сохранено");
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
        MuseumGUIStyle.Ensure();
        GUISkin prevSkin = GUI.skin;
        GUI.skin = MuseumGUIStyle.Skin;
        try
        {
            DrawEditorGUI();
        }
        finally
        {
            GUI.skin = prevSkin;
            GUI.color = Color.white;
        }
    }

    void DrawEditorGUI()
    {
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
                if (hovered != null && hovered != selected && TryGetBounds(hovered, out b))
                    DrawBox(b, new Color(0.96f, 0.88f, 0.68f, 0.78f), 2f);
                if (selected != null && TryGetBounds(selected, out b))
                    DrawBox(b, grabbing ? MuseumGUIStyle.EmeraldGlow : MuseumGUIStyle.GoldHighlight, 3f);
            }

            DrawPanel(w);
            if (menuOpen) DrawMenu(w, h);

            // Название объекта под прицелом в орехово-латунной плашке
            if (hovered != null && !grabbing && !menuOpen)
            {
                string title = Describe(hovered);
                bool movable = IsMovable(hovered);
                float pillW = Mathf.Clamp(MuseumGUIStyle.Toast.CalcSize(new GUIContent(title)).x + 56f, 280f, 560f);
                float pillH = movable ? 62f : 38f;
                Rect pill = new Rect(w / 2f - pillW / 2f, h / 2f + 24f, pillW, pillH);
                MuseumGUIStyle.DrawPillBox(pill);
                GUI.Label(new Rect(pill.x + 12f, pill.y + 6f, pill.width - 24f, 26f), title, MuseumGUIStyle.Toast);
                if (movable)
                    GUI.Label(new Rect(pill.x + 12f, pill.y + 33f, pill.width - 24f, 22f), "ЛКМ — выбрать   ·   удерживать ЛКМ — перетащить", MuseumGUIStyle.SmallCenter);
            }
        }

        if (Time.unscaledTime < toastUntil && !string.IsNullOrEmpty(toast))
            MuseumGUIStyle.DrawToastBanner(w * 0.5f, h * 0.87f, toast);

        GUI.color = Color.white;
    }

    void DrawToolbarButtons(float x, float y, float width)
    {
        const float gap = 6f;
        const float bh = 32f;
        float avail = Mathf.Max(320f, width - gap * 4f);
        float bwCatalog = Mathf.Floor(avail * 0.23f);
        float bwSave    = Mathf.Floor(avail * 0.21f);
        float bwUndo    = Mathf.Floor(avail * 0.18f);
        float bwHints   = Mathf.Floor(avail * 0.20f);
        float bwExit    = avail - bwCatalog - bwSave - bwUndo - bwHints;

        float cx = x;
        GUIStyle catStyle = menuOpen ? MuseumGUIStyle.PrimaryToolButton : MuseumGUIStyle.ToolButton;
        if (GUI.Button(new Rect(cx, y, bwCatalog, bh), "Каталог [Tab]", catStyle))
            Defer(() => { if (menuOpen) CloseMenu(); else if (!grabbing) OpenMenu(); });
        cx += bwCatalog + gap;

        GUIStyle saveStyle = dirty ? MuseumGUIStyle.PrimaryToolButton : MuseumGUIStyle.ToolButton;
        if (GUI.Button(new Rect(cx, y, bwSave, bh), dirty ? "Сохранить *" : "Сохранить", saveStyle))
            Defer(Save);
        cx += bwSave + gap;

        bool prevEnabled = GUI.enabled;
        GUI.enabled = dirty && !reloading;
        if (GUI.Button(new Rect(cx, y, bwUndo, bh), "Сброс [F5]", MuseumGUIStyle.ToolButton))
            Defer(Reload);
        GUI.enabled = prevEnabled;
        cx += bwUndo + gap;

        GUIStyle hintBtnStyle = hintsOpen ? MuseumGUIStyle.PrimaryToolButton : MuseumGUIStyle.ToolButton;
        if (GUI.Button(new Rect(cx, y, bwHints, bh), hintsOpen ? "Скрыть [H]" : "Справка [H]", hintBtnStyle))
            Defer(() => hintsOpen = !hintsOpen);
        cx += bwHints + gap;

        if (GUI.Button(new Rect(cx, y, bwExit, bh), "Выход [F2]", MuseumGUIStyle.ToolButton))
            Defer(Exit);
    }

    static void DrawHotkeyRow(ref float y, float x, float w, string key, string desc)
    {
        const float keyW = 84f;
        GUI.Label(new Rect(x, y, keyW, 24f), key, MuseumGUIStyle.Keycap);
        GUI.Label(new Rect(x + keyW + 10f, y + 1f, w - keyW - 10f, 24f), desc, MuseumGUIStyle.Small);
        y += 27f;
    }

    void DrawPanel(float screenW)
    {
        string title = loader != null && loader.Data != null && !string.IsNullOrEmpty(loader.Data.title) ? loader.Data.title : "Зал музея";
        float pw = Mathf.Min(568f, screenW * 0.45f);
        float innerX = 16f + 16f;
        float innerW = pw - 32f;

        // Свёрнутая панель инструментов: компактная орехово-латунная плашка с кнопками
        if (!hintsOpen)
        {
            bool hasSel = selected != null;
            float ph = hasSel ? 116f : 92f;
            Rect bar = new Rect(16f, 16f, pw, ph);
            MuseumGUIStyle.DrawPanelBox(bar);

            float y = bar.y + 11f;
            GUI.Label(new Rect(innerX, y, 185f, 26f), "ИНСТРУМЕНТЫ", MuseumGUIStyle.Title);

            string statusText = dirty ? "• не сохранено" : "• сохранено";
            Color oldCol = GUI.color;
            GUI.color = dirty ? MuseumGUIStyle.WarnCoral : MuseumGUIStyle.BrassMid;
            GUI.Label(new Rect(innerX + 185f, y + 2f, innerW - 185f, 22f), title + "   " + statusText, MuseumGUIStyle.SmallRightBold);
            GUI.color = oldCol;

            y += 28f;
            MuseumGUIStyle.DrawDivider(innerX, y, innerW);
            y += 8f;

            DrawToolbarButtons(innerX, y, innerW);
            y += 38f;

            if (hasSel)
            {
                string selLine = "Выбрано: " + Describe(selected) + (IsMovable(selected) ? "" : "  (часть комнаты)");
                GUI.color = MuseumGUIStyle.BrassBright;
                GUI.Label(new Rect(innerX, y, innerW, 22f), selLine, MuseumGUIStyle.Small);
                GUI.color = Color.white;
            }
            return;
        }

        // Развёрнутая панель инструментов со справочником горячих клавиш
        string selText = selected == null
            ? "Выбранного объекта нет — наведите прицел и нажмите ЛКМ"
            : "Выбрано: " + Describe(selected) + (IsMovable(selected) ? "   (можно двигать, крутить, масштабировать)" : "\nЧасть модели комнаты — перемещать и удалять нельзя");
        float selH = MuseumGUIStyle.Small.CalcHeight(new GUIContent(selText), innerW - 24f) + 18f;
        float hotkeysH = 8f + 27f * 7 + 8f;
        float panelH = 12f + 28f + 10f + 36f + 10f + hotkeysH + 10f + selH + 14f;

        Rect panel = new Rect(16f, 16f, pw, panelH);
        MuseumGUIStyle.DrawPanelBox(panel);

        float py = panel.y + 12f;
        GUI.Label(new Rect(innerX, py, 260f, 26f), "ПАНЕЛЬ ИНСТРУМЕНТОВ", MuseumGUIStyle.Title);

        Color old = GUI.color;
        GUI.color = dirty ? MuseumGUIStyle.WarnCoral : MuseumGUIStyle.BrassMid;
        GUI.Label(new Rect(innerX + 260f, py + 2f, innerW - 260f, 22f), title + (dirty ? "  • не сохранено" : "  • сохранено"), MuseumGUIStyle.SmallRightBold);
        GUI.color = old;

        py += 28f;
        MuseumGUIStyle.DrawDivider(innerX, py, innerW);
        py += 8f;

        DrawToolbarButtons(innerX, py, innerW);
        py += 40f;

        // Врезная карточка горячих клавиш
        Rect keysCard = new Rect(innerX, py, innerW, hotkeysH);
        MuseumGUIStyle.DrawCardBox(keysCard);
        float ky = keysCard.y + 9f;
        float kx = keysCard.x + 12f;
        float kw = keysCard.width - 24f;
        DrawHotkeyRow(ref ky, kx, kw, "ЛКМ", "Выбрать объект; удерживать ЛКМ — перетащить");
        DrawHotkeyRow(ref ky, kx, kw, "G", "Взять и носить (ЛКМ — поставить, ПКМ — отмена)");
        DrawHotkeyRow(ref ky, kx, kw, "Q / E", "Повернуть объект вокруг оси (Shift — точнее)");
        DrawHotkeyRow(ref ky, kx, kw, "R / F", "Поднять выше / опустить ниже (Shift — точнее)");
        DrawHotkeyRow(ref ky, kx, kw, "Z / X", "Уменьшить / увеличить масштаб (Shift — точнее)");
        DrawHotkeyRow(ref ky, kx, kw, "Delete", "Удалить выбранный предмет (F5 вернёт до сохранения)");
        DrawHotkeyRow(ref ky, kx, kw, "Tab / H", "Каталог предметов и комнат / свернуть справку");

        py += hotkeysH + 10f;

        // Врезная карточка статуса выбранного объекта
        Rect selCard = new Rect(innerX, py, innerW, selH);
        MuseumGUIStyle.DrawCardBox(selCard);
        GUI.color = selected != null ? MuseumGUIStyle.BrassBright : MuseumGUIStyle.MutedText;
        GUI.Label(new Rect(selCard.x + 12f, selCard.y + 8f, selCard.width - 24f, selH - 14f), selText, MuseumGUIStyle.Small);
        GUI.color = Color.white;
    }

    void DrawLogin(float w, float h, Texture2D white)
    {
        // Тёплое затемнение фона
        GUI.color = new Color(0.05f, 0.03f, 0.015f, 0.62f);
        GUI.DrawTexture(new Rect(0f, 0f, w, h), white);
        GUI.color = Color.white;

        Rect r = new Rect(w / 2f - 235f, h / 2f - 142f, 470f, 284f);
        MuseumGUIStyle.DrawPanelBox(r);

        GUI.Label(new Rect(r.x + 24f, r.y + 20f, r.width - 48f, 32f), "ВХОД МЕНЕДЖЕРА", MuseumGUIStyle.Title);
        MuseumGUIStyle.DrawDivider(r.x + 24f, r.y + 56f, r.width - 48f);
        GUI.Label(new Rect(r.x + 24f, r.y + 68f, r.width - 48f, 26f), "Пароль доступа к редактированию:", MuseumGUIStyle.Label);

        Event e = Event.current;
        if (e.type == EventType.KeyDown)
        {
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { TryLogin(); e.Use(); return; }
            if (e.keyCode == KeyCode.Escape) { CloseLogin(); e.Use(); return; }
        }

        GUI.SetNextControlName("pw");
        password = GUI.PasswordField(new Rect(r.x + 24f, r.y + 102f, r.width - 48f, 42f), password, '*', MuseumGUIStyle.Field);
        if (focusPassword && e.type == EventType.Repaint)
        {
            GUI.FocusControl("pw");
            focusPassword = false;
        }

        if (!string.IsNullOrEmpty(loginError))
        {
            GUI.color = MuseumGUIStyle.WarnCoral;
            GUI.Label(new Rect(r.x + 24f, r.y + 152f, r.width - 48f, 26f), loginError, MuseumGUIStyle.Label);
            GUI.color = Color.white;
        }

        if (GUI.Button(new Rect(r.x + 24f, r.y + 208f, 200f, 46f), "Войти", MuseumGUIStyle.PrimaryButton)) TryLogin();
        if (GUI.Button(new Rect(r.x + r.width - 224f, r.y + 208f, 200f, 46f), "Отмена", MuseumGUIStyle.Button)) CloseLogin();
    }
}
