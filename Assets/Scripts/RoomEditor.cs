using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

// Режим редактирования комнаты прямо в игре.
// Доступен авторизованным администраторам (все комнаты) и модераторам (только комнаты с выданным ключом).
//
// Кнопка «Инструменты» или F2 — открыть/закрыть режим правки
// ЛКМ — выбрать объект, на который смотришь (удержание ЛКМ — перетащить)
// G — взять объект и носить его (он следует за прицелом); ЛКМ — поставить, ПКМ — вернуть на место
// Q / E — повернуть, R / F — выше / ниже, Колесо мыши — уменьшить / увеличить (Shift = точнее)
// Delete — удалить, Ctrl+S — сохранить, F5 — отменить всё несохранённое
// Tab — каталог (предметы для расстановки, комнаты, привязка комнаты к картине)
// H — свернуть / развернуть панель подсказок
//
// Пока режим включён, взаимодействие по E (порталы, кафедры) отключено, чтобы не мешать.
// Повесить на объект Player (рядом с Interactor).
public partial class RoomEditor : MonoBehaviour
{
    public static RoomEditor Instance { get; private set; }
    public static bool Active { get; private set; }

    [Header("Настройки")]
    public KeyCode toggleKey = KeyCode.F2;
    public float selectDistance = 80f;

    // Пределы масштабирования предметов колесом мыши
    private const float MinItemScale = 0.25f;
    private const float MinThinAxisScale = 0.04f;
    private const float MaxItemScale = 8.0f;
    private const float MaxPortalScale = 15.0f;

    [Header("Интерфейс")]
    [SerializeField] private Button toolsButton;

    private Transform cam;
    private Camera camComp;
    private RoomLoader loader;
    private FirstPersonController movement;

    private RoomObject hovered, selected;
    private bool grabbing;
    private float heightOffset;
    private Vector3 grabStartPos;
    private Quaternion grabStartRot;
    private int grabStartFrame;
    private bool grabManualRotated;
    private bool grabHasSmooth;
    private Vector3 grabSmoothPos;
    private Vector3 grabSmoothNormal;
    private readonly System.Collections.Generic.List<Collider> grabDisabledColliders = new System.Collections.Generic.List<Collider>();
    private float rotSnapPauseLeft;
    private int rotLastSign;
    private int rotLastSnappedQuarter = -999;
    private int lastDeleteFrame = -1;
    private bool dirty;
    private bool reloading;
    private bool spawning;
    private bool grabIsNew;          // объект только что взят из каталога (отмена = удалить)
    private bool hintsOpen;          // развёрнута ли панель подсказок
    private bool freeFlySetup;       // режим «Свободный полёт / Призрак» для постановки спавна и масштаба
    private bool dragHold;           // объект тащат с зажатой ЛКМ (отпустил, и он встал)
    private RoomObject dragCandidate;
    private float lmbDownAt;
    private System.Action pending;   // действие из интерфейса, выполняется в Update (так OnGUI не ломается)

    private string toast;
    private float toastUntil;

    private GUIStyle labelStyle, boldStyle, smallStyle, smallCenter, fieldStyle, buttonStyle, toastStyle;

    public bool IsMenuOpen
    {
        get { return menuOpen || inspectorOpen || requirementsOpen; }
    }

    public bool IsFreeFlySetup => freeFlySetup;

    public void StartFreeFlySetup(string bannerHint = null)
    {
        if (movement == null) return;
        if (menuOpen) CloseMenu(false);
        if (inspectorOpen) CloseInspector(false);
        if (grabbing) CancelGrab();

        Active = true;
        freeFlySetup = true;
        movement.enabled = true;
        movement.SetFreeFly(true);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        ShowToast(string.IsNullOrEmpty(bannerHint)
            ? "Свободный полёт: пролетите внутрь зала и нажмите Enter, чтобы поставить спавн"
            : bannerHint);
    }

    public void StopFreeFlySetup()
    {
        if (!freeFlySetup) return;
        freeFlySetup = false;
        if (movement != null) movement.SetFreeFly(false);
        ShowToast("Режим полёта выключен. Теперь можно расставлять предметы (Tab) и настраивать E/F/C (I).");
    }

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        Active = false;
        previews = new GameObject("PreviewRenderer").AddComponent<PreviewRenderer>();
        camComp = Camera.main;
        if (camComp != null) cam = camComp.transform;
        movement = GetComponent<FirstPersonController>();
        loader = FindObjectOfType<RoomLoader>();
        if (loader == null) Debug.LogError("RoomEditor: в сцене нет объекта с RoomLoader");
        else loader.RoomChanged += OnRoomChanged;

        if (toolsButton != null)
        {
            toolsButton.onClick.RemoveListener(OnToolsButtonClick);
            toolsButton.onClick.AddListener(OnToolsButtonClick);
            toolsButton.gameObject.SetActive(Session.IsManager);
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Active = false;
        if (toolsButton != null) toolsButton.onClick.RemoveListener(OnToolsButtonClick);
        if (loader != null) loader.RoomChanged -= OnRoomChanged;
        if (previews != null) Destroy(previews.gameObject);
    }

    void OnRoomChanged()
    {
        RestoreGrabColliders();
        hovered = null;
        selected = null;
        grabbing = false;
        grabIsNew = false;
        dragHold = false;
        dragCandidate = null;
        dirty = false;
        rotSnapPauseLeft = 0f;
        rotLastSign = 0;
        rotLastSnappedQuarter = -999;
        if (inspectorOpen) CloseInspector(false);
        if (freeFlySetup)
        {
            freeFlySetup = false;
            if (movement != null) movement.SetFreeFly(false);
        }

        if (Active && Session.IsModerator)
            _ = RefreshPermissionsAndNotifyAsync();

        // Если открыта только что импортированная комната с needsSpawnSetup, сразу включаем «Свободный полёт»
        if (Active && CanEditCurrentRoom() && loader != null && loader.Data != null && loader.Data.needsSpawnSetup)
            StartFreeFlySetup("Новая комната: пролетите сквозь стены внутрь и нажмите Enter для точки появления");
    }

