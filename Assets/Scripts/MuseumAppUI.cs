using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

// Полностью адаптивный процедурный интерфейс приложения (без растягивающихся PNG-картинок):
// Работает ровно на любых экранах и соотношениях сторон (16:9, 16:10, 21:9 ultrawide, 4:3, 4K).
// Включает:
// - Верхнюю шапку («Виртуальный Музей», текущий зал, «Инструменты», переключатель аккаунтов как в ВК, кнопки окна —/□/✕)
// - Выпадающее меню мульти-аккаунтов (мгновенное переключение между Админом, Модераторами и Гостем)
// - Адаптивные окна: Вход, Регистрация, Подтверждение кода (с таймером), Сброс пароля, Настройки сервера
// - Личный кабинет модератора (запрос ключей с русскими названиями и статуса админа)
// - Личный кабинет администратора (модераторы + ключи + бан, почта/заявки, стартовая комната музея + адрес сервера)
public class MuseumAppUI : MonoBehaviour
{
    public const float TopBarHeight = 54f;

    public static MuseumAppUI Instance { get; private set; }

    private enum ModalKind { None, Login, Register, Forgot, VerifyCode, ModerCabinet, AdminCabinet, ServerSettings }
    private enum AdminTab { Moderators, Mail, MuseumSettings }

    private ModalKind activeModal = ModalKind.None;
    private AdminTab adminTab = AdminTab.Moderators;
    private bool accountDropdownOpen;
    private Rect dropdownRect;
    private Rect modalRect;
    private Action deferredAction;

    // Тост-уведомление в верхней части экрана
    private string noticeText = "";
    private bool noticeIsError;
    private float noticeUntil;

    // Поля авторизации
    private string loginEmail = "", loginPass = "", loginErr = "";
    private bool loginShowPass;
    private bool authBusy;

    private string regName = "", regEmail = "", regPass = "", regErr = "";
    private bool regShowPass;
    private bool regAsAdmin;

    private string forgotEmail = "", forgotPass = "", forgotErr = "";
    private bool forgotShowPass;

    private string codeInput = "", codeErr = "";
    private DateTimeOffset codeTimerEnd = DateTimeOffset.MinValue;
    private bool codeTimerActive;

    // Настройки сервера
    private string serverUrlInput = "";
    private string serverStatusMsg = "";
    private bool serverTesting;

    // Кабинет модератора
    private bool moderLoading;
    private string[] moderAllKeys = Array.Empty<string>();
    private HashSet<string> moderGranted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private HashSet<string> moderSelectedToRequest = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private Vector2 moderKeysScroll;

    // Кабинет администратора
    private bool adminLoading;
    private ModerInfoForAdmin[] adminModers = Array.Empty<ModerInfoForAdmin>();
    private string[] adminAllKeys = Array.Empty<string>();
    private int selectedModerIdx = -1;
    private HashSet<string> editedModerKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private MessageData[] adminMail = Array.Empty<MessageData>();
    private int selectedMailIdx = -1;
    private Vector2 adminModersScroll, adminKeysScroll, adminMailScroll, adminRoomsScroll;
    private List<RoomInfo> cachedRooms = new List<RoomInfo>();

    private RoomLoader roomLoader;
    private GUIStyle dropdownItemStyle, dropdownEmailStyle, winBtnStyle, roomChipStyle, keyRowStyle;

    public static bool BlocksGameplayInput
    {
        get
        {
            if (Instance == null) return false;
            return Instance.activeModal != ModalKind.None || Instance.accountDropdownOpen;
        }
    }

    public static bool IsPointerOverUI()
    {
        if (Instance == null) return false;
        if (Instance.activeModal != ModalKind.None) return true;

        Vector2 mp = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
        if (mp.y <= TopBarHeight + 4f) return true;
        if (Instance.accountDropdownOpen && Instance.dropdownRect.Contains(mp)) return true;
        if (RoomEditor.Instance != null && RoomEditor.Instance.IsMenuOpen) return true;
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("MuseumAppUI");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<MuseumAppUI>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        FirstPersonController.ExternalModalCheck = () => BlocksGameplayInput;
        FirstPersonController.ExternalPointerOverUI = IsPointerOverUI;
    }