    async Task RefreshPermissionsAndNotifyAsync()
    {
        await Session.RefreshPermissionsAsync();
        if (this == null || !Active) return;
        if (!CanEditCurrentRoom())
            ShowToast(Session.GetRoomAccessDeniedMessage(CurrentRoomTitle()));
    }

    // ---------- внешние вызовы (кнопка «Инструменты», вход/выход) ----------

    public void OnToolsButtonClick()
    {
        _ = HandleToolsButtonClickAsync();
    }

    async Task HandleToolsButtonClickAsync()
    {
        if (!Session.IsManager)
        {
            ShowToast("Войдите в аккаунт модератора или администратора");
            if (toolsButton != null) toolsButton.gameObject.SetActive(false);
            return;
        }

        if (loader == null || reloading) return;

        if (menuOpen)
        {
            CloseMenu();
            return;
        }

        await Session.RefreshPermissionsAsync();
        if (this == null) return;

        if (!Active)
        {
            Active = true;
            if (!CanEditCurrentRoom())
                tab = MenuTab.Rooms;
            else
                tab = MenuTab.Items;
        }

        if (grabbing) CancelGrab();
        OpenMenu();
    }

    public void OnAccountLogin()
    {
        if (toolsButton != null)
            toolsButton.gameObject.SetActive(Session.IsManager);

        // При быстром переключении аккаунта сбрасываем формы создания/удаления и закрываем инспектор/полёт,
        // если у нового профиля нет прав на текущую комнату или создание комнат.
        if (!Session.CanCreateRooms())
        {
            creatingParametricRoom = false;
            newRoomModel = null;
            confirmDeleteId = null;
            confirmDeleteFileKey = null;
        }
        if (!CanEditCurrentRoom())
        {
            if (grabbing) CancelGrab();
            if (inspectorOpen) CloseInspector(false);
            if (freeFlySetup) StopFreeFlySetup();
        }
    }

    public void OnAccountLogout()
    {
        if (menuOpen) CloseMenu(false);
        if (inspectorOpen) CloseInspector(false);
        if (freeFlySetup) StopFreeFlySetup();
        if (Active) Exit();
        Session.Clear();
        if (toolsButton != null)
            toolsButton.gameObject.SetActive(false);
    }

    // Закрыть панель каталога перед открытием окон ЛК/авторизации, не захватывая курсор обратно
    public void CloseMenuForUI()
    {
        if (menuOpen) CloseMenu(false);
        if (inspectorOpen) CloseInspector(false);
    }

    public void SetToolsButtonVisible(bool visible)
    {
        if (toolsButton != null)
            toolsButton.gameObject.SetActive(visible && Session.IsManager);
    }

    // ---------- права на текущую комнату ----------

    string CurrentRoomTitle()
    {
        if (loader == null) return "";
        if (loader.Data != null && !string.IsNullOrEmpty(loader.Data.title)) return loader.Data.title;
        return loader.CurrentRoomId ?? "";
    }

    bool CanEditCurrentRoom()
    {
        if (loader == null) return false;
        return Session.CanEditRoom(loader.CurrentRoomId, loader.Data != null ? loader.Data.title : null);
    }

    bool RequireRoomAccess()
    {
        if (CanEditCurrentRoom()) return true;
        ShowToast(Session.GetRoomAccessDeniedMessage(CurrentRoomTitle()));
        return false;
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

        if (MuseumAppUI.BlocksGameplayInput || ServerLoadingUI.IsFullCoverActive) return;

        if (Input.GetKeyDown(toggleKey))
        {
            if (inspectorOpen) { CloseInspector(); Exit(); }
            else if (menuOpen) { CloseMenu(); Exit(); }
            else _ = ToggleAsync();
            return;
        }

        if (!Active || loader == null) return;

        // Если вышли из аккаунта во время редактирования — принудительно выходим
        if (!Session.IsManager)
        {
            Exit();
            return;
        }

        // Справка «Требования к файлам» открыта поверх каталога/инспектора
        if (requirementsOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) CloseRequirements();
            return;
        }

        // Открыт инспектор объекта (E/F/C): курсор свободен
        if (inspectorOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) CloseInspector(true);
            return;
        }

        // Каталог открыт: курсор свободен, управляем мышкой
        if (menuOpen)
        {
            if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.Escape)) CloseMenu();
            return;
        }

        // Режим «Свободный полёт / Призрак» для постановки точки появления и масштаба
        if (freeFlySetup)
        {
            if (Input.GetKeyDown(KeyCode.Tab)) { OpenMenu(); return; }
            if (Cursor.lockState != CursorLockMode.Locked || reloading) return;

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                Vector3 pos = loader.SetSpawnFromFreeFly(out bool snapped);
                MarkDirty();
                Save();
                StopFreeFlySetup();
                ShowToast(snapped
                    ? $"Точка появления установлена на полу ({pos.x:0.0}, {pos.y:0.0}, {pos.z:0.0}) и сохранена!"
                    : "Точка появления установлена здесь и сохранена!");
                return;
            }
            if (Input.GetKeyDown(KeyCode.LeftBracket))
            {
                ApplyRoomScale(loader.RoomModelScale * 0.8f);
                return;
            }
            if (Input.GetKeyDown(KeyCode.RightBracket))
            {
                ApplyRoomScale(loader.RoomModelScale * 1.25f);
                return;
            }
            if (Input.GetKeyDown(KeyCode.G))
            {
                StopFreeFlySetup();
                return;
            }
            return;
        }

        if (Cursor.lockState != CursorLockMode.Locked || reloading) return;

        if (Input.GetKeyDown(KeyCode.H)) hintsOpen = !hintsOpen;
        if (Input.GetKeyDown(KeyCode.Tab) && !grabbing) { OpenMenu(); return; }
        if (Input.GetKeyDown(KeyCode.I) && !grabbing && (selected != null || hovered != null))
        {
            if (selected == null) selected = hovered;
            OpenInspector();
            return;
        }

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
                if (hovered != null && !CanEditCurrentRoom())
                {
                    selected = null;
                    dragCandidate = null;
                    ShowToast(Session.GetRoomAccessDeniedMessage(CurrentRoomTitle()));
                }
                else
                {
                    selected = hovered;
                    dragCandidate = (selected != null && IsMovable(selected)) ? selected : null;
                    lmbDownAt = Time.unscaledTime;
                }
            }
            if (dragCandidate != null && Input.GetMouseButton(0) && Time.unscaledTime - lmbDownAt > 0.2f)
            {
                if (RequireRoomAccess())
                {
                    selected = dragCandidate;
                    dragCandidate = null;
                    BeginGrab();
                    dragHold = true;
                }
                else
                {
                    dragCandidate = null;
                }
            }
            if (Input.GetMouseButtonUp(0)) dragCandidate = null;
        }

        if (selected != null) HandleObjectKeys();
        else if (hovered != null && IsDeletePressed()) TryDeleteHoveredOrSelected();
    }

    static bool IsDeletePressed()
    {
        return Input.GetKeyDown(KeyCode.Delete)
            || Input.GetKeyDown(KeyCode.Backspace)
            || Input.GetKeyDown(KeyCode.KeypadPeriod)
            || Input.GetKeyDown(KeyCode.X);
    }

    void TryDeleteHoveredOrSelected()
    {
        if (lastDeleteFrame == Time.frameCount) return;
        lastDeleteFrame = Time.frameCount;

        RoomObject target = selected != null ? selected : hovered;
        if (target == null) return;
        selected = target;
        if (RequireRoomAccess()) DeleteSelected();
        else selected = null;
    }

    async Task ToggleAsync()
    {
        // Пока игрок заморожен (читает книгу или грузится комната), режим не переключаем
        if (movement != null && !movement.enabled) return;

        if (Active) { Exit(); return; }
        if (!Session.IsManager)
        {
            ShowToast("Войдите в аккаунт модератора или администратора");
            return;
        }

        await Session.RefreshPermissionsAsync();
        if (this == null) return;
        Enter();
    }

    void Enter()
    {
        Active = true;
        if (CanEditCurrentRoom())
            ShowToast("Режим редактирования включён");
        else
            ShowToast(Session.GetRoomAccessDeniedMessage(CurrentRoomTitle()) + " Откройте каталог (Tab) для выбора комнаты.");
    }

    void Exit()
    {
        if (menuOpen) CloseMenu();
        if (inspectorOpen) CloseInspector();
        if (requirementsOpen) CloseRequirements();
        if (freeFlySetup) StopFreeFlySetup();
        if (grabbing) CancelGrab();
        selected = null;
        hovered = null;
        dragCandidate = null;
        Active = false;
        ShowToast(dirty ? "Вышли из правки. Есть несохранённые изменения!" : "Режим редактирования выключен");
    }

    // ---------- выбор и перенос ----------

    RoomObject Pick()
    {
        if (cam == null) return null;
        RaycastHit[] hits = Physics.RaycastAll(cam.position, cam.forward, selectDistance, ~0, QueryTriggerInteraction.Ignore);
        if (hits.Length == 0) return null;
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null) continue;
            if (hit.collider.transform.IsChildOf(transform)) continue;   // пропускаем коллайдер игрока
            return hit.collider.GetComponentInParent<RoomObject>();
        }
        return null;
    }

    static bool IsMovable(RoomObject ro)
    {
        return ro != null && ro.data != null && string.IsNullOrEmpty(ro.data.anchor);
    }

    void DisableGrabColliders(RoomObject ro)
    {
        RestoreGrabColliders();
        if (ro == null) return;
        foreach (Collider c in ro.GetComponentsInChildren<Collider>(true))
        {
            if (c != null && c.enabled)
            {
                c.enabled = false;
                grabDisabledColliders.Add(c);
            }
        }
    }

    void RestoreGrabColliders()
    {
        for (int i = 0; i < grabDisabledColliders.Count; i++)
        {
            if (grabDisabledColliders[i] != null)
                grabDisabledColliders[i].enabled = true;
        }
        grabDisabledColliders.Clear();
    }

    static bool IsWallMountable(RoomObject ro, out bool frontIsNegZ)
    {
        frontIsNegZ = false;
        if (ro == null || ro.data == null) return false;
        string sp = ro.data.GetSpecialType();
        if (sp == "canvas") { frontIsNegZ = true; return true; }
        if (sp == "tv_screen") { frontIsNegZ = false; return true; }
        if (string.Equals(ro.data.type, "portal", System.StringComparison.OrdinalIgnoreCase))
        {
            bool isFramed = !string.IsNullOrEmpty(ro.data.model) && ro.data.model.IndexOf("Framed_Painting", System.StringComparison.OrdinalIgnoreCase) >= 0;
            frontIsNegZ = isFramed;
            return true;
        }
        return false;
    }

    void BeginGrab()
    {
        if (selected == null) return;
        grabbing = true;
        heightOffset = 0f;
        grabStartPos = selected.transform.position;
        grabStartRot = selected.transform.rotation;
        grabStartFrame = Time.frameCount;
        grabManualRotated = false;
        grabHasSmooth = false;
        DisableGrabColliders(selected);
    }

    void EndGrab(bool markIfMoved)
    {
        bool wasNew = grabIsNew;
        grabbing = false;
        grabIsNew = false;
        dragHold = false;
        grabHasSmooth = false;
        RestoreGrabColliders();
        Physics.SyncTransforms();
        if (markIfMoved && (wasNew || (selected != null && ((selected.transform.position - grabStartPos).sqrMagnitude > 1e-6f || Quaternion.Angle(selected.transform.rotation, grabStartRot) > 0.05f))))
        {
            MarkDirty();
            if (loader != null) loader.RefreshReflections();
        }
    }

    void CancelGrab()
    {
        grabbing = false;
        dragHold = false;
        grabHasSmooth = false;
        RestoreGrabColliders();
        if (grabIsNew)
        {
            // новый предмет из каталога: отмена = не ставить его вовсе
            grabIsNew = false;
            if (selected != null && loader != null) loader.RemoveObject(selected);
            selected = null;
            return;
        }
        if (selected != null)
        {
            selected.transform.position = grabStartPos;
            selected.transform.rotation = grabStartRot;
            Physics.SyncTransforms();
        }
    }

    void UpdateGrab()
    {
        if (selected == null || cam == null)
        {
            RestoreGrabColliders();
            grabbing = false;
            grabIsNew = false;
            dragHold = false;
            grabHasSmooth = false;
            return;
        }

        if (Input.GetMouseButtonDown(1)) { CancelGrab(); return; }                    // отмена

        // Не ставим объект в тот же кадр, в который он был взят (иначе клик по плитке в каталоге сразу бросит его)
        if (Time.frameCount > grabStartFrame)
        {
            bool drop = dragHold ? Input.GetMouseButtonUp(0) : Input.GetMouseButtonDown(0);
            if (drop)
            {
                EndGrab(true);
                return;
            }
        }

        // Ищем поверхность, на которую смотрит прицел (коллайдеры самого объекта отключены на время переноса)
        RaycastHit[] hits = Physics.RaycastAll(cam.position, cam.forward, selectDistance, ~0, QueryTriggerInteraction.Ignore);
        if (hits.Length == 0) return;
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        RaycastHit found = default(RaycastHit);
        bool ok = false;
        foreach (RaycastHit h in hits)
        {
            if (h.collider == null) continue;
            if (h.collider.transform.IsChildOf(selected.transform)) continue;
            if (h.collider.transform.IsChildOf(transform)) continue;       // не цепляем объект к самому игроку
            RoomObject ro = h.collider.GetComponentInParent<RoomObject>();
            if (ro != null && ro.data != null && (!string.IsNullOrEmpty(ro.data.anchor) || (ro.data.shape ?? "").ToLower() == "none")) continue;
            found = h;
            ok = true;
            break;
        }
        if (!ok) return;

        if (!IsFinite(found.point) || !IsFinite(found.normal) || found.normal.sqrMagnitude < 1e-6f) return;

        Vector3 rawN = found.normal.normalized;
        bool isWallHit = Mathf.Abs(rawN.y) < 0.55f;
        bool wallObj = IsWallMountable(selected, out bool frontIsNegZ);

        // На стенах стабилизируем нормаль горизонтально, чтобы скосы молдингов/камня не подбрасывали объект в воздух
        Vector3 n = rawN;
        if (isWallHit)
        {
            Vector3 horizN = new Vector3(rawN.x, 0f, rawN.z);
            if (horizN.sqrMagnitude > 1e-4f)
            {
                n = horizN.normalized;
                // Притягиваем к ровным осям (±X / ±Z), если стена почти ортогональна (в пределах 7°)
                if (Mathf.Abs(n.x) > 0.992f) n = new Vector3(Mathf.Sign(n.x), 0f, 0f);
                else if (Mathf.Abs(n.z) > 0.992f) n = new Vector3(0f, 0f, Mathf.Sign(n.z));
            }
        }
        else if (rawN.y > 0.85f)
        {
            n = Vector3.up;
        }

        if (!grabHasSmooth)
            grabSmoothNormal = n;
        else
            grabSmoothNormal = Vector3.Slerp(grabSmoothNormal, n, Mathf.Min(1f, Time.unscaledDeltaTime * 20f)).normalized;

        Transform t = selected.transform;

        // Для картин и ТВ при наведении на стену автоматически разворачиваем их плоско к стене
        // (если пользователь не начал вручную крутить Q/E)
        if (wallObj && isWallHit && !grabManualRotated)
        {
            Vector3 lookDir = frontIsNegZ ? -grabSmoothNormal : grabSmoothNormal;
            if (lookDir.sqrMagnitude > 1e-4f)
            {
                Quaternion targetRot = Quaternion.LookRotation(lookDir, Vector3.up);
                t.rotation = grabHasSmooth
                    ? Quaternion.Slerp(t.rotation, targetRot, Mathf.Min(1f, Time.unscaledDeltaTime * 22f))
                    : targetRot;
            }
        }

        // Вычисляем точное касание поверхности по проекции реальных углов OBB (без раздутия мирового AABB!)
        if (!TryGetSurfacePlacement(selected, n, out Vector3 boundsCenter, out float minProjAlongN))
            return;

        Vector3 delta = boundsCenter - t.position;
        Vector3 lateralDelta = delta - n * Vector3.Dot(delta, n);
        Vector3 targetPos = found.point - lateralDelta + n * (-minProjAlongN + 0.008f) + Vector3.up * heightOffset;

        if (!IsFinite(targetPos)) return;
        float maxRange = selectDistance + 50f;
        if ((targetPos - cam.position).sqrMagnitude > maxRange * maxRange) return;

        if (!grabHasSmooth)
        {
            grabSmoothPos = targetPos;
            grabHasSmooth = true;
        }
        else
        {
            float blend = Mathf.Min(1f, Time.unscaledDeltaTime * 26f);
            grabSmoothPos = Vector3.Lerp(grabSmoothPos, targetPos, blend);
        }

        t.position = grabSmoothPos;
    }

    void HandleObjectKeys()
    {
        if (IsDeletePressed())
        {
            TryDeleteHoveredOrSelected();
            return;
        }

        if (!IsMovable(selected))
        {
            if (Input.GetKeyDown(KeyCode.G)) ShowToast("Это часть модели комнаты, её двигать нельзя");
            return;
        }

        if (!CanEditCurrentRoom()) return;

        float dt = Time.deltaTime;
        bool fine = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        Transform t = selected.transform;
        bool transformed = false;

        if (Input.GetKeyDown(KeyCode.G))
        {
            if (grabbing) EndGrab(true);
            else BeginGrab();
        }

        // Вращение Q / E с магнитной остановкой на 0.5 сек каждые 90° (0°, 90°, 180°, 270°)
        float rot = (Input.GetKey(KeyCode.E) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f);
        if (rot == 0f)
        {
            rotSnapPauseLeft = 0f;
            rotLastSign = 0;
            rotLastSnappedQuarter = -999;
        }
        else
        {
            if (grabbing) grabManualRotated = true;
            int sign = rot > 0f ? 1 : -1;
            if (sign != rotLastSign)
            {
                rotSnapPauseLeft = 0f;
                rotLastSnappedQuarter = -999;
                rotLastSign = sign;
            }

            if (rotSnapPauseLeft > 0f)
            {
                rotSnapPauseLeft -= dt;
            }
            else
            {
                float curYaw = Mathf.Repeat(t.eulerAngles.y, 360f);
                float step = rot * (fine ? 20f : 90f) * dt;
                float nextYaw = curYaw + step;
                bool snapped = false;

                if (sign > 0)
                {
                    int nextQ = Mathf.FloorToInt((curYaw + 0.01f) / 90f) + 1;
                    float targetDeg = nextQ * 90f;
                    int qMod = ((nextQ % 4) + 4) % 4;
                    if (nextYaw >= targetDeg && qMod != rotLastSnappedQuarter)
                    {
                        Vector3 eu = t.eulerAngles;
                        eu.y = qMod * 90f;
                        t.eulerAngles = eu;
                        rotSnapPauseLeft = 0.5f;
                        rotLastSnappedQuarter = qMod;
                        snapped = true;
                    }
                }
                else
                {
                    int prevQ = Mathf.CeilToInt((curYaw - 0.01f) / 90f) - 1;
                    float targetDeg = prevQ * 90f;
                    int qMod = ((prevQ % 4) + 4) % 4;
                    if (nextYaw <= targetDeg && qMod != rotLastSnappedQuarter)
                    {
                        Vector3 eu = t.eulerAngles;
                        eu.y = qMod * 90f;
                        t.eulerAngles = eu;
                        rotSnapPauseLeft = 0.5f;
                        rotLastSnappedQuarter = qMod;
                        snapped = true;
                    }
                }

                if (!snapped)
                {
                    t.Rotate(0f, step, 0f, Space.World);
                    if (rotLastSnappedQuarter >= 0)
                    {
                        float distFromSnap = Mathf.Abs(Mathf.DeltaAngle(t.eulerAngles.y, rotLastSnappedQuarter * 90f));
                        if (distFromSnap > 5f) rotLastSnappedQuarter = -999;
                    }
                }

                transformed = true;
                MarkDirty();
            }
        }

        float up = (Input.GetKey(KeyCode.R) ? 1f : 0f) - (Input.GetKey(KeyCode.F) ? 1f : 0f);
        if (up != 0f)
        {
            float step = up * (fine ? 0.3f : 1.5f) * dt;
            if (grabbing) heightOffset = Mathf.Clamp(heightOffset + step, -20f, 20f);
            else { t.position += Vector3.up * step; transformed = true; }
            MarkDirty();
        }

        float wheel = Input.mouseScrollDelta.y;
        if (Mathf.Abs(wheel) > 0.001f)
        {
            float stepBase = fine ? 1.03f : 1.12f;
            float factor = Mathf.Pow(stepBase, wheel);
            bool isPortal = selected.data != null && selected.data.type == "portal";
            Vector3 s = t.localScale;
            bool keepThinX = isPortal && s.x < s.z && s.x < s.y;
            bool keepThinZ = isPortal && !keepThinX;
            float maxLimit = isPortal ? MaxPortalScale : MaxItemScale;
            float maxAxis = keepThinX ? Mathf.Max(s.y, s.z) : (keepThinZ ? Mathf.Max(s.x, s.y) : Mathf.Max(s.x, Mathf.Max(s.y, s.z)));
            float minAxis = keepThinX ? Mathf.Min(s.y, s.z) : (keepThinZ ? Mathf.Min(s.x, s.y) : Mathf.Min(s.x, Mathf.Min(s.y, s.z)));

            float maxFactor = maxAxis > 1e-4f ? maxLimit / maxAxis : 1f;
            float minFactor = Mathf.Max(
                maxAxis > 1e-4f ? MinItemScale / maxAxis : 1f,
                minAxis > 1e-4f ? MinThinAxisScale / minAxis : 1f);

            float clampedFactor = wheel > 0f
                ? Mathf.Min(factor, Mathf.Max(maxFactor, 1f))
                : Mathf.Max(factor, Mathf.Min(minFactor, 1f));

            if (Mathf.Abs(clampedFactor - 1f) < 1e-4f)
            {
                ShowToast(wheel > 0f ? "Достигнут максимальный размер" : "Достигнут минимальный размер");
            }
            else
            {
                Bounds beforeBounds = default(Bounds);
                bool keepBottom = !grabbing && TryGetBounds(selected, out beforeBounds);

                if (!keepThinX) s.x *= clampedFactor;
                s.y *= clampedFactor;
                if (!keepThinZ) s.z *= clampedFactor;   // у картины/двери-портала толщину не меняем
                t.localScale = s;

                if (keepBottom)
                {
                    Bounds afterBounds;
                    if (TryGetBounds(selected, out afterBounds))
                        t.position += Vector3.up * (beforeBounds.min.y - afterBounds.min.y);
                }

                transformed = true;
                MarkDirty();
            }
        }

        if (transformed && !grabbing) Physics.SyncTransforms();
    }

    void DeleteSelected()
    {
        if (!RequireRoomAccess()) return;
        if (!IsMovable(selected))
        {
            ShowToast("Это часть модели комнаты, её удалить нельзя");
            return;
        }

        RestoreGrabColliders();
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
        if (!RequireRoomAccess()) return;

        // Двухстороннее правило гарантированного выхода: нельзя сохранить комнату без выхода (E -> Вернуться назад),
        // если на неё уже ссылаются телепорты из других комнат!
        if (!RoomNavigation.CanSaveRoom(loader.Data, out string exitBlockError))
        {
            ShowToast(exitBlockError);
            SetInspectorStatus(exitBlockError, true);
            menuMessage = exitBlockError;
            return;
        }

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

    // ---------- интерфейс и расчёт границ ----------

    static bool IsFinite(Vector3 v)
    {
        return !float.IsNaN(v.x) && !float.IsInfinity(v.x)
            && !float.IsNaN(v.y) && !float.IsInfinity(v.y)
            && !float.IsNaN(v.z) && !float.IsInfinity(v.z);
    }

    // Точное вычисление центра объекта и минимальной проекции всех его углов вдоль нормали поверхности n
    // (учитывает реальный поворот OBB — плоская картина на стене под любым углом прилегает вплотную)
    static bool TryGetSurfacePlacement(RoomObject ro, Vector3 n, out Vector3 boundsCenter, out float minProjAlongN)
    {
        boundsCenter = Vector3.zero;
        minProjAlongN = 0f;
        if (ro == null) return false;

        Transform rootT = ro.transform;
        Vector3 origin = rootT.position;
        Bounds b = new Bounds();
        bool has = false;
        float minDot = float.PositiveInfinity;

        BoxCollider[] boxes = ro.GetComponentsInChildren<BoxCollider>(true);
        for (int idx = 0; idx < boxes.Length; idx++)
        {
            BoxCollider col = boxes[idx];
            if (col == null) continue;
            Vector3 c = col.center;
            Vector3 e = col.size * 0.5f;
            if (!IsFinite(c) || !IsFinite(e)) continue;

            Transform ct = col.transform;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3(
                    c.x + ((i & 1) != 0 ? e.x : -e.x),
                    c.y + ((i & 2) != 0 ? e.y : -e.y),
                    c.z + ((i & 4) != 0 ? e.z : -e.z));
                Vector3 pt = ct.TransformPoint(corner);
                if (!IsFinite(pt)) continue;

                if (!has) { b = new Bounds(pt, Vector3.zero); has = true; }
                else b.Encapsulate(pt);
                float d = Vector3.Dot(pt - origin, n);
                if (d < minDot) minDot = d;
            }
        }

        if (!has)
        {
            MeshFilter[] filters = ro.GetComponentsInChildren<MeshFilter>(true);
            for (int idx = 0; idx < filters.Length; idx++)
            {
                MeshFilter mf = filters[idx];
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Vector3 c = mb.center;
                Vector3 e = mb.extents;
                if (!IsFinite(c) || !IsFinite(e)) continue;

                Transform mt = mf.transform;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = new Vector3(
                        c.x + ((i & 1) != 0 ? e.x : -e.x),
                        c.y + ((i & 2) != 0 ? e.y : -e.y),
                        c.z + ((i & 4) != 0 ? e.z : -e.z));
                    Vector3 pt = mt.TransformPoint(corner);
                    if (!IsFinite(pt)) continue;

                    if (!has) { b = new Bounds(pt, Vector3.zero); has = true; }
                    else b.Encapsulate(pt);
                    float d = Vector3.Dot(pt - origin, n);
                    if (d < minDot) minDot = d;
                }
            }
        }

        if (!has || !IsFinite(b.center) || !IsFinite(b.extents) || float.IsInfinity(minDot)) return false;
        if (b.extents.sqrMagnitude > 1000f * 1000f) return false;
        boundsCenter = b.center;
        minProjAlongN = minDot;
        return true;
    }

    // Точный мировой AABB по текущему Transform (без зависимости от устаревающего кэша Collider.bounds при AutoSyncTransforms = false)
    static bool TryGetBounds(RoomObject ro, out Bounds b)
    {
        b = new Bounds();
        if (ro == null) return false;

        bool has = false;

        BoxCollider[] boxes = ro.GetComponentsInChildren<BoxCollider>();
        for (int idx = 0; idx < boxes.Length; idx++)
        {
            BoxCollider col = boxes[idx];
            if (col == null) continue;
            Vector3 c = col.center;
            Vector3 e = col.size * 0.5f;
            if (!IsFinite(c) || !IsFinite(e)) continue;

            Transform ct = col.transform;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3(
                    c.x + ((i & 1) != 0 ? e.x : -e.x),
                    c.y + ((i & 2) != 0 ? e.y : -e.y),
                    c.z + ((i & 4) != 0 ? e.z : -e.z));
                Vector3 pt = ct.TransformPoint(corner);
                if (!IsFinite(pt)) continue;

                if (!has) { b = new Bounds(pt, Vector3.zero); has = true; }
                else b.Encapsulate(pt);
            }
        }

        if (!has)
        {
            MeshFilter[] filters = ro.GetComponentsInChildren<MeshFilter>();
            for (int idx = 0; idx < filters.Length; idx++)
            {
                MeshFilter mf = filters[idx];
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Vector3 c = mb.center;
                Vector3 e = mb.extents;
                if (!IsFinite(c) || !IsFinite(e)) continue;

                Transform mt = mf.transform;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = new Vector3(
                        c.x + ((i & 1) != 0 ? e.x : -e.x),
                        c.y + ((i & 2) != 0 ? e.y : -e.y),
                        c.z + ((i & 4) != 0 ? e.z : -e.z));
                    Vector3 pt = mt.TransformPoint(corner);
                    if (!IsFinite(pt)) continue;

                    if (!has) { b = new Bounds(pt, Vector3.zero); has = true; }
                    else b.Encapsulate(pt);
                }
            }
        }

        if (!has)
        {
            Physics.SyncTransforms();
            Collider[] cols = ro.GetComponentsInChildren<Collider>();
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] == null || !cols[i].enabled) continue;
                Bounds cb = cols[i].bounds;
                if (!IsFinite(cb.center) || !IsFinite(cb.extents)) continue;
                if (!has) { b = cb; has = true; }
                else b.Encapsulate(cb);
            }
        }

        if (!has || !IsFinite(b.center) || !IsFinite(b.extents)) return false;
        if (b.extents.sqrMagnitude > 1000f * 1000f) return false;
        return true;
    }

    void EnsureStyles()
    {
        MuseumUITheme.EnsureInitialized();
        if (labelStyle != null) return;

        labelStyle = MuseumUITheme.BodyCream;
        boldStyle = MuseumUITheme.TitleGold;
        smallStyle = MuseumUITheme.SmallCream;
        smallCenter = MuseumUITheme.SmallCenter;
        toastStyle = MuseumUITheme.ToastStyle;
        fieldStyle = MuseumUITheme.TextFieldDark;
        buttonStyle = MuseumUITheme.ButtonBronze;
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
        if (camComp == null) return;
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
        if (ro == null || ro.data == null) return ro != null ? ro.name : "";
        ObjectData d = ro.data;
        d.EnsureInteractionDefaults();

        string name = !string.IsNullOrEmpty(d.label) ? d.label : (!string.IsNullOrEmpty(d.id) ? d.id : ro.name);
        string sp = d.GetSpecialType();
        var tags = new System.Collections.Generic.List<string>(3);

        if (sp == "billiard_table" || sp == "cue_rack")
        {
            tags.Add("бильярд");
        }
        else if (sp == "tv_screen")
        {
            tags.Add("ТВ-экран");
        }
        else
        {
            if (sp == "easel") tags.Add("мольберт");
            else if (sp == "canvas") tags.Add("картина");

            bool hasTeleport = d.eEnabled && (string.Equals(d.eMode, "back", System.StringComparison.OrdinalIgnoreCase) || !string.IsNullOrEmpty(d.target));
            if (hasTeleport) tags.Add("teleport");

            if (string.IsNullOrEmpty(sp))
            {
                if (d.fEnabled)
                {
                    string ft = (d.fType ?? "text").ToLowerInvariant();
                    tags.Add(ft == "video" ? "видео" : (ft == "image" ? "фото" : "текст"));
                }
                if (d.cEnabled) tags.Add("3D");
            }
        }

        return tags.Count > 0 ? $"{name}  ({string.Join(" · ", tags)})" : name;
    }

    void OnGUI()
    {
        if (ServerLoadingUI.IsFullCoverActive) return;
        EnsureStyles();
        float w = Screen.width, h = Screen.height;
        Texture2D white = Texture2D.whiteTexture;

        if (Active)
        {
            // Запасной перехват Delete/Backspace через IMGUI (если фокус/раскладка в Unity Editor съедает Input.GetKeyDown(Delete))
            if (!menuOpen && !inspectorOpen && !freeFlySetup && !reloading && Cursor.lockState == CursorLockMode.Locked
                && Event.current.type == EventType.KeyDown
                && (Event.current.keyCode == KeyCode.Delete || Event.current.keyCode == KeyCode.Backspace)
                && (selected != null || hovered != null))
            {
                TryDeleteHoveredOrSelected();
                Event.current.Use();
            }

            if (Event.current.type == EventType.Repaint)
            {
                Bounds b;
                if (hovered != null && hovered != selected && TryGetBounds(hovered, out b)) DrawBox(b, new Color(1f, 1f, 1f, 0.7f), 2f);
                if (selected != null && TryGetBounds(selected, out b))
                    DrawBox(b, grabbing ? new Color(0.4f, 1f, 0.5f, 1f) : new Color(1f, 0.85f, 0.2f, 1f), 3f);
            }

            if (!freeFlySetup) DrawPanel(white);
            if (freeFlySetup) DrawFreeFlyBanner(w);
            if (requirementsOpen)
            {
                DrawRequirementsModal(w, h);
            }
            else
            {
                if (menuOpen) DrawMenu(w, h, white);
                if (inspectorOpen) DrawInspector(w, h);
            }

            // Название объекта под прицелом в стиле технической таблички
            if (hovered != null && !grabbing && !menuOpen && !inspectorOpen && !freeFlySetup)
            {
                string titleText = Describe(hovered);
                string subText = !CanEditCurrentRoom()
                    ? "нет ключа доступа к этой комнате"
                    : (IsMovable(hovered) ? "ЛКМ — выбрать · I — свойства (E/F/C) · Del / X — удалить" : "часть модели комнаты · I — свойства (E/F/C)");

                float bw = Mathf.Clamp(Mathf.Max(
                    boldStyle.CalcSize(new GUIContent(titleText)).x,
                    smallCenter.CalcSize(new GUIContent(subText)).x) + 48f, 260f, 580f);
                Rect box = new Rect((w - bw) * 0.5f, h * 0.5f + 22f, bw, 62f);
                MuseumUITheme.DrawWoodPanel(box, 0.90f, true);
                GUIStyle centerTitle = new GUIStyle(boldStyle) { alignment = TextAnchor.MiddleCenter };
                GUI.Label(new Rect(box.x + 12f, box.y + 6f, box.width - 24f, 28f), titleText, centerTitle);
                GUI.Label(new Rect(box.x + 12f, box.y + 34f, box.width - 24f, 22f), subText, smallCenter);
            }
        }

        if (Time.unscaledTime < toastUntil && !string.IsNullOrEmpty(toast))
            MuseumUITheme.DrawToastPill(w, h * 0.88f, toast);

        GUI.color = Color.white;
    }

    void DrawPanel(Texture2D white)
    {
        string title = CurrentRoomTitle();
        bool canEdit = CanEditCurrentRoom();
        string accessTag = canEdit ? "" : "   [НЕТ КЛЮЧА — просмотр]";
        string selShort = selected == null ? "" : "   |   выбрано: " + Describe(selected);
        float pw = 540f;

        // Свёрнутая панель: компактная техническая плашка
        if (!hintsOpen)
        {
            string head = "РЕДАКТИРОВАНИЕ (" + Session.RoleLabel + ") · " + title
                        + accessTag
                        + (dirty ? "   [НЕ СОХРАНЕНО]" : "") + selShort;
            string sub = "Tab — каталог   ·   I — свойства объекта (E/F/C)   ·   H — подсказки   ·   F2 — выход";
            float hh = smallStyle.CalcHeight(new GUIContent(head), pw - 32f);
            Rect small = new Rect(16f, 62f, pw, hh + 38f);
            MuseumUITheme.DrawWoodPanel(small, 0.88f, true);
            Color prevC = GUI.contentColor;
            GUI.contentColor = (!canEdit || dirty) ? MuseumUITheme.AccentWarn : MuseumUITheme.InkBlack;
            GUI.Label(new Rect(small.x + 16f, small.y + 10f, pw - 32f, hh + 2f), head, smallStyle);
            GUI.contentColor = MuseumUITheme.InkMuted;
            GUI.Label(new Rect(small.x + 16f, small.y + 14f + hh, pw - 32f, 20f), sub, smallStyle);
            GUI.contentColor = prevC;
            return;
        }

        string hints =
            "ЛКМ — выбрать объект; держать ЛКМ — перетащить\n" +
            "I — настроить свойства объекта (E — телепорт, F — текст/фото/видео, C — 3D-осмотр)\n" +
            "G — взять и носить (ЛКМ — поставить, ПКМ — отмена)\n" +
            "Q / E — повернуть     R / F — выше / ниже\n" +
            "Колесо мыши — уменьшить / увеличить  (Shift — точнее)\n" +
            "Delete / Backspace / X — удалить\n" +
            "Tab — каталог (предметы, комнаты, загрузка .blend/.glb)\n" +
            "Ctrl+S — сохранить     F5 — отменить несохранённое\n" +
            "H — свернуть это окно     F2 — выйти из режима";

        string sel = !canEdit
            ? "Нет ключа доступа к этой комнате (редактирование заблокировано)"
            : (selected == null ? "Выбранного объекта нет" : "Выбрано: " + Describe(selected) + (IsMovable(selected) ? "" : "\n(часть модели комнаты, двигать нельзя)"));

        Rect panel = new Rect(16f, 62f, pw, 0f);
        float hHints = smallStyle.CalcHeight(new GUIContent(hints), panel.width - 36f);
        float hSel = labelStyle.CalcHeight(new GUIContent(sel), panel.width - 36f);
        panel.height = 18f + 30f + 26f + (dirty ? 26f : 0f) + 12f + hHints + 16f + hSel + 16f;

        MuseumUITheme.DrawWoodPanel(panel, 0.90f, true);

        float y = panel.y + 14f;
        GUI.Label(new Rect(panel.x + 18f, y, panel.width - 36f, 30f), "РЕДАКТИРОВАНИЕ // " + Session.RoleLabel.ToUpperInvariant(), boldStyle);
        y += 30f;
        GUI.Label(new Rect(panel.x + 18f, y, panel.width - 36f, 26f), title + accessTag, labelStyle);
        y += 26f;
        if (dirty)
        {
            Color prevC = GUI.contentColor;
            GUI.contentColor = MuseumUITheme.AccentWarn;
            GUI.Label(new Rect(panel.x + 18f, y, panel.width - 36f, 26f), "ЕСТЬ НЕСОХРАНЁННЫЕ ИЗМЕНЕНИЯ (Ctrl+S)", labelStyle);
            GUI.contentColor = prevC;
            y += 26f;
        }
        MuseumUITheme.DrawDivider(new Rect(panel.x + 18f, y + 4f, panel.width - 36f, 2f));
        y += 12f;
        GUI.Label(new Rect(panel.x + 18f, y, panel.width - 36f, hHints), hints, smallStyle);
        y += hHints + 10f;
        MuseumUITheme.DrawDivider(new Rect(panel.x + 18f, y, panel.width - 36f, 2f));
        y += 8f;
        GUI.Label(new Rect(panel.x + 18f, y, panel.width - 36f, hSel), sel, labelStyle);
    }

    void DrawFreeFlyBanner(float w)
    {
        float bw = Mathf.Clamp(w * 0.56f, 540f, 760f);
        float bh = 104f;
        Rect r = new Rect((w - bw) * 0.5f, 64f, bw, bh);
        MuseumUITheme.DrawWoodPanel(r, 0.90f, true);

        Bounds b;
        string sizeStr = loader != null && loader.TryGetRoomModelBounds(out b)
            ? $"Размер: {b.size.x:0.0} × {b.size.y:0.0} × {b.size.z:0.0} м   ·   Масштаб ×{loader.RoomModelScale:0.##}"
            : $"Масштаб ×{(loader != null ? loader.RoomModelScale : 1f):0.##}";

        GUI.Label(new Rect(r.x + 18f, r.y + 10f, r.width - 36f, 22f), "РЕЖИМ «СВОБОДНЫЙ ПОЛЁТ / ПРИЗРАК» — НАСТРОЙКА ТОЧКИ ПОЯВЛЕНИЯ", MuseumUITheme.HeaderBrass);
        GUI.Label(new Rect(r.x + 18f, r.y + 34f, r.width - 36f, 22f), "WASD + Мышь — полёт сквозь стены   ·   Space / Ctrl — вверх / вниз   ·   Shift — быстрее", labelStyle);
        GUI.Label(new Rect(r.x + 18f, r.y + 58f, r.width - 36f, 20f), "[ / ] — уменьшить / увеличить комнату   ·   " + sizeStr, smallStyle);
        GUI.Label(new Rect(r.x + 18f, r.y + 78f, r.width - 36f, 20f), "ENTER — поставить точку появления здесь (автопривязка к полу) и сохранить   ·   G — выход из полёта", MuseumUITheme.HeaderBrass);
    }
}