    void Start()
    {
        roomLoader = FindObjectOfType<RoomLoader>();
        DisableLegacyRasterCanvas();
        serverUrlInput = AppConfig.URL;
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            FirstPersonController.ExternalModalCheck = null;
            FirstPersonController.ExternalPointerOverUI = null;
        }
    }

    // Скрываем старый растровый Canvas (который растягивался на 21:9 и разных экранах),
    // не ломая сцену и ссылки других скриптов.
    void DisableLegacyRasterCanvas()
    {
        foreach (Canvas c in FindObjectsOfType<Canvas>(true))
        {
            if (c != null && c.gameObject.name == "Canvas")
                c.gameObject.SetActive(false);
        }
    }

    void Defer(Action a)
    {
        deferredAction += a;
    }

    public void ShowNotice(string text, bool isError = false, float duration = 3.5f)
    {
        noticeText = text ?? "";
        noticeIsError = isError;
        noticeUntil = Time.unscaledTime + duration;
    }

    void Update()
    {
        if (deferredAction != null)
        {
            Action a = deferredAction;
            deferredAction = null;
            a();
        }

        if (roomLoader == null)
            roomLoader = FindObjectOfType<RoomLoader>();

        if (codeTimerActive && DateTimeOffset.UtcNow >= codeTimerEnd)
            codeTimerActive = false;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (activeModal != ModalKind.None)
                CloseModal();
            else if (accountDropdownOpen)
                accountDropdownOpen = false;
        }
    }

    void OpenModal(ModalKind kind)
    {
        RoomEditor.Instance?.CloseMenuForUI();
        accountDropdownOpen = false;
        activeModal = kind;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (kind == ModalKind.Login) { loginErr = ""; }
        else if (kind == ModalKind.Register) { regErr = ""; }
        else if (kind == ModalKind.Forgot) { forgotErr = ""; }
        else if (kind == ModalKind.VerifyCode) { codeErr = ""; }
        else if (kind == ModalKind.ServerSettings) { serverUrlInput = AppConfig.URL; serverStatusMsg = ""; }
        else if (kind == ModalKind.ModerCabinet) { _ = LoadModerCabinetAsync(); }
        else if (kind == ModalKind.AdminCabinet) { serverUrlInput = AppConfig.URL; serverStatusMsg = ""; _ = LoadAdminCabinetAsync(); }
    }

    void CloseModal()
    {
        if (activeModal == ModalKind.VerifyCode && Data.IsNotEndRegistration)
        {
            GetResponse.EmptyResponse("deleteWaiting", new TokenData());
            Data.IsNotEndRegistration = false;
        }
        activeModal = ModalKind.None;
        codeTimerActive = false;
    }

    // ---------- сетевые действия: авторизация ----------

    async Task SubmitLoginAsync()
    {
        if (authBusy) return;
        loginErr = "";
        string em = (loginEmail ?? "").Trim();
        string pw = (loginPass ?? "").Trim();
        if (string.IsNullOrEmpty(em) || string.IsNullOrEmpty(pw))
        {
            loginErr = "Введите почту и пароль.";
            return;
        }

        authBusy = true;
        try
        {
            AuthResponse answer = await GetResponse.FullResponse<LoginData, AuthResponse>(
                "login",
                new LoginData { email = em, password = pw });

            if (answer == null || !answer.ok || answer.res == null)
            {
                loginErr = answer != null && !string.IsNullOrEmpty(answer.err) ? answer.err : "Неверная почта или пароль.";
                return;
            }

            GetUserData.UserData = answer.res;
            Data.Token = null;
            Data.IsInAccount = true;
            await Session.RefreshPermissionsAsync();
            AccountManager.RememberCurrentUser();
            RoomEditor.Instance?.OnAccountLogin();

            loginPass = "";
            activeModal = ModalKind.None;
            ShowNotice($"Вход выполнен: {answer.res.name} ({Session.RoleLabel})");
        }
        catch (Exception e)
        {
            loginErr = "Сервер недоступен: " + e.Message;
        }
        finally
        {
            authBusy = false;
        }
    }

    async Task SubmitRegisterAsync()
    {
        if (authBusy) return;
        regErr = "";
        string nm = (regName ?? "").Trim();
        string em = (regEmail ?? "").Trim();
        string pw = (regPass ?? "").Trim();
        if (string.IsNullOrEmpty(nm) || string.IsNullOrEmpty(em) || string.IsNullOrEmpty(pw))
        {
            regErr = "Заполните все поля.";
            return;
        }

        authBusy = true;
        try
        {
            StandartResponse resp = await GetResponse.FullResponse<RegistrationData, StandartResponse>(
                "registration",
                new RegistrationData { name = nm, email = em, password = pw, status = regAsAdmin ? "admin" : "moderator" });

            if (resp == null || !resp.ok)
            {
                regErr = resp != null && !string.IsNullOrEmpty(resp.res) ? resp.res : "Ошибка регистрации.";
                return;
            }

            Data.Token = resp.res;
            Data.IsNotEndRegistration = true;
            Data.NeedStatus = regAsAdmin ? UserStatus.Admin : UserStatus.Moderator;
            Data.Status = Data.NeedStatus;
            Data.From = WindowFrom.Registration;

            codeInput = "";
            codeErr = "";
            StartCodeTimer(120);
            activeModal = ModalKind.VerifyCode;
            ShowNotice("Код подтверждения отправлен на почту (в локальном режиме — в лог сервера).");
        }
        catch (Exception e)
        {
            regErr = "Ошибка сервера: " + e.Message;
        }
        finally
        {
            authBusy = false;
        }
    }

    async Task SubmitForgotAsync()
    {
        if (authBusy) return;
        forgotErr = "";
        string em = (forgotEmail ?? "").Trim();
        string pw = (forgotPass ?? "").Trim();
        if (string.IsNullOrEmpty(em) || string.IsNullOrEmpty(pw))
        {
            forgotErr = "Введите почту и новый пароль.";
            return;
        }

        authBusy = true;
        try
        {
            StandartResponse resp = await GetResponse.FullResponse<ForgotData, StandartResponse>(
                "updatePassword",
                new ForgotData { email = em, password = pw });

            if (resp == null || !resp.ok)
            {
                forgotErr = resp != null && !string.IsNullOrEmpty(resp.res) ? resp.res : "Не удалось запросить смену пароля.";
                return;
            }

            Data.Token = resp.res;
            Data.IsNotEndRegistration = true;
            Data.From = WindowFrom.Login;
            codeInput = "";
            codeErr = "";
            StartCodeTimer(120);
            activeModal = ModalKind.VerifyCode;
            ShowNotice("Код подтверждения смены пароля отправлен.");
        }
        catch (Exception e)
        {
            forgotErr = "Ошибка сервера: " + e.Message;
        }
        finally
        {
            authBusy = false;
        }
    }

    void StartCodeTimer(int seconds)
    {
        codeTimerEnd = DateTimeOffset.UtcNow.AddSeconds(seconds);
        codeTimerActive = true;
    }

    async Task SubmitCodeAsync()
    {
        if (authBusy) return;
        codeErr = "";
        string code = (codeInput ?? "").Trim();
        if (string.IsNullOrEmpty(code))
        {
            codeErr = "Введите код подтверждения.";
            return;
        }

        authBusy = true;
        try
        {
            StandartResponse resp = Data.From == WindowFrom.Registration
                ? await GetResponse.FullResponse<ConfirmationEmailData, StandartResponse>(
                    "registration/checkCode",
                    new ConfirmationEmailData { code = code })
                : await GetResponse.FullResponse<UpdatePasswordData, StandartResponse>(
                    "registration/updatePassword",
                    new UpdatePasswordData { code = code });

            if (resp == null || !resp.ok)
            {
                codeErr = resp != null && !string.IsNullOrEmpty(resp.res) ? resp.res : "Неверный код.";
                return;
            }

            Data.IsNotEndRegistration = false;
            codeTimerActive = false;
            activeModal = ModalKind.Login;
            ShowNotice(Data.From == WindowFrom.Registration
                ? "Почта подтверждена! Теперь войдите в аккаунт."
                : "Пароль обновлён! Теперь войдите с новым паролем.");
        }
        catch (Exception e)
        {
            codeErr = "Ошибка сервера: " + e.Message;
        }
        finally
        {
            authBusy = false;
        }
    }

    async Task ResendCodeAsync()
    {
        if (authBusy) return;
        authBusy = true;
        try
        {
            StandartResponse resp = await GetResponse.FullResponse<TokenData, StandartResponse>("updateCode", new TokenData());
            if (resp != null && resp.ok)
            {
                StartCodeTimer(120);
                ShowNotice("Код отправлен повторно.");
            }
            else
            {
                codeErr = resp != null && !string.IsNullOrEmpty(resp.res) ? resp.res : "Не удалось отправить код.";
            }
        }
        catch (Exception e)
        {
            codeErr = "Ошибка: " + e.Message;
        }
        finally
        {
            authBusy = false;
        }
    }

    async Task SwitchProfileAsync(AccountManager.SavedProfile profile)
    {
        accountDropdownOpen = false;
        RoomEditor.Instance?.CloseMenuForUI();
        bool ok = await AccountManager.SwitchToProfileAsync(profile);
        if (ok) ShowNotice($"Активный профиль: {profile.name} ({Session.RoleLabel})");
    }

    void SwitchToGuest()
    {
        accountDropdownOpen = false;
        activeModal = ModalKind.None;
        AccountManager.SwitchToGuest();
        ShowNotice("Вы переключились в режим гостя.");
    }

    // ---------- сетевые действия: кабинет модератора ----------

    async Task LoadModerCabinetAsync()
    {
        if (moderLoading) return;
        moderLoading = true;
        moderSelectedToRequest.Clear();
        try
        {
            Task<PermissionsResponse> allTask = GetResponse.GetServerResponse<PermissionsResponse>("getAllKeys");
            Task<PermissionsResponse> myTask = GetResponse.FullResponse<TokenData, PermissionsResponse>("getPermissions", new TokenData());
            await Task.WhenAll(allTask, myTask);

            PermissionsResponse allResp = allTask.Result;
            PermissionsResponse myResp = myTask.Result;

            moderAllKeys = (allResp != null && allResp.ok)
                ? Session.EnsureMandatoryKeys(allResp.permission)
                : Session.EnsureMandatoryKeys(Array.Empty<string>());

            string[] granted = (myResp != null && myResp.ok && myResp.permission != null)
                ? myResp.permission
                : Array.Empty<string>();
            Session.SetPermissions(granted);
            moderGranted = new HashSet<string>(granted, StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception e)
        {
            ShowNotice("Ошибка загрузки ключей: " + e.Message, true);
        }
        finally
        {
            moderLoading = false;
        }
    }

    async Task SendModerKeyRequestAsync()
    {
        if (moderSelectedToRequest.Count == 0) return;
        try
        {
            string[] merged = moderGranted.Union(moderSelectedToRequest, StringComparer.OrdinalIgnoreCase).ToArray();
            StandartResponse resp = await GetResponse.FullResponse<SendPermissionsData, StandartResponse>(
                "sendPermissions",
                new SendPermissionsData { permissions = merged });
            if (resp != null && resp.ok)
            {
                moderSelectedToRequest.Clear();
                ShowNotice("Заявка на ключи отправлена администратору.");
            }
            else
            {
                ShowNotice(resp != null ? resp.res : "Не удалось отправить заявку.", true);
            }
        }
        catch (Exception e)
        {
            ShowNotice("Ошибка отправки заявки: " + e.Message, true);
        }
    }

    async Task SendModerAdminUpgradeAsync()
    {
        try
        {
            StandartResponse resp = await GetResponse.FullResponse<TokenData, StandartResponse>("requestUpdateStatus", new TokenData());
            if (resp != null && resp.ok) ShowNotice("Заявка на права администратора отправлена.");
            else ShowNotice(resp != null ? resp.res : "Не удалось отправить заявку.", true);
        }
        catch (Exception e)
        {
            ShowNotice("Ошибка: " + e.Message, true);
        }
    }

    // ---------- сетевые действия: кабинет администратора ----------

    async Task LoadAdminCabinetAsync()
    {
        if (adminLoading) return;
        adminLoading = true;
        try
        {
            Task<GetModersResponse> modersTask = GetResponse.GetServerResponse<GetModersResponse>("getModers");
            Task<PermissionsResponse> keysTask = GetResponse.GetServerResponse<PermissionsResponse>("getAllKeys");
            Task<MessageResponse> mailTask = GetResponse.GetServerResponse<MessageResponse>("getAllMail");
            Task<bool> roomsTask = ContentStore.SyncRooms();
            await Task.WhenAll(modersTask, keysTask, mailTask, roomsTask);

            adminModers = (modersTask.Result != null && modersTask.Result.ok && modersTask.Result.res != null)
                ? modersTask.Result.res
                : Array.Empty<ModerInfoForAdmin>();

            adminAllKeys = (keysTask.Result != null && keysTask.Result.ok)
                ? Session.EnsureMandatoryKeys(keysTask.Result.permission)
                : Session.EnsureMandatoryKeys(Array.Empty<string>());

            adminMail = (mailTask.Result != null && mailTask.Result.ok && mailTask.Result.res != null)
                ? mailTask.Result.res
                : Array.Empty<MessageData>();

            cachedRooms = ContentStore.ListRooms();

            if (selectedModerIdx >= adminModers.Length) selectedModerIdx = -1;
            if (selectedModerIdx < 0 && adminModers.Length > 0) SelectModer(0);
            else if (selectedModerIdx >= 0) SelectModer(selectedModerIdx);

            if (selectedMailIdx >= adminMail.Length) selectedMailIdx = adminMail.Length > 0 ? 0 : -1;
        }
        catch (Exception e)
        {
            ShowNotice("Ошибка загрузки кабинета администратора: " + e.Message, true);
        }
        finally
        {
            adminLoading = false;
        }
    }

    void SelectModer(int idx)
    {
        selectedModerIdx = idx;
        editedModerKeys.Clear();
        if (idx >= 0 && idx < adminModers.Length && adminModers[idx].permissions != null)
            foreach (string k in adminModers[idx].permissions)
                if (!string.IsNullOrEmpty(k)) editedModerKeys.Add(k);
    }

    bool ModerKeysDirty()
    {
        if (selectedModerIdx < 0 || selectedModerIdx >= adminModers.Length) return false;
        string[] orig = adminModers[selectedModerIdx].permissions ?? Array.Empty<string>();
        if (orig.Length != editedModerKeys.Count) return true;
        foreach (string k in orig)
            if (!editedModerKeys.Contains(k)) return true;
        return false;
    }

    async Task SaveModerKeysAsync()
    {
        if (selectedModerIdx < 0 || selectedModerIdx >= adminModers.Length) return;
        ModerInfoForAdmin m = adminModers[selectedModerIdx];
        try
        {
            string[] arr = editedModerKeys.ToArray();
            StandartResponse resp = await GetResponse.FullResponse<UpdatePermissionsData, StandartResponse>(
                "updatePermissions",
                new UpdatePermissionsData { email = m.email, permissions = arr });
            if (resp != null && resp.ok)
            {
                m.permissions = arr;
                ShowNotice($"Ключи модератора {m.name} сохранены.");
            }
            else ShowNotice(resp != null ? resp.res : "Ошибка сохранения ключей.", true);
        }
        catch (Exception e)
        {
            ShowNotice("Ошибка: " + e.Message, true);
        }
    }

    async Task ToggleModerBanAsync()
    {
        if (selectedModerIdx < 0 || selectedModerIdx >= adminModers.Length) return;
        ModerInfoForAdmin m = adminModers[selectedModerIdx];
        try
        {
            bool nextBan = !m.is_blocked;
            StandartResponse resp = await GetResponse.FullResponse<BanData, StandartResponse>(
                "ban",
                new BanData { email = m.email, isBan = nextBan });
            if (resp != null && resp.ok)
            {
                m.is_blocked = nextBan;
                ShowNotice(nextBan ? $"Модератор {m.name} заблокирован." : $"Модератор {m.name} разблокирован.");
            }
            else ShowNotice(resp != null ? resp.res : "Ошибка смены статуса.", true);
        }
        catch (Exception e)
        {
            ShowNotice("Ошибка: " + e.Message, true);
        }
    }

    async Task HandleMailDecisionAsync(bool approve)
    {
        if (selectedMailIdx < 0 || selectedMailIdx >= adminMail.Length) return;
        MessageData msg = adminMail[selectedMailIdx];
        try
        {
            StandartResponse resp = approve
                ? await GetResponse.FullResponse<ConfirmData, StandartResponse>(
                    "confirm",
                    new ConfirmData { id = msg.id, messType = msg.type, permissions = msg.need_permissions })
                : await GetResponse.FullResponse<MessageSendData, StandartResponse>(
                    "notConfirm",
                    new MessageSendData { id = msg.id, messType = msg.type });

            if (resp != null && resp.ok)
            {
                ShowNotice(approve ? "Заявка одобрена." : "Заявка отклонена.");
                await LoadAdminCabinetAsync();
            }
            else ShowNotice(resp != null ? resp.res : "Не удалось обработать заявку.", true);
        }
        catch (Exception e)
        {
            ShowNotice("Ошибка обработки заявки: " + e.Message, true);
        }
    }

    async Task SetStartRoomAsync(string roomId, string roomTitle)
    {
        bool ok = await ContentStore.SetStartRoomAsync(roomId);
        if (ok)
        {
            if (roomLoader != null) roomLoader.startRoomId = roomId;
            ShowNotice($"Стартовая комната изменена на: «{roomTitle}» ({roomId}).");
        }
        else
        {
            ShowNotice("Не удалось сохранить стартовую комнату на сервере.", true);
        }
    }

    async Task TestServerUrlAsync(string url)
    {
        if (serverTesting) return;
        serverTesting = true;
        serverStatusMsg = "Проверка соединения...";
        try
        {
            string clean = (url ?? "").Trim().TrimEnd('/');
            using (var resp = await AppConfig.Http.GetAsync(clean + "/health"))
            {
                serverStatusMsg = resp.IsSuccessStatusCode
                    ? "Связь установлена (сервер отвечает 200 OK)."
                    : $"Сервер ответил кодом {(int)resp.StatusCode}.";
            }
        }
        catch (Exception e)
        {
            serverStatusMsg = "Нет связи: " + e.Message;
        }
        finally
        {
            serverTesting = false;
        }
    }

    async Task ApplyServerUrlAsync(string url)
    {
        if (!AppConfig.SetServerUrl(url))
        {
            serverStatusMsg = "Укажите адрес, начинающийся с http:// или https://";
            return;
        }
        serverStatusMsg = "Адрес сохранён в server_config.txt. Синхронизация...";
        ModelStore.ClearCache();
        string startId = await ContentStore.SyncMuseumConfigAsync();
        await RoomLighting.SyncPresetsFromServerAsync();
        await ContentStore.SyncRooms();
        await MediaStore.LoadMediaListAsync();
        await ModelStore.LoadManifest();
        cachedRooms = ContentStore.ListRooms();
        if (roomLoader != null && !string.IsNullOrEmpty(startId))
        {
            roomLoader.startRoomId = startId;
            await roomLoader.LoadRoom(startId);
        }
        serverStatusMsg = "Готово! Подключено к " + AppConfig.URL;
        ShowNotice("Подключено к серверу: " + AppConfig.URL);
    }

    // ---------- стили и OnGUI ----------

    void EnsureStyles()
    {
        MuseumUITheme.EnsureInitialized();
        if (dropdownItemStyle != null) return;

        dropdownItemStyle = new GUIStyle(MuseumUITheme.ButtonSmall)
        {
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(12, 10, 4, 4),
            fontSize = 14
        };

        dropdownEmailStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip
        };
        dropdownEmailStyle.normal.textColor = MuseumUITheme.MutedCream;

        winBtnStyle = new GUIStyle(MuseumUITheme.ButtonSmall)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };

        roomChipStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip
        };
        roomChipStyle.normal.textColor = MuseumUITheme.CreamText;

        keyRowStyle = new GUIStyle(MuseumUITheme.ButtonSmall)
        {
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(10, 10, 4, 4),
            fontSize = 14
        };
    }

    void OnGUI()
    {
        if (ServerLoadingUI.IsFullCoverActive) return;

        EnsureStyles();
        GUI.depth = -100;

        float w = Screen.width;
        float h = Screen.height;

        DrawTopBar(w);

        if (accountDropdownOpen)
            DrawAccountDropdown(w, h);

        if (activeModal != ModalKind.None)
            DrawActiveModal(w, h);

        if (Time.unscaledTime < noticeUntil && !string.IsNullOrEmpty(noticeText))
        {
            Color prev = GUI.color;
            if (noticeIsError) GUI.color = new Color(1f, 0.85f, 0.82f, 1f);
            MuseumUITheme.DrawToastPill(w, TopBarHeight + 34f, noticeText);
            GUI.color = prev;
        }
    }

    // ---------- верхняя адаптивная шапка ----------

    void DrawTopBar(float w)
    {
        Rect bar = new Rect(0f, 0f, w, TopBarHeight);
        MuseumUITheme.DrawTopBarBackground(bar);

        // Правая группа: фиксированные чёткие размеры — никогда не растягивается на 21:9 и 4K!
        float xRight = w - 10f;

        // 3 системные кнопки окна (✕, □, —)
        const float winSz = 34f;
        const float winGap = 5f;
        float winY = (TopBarHeight - winSz) * 0.5f;

        Rect rExit = new Rect(xRight - winSz, winY, winSz, winSz);
        xRight = rExit.x - winGap;
        Rect rFull = new Rect(xRight - winSz, winY, winSz, winSz);
        xRight = rFull.x - winGap;
        Rect rMin = new Rect(xRight - winSz, winY, winSz, winSz);
        xRight = rMin.x - 14f;

        if (GUI.Button(rMin, "—", winBtnStyle)) Defer(WindowControlButtons.MinimizeWindow);
        if (GUI.Button(rFull, "□", winBtnStyle)) Defer(WindowControlButtons.ToggleFullscreen);
        if (GUI.Button(rExit, "✕", MuseumUITheme.ButtonDanger)) Defer(WindowControlButtons.QuitApplication);

        // Переключатель аккаунта (в стиле ВК)
        string profileLabel = Session.IsLoggedIn
            ? $"{Truncate(GetUserData.UserData.name, 16)} ({ShortRole()})  ▾"
            : "Аккаунт (Гость)  ▾";
        float accW = Mathf.Clamp(MuseumUITheme.ButtonSmall.CalcSize(new GUIContent(profileLabel)).x + 28f, 156f, 270f);
        Rect rAcc = new Rect(xRight - accW, 9f, accW, 36f);
        xRight = rAcc.x - 10f;

        GUIStyle accStyle = accountDropdownOpen ? MuseumUITheme.ButtonFilterActive : MuseumUITheme.ButtonSmall;
        if (GUI.Button(rAcc, profileLabel, accStyle))
        {
            Defer(() =>
            {
                accountDropdownOpen = !accountDropdownOpen;
                if (accountDropdownOpen)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
            });
        }

        // Позиционируем выпадающее меню ровно под кнопкой аккаунта
        dropdownRect = new Rect(Mathf.Min(rAcc.x, w - 316f), TopBarHeight + 4f, 306f, 10f);

        // Кнопка «Инструменты» (только для администратора и модератора)
        if (Session.IsManager)
        {
            string toolsTxt = RoomEditor.Active ? "⚙ Редактор (Вкл)" : "⚙ Инструменты";
            float toolsW = RoomEditor.Active ? 156f : 144f;
            Rect rTools = new Rect(xRight - toolsW, 9f, toolsW, 36f);
            xRight = rTools.x - 12f;

            GUIStyle tStyle = RoomEditor.Active ? MuseumUITheme.ButtonFilterActive : MuseumUITheme.ButtonSmall;
            if (GUI.Button(rTools, toolsTxt, tStyle))
            {
                Defer(() =>
                {
                    accountDropdownOpen = false;
                    activeModal = ModalKind.None;
                    RoomEditor.Instance?.OnToolsButtonClick();
                });
            }
        }

        // Левая группа: логотип + название + текущий зал (обрезается безопасно, никогда не наползает на правую часть)
        float leftMaxX = xRight - 10f;
        Rect rLogo = new Rect(14f, 11f, 32f, 32f);
        MuseumUITheme.DrawPillBadge(rLogo, "◈", new Color(0.32f, 0.20f, 0.08f, 1f), MuseumUITheme.GoldText);

        Rect rBrand = new Rect(54f, 0f, Mathf.Min(230f, Mathf.Max(80f, leftMaxX - 54f)), TopBarHeight);
        GUI.Label(rBrand, "Виртуальный Музей", MuseumUITheme.BrandTitle);

        float chipX = 286f;
        if (leftMaxX - chipX > 140f)
        {
            // Вертикальный разделитель
            GUI.color = new Color(MuseumUITheme.BrassMid.r, MuseumUITheme.BrassMid.g, MuseumUITheme.BrassMid.b, 0.55f);
            GUI.DrawTexture(new Rect(chipX - 12f, 12f, 1f, TopBarHeight - 24f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            string roomTitle = (roomLoader != null && roomLoader.Data != null && !string.IsNullOrEmpty(roomLoader.Data.title))
                ? roomLoader.Data.title
                : (roomLoader != null ? roomLoader.CurrentRoomId : "");
            if (!string.IsNullOrEmpty(roomTitle))
            {
                bool isStart = roomLoader != null && string.Equals(roomLoader.CurrentRoomId, ContentStore.StartRoomId, StringComparison.OrdinalIgnoreCase);
                string chipTxt = isStart ? $"Зал: {roomTitle}  ★" : $"Зал: {roomTitle}";
                float availW = leftMaxX - chipX;
                if (Cursor.lockState == CursorLockMode.Locked && availW > 320f)
                    chipTxt += "    ·    Esc — меню";
                GUI.Label(new Rect(chipX, 0f, availW, TopBarHeight), chipTxt, roomChipStyle);
            }
        }
    }

    // ---------- выпадающее меню мульти-аккаунтов (как в ВК) ----------

    void DrawAccountDropdown(float w, float h)
    {
        IReadOnlyList<AccountManager.SavedProfile> saved = AccountManager.Profiles;
        float rowH = 44f;
        float headerH = Session.IsLoggedIn ? 88f : 42f;
        float listH = saved.Count > 0 ? (24f + Mathf.Min(saved.Count, 5) * (rowH + 4f)) : 0f;
        float footerH = 114f;
        float totalH = Mathf.Min(h - TopBarHeight - 24f, headerH + listH + footerH + 16f);

        dropdownRect = new Rect(Mathf.Clamp(dropdownRect.x, 12f, w - 318f), TopBarHeight + 4f, 306f, totalH);

        // Закрытие при клике мимо выпадашки
        if (Event.current.type == EventType.MouseDown && Event.current.button == 0)
        {
            Vector2 mp = Event.current.mousePosition;
            if (!dropdownRect.Contains(mp) && mp.y > TopBarHeight)
            {
                Defer(() => accountDropdownOpen = false);
            }
        }

        MuseumUITheme.DrawWoodPanel(dropdownRect, 0.98f, false);

        GUILayout.BeginArea(new Rect(dropdownRect.x + 12f, dropdownRect.y + 10f, dropdownRect.width - 24f, dropdownRect.height - 20f));

        if (Session.IsLoggedIn)
        {
            User u = GetUserData.UserData;
            GUILayout.Label($"{u.name}  ({Session.RoleLabel})", MuseumUITheme.HeaderBrass);
            GUILayout.Label(u.email, dropdownEmailStyle);
            GUILayout.Space(6f);
            if (GUILayout.Button(Session.IsAdmin ? "Открыть кабинет администратора" : "Открыть кабинет модератора", MuseumUITheme.ButtonSmall, GUILayout.Height(32f)))
            {
                Defer(() => OpenModal(Session.IsAdmin ? ModalKind.AdminCabinet : ModalKind.ModerCabinet));
            }
        }
        else
        {
            GUILayout.Label("ТЕКУЩИЙ РЕЖИМ: ГОСТЬ", MuseumUITheme.HeaderBrass);
        }

        if (saved.Count > 0)
        {
            GUILayout.Space(8f);
            GUILayout.Label("БЫСТРОЕ ПЕРЕКЛЮЧЕНИЕ (ВК-ПРОФИЛИ)", MuseumUITheme.HeaderBrass);
            GUILayout.Space(2f);

            int shown = Mathf.Min(saved.Count, 5);
            for (int i = 0; i < shown; i++)
            {
                AccountManager.SavedProfile p = saved[i];
                bool isCurrent = Session.IsLoggedIn &&
                    string.Equals(GetUserData.UserData.email, p.email, StringComparison.OrdinalIgnoreCase);
                string badge = string.Equals(p.status, "admin", StringComparison.OrdinalIgnoreCase) ? "Админ" : "Модер";
                string label = (isCurrent ? "✓ " : "● ") + Truncate(p.name, 14) + " [" + badge + "]";

                GUILayout.BeginHorizontal();
                GUIStyle st = isCurrent ? MuseumUITheme.ButtonFilterActive : dropdownItemStyle;
                if (GUILayout.Button(label, st, GUILayout.Height(34f), GUILayout.ExpandWidth(true)))
                {
                    AccountManager.SavedProfile captured = p;
                    Defer(() => _ = SwitchProfileAsync(captured));
                }
                if (GUILayout.Button("×", MuseumUITheme.ButtonSmall, GUILayout.Width(28f), GUILayout.Height(34f)))
                {
                    string remEmail = p.email;
                    Defer(() => AccountManager.RemoveProfile(remEmail));
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(2f);
            }
        }

        GUILayout.Space(8f);
        if (GUILayout.Button("+ Добавить / Войти в аккаунт", MuseumUITheme.ButtonBronze, GUILayout.Height(34f)))
            Defer(() => OpenModal(ModalKind.Login));

        GUILayout.Space(4f);
        GUILayout.BeginHorizontal();
        GUI.enabled = Session.IsLoggedIn;
        if (GUILayout.Button("Режим гостя", MuseumUITheme.ButtonSmall, GUILayout.Height(30f)))
            Defer(SwitchToGuest);
        GUI.enabled = true;
        if (GUILayout.Button("Сервер...", MuseumUITheme.ButtonSmall, GUILayout.Height(30f)))
            Defer(() => OpenModal(ModalKind.ServerSettings));
        GUILayout.EndHorizontal();

        GUILayout.EndArea();
    }

    // ---------- модальные окна ----------

    void DrawActiveModal(float w, float h)
    {
        // Затемнение фона под модальным окном
        GUI.color = new Color(0.04f, 0.025f, 0.015f, 0.58f);
        GUI.DrawTexture(new Rect(0f, TopBarHeight, w, h - TopBarHeight), Texture2D.whiteTexture);
        GUI.color = Color.white;

        switch (activeModal)
        {
            case ModalKind.Login: DrawLoginModal(w, h); break;
            case ModalKind.Register: DrawRegisterModal(w, h); break;
            case ModalKind.Forgot: DrawForgotModal(w, h); break;
            case ModalKind.VerifyCode: DrawVerifyCodeModal(w, h); break;
            case ModalKind.ModerCabinet: DrawModerCabinetModal(w, h); break;
            case ModalKind.AdminCabinet: DrawAdminCabinetModal(w, h); break;
            case ModalKind.ServerSettings: DrawServerSettingsModal(w, h); break;
        }
    }

    Rect BeginCenteredModal(float w, float h, float desiredW, float desiredH, string title)
    {
        float mw = Mathf.Min(desiredW, w - 32f);
        float mh = Mathf.Min(desiredH, h - TopBarHeight - 32f);
        modalRect = new Rect((w - mw) * 0.5f, TopBarHeight + (h - TopBarHeight - mh) * 0.5f, mw, mh);

        MuseumUITheme.DrawWoodPanel(modalRect, 0.98f, true);

        // Заголовок + кнопка закрыть
        Rect header = new Rect(modalRect.x + 18f, modalRect.y + 12f, modalRect.width - 68f, 34f);
        GUI.Label(header, title, MuseumUITheme.TitleGold);

        Rect closeBtn = new Rect(modalRect.xMax - 46f, modalRect.y + 12f, 32f, 32f);
        if (GUI.Button(closeBtn, "✕", MuseumUITheme.ButtonSmall))
            Defer(CloseModal);

        MuseumUITheme.DrawDivider(new Rect(modalRect.x + 18f, modalRect.y + 50f, modalRect.width - 36f, 2f));
        return new Rect(modalRect.x + 22f, modalRect.y + 60f, modalRect.width - 44f, modalRect.height - 76f);
    }

    // --- 1. Вход ---

    void DrawLoginModal(float w, float h)
    {
        Rect inner = BeginCenteredModal(w, h, 450f, 370f, "ВХОД В АККАУНТ");
        GUILayout.BeginArea(inner);

        GUILayout.Label("Электронная почта", MuseumUITheme.HeaderBrass);
        loginEmail = GUILayout.TextField(loginEmail, 100, MuseumUITheme.TextFieldDark, GUILayout.Height(38f));
        GUILayout.Space(10f);

        GUILayout.Label("Пароль", MuseumUITheme.HeaderBrass);
        GUILayout.BeginHorizontal();
        loginPass = loginShowPass
            ? GUILayout.TextField(loginPass, 100, MuseumUITheme.TextFieldDark, GUILayout.Height(38f))
            : GUILayout.PasswordField(loginPass, '•', 100, MuseumUITheme.TextFieldDark, GUILayout.Height(38f));
        if (GUILayout.Button(loginShowPass ? "Скрыть" : "Показать", MuseumUITheme.ButtonSmall, GUILayout.Width(82f), GUILayout.Height(38f)))
            loginShowPass = !loginShowPass;
        GUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(loginErr))
        {
            GUILayout.Space(6f);
            GUILayout.Label(loginErr, MuseumUITheme.ErrorLabel);
        }

        GUILayout.Space(16f);
        GUI.enabled = !authBusy;
        if (GUILayout.Button(authBusy ? "Вход..." : "Войти", MuseumUITheme.ButtonTabActive, GUILayout.Height(42f)))
            Defer(() => _ = SubmitLoginAsync());
        GUI.enabled = true;

        GUILayout.Space(10f);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Регистрация", MuseumUITheme.ButtonSmall, GUILayout.Height(34f)))
            Defer(() => OpenModal(ModalKind.Register));
        GUILayout.Space(8f);
        if (GUILayout.Button("Забыли пароль?", MuseumUITheme.ButtonSmall, GUILayout.Height(34f)))
            Defer(() => OpenModal(ModalKind.Forgot));
        GUILayout.EndHorizontal();

        GUILayout.Space(8f);
        GUILayout.Label("Сервер: " + AppConfig.URL, dropdownEmailStyle);

        GUILayout.EndArea();

        if (!authBusy && Event.current.type == EventType.KeyDown &&
            (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter))
        {
            Event.current.Use();
            Defer(() => _ = SubmitLoginAsync());
        }
    }

    // --- 2. Регистрация ---

    void DrawRegisterModal(float w, float h)
    {
        Rect inner = BeginCenteredModal(w, h, 470f, 470f, "РЕГИСТРАЦИЯ");
        GUILayout.BeginArea(inner);

        GUILayout.Label("Имя / ФИО", MuseumUITheme.HeaderBrass);
        regName = GUILayout.TextField(regName, 80, MuseumUITheme.TextFieldDark, GUILayout.Height(36f));
        GUILayout.Space(8f);

        GUILayout.Label("Электронная почта", MuseumUITheme.HeaderBrass);
        regEmail = GUILayout.TextField(regEmail, 100, MuseumUITheme.TextFieldDark, GUILayout.Height(36f));
        GUILayout.Space(8f);

        GUILayout.Label("Пароль", MuseumUITheme.HeaderBrass);
        GUILayout.BeginHorizontal();
        regPass = regShowPass
            ? GUILayout.TextField(regPass, 100, MuseumUITheme.TextFieldDark, GUILayout.Height(36f))
            : GUILayout.PasswordField(regPass, '•', 100, MuseumUITheme.TextFieldDark, GUILayout.Height(36f));
        if (GUILayout.Button(regShowPass ? "Скрыть" : "Показать", MuseumUITheme.ButtonSmall, GUILayout.Width(82f), GUILayout.Height(36f)))
            regShowPass = !regShowPass;
        GUILayout.EndHorizontal();
        GUILayout.Space(10f);

        GUILayout.Label("Запрашиваемая роль", MuseumUITheme.HeaderBrass);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Модератор", !regAsAdmin ? MuseumUITheme.ButtonFilterActive : MuseumUITheme.ButtonSmall, GUILayout.Height(34f)))
            regAsAdmin = false;
        GUILayout.Space(6f);
        if (GUILayout.Button("Администратор", regAsAdmin ? MuseumUITheme.ButtonFilterActive : MuseumUITheme.ButtonSmall, GUILayout.Height(34f)))
            regAsAdmin = true;
        GUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(regErr))
        {
            GUILayout.Space(6f);
            GUILayout.Label(regErr, MuseumUITheme.ErrorLabel);
        }

        GUILayout.Space(14f);
        GUI.enabled = !authBusy;
        if (GUILayout.Button(authBusy ? "Отправка..." : "Зарегистрироваться", MuseumUITheme.ButtonTabActive, GUILayout.Height(42f)))
            Defer(() => _ = SubmitRegisterAsync());
        GUI.enabled = true;

        GUILayout.Space(8f);
        if (GUILayout.Button("Уже есть аккаунт — Войти", MuseumUITheme.ButtonSmall, GUILayout.Height(32f)))
            Defer(() => OpenModal(ModalKind.Login));

        GUILayout.EndArea();
    }

    // --- 3. Сброс пароля ---

    void DrawForgotModal(float w, float h)
    {
        Rect inner = BeginCenteredModal(w, h, 450f, 360f, "СБРОС ПАРОЛЯ");
        GUILayout.BeginArea(inner);

        GUILayout.Label("Электронная почта аккаунта", MuseumUITheme.HeaderBrass);
        forgotEmail = GUILayout.TextField(forgotEmail, 100, MuseumUITheme.TextFieldDark, GUILayout.Height(38f));
        GUILayout.Space(10f);

        GUILayout.Label("Новый пароль", MuseumUITheme.HeaderBrass);
        GUILayout.BeginHorizontal();
        forgotPass = forgotShowPass
            ? GUILayout.TextField(forgotPass, 100, MuseumUITheme.TextFieldDark, GUILayout.Height(38f))
            : GUILayout.PasswordField(forgotPass, '•', 100, MuseumUITheme.TextFieldDark, GUILayout.Height(38f));
        if (GUILayout.Button(forgotShowPass ? "Скрыть" : "Показать", MuseumUITheme.ButtonSmall, GUILayout.Width(82f), GUILayout.Height(38f)))
            forgotShowPass = !forgotShowPass;
        GUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(forgotErr))
        {
            GUILayout.Space(6f);
            GUILayout.Label(forgotErr, MuseumUITheme.ErrorLabel);
        }

        GUILayout.Space(16f);
        GUI.enabled = !authBusy;
        if (GUILayout.Button(authBusy ? "Отправка..." : "Отправить код подтверждения", MuseumUITheme.ButtonTabActive, GUILayout.Height(40f)))
            Defer(() => _ = SubmitForgotAsync());
        GUI.enabled = true;

        GUILayout.Space(8f);
        if (GUILayout.Button("Назад ко входу", MuseumUITheme.ButtonSmall, GUILayout.Height(32f)))
            Defer(() => OpenModal(ModalKind.Login));

        GUILayout.EndArea();
    }

    // --- 4. Подтверждение кода по почте ---

    void DrawVerifyCodeModal(float w, float h)
    {
        Rect inner = BeginCenteredModal(w, h, 430f, 320f, "ПОДТВЕРЖДЕНИЕ ПОЧТЫ");
        GUILayout.BeginArea(inner);

        GUILayout.Label("Введите код подтверждения, отправленный на вашу почту:", MuseumUITheme.SmallCream);
        GUILayout.Space(8f);
        codeInput = GUILayout.TextField(codeInput, 12, MuseumUITheme.TextFieldDark, GUILayout.Height(40f));

        if (!string.IsNullOrEmpty(codeErr))
        {
            GUILayout.Space(6f);
            GUILayout.Label(codeErr, MuseumUITheme.ErrorLabel);
        }

        GUILayout.Space(10f);
        if (codeTimerActive)
        {
            TimeSpan left = codeTimerEnd - DateTimeOffset.UtcNow;
            if (left < TimeSpan.Zero) left = TimeSpan.Zero;
            GUILayout.Label($"Повторная отправка доступна через {(int)left.TotalMinutes:D2}:{left.Seconds:D2}", MuseumUITheme.SmallCream);
        }
        else
        {
            GUI.enabled = !authBusy;
            if (GUILayout.Button("Отправить код повторно", MuseumUITheme.ButtonSmall, GUILayout.Height(32f)))
                Defer(() => _ = ResendCodeAsync());
            GUI.enabled = true;
        }

        GUILayout.Space(14f);
        GUI.enabled = !authBusy;
        if (GUILayout.Button(authBusy ? "Проверка..." : "Подтвердить", MuseumUITheme.ButtonTabActive, GUILayout.Height(40f)))
            Defer(() => _ = SubmitCodeAsync());
        GUI.enabled = true;

        GUILayout.Space(6f);
        if (GUILayout.Button("Отмена", MuseumUITheme.ButtonSmall, GUILayout.Height(32f)))
            Defer(CloseModal);

        GUILayout.EndArea();
    }

    // --- 5. Кабинет модератора ---

    void DrawModerCabinetModal(float w, float h)
    {
        float mw = Mathf.Clamp(w * 0.66f, 640f, 880f);
        float mh = Mathf.Clamp(h * 0.74f, 460f, 660f);
        Rect inner = BeginCenteredModal(w, h, mw, mh, "ЛИЧНЫЙ КАБИНЕТ МОДЕРАТОРА");

        GUILayout.BeginArea(inner);
        GUILayout.BeginHorizontal();

        // Левая колонка — профиль
        GUILayout.BeginVertical(GUILayout.Width(240f));
        User u = GetUserData.UserData;
        GUILayout.Label("ПРОФИЛЬ", MuseumUITheme.HeaderBrass);
        GUILayout.Space(4f);
        GUILayout.Label(u != null ? u.name : "", MuseumUITheme.BodyCream);
        GUILayout.Label(u != null ? u.email : "", dropdownEmailStyle);
        GUILayout.Label("Роль: Модератор", MuseumUITheme.SmallCream);
        GUILayout.Space(14f);

        if (GUILayout.Button("Запросить права админа", MuseumUITheme.ButtonSmall, GUILayout.Height(36f)))
            Defer(() => _ = SendModerAdminUpgradeAsync());
        GUILayout.Space(6f);
        if (GUILayout.Button("Обновить ключи", MuseumUITheme.ButtonSmall, GUILayout.Height(34f)))
            Defer(() => _ = LoadModerCabinetAsync());
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Выйти в гостя", MuseumUITheme.ButtonDanger, GUILayout.Height(36f)))
            Defer(SwitchToGuest);
        GUILayout.EndVertical();

        GUILayout.Space(18f);

        // Правая колонка — ключи доступа
        GUILayout.BeginVertical();
        GUILayout.Label("КЛЮЧИ ДОСТУПА К КОМНАТАМ", MuseumUITheme.HeaderBrass);
        GUILayout.Label("Зелёным отмечены выданные ключи. Выберите нужные и отправьте заявку администратору.", MuseumUITheme.SmallCream);
        GUILayout.Space(6f);

        moderKeysScroll = GUILayout.BeginScrollView(moderKeysScroll, GUILayout.ExpandHeight(true));
        if (moderLoading)
        {
            GUILayout.Label("Загрузка ключей...", MuseumUITheme.SmallCream);
        }
        else
        {
            foreach (string key in moderAllKeys)
            {
                bool has = moderGranted.Contains(key);
                bool sel = moderSelectedToRequest.Contains(key);
                string disp = Session.FormatKeyDisplayName(key);

                if (has)
                {
                    GUI.color = MuseumUITheme.AccentOk;
                    GUILayout.Label("✓  " + disp + "   [Выдан]", MuseumUITheme.BodyCream);
                    GUI.color = Color.white;
                }
                else
                {
                    string prefix = sel ? "[✓]  " : "[  ]  ";
                    GUIStyle st = sel ? MuseumUITheme.ButtonFilterActive : keyRowStyle;
                    if (GUILayout.Button(prefix + disp, st, GUILayout.Height(34f)))
                    {
                        string k = key;
                        Defer(() =>
                        {
                            if (moderSelectedToRequest.Contains(k)) moderSelectedToRequest.Remove(k);
                            else moderSelectedToRequest.Add(k);
                        });
                    }
                }
                GUILayout.Space(3f);
            }
        }
        GUILayout.EndScrollView();

        GUILayout.Space(8f);
        GUI.enabled = moderSelectedToRequest.Count > 0;
        string sendLabel = moderSelectedToRequest.Count > 0
            ? $"Отправить заявку на ключи ({moderSelectedToRequest.Count})"
            : "Выберите ключи для запроса";
        if (GUILayout.Button(sendLabel, MuseumUITheme.ButtonTabActive, GUILayout.Height(40f)))
            Defer(() => _ = SendModerKeyRequestAsync());
        GUI.enabled = true;

        GUILayout.EndVertical();
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }

    // --- 6. Кабинет администратора ---

    void DrawAdminCabinetModal(float w, float h)
    {
        float mw = Mathf.Clamp(w * 0.78f, 760f, 1100f);
        float mh = Mathf.Clamp(h * 0.80f, 500f, 740f);
        Rect inner = BeginCenteredModal(w, h, mw, mh, "ЛИЧНЫЙ КАБИНЕТ АДМИНИСТРАТОРА");

        GUILayout.BeginArea(inner);

        // Вкладки админ-кабинета
        GUILayout.BeginHorizontal();
        AdminTabButton($"Модераторы и ключи ({adminModers.Length})", AdminTab.Moderators);
        GUILayout.Space(6f);
        AdminTabButton(adminMail.Length > 0 ? $"Заявки / Почта ({adminMail.Length})" : "Заявки / Почта", AdminTab.Mail);
        GUILayout.Space(6f);
        AdminTabButton("Настройки музея и сервера", AdminTab.MuseumSettings);
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Обновить", MuseumUITheme.ButtonSmall, GUILayout.Width(96f), GUILayout.Height(34f)))
            Defer(() => _ = LoadAdminCabinetAsync());
        GUILayout.EndHorizontal();

        GUILayout.Space(10f);

        if (adminLoading)
            GUILayout.Label("Загрузка данных с сервера...", MuseumUITheme.BodyCream);
        else if (adminTab == AdminTab.Moderators)
            DrawAdminModeratorsTab();
        else if (adminTab == AdminTab.Mail)
            DrawAdminMailTab();
        else
            DrawAdminMuseumSettingsTab();

        GUILayout.EndArea();
    }

    void AdminTabButton(string label, AdminTab t)
    {
        GUIStyle st = adminTab == t ? MuseumUITheme.ButtonFilterActive : MuseumUITheme.ButtonSmall;
        if (GUILayout.Button(label, st, GUILayout.Height(34f)))
            Defer(() => adminTab = t);
    }

    void DrawAdminModeratorsTab()
    {
        GUILayout.BeginHorizontal();

        // Левая колонка: список модераторов
        GUILayout.BeginVertical(GUILayout.Width(240f));
        GUILayout.Label("МОДЕРАТОРЫ", MuseumUITheme.HeaderBrass);
        GUILayout.Space(4f);
        adminModersScroll = GUILayout.BeginScrollView(adminModersScroll, GUILayout.ExpandHeight(true));
        if (adminModers.Length == 0)
        {
            GUILayout.Label("Модераторов пока нет.", MuseumUITheme.SmallCream);
        }
        else
        {
            for (int i = 0; i < adminModers.Length; i++)
            {
                ModerInfoForAdmin m = adminModers[i];
                bool isSel = i == selectedModerIdx;
                string tag = m.is_blocked ? " [БАН]" : "";
                GUIStyle st = isSel ? MuseumUITheme.ButtonFilterActive : keyRowStyle;
                if (GUILayout.Button($"{m.name}{tag}\n{m.email}", st, GUILayout.Height(46f)))
                {
                    int idx = i;
                    Defer(() => SelectModer(idx));
                }
                GUILayout.Space(4f);
            }
        }
        GUILayout.EndScrollView();
        GUILayout.EndVertical();

        GUILayout.Space(14f);

        // Центральная колонка: ключи выбранного модератора
        GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
        if (selectedModerIdx >= 0 && selectedModerIdx < adminModers.Length)
        {
            ModerInfoForAdmin m = adminModers[selectedModerIdx];
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label(m.name, MuseumUITheme.TitleGold);
            GUILayout.Label(m.email, dropdownEmailStyle);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            GUIStyle banSt = m.is_blocked ? MuseumUITheme.ButtonBronze : MuseumUITheme.ButtonDanger;
            if (GUILayout.Button(m.is_blocked ? "Разбанить" : "Забанить", banSt, GUILayout.Width(120f), GUILayout.Height(36f)))
                Defer(() => _ = ToggleModerBanAsync());
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);
            GUILayout.Label("КЛЮЧИ ДОСТУПА", MuseumUITheme.HeaderBrass);
            adminKeysScroll = GUILayout.BeginScrollView(adminKeysScroll, GUILayout.ExpandHeight(true));
            foreach (string key in adminAllKeys)
            {
                bool active = editedModerKeys.Contains(key);
                string txt = (active ? "✓  " : "○  ") + Session.FormatKeyDisplayName(key);
                GUIStyle st = active ? MuseumUITheme.ButtonFilterActive : keyRowStyle;
                if (GUILayout.Button(txt, st, GUILayout.Height(34f)))
                {
                    string k = key;
                    Defer(() =>
                    {
                        if (editedModerKeys.Contains(k)) editedModerKeys.Remove(k);
                        else editedModerKeys.Add(k);
                    });
                }
                GUILayout.Space(3f);
            }
            GUILayout.EndScrollView();

            GUILayout.Space(8f);
            GUI.enabled = ModerKeysDirty();
            if (GUILayout.Button("Сохранить изменения ключей", MuseumUITheme.ButtonTabActive, GUILayout.Height(40f)))
                Defer(() => _ = SaveModerKeysAsync());
            GUI.enabled = true;
        }
        else
        {
            GUILayout.Label("Выберите модератора в списке слева.", MuseumUITheme.SmallCream);
        }
        GUILayout.EndVertical();

        GUILayout.Space(14f);

        // Правая колонка: карточка администратора
        GUILayout.BeginVertical(GUILayout.Width(210f));
        User u = GetUserData.UserData;
        GUILayout.Label("АДМИНИСТРАТОР", MuseumUITheme.HeaderBrass);
        GUILayout.Space(4f);
        GUILayout.Label(u != null ? u.name : "", MuseumUITheme.BodyCream);
        GUILayout.Label(u != null ? u.email : "", dropdownEmailStyle);
        GUILayout.Space(12f);
        GUILayout.Label("Стартовый зал:", MuseumUITheme.HeaderBrass);
        GUILayout.Label(ContentStore.StartRoomId, MuseumUITheme.SmallCream);
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Выйти в гостя", MuseumUITheme.ButtonDanger, GUILayout.Height(36f)))
            Defer(SwitchToGuest);
        GUILayout.EndVertical();

        GUILayout.EndHorizontal();
    }

    void DrawAdminMailTab()
    {
        GUILayout.BeginHorizontal();

        GUILayout.BeginVertical(GUILayout.Width(290f));
        GUILayout.Label("ВХОДЯЩИЕ ЗАЯВКИ", MuseumUITheme.HeaderBrass);
        adminMailScroll = GUILayout.BeginScrollView(adminMailScroll, GUILayout.ExpandHeight(true));
        if (adminMail.Length == 0)
        {
            GUILayout.Label("Новых заявок нет.", MuseumUITheme.SmallCream);
        }
        else
        {
            for (int i = 0; i < adminMail.Length; i++)
            {
                MessageData m = adminMail[i];
                bool sel = i == selectedMailIdx;
                string typeRus = m.type == "permissions" ? "Ключи" : (m.type == "registration" ? "Регистрация" : (m.type ?? "Заявка"));
                if (GUILayout.Button($"[{typeRus}] {m.name}\n{m.email}", sel ? MuseumUITheme.ButtonFilterActive : keyRowStyle, GUILayout.Height(48f)))
                {
                    int idx = i;
                    Defer(() => selectedMailIdx = idx);
                }
                GUILayout.Space(4f);
            }
        }
        GUILayout.EndScrollView();
        GUILayout.EndVertical();

        GUILayout.Space(16f);

        GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
        if (selectedMailIdx >= 0 && selectedMailIdx < adminMail.Length)
        {
            MessageData msg = adminMail[selectedMailIdx];
            GUILayout.Label($"От: {msg.name} ({msg.email})", MuseumUITheme.TitleGold);
            GUILayout.Label($"Тип: {msg.type}   ·   {msg.created_at.ToLocalTime():dd.MM.yyyy HH:mm}", dropdownEmailStyle);
            GUILayout.Space(10f);
            if (!string.IsNullOrEmpty(msg.message))
                GUILayout.Label(msg.message, MuseumUITheme.BodyCream);

            if (msg.need_permissions != null && msg.need_permissions.Length > 0)
            {
                GUILayout.Space(8f);
                GUILayout.Label("Запрошенные ключи:", MuseumUITheme.HeaderBrass);
                foreach (string k in msg.need_permissions)
                    GUILayout.Label("  • " + Session.FormatKeyDisplayName(k), MuseumUITheme.SmallCream);
            }

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("✓ Одобрить", MuseumUITheme.ButtonTabActive, GUILayout.Height(40f)))
                Defer(() => _ = HandleMailDecisionAsync(true));
            GUILayout.Space(10f);
            if (GUILayout.Button("✕ Отклонить", MuseumUITheme.ButtonDanger, GUILayout.Height(40f)))
                Defer(() => _ = HandleMailDecisionAsync(false));
            GUILayout.EndHorizontal();
        }
        else
        {
            GUILayout.Label("Выберите заявку из списка слева.", MuseumUITheme.SmallCream);
        }
        GUILayout.EndVertical();

        GUILayout.EndHorizontal();
    }

    void DrawAdminMuseumSettingsTab()
    {
        GUILayout.BeginHorizontal();

        // Левая половина — выбор стартовой комнаты («Главный холл»)
        GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
        GUILayout.Label("СТАРТОВАЯ КОМНАТА МУЗЕЯ («ГЛАВНЫЙ ХОЛЛ»)", MuseumUITheme.HeaderBrass);
        GUILayout.Label("Любую комнату можно назначить стартовой: в неё попадают все посетители при входе, и она защищена от удаления.", MuseumUITheme.SmallCream);
        GUILayout.Space(8f);

        adminRoomsScroll = GUILayout.BeginScrollView(adminRoomsScroll, GUILayout.ExpandHeight(true));
        foreach (RoomInfo r in cachedRooms)
        {
            bool isStart = string.Equals(r.id, ContentStore.StartRoomId, StringComparison.OrdinalIgnoreCase);
            GUILayout.BeginHorizontal();
            GUI.color = isStart ? MuseumUITheme.GoldText : MuseumUITheme.CreamText;
            GUILayout.Label((isStart ? "★  " : "    ") + r.title + $"  [{r.id}]", MuseumUITheme.BodyCream, GUILayout.ExpandWidth(true));
            GUI.color = Color.white;

            GUI.enabled = !isStart;
            if (GUILayout.Button(isStart ? "Стартовая" : "Сделать стартовой", isStart ? MuseumUITheme.ButtonFilterActive : MuseumUITheme.ButtonSmall, GUILayout.Width(160f), GUILayout.Height(32f)))
            {
                string id = r.id;
                string title = r.title;
                Defer(() => _ = SetStartRoomAsync(id, title));
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
        }
        GUILayout.EndScrollView();
        GUILayout.EndVertical();

        GUILayout.Space(18f);

        // Правая половина — адрес сервера (server_config.txt)
        GUILayout.BeginVertical(GUILayout.Width(320f));
        DrawServerConfigControls();
        GUILayout.EndVertical();

        GUILayout.EndHorizontal();
    }

    // --- 7. Отдельное окно «Настройки сервера» ---

    void DrawServerSettingsModal(float w, float h)
    {
        Rect inner = BeginCenteredModal(w, h, 480f, 310f, "ПОДКЛЮЧЕНИЕ К СЕРВЕРУ");
        GUILayout.BeginArea(inner);
        DrawServerConfigControls();
        GUILayout.EndArea();
    }

    void DrawServerConfigControls()
    {
        GUILayout.Label("АДРЕС СЕРВЕРА (server_config.txt)", MuseumUITheme.HeaderBrass);
        GUILayout.Label("Хранится во внешнем файле рядом с .exe — перенос на другой сервер не требует пересборки Unity.", MuseumUITheme.SmallCream);
        GUILayout.Space(8f);
        serverUrlInput = GUILayout.TextField(serverUrlInput, 180, MuseumUITheme.TextFieldDark, GUILayout.Height(38f));
        GUILayout.Space(8f);

        GUILayout.BeginHorizontal();
        GUI.enabled = !serverTesting;
        if (GUILayout.Button("Проверить связь", MuseumUITheme.ButtonSmall, GUILayout.Height(36f)))
            Defer(() => _ = TestServerUrlAsync(serverUrlInput));
        GUILayout.Space(6f);
        if (GUILayout.Button("Сохранить", MuseumUITheme.ButtonTabActive, GUILayout.Height(36f)))
            Defer(() => _ = ApplyServerUrlAsync(serverUrlInput));
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(serverStatusMsg))
        {
            GUILayout.Space(8f);
            GUILayout.Label(serverStatusMsg, MuseumUITheme.SmallCream);
        }

        GUILayout.Space(8f);
        GUILayout.Label("Файл: " + AppConfig.ActiveConfigPath, dropdownEmailStyle);
    }

    // ---------- утилиты ----------

    static string ShortRole()
    {
        if (Session.IsAdmin) return "Админ";
        if (Session.IsModerator) return "Модер";
        return "Гость";
    }

    static string Truncate(string s, int maxLen)
    {
        if (string.IsNullOrEmpty(s) || s.Length <= maxLen) return s ?? "";
        return s.Substring(0, maxLen - 1) + "…";
    }
}
