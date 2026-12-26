using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

// Полностью адаптивный процедурный интерфейс в стиле NASA-Punk / Swiss Editorial:
// - Для обычного посетителя (Гость): ЧИСТЫЙ экран без верхней полоски!
//   Esc открывает аккуратное меню паузы/выхода; F10 (или F8) — вход персонала / быстрый переключатель профилей.
// - Для администратора / модератора (после входа): сверху появляется компактная панель управления
//   (текущий зал, «Инструменты», ВК-переключатель профилей, системные кнопки — / □ / ✕).
// - Никаких растягивающихся PNG — идеально на 16:9, 21:9 ultrawide, 4:3 и 4K.
public class MuseumAppUI : MonoBehaviour
{
    public const float TopBarHeight = 50f;

    public static MuseumAppUI Instance { get; private set; }
    public static bool IsTopBarVisible => Instance != null && Session.IsManager;
    public static int LastModalClosedAtFrame { get; private set; } = -1;

    private enum ModalKind { None, PauseMenu, Login, Register, Forgot, VerifyCode, ModerCabinet, AdminCabinet, ServerSettings }
    private enum AdminTab { Moderators, Mail, MuseumSettings }

    private ModalKind activeModal = ModalKind.None;
    private AdminTab adminTab = AdminTab.Moderators;
    private bool accountDropdownOpen;
    private Rect dropdownRect;
    private Rect modalRect;
    private Action deferredAction;

    // Уведомление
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
    private GUIStyle dropdownItemStyle, dropdownEmailStyle, winBtnStyle, roomChipStyle, keyRowStyle, darkTitleStyle;

    public static bool BlocksGameplayInput
    {
        get
        {
            if (Interactor.IsAnyOverlayOpen) return true;
            if (Instance == null) return false;
            return Instance.activeModal != ModalKind.None || Instance.accountDropdownOpen;
        }
    }

    public static bool IsPointerOverUI()
    {
        if (Instance == null) return false;
        if (Instance.activeModal != ModalKind.None) return true;

        Vector2 mp = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
        if (IsTopBarVisible && mp.y <= TopBarHeight + 4f) return true;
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

        if (ServerLoadingUI.IsFullCoverActive) return;

        // F10 или F8 — быстрый доступ персонала (вход / ВК-переключатель профилей)
        if (Input.GetKeyDown(KeyCode.F10) || Input.GetKeyDown(KeyCode.F8))
        {
            if (activeModal == ModalKind.Login)
            {
                CloseModal(true);
            }
            else if (!Session.IsManager)
            {
                OpenModal(ModalKind.Login);
            }
            else
            {
                if (activeModal != ModalKind.None) CloseModal(false);
                accountDropdownOpen = !accountDropdownOpen;
                if (accountDropdownOpen)
                {
                    RoomEditor.Instance?.CloseMenuForUI();
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
            }
            return;
        }

        // Esc — закрытие открытого окна, либо меню паузы для гостя (т.к. у гостя нет верхней панели)
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (activeModal != ModalKind.None)
            {
                bool relock = activeModal == ModalKind.PauseMenu || !Session.IsManager;
                CloseModal(relock);
            }
            else if (accountDropdownOpen)
            {
                accountDropdownOpen = false;
            }
            else if (!Session.IsManager && !Interactor.IsAnyOverlayOpen
                && Interactor.AnyLastClosedAtFrame != Time.frameCount
                && !(RoomEditor.Instance != null && RoomEditor.Instance.IsMenuOpen))
            {
                OpenModal(ModalKind.PauseMenu);
            }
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

    void CloseModal(bool relockCursor = false)
    {
        if (activeModal == ModalKind.VerifyCode && Data.IsNotEndRegistration)
        {
            GetResponse.EmptyResponse("deleteWaiting", new TokenData());
            Data.IsNotEndRegistration = false;
        }
        activeModal = ModalKind.None;
        codeTimerActive = false;
        LastModalClosedAtFrame = Time.frameCount;

        if (relockCursor)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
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
            ShowNotice($"ВХОД: {answer.res.name} // {Session.RoleLabel.ToUpperInvariant()}");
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
            ShowNotice("Код подтверждения отправлен на почту.");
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
        if (ok)
        {
            activeModal = ModalKind.None;
            ShowNotice($"ПРОФИЛЬ: {profile.name} // {Session.RoleLabel.ToUpperInvariant()}");
        }
        else
        {
            string err = string.IsNullOrEmpty(AccountManager.LastError)
                ? "Сессия недействительна. Войдите по почте и паролю."
                : AccountManager.LastError;
            loginEmail = profile != null ? (profile.email ?? "") : "";
            loginPass = "";
            loginErr = err;
            activeModal = ModalKind.Login;
            ShowNotice(err, true);
        }
    }

    void SwitchToGuest()
    {
        accountDropdownOpen = false;
        activeModal = ModalKind.None;
        AccountManager.SwitchToGuest();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        ShowNotice("РЕЖИМ ГОСТЯ // Панель скрыта (F10 — вход персонала)");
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
                ? myResp.permission.Where(k => !Session.IsDeprecatedRoomAdminKey(k)).ToArray()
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
                if (!string.IsNullOrEmpty(k) && !Session.IsDeprecatedRoomAdminKey(k)) editedModerKeys.Add(k);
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
            ShowNotice($"СТАРТОВЫЙ ЗАЛ: «{roomTitle}» ({roomId})");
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
                    ? "OK // Связь установлена (HTTP 200)."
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
        string prevUrl = AppConfig.URL;
        if (!AppConfig.SetServerUrl(url))
        {
            serverStatusMsg = "Укажите адрес, начинающийся с http:// или https://";
            return;
        }
        // При переключении на другой сервер сбрасываем текущую сессию,
        // чтобы аккаунт от одного сервера никогда не переносился на другой!
        if (!string.Equals(prevUrl, AppConfig.URL, StringComparison.OrdinalIgnoreCase) && Session.IsLoggedIn)
        {
            AccountManager.SwitchToGuest();
        }
        serverStatusMsg = "Сохранено в server_config.txt. Синхронизация...";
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
        serverStatusMsg = "Подключено: " + AppConfig.URL;
        ShowNotice("СЕРВЕР: " + AppConfig.URL);
    }

    // ---------- стили и OnGUI ----------

    void EnsureStyles()
    {
        MuseumUITheme.EnsureInitialized();
        if (dropdownItemStyle != null) return;

        dropdownItemStyle = new GUIStyle(MuseumUITheme.ButtonSmall)
        {
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(10, 10, 4, 4),
            fontSize = 13
        };

        dropdownEmailStyle = new GUIStyle(GUI.skin.label)
        {
            font = MuseumUITheme.MonoFont ?? MuseumUITheme.SansFont,
            fontSize = 12,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip
        };
        MuseumUITheme.SetAllTextStates(dropdownEmailStyle, MuseumUITheme.InkMuted);

        winBtnStyle = new GUIStyle(MuseumUITheme.ButtonSmall)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };

        roomChipStyle = new GUIStyle(GUI.skin.label)
        {
            font = MuseumUITheme.MonoBoldFont,
            fontSize = 13,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip
        };
        MuseumUITheme.SetAllTextStates(roomChipStyle, MuseumUITheme.SlateMuted);

        keyRowStyle = new GUIStyle(MuseumUITheme.ButtonSmall)
        {
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(10, 10, 3, 5),
            fontSize = 13
        };

        darkTitleStyle = new GUIStyle(GUI.skin.label)
        {
            font = MuseumUITheme.DisplayFont ?? MuseumUITheme.MonoBoldFont,
            fontSize = 16,
            alignment = TextAnchor.MiddleLeft
        };
        MuseumUITheme.SetAllTextStates(darkTitleStyle, MuseumUITheme.InkGraphite);
    }

    void OnGUI()
    {
        if (ServerLoadingUI.IsFullCoverActive) return;

        EnsureStyles();
        GUI.depth = -100;

        float w = Screen.width;
        float h = Screen.height;

        // Верхняя панель показывается ТОЛЬКО администратору / модератору!
        // У обычного посетителя (Гостя) 100% чистый полноэкранный музей без лишних полос.
        if (IsTopBarVisible)
            DrawTopBar(w);

        if (accountDropdownOpen && IsTopBarVisible)
            DrawAccountDropdown(w, h);

        if (activeModal != ModalKind.None)
            DrawActiveModal(w, h);

        if (Time.unscaledTime < noticeUntil && !string.IsNullOrEmpty(noticeText))
        {
            float toastY = IsTopBarVisible ? (TopBarHeight + 32f) : 34f;
            MuseumUITheme.DrawToastPill(w, toastY, noticeText);
        }
    }

    // ---------- верхняя адаптивная панель персонала (только для Админа / Модератора) ----------

    void DrawTopBar(float w)
    {
        Rect bar = new Rect(0f, 0f, w, TopBarHeight);
        MuseumUITheme.DrawTopBarBackground(bar);

        float xRight = w - 10f;

        // Системные кнопки окна (фиксированные чёткие квадраты 32×32)
        const float winSz = 32f;
        const float winGap = 5f;
        float winY = (TopBarHeight - winSz) * 0.5f;

        Rect rExit = new Rect(xRight - winSz, winY, winSz, winSz);
        xRight = rExit.x - winGap;
        Rect rFull = new Rect(xRight - winSz, winY, winSz, winSz);
        xRight = rFull.x - winGap;
        Rect rMin = new Rect(xRight - winSz, winY, winSz, winSz);
        xRight = rMin.x - 14f;

        if (GUI.Button(rMin, "", winBtnStyle)) Defer(WindowControlButtons.MinimizeWindow);
        if (GUI.Button(rFull, "", winBtnStyle)) Defer(WindowControlButtons.ToggleFullscreen);
        if (GUI.Button(rExit, "✕", MuseumUITheme.ButtonDanger)) Defer(WindowControlButtons.QuitApplication);

        if (Event.current.type == EventType.Repaint)
        {
            Color prevC = GUI.color;
            GUI.color = MuseumUITheme.InkGraphite;
            Texture2D px = Texture2D.whiteTexture;

            // Чёткая горизонтальная черта «Свернуть» строго по центру
            float minW = 12f, minH = 2f;
            GUI.DrawTexture(new Rect(Mathf.Round(rMin.center.x - minW * 0.5f), Mathf.Round(rMin.center.y - minH * 0.5f), minW, minH), px);

            // Чёткий квадрат «Развернуть» ровно того же визуального веса (12×12, толщина 2px)
            float sq = 12f, st = 2f;
            float sx = Mathf.Round(rFull.center.x - sq * 0.5f);
            float sy = Mathf.Round(rFull.center.y - sq * 0.5f);
            GUI.DrawTexture(new Rect(sx, sy, sq, st), px);
            GUI.DrawTexture(new Rect(sx, sy + sq - st, sq, st), px);
            GUI.DrawTexture(new Rect(sx, sy, st, sq), px);
            GUI.DrawTexture(new Rect(sx + sq - st, sy, st, sq), px);

            GUI.color = prevC;
        }

        // Переключатель профиля (ВК-формат)
        string profileLabel = $"{Truncate(GetUserData.UserData.name, 16)} [{ShortRole()}]  ▾";
        float accW = Mathf.Clamp(MuseumUITheme.ButtonSmall.CalcSize(new GUIContent(profileLabel)).x + 26f, 160f, 270f);
        Rect rAcc = new Rect(xRight - accW, 8f, accW, 34f);
        xRight = rAcc.x - 8f;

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
        dropdownRect = new Rect(Mathf.Min(rAcc.x, w - 320f), TopBarHeight + 4f, 310f, 10f);

        // Кнопка «Инструменты»
        string toolsTxt = RoomEditor.Active ? "■ РЕДАКТОР: ВКЛ" : "⚙ ИНСТРУМЕНТЫ";
        float toolsW = RoomEditor.Active ? 156f : 144f;
        Rect rTools = new Rect(xRight - toolsW, 8f, toolsW, 34f);
        xRight = rTools.x - 12f;

        GUIStyle tStyle = RoomEditor.Active ? MuseumUITheme.PrimaryCtaButton : MuseumUITheme.ButtonSmall;
        if (GUI.Button(rTools, toolsTxt, tStyle))
        {
            Defer(() =>
            {
                accountDropdownOpen = false;
                activeModal = ModalKind.None;
                RoomEditor.Instance?.OnToolsButtonClick();
            });
        }

        // Левая часть: бейдж + название + текущий зал
        float leftMaxX = xRight - 10f;
        Rect rTag = new Rect(12f, 9f, 52f, 28f);
        MuseumUITheme.DrawPillBadge(rTag, Session.IsAdmin ? "ADM" : "MOD", MuseumUITheme.TapeRed, MuseumUITheme.LabelPaper);

        Rect rBrand = new Rect(72f, 0f, Mathf.Min(216f, Mathf.Max(80f, leftMaxX - 72f)), TopBarHeight - 6f);
        GUI.Label(rBrand, "ВИРТУАЛЬНЫЙ МУЗЕЙ", MuseumUITheme.BrandTitle);

        float chipX = 290f;
        if (leftMaxX - chipX > 140f)
        {
            GUI.color = MuseumUITheme.Hairline;
            GUI.DrawTexture(new Rect(chipX - 10f, 11f, 1f, TopBarHeight - 28f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            string roomTitle = (roomLoader != null && roomLoader.Data != null && !string.IsNullOrEmpty(roomLoader.Data.title))
                ? roomLoader.Data.title
                : (roomLoader != null ? roomLoader.CurrentRoomId : "");
            if (!string.IsNullOrEmpty(roomTitle))
            {
                bool isStart = roomLoader != null && string.Equals(roomLoader.CurrentRoomId, ContentStore.StartRoomId, StringComparison.OrdinalIgnoreCase);
                string chipTxt = isStart ? $"ЗАЛ: {roomTitle}  [★ СТАРТ]" : $"ЗАЛ: {roomTitle}";
                float availW = leftMaxX - chipX;
                if (Cursor.lockState == CursorLockMode.Locked && availW > 320f)
                    chipTxt += "   //   ESC — КУРСОР · F10 — ПРОФИЛЬ";
                GUI.Label(new Rect(chipX, 0f, availW, TopBarHeight - 6f), chipTxt, roomChipStyle);
            }
        }
    }

    // ---------- выпадающее меню мульти-аккаунтов (как в ВК) ----------

    void DrawAccountDropdown(float w, float h)
    {
        IReadOnlyList<AccountManager.SavedProfile> saved = AccountManager.Profiles;
        float rowH = 38f;
        float headerH = 88f;
        float listH = saved.Count > 0 ? (26f + Mathf.Min(saved.Count, 5) * (rowH + 3f)) : 0f;
        float footerH = 112f;
        float totalH = Mathf.Min(h - TopBarHeight - 20f, headerH + listH + footerH + 14f);

        dropdownRect = new Rect(Mathf.Clamp(dropdownRect.x, 12f, w - 322f), TopBarHeight + 4f, 310f, totalH);

        if (Event.current.type == EventType.MouseDown && Event.current.button == 0)
        {
            Vector2 mp = Event.current.mousePosition;
            if (!dropdownRect.Contains(mp) && mp.y > TopBarHeight)
                Defer(() => accountDropdownOpen = false);
        }

        MuseumUITheme.DrawWoodPanel(dropdownRect, 0.92f, true);
        GUILayout.BeginArea(new Rect(dropdownRect.x + 14f, dropdownRect.y + 12f, dropdownRect.width - 28f, dropdownRect.height - 24f));

        User u = GetUserData.UserData;
        GUILayout.Label($"{u.name}  //  {Session.RoleLabel.ToUpperInvariant()}", MuseumUITheme.HeaderBrass);
        GUILayout.Label(u.email, dropdownEmailStyle);
        GUILayout.Space(6f);
        if (GUILayout.Button(Session.IsAdmin ? "КАБИНЕТ АДМИНИСТРАТОРА" : "КАБИНЕТ МОДЕРАТОРА", MuseumUITheme.ButtonTabActive, GUILayout.Height(32f)))
            Defer(() => OpenModal(Session.IsAdmin ? ModalKind.AdminCabinet : ModalKind.ModerCabinet));

        if (saved.Count > 0)
        {
            GUILayout.Space(8f);
            GUILayout.Label("БЫСТРАЯ СМЕНА ПРОФИЛЯ", MuseumUITheme.HeaderBrass);
            GUILayout.Space(2f);

            int shown = Mathf.Min(saved.Count, 5);
            float dropBtnW = Mathf.Max(140f, dropdownRect.width - 28f - 34f);
            for (int i = 0; i < shown; i++)
            {
                AccountManager.SavedProfile p = saved[i];
                bool isCurrent = string.Equals(u.email, p.email, StringComparison.OrdinalIgnoreCase);
                string badge = string.Equals(p.status, "admin", StringComparison.OrdinalIgnoreCase) ? "ADM" : "MOD";
                string label = Truncate((isCurrent ? "✓ " : "▸ ") + p.name + $" [{badge}]", 28);

                GUILayout.BeginHorizontal();
                GUIStyle st = isCurrent ? MuseumUITheme.ButtonFilterActive : dropdownItemStyle;
                if (GUILayout.Button(label, st, GUILayout.Width(dropBtnW), GUILayout.Height(34f)))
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
        if (GUILayout.Button("+ ДОБАВИТЬ АККАУНТ", MuseumUITheme.ButtonSmall, GUILayout.Height(32f)))
            Defer(() => OpenModal(ModalKind.Login));

        GUILayout.Space(4f);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("РЕЖИМ ГОСТЯ", MuseumUITheme.ButtonSmall, GUILayout.Height(30f)))
            Defer(SwitchToGuest);
        GUILayout.Space(4f);
        if (GUILayout.Button("СЕРВЕР...", MuseumUITheme.ButtonSmall, GUILayout.Height(30f)))
            Defer(() => OpenModal(ModalKind.ServerSettings));
        GUILayout.EndHorizontal();

        GUILayout.EndArea();
    }

    // ---------- модальные окна ----------

    void DrawActiveModal(float w, float h)
    {
        float topOffset = IsTopBarVisible ? TopBarHeight : 0f;
        GUI.color = new Color(0.06f, 0.07f, 0.09f, 0.34f);
        GUI.DrawTexture(new Rect(0f, topOffset, w, h - topOffset), Texture2D.whiteTexture);
        GUI.color = Color.white;

        switch (activeModal)
        {
            case ModalKind.PauseMenu: DrawPauseMenuModal(w, h); break;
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
        float topOffset = IsTopBarVisible ? TopBarHeight : 0f;
        float mw = Mathf.Min(desiredW, w - 32f);
        float mh = Mathf.Min(desiredH, h - topOffset - 32f);
        modalRect = new Rect((w - mw) * 0.5f, topOffset + (h - topOffset - mh) * 0.5f, mw, mh);

        MuseumUITheme.DrawWoodPanel(modalRect, 0.92f, false);

        // Тёмный кассетный блок заголовка + вент-решётка + 4-цветная полоса кассеты снизу
        float hdrH = 44f;
        Rect hdrBar = new Rect(modalRect.x + 2f, modalRect.y + 2f, modalRect.width - 4f, hdrH);
        GUI.color = MuseumUITheme.CasingDark;
        GUI.DrawTexture(hdrBar, Texture2D.whiteTexture);
        GUI.color = Color.white;

        GUI.Label(new Rect(hdrBar.x + 16f, hdrBar.y, hdrBar.width - 116f, hdrBar.height), title, darkTitleStyle);
        MuseumUITheme.DrawHardwareVents(new Rect(modalRect.xMax - 96f, modalRect.y + 13f, 44f, 20f), 5, true);

        Rect closeBtn = new Rect(modalRect.xMax - 40f, modalRect.y + 8f, 30f, 30f);
        if (GUI.Button(closeBtn, "✕", MuseumUITheme.ButtonDanger))
            Defer(() => CloseModal(!Session.IsManager));

        MuseumUITheme.DrawCassetteRibbon(new Rect(hdrBar.x, hdrBar.yMax, hdrBar.width, 3f), 1f);

        return new Rect(modalRect.x + 22f, modalRect.y + hdrH + 16f, modalRect.width - 44f, modalRect.height - hdrH - 30f);
    }

    // --- 0. Компактное меню паузы для гостя (по Esc) ---

    void DrawPauseMenuModal(float w, float h)
    {
        string roomTitle = (roomLoader != null && roomLoader.Data != null && !string.IsNullOrEmpty(roomLoader.Data.title))
            ? roomLoader.Data.title : "Музей";
        Rect inner = BeginCenteredModal(w, h, 390f, 340f, "ВИРТУАЛЬНЫЙ МУЗЕЙ // ПАУЗА");
        GUILayout.BeginArea(inner);

        GUILayout.Label($"ТЕКУЩИЙ ЗАЛ: {roomTitle.ToUpperInvariant()}", MuseumUITheme.HeaderBrass);
        GUILayout.Space(12f);

        if (GUILayout.Button("ПРОДОЛЖИТЬ ОСМОТР (ESC)", MuseumUITheme.PrimaryCtaButton, GUILayout.Height(40f)))
            Defer(() => CloseModal(true));
        GUILayout.Space(8f);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("ПОЛНЫЙ ЭКРАН / ОКНО", MuseumUITheme.ButtonSmall, GUILayout.Height(36f)))
            Defer(WindowControlButtons.ToggleFullscreen);
        GUILayout.Space(6f);
        if (GUILayout.Button("СВЕРНУТЬ", MuseumUITheme.ButtonSmall, GUILayout.Width(104f), GUILayout.Height(36f)))
            Defer(WindowControlButtons.MinimizeWindow);
        GUILayout.EndHorizontal();

        GUILayout.Space(8f);
        if (GUILayout.Button("ВХОД ДЛЯ ПЕРСОНАЛА (F10)", MuseumUITheme.ButtonSmall, GUILayout.Height(34f)))
            Defer(() => OpenModal(ModalKind.Login));

        GUILayout.FlexibleSpace();
        if (GUILayout.Button("ВЫЙТИ ИЗ МУЗЕЯ", MuseumUITheme.ButtonDanger, GUILayout.Height(36f)))
            Defer(WindowControlButtons.QuitApplication);

        GUILayout.EndArea();
    }

    // --- 1. Вход + быстрые ВК-профили (по F10/F8) ---

    void DrawLoginModal(float w, float h)
    {
        IReadOnlyList<AccountManager.SavedProfile> saved = AccountManager.Profiles;
        float savedBlockH = saved.Count > 0 ? (34f + Mathf.Min(saved.Count, 3) * 38f) : 0f;
        Rect inner = BeginCenteredModal(w, h, 460f, 390f + savedBlockH, "ДОСТУП ПЕРСОНАЛА // ВХОД");
        GUILayout.BeginArea(inner);

        if (saved.Count > 0)
        {
            GUILayout.Label("БЫСТРЫЙ ВХОД (СОХРАНЁННЫЕ ПРОФИЛИ)", MuseumUITheme.HeaderBrass);
            GUILayout.Space(4f);
            int shown = Mathf.Min(saved.Count, 3);
            float btnW = Mathf.Max(180f, inner.width - 36f);
            for (int i = 0; i < shown; i++)
            {
                AccountManager.SavedProfile p = saved[i];
                string roleTag = string.Equals(p.status, "admin", StringComparison.OrdinalIgnoreCase) ? "ADM" : "MOD";
                string shortText = Truncate($"▸ {p.name} [{roleTag}] · {p.email}", 42);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(shortText, dropdownItemStyle, GUILayout.Width(btnW), GUILayout.Height(34f)))
                {
                    AccountManager.SavedProfile captured = p;
                    Defer(() => _ = SwitchProfileAsync(captured));
                }
                if (GUILayout.Button("×", MuseumUITheme.ButtonSmall, GUILayout.Width(30f), GUILayout.Height(34f)))
                {
                    string rem = p.email;
                    Defer(() => AccountManager.RemoveProfile(rem));
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(3f);
            }
            GUILayout.Space(8f);
        }

        GUI.color = Color.white;
        GUI.contentColor = Color.white;
        GUILayout.Label("ЭЛЕКТРОННАЯ ПОЧТА", MuseumUITheme.HeaderBrass);
        loginEmail = GUILayout.TextField(loginEmail, 100, MuseumUITheme.TextFieldDark, GUILayout.Height(36f));
        GUILayout.Space(8f);

        GUI.color = Color.white;
        GUI.contentColor = Color.white;
        GUILayout.Label("ПАРОЛЬ", MuseumUITheme.HeaderBrass);
        GUILayout.BeginHorizontal();
        loginPass = loginShowPass
            ? GUILayout.TextField(loginPass, 100, MuseumUITheme.TextFieldDark, GUILayout.Height(36f))
            : GUILayout.PasswordField(loginPass, '•', 100, MuseumUITheme.TextFieldDark, GUILayout.Height(36f));
        if (GUILayout.Button(loginShowPass ? "СКРЫТЬ" : "ПОКАЗАТЬ", MuseumUITheme.ButtonSmall, GUILayout.Width(86f), GUILayout.Height(36f)))
            loginShowPass = !loginShowPass;
        GUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(loginErr))
        {
            GUILayout.Space(6f);
            GUILayout.Label(loginErr, MuseumUITheme.ErrorLabel);
        }

        GUILayout.Space(14f);
        GUI.enabled = !authBusy;
        if (GUILayout.Button(authBusy ? "ПРОВЕРКА..." : "ВОЙТИ В СИСТЕМУ", MuseumUITheme.PrimaryCtaButton, GUILayout.Height(40f)))
            Defer(() => _ = SubmitLoginAsync());
        GUI.enabled = true;

        GUILayout.Space(8f);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("РЕГИСТРАЦИЯ", MuseumUITheme.ButtonSmall, GUILayout.Height(32f)))
            Defer(() => OpenModal(ModalKind.Register));
        GUILayout.Space(6f);
        if (GUILayout.Button("ЗАБЫЛИ ПАРОЛЬ?", MuseumUITheme.ButtonSmall, GUILayout.Height(32f)))
            Defer(() => OpenModal(ModalKind.Forgot));
        GUILayout.Space(6f);
        if (GUILayout.Button("СЕРВЕР", MuseumUITheme.ButtonSmall, GUILayout.Width(76f), GUILayout.Height(32f)))
            Defer(() => OpenModal(ModalKind.ServerSettings));
        GUILayout.EndHorizontal();

        GUILayout.Space(6f);
        GUILayout.Label("ENDPOINT: " + AppConfig.URL, dropdownEmailStyle);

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
        Rect inner = BeginCenteredModal(w, h, 470f, 470f, "РЕГИСТРАЦИЯ СОТРУДНИКА");
        GUILayout.BeginArea(inner);

        GUILayout.Label("ИМЯ / ФИО", MuseumUITheme.HeaderBrass);
        regName = GUILayout.TextField(regName, 80, MuseumUITheme.TextFieldDark, GUILayout.Height(36f));
        GUILayout.Space(8f);

        GUILayout.Label("ЭЛЕКТРОННАЯ ПОЧТА", MuseumUITheme.HeaderBrass);
        regEmail = GUILayout.TextField(regEmail, 100, MuseumUITheme.TextFieldDark, GUILayout.Height(36f));
        GUILayout.Space(8f);

        GUILayout.Label("ПАРОЛЬ", MuseumUITheme.HeaderBrass);
        GUILayout.BeginHorizontal();
        regPass = regShowPass
            ? GUILayout.TextField(regPass, 100, MuseumUITheme.TextFieldDark, GUILayout.Height(36f))
            : GUILayout.PasswordField(regPass, '•', 100, MuseumUITheme.TextFieldDark, GUILayout.Height(36f));
        if (GUILayout.Button(regShowPass ? "СКРЫТЬ" : "ПОКАЗАТЬ", MuseumUITheme.ButtonSmall, GUILayout.Width(86f), GUILayout.Height(36f)))
            regShowPass = !regShowPass;
        GUILayout.EndHorizontal();
        GUILayout.Space(10f);

        GUILayout.Label("ЗАПРАШИВАЕМАЯ РОЛЬ", MuseumUITheme.HeaderBrass);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("МОДЕРАТОР", !regAsAdmin ? MuseumUITheme.ButtonFilterActive : MuseumUITheme.ButtonSmall, GUILayout.Height(34f)))
            regAsAdmin = false;
        GUILayout.Space(6f);
        if (GUILayout.Button("АДМИНИСТРАТОР", regAsAdmin ? MuseumUITheme.ButtonFilterActive : MuseumUITheme.ButtonSmall, GUILayout.Height(34f)))
            regAsAdmin = true;
        GUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(regErr))
        {
            GUILayout.Space(6f);
            GUILayout.Label(regErr, MuseumUITheme.ErrorLabel);
        }

        GUILayout.Space(14f);
        GUI.enabled = !authBusy;
        if (GUILayout.Button(authBusy ? "ОТПРАВКА..." : "ЗАРЕГИСТРИРОВАТЬСЯ", MuseumUITheme.PrimaryCtaButton, GUILayout.Height(40f)))
            Defer(() => _ = SubmitRegisterAsync());
        GUI.enabled = true;

        GUILayout.Space(8f);
        if (GUILayout.Button("НАЗАД КО ВХОДУ", MuseumUITheme.ButtonSmall, GUILayout.Height(32f)))
            Defer(() => OpenModal(ModalKind.Login));

        GUILayout.EndArea();
    }

    // --- 3. Сброс пароля ---

    void DrawForgotModal(float w, float h)
    {
        Rect inner = BeginCenteredModal(w, h, 450f, 360f, "СБРОС ПАРОЛЯ");
        GUILayout.BeginArea(inner);

        GUILayout.Label("ЭЛЕКТРОННАЯ ПОЧТА", MuseumUITheme.HeaderBrass);
        forgotEmail = GUILayout.TextField(forgotEmail, 100, MuseumUITheme.TextFieldDark, GUILayout.Height(36f));
        GUILayout.Space(10f);

        GUILayout.Label("НОВЫЙ ПАРОЛЬ", MuseumUITheme.HeaderBrass);
        GUILayout.BeginHorizontal();
        forgotPass = forgotShowPass
            ? GUILayout.TextField(forgotPass, 100, MuseumUITheme.TextFieldDark, GUILayout.Height(36f))
            : GUILayout.PasswordField(forgotPass, '•', 100, MuseumUITheme.TextFieldDark, GUILayout.Height(36f));
        if (GUILayout.Button(forgotShowPass ? "СКРЫТЬ" : "ПОКАЗАТЬ", MuseumUITheme.ButtonSmall, GUILayout.Width(86f), GUILayout.Height(36f)))
            forgotShowPass = !forgotShowPass;
        GUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(forgotErr))
        {
            GUILayout.Space(6f);
            GUILayout.Label(forgotErr, MuseumUITheme.ErrorLabel);
        }

        GUILayout.Space(14f);
        GUI.enabled = !authBusy;
        if (GUILayout.Button(authBusy ? "ОТПРАВКА..." : "ОТПРАВИТЬ КОД ПОДТВЕРЖДЕНИЯ", MuseumUITheme.PrimaryCtaButton, GUILayout.Height(40f)))
            Defer(() => _ = SubmitForgotAsync());
        GUI.enabled = true;

        GUILayout.Space(8f);
        if (GUILayout.Button("НАЗАД КО ВХОДУ", MuseumUITheme.ButtonSmall, GUILayout.Height(32f)))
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
        codeInput = GUILayout.TextField(codeInput, 12, MuseumUITheme.TextFieldDark, GUILayout.Height(38f));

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
            GUILayout.Label($"Повторная отправка через {(int)left.TotalMinutes:D2}:{left.Seconds:D2}", MuseumUITheme.SmallCream);
        }
        else
        {
            GUI.enabled = !authBusy;
            if (GUILayout.Button("ОТПРАВИТЬ КОД ПОВТОРНО", MuseumUITheme.ButtonSmall, GUILayout.Height(32f)))
                Defer(() => _ = ResendCodeAsync());
            GUI.enabled = true;
        }

        GUILayout.Space(14f);
        GUI.enabled = !authBusy;
        if (GUILayout.Button(authBusy ? "ПРОВЕРКА..." : "ПОДТВЕРДИТЬ", MuseumUITheme.PrimaryCtaButton, GUILayout.Height(40f)))
            Defer(() => _ = SubmitCodeAsync());
        GUI.enabled = true;

        GUILayout.Space(6f);
        if (GUILayout.Button("ОТМЕНА", MuseumUITheme.ButtonSmall, GUILayout.Height(32f)))
            Defer(() => CloseModal(false));

        GUILayout.EndArea();
    }

    // --- 5. Кабинет модератора ---

    void DrawModerCabinetModal(float w, float h)
    {
        float mw = Mathf.Clamp(w * 0.66f, 640f, 880f);
        float mh = Mathf.Clamp(h * 0.74f, 460f, 660f);
        Rect inner = BeginCenteredModal(w, h, mw, mh, "КАБИНЕТ МОДЕРАТОРА // КЛЮЧИ ДОСТУПА");

        GUILayout.BeginArea(inner);
        GUILayout.BeginHorizontal();

        GUILayout.BeginVertical(GUILayout.Width(240f));
        User u = GetUserData.UserData;
        GUILayout.Label("ПРОФИЛЬ", MuseumUITheme.HeaderBrass);
        GUILayout.Space(4f);
        GUILayout.Label(u != null ? u.name : "", MuseumUITheme.BodyCream);
        GUILayout.Label(u != null ? u.email : "", dropdownEmailStyle);
        GUILayout.Label("Роль: Модератор", MuseumUITheme.SmallCream);
        GUILayout.Space(14f);

        if (GUILayout.Button("ЗАПРОСИТЬ ПРАВА АДМИНА", MuseumUITheme.ButtonSmall, GUILayout.Height(34f)))
            Defer(() => _ = SendModerAdminUpgradeAsync());
        GUILayout.Space(6f);
        if (GUILayout.Button("ОБНОВИТЬ КЛЮЧИ", MuseumUITheme.ButtonSmall, GUILayout.Height(34f)))
            Defer(() => _ = LoadModerCabinetAsync());
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("ВЫЙТИ В ГОСТЯ", MuseumUITheme.ButtonDanger, GUILayout.Height(36f)))
            Defer(SwitchToGuest);
        GUILayout.EndVertical();

        GUILayout.Space(18f);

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
                    Color prev = GUI.contentColor;
                    GUI.contentColor = MuseumUITheme.AccentOk;
                    GUILayout.Label("✓  " + disp + "   [ВЫДАН]", MuseumUITheme.BodyCream);
                    GUI.contentColor = prev;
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
            ? $"ОТПРАВИТЬ ЗАЯВКУ ({moderSelectedToRequest.Count})"
            : "ВЫБЕРИТЕ КЛЮЧИ ДЛЯ ЗАПРОСА";
        if (GUILayout.Button(sendLabel, MuseumUITheme.PrimaryCtaButton, GUILayout.Height(40f)))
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
        Rect inner = BeginCenteredModal(w, h, mw, mh, "КАБИНЕТ АДМИНИСТРАТОРА // УПРАВЛЕНИЕ");

        GUILayout.BeginArea(inner);

        GUILayout.BeginHorizontal();
        AdminTabButton($"МОДЕРАТОРЫ ({adminModers.Length})", AdminTab.Moderators);
        GUILayout.Space(6f);
        AdminTabButton(adminMail.Length > 0 ? $"ЗАЯВКИ ({adminMail.Length})" : "ЗАЯВКИ", AdminTab.Mail);
        GUILayout.Space(6f);
        AdminTabButton("СТАРТОВЫЙ ЗАЛ И СЕРВЕР", AdminTab.MuseumSettings);
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("ОБНОВИТЬ", MuseumUITheme.ButtonSmall, GUILayout.Width(96f), GUILayout.Height(34f)))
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

        GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
        if (selectedModerIdx >= 0 && selectedModerIdx < adminModers.Length)
        {
            ModerInfoForAdmin m = adminModers[selectedModerIdx];
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label(m.name.ToUpperInvariant(), MuseumUITheme.TitleGold);
            GUILayout.Label(m.email, dropdownEmailStyle);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            GUIStyle banSt = m.is_blocked ? MuseumUITheme.ButtonBronze : MuseumUITheme.ButtonDanger;
            if (GUILayout.Button(m.is_blocked ? "РАЗБАНИТЬ" : "ЗАБАНИТЬ", banSt, GUILayout.Width(120f), GUILayout.Height(36f)))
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
            if (GUILayout.Button("СОХРАНИТЬ ИЗМЕНЕНИЯ КЛЮЧЕЙ", MuseumUITheme.PrimaryCtaButton, GUILayout.Height(40f)))
                Defer(() => _ = SaveModerKeysAsync());
            GUI.enabled = true;
        }
        else
        {
            GUILayout.Label("Выберите модератора в списке слева.", MuseumUITheme.SmallCream);
        }
        GUILayout.EndVertical();

        GUILayout.Space(14f);

        GUILayout.BeginVertical(GUILayout.Width(210f));
        User u = GetUserData.UserData;
        GUILayout.Label("АДМИНИСТРАТОР", MuseumUITheme.HeaderBrass);
        GUILayout.Space(4f);
        GUILayout.Label(u != null ? u.name : "", MuseumUITheme.BodyCream);
        GUILayout.Label(u != null ? u.email : "", dropdownEmailStyle);
        GUILayout.Space(12f);
        GUILayout.Label("СТАРТОВЫЙ ЗАЛ", MuseumUITheme.HeaderBrass);
        GUILayout.Label(ContentStore.StartRoomId, MuseumUITheme.BodyCream);
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("ВЫЙТИ В ГОСТЯ", MuseumUITheme.ButtonDanger, GUILayout.Height(36f)))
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
                string typeRus = FormatMailType(m.type);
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
            GUILayout.Label($"{msg.name} ({msg.email})", MuseumUITheme.TitleGold);
            GUILayout.Label($"ТИП: {FormatMailType(msg.type)}  //  {msg.created_at.ToLocalTime():dd.MM.yyyy HH:mm}", dropdownEmailStyle);
            GUILayout.Space(10f);
            if (!string.IsNullOrEmpty(msg.message))
                GUILayout.Label(msg.message, MuseumUITheme.BodyCream);

            if (msg.need_permissions != null && msg.need_permissions.Length > 0)
            {
                GUILayout.Space(8f);
                GUILayout.Label("ЗАПРОШЕННЫЕ КЛЮЧИ", MuseumUITheme.HeaderBrass);
                foreach (string k in msg.need_permissions)
                    GUILayout.Label("  • " + Session.FormatKeyDisplayName(k), MuseumUITheme.BodyCream);
            }

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("✓ ОДОБРИТЬ", MuseumUITheme.PrimaryCtaButton, GUILayout.Height(40f)))
                Defer(() => _ = HandleMailDecisionAsync(true));
            GUILayout.Space(10f);
            if (GUILayout.Button("✕ ОТКЛОНИТЬ", MuseumUITheme.ButtonDanger, GUILayout.Height(40f)))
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

    static string FormatMailType(string rawType)
    {
        switch ((rawType ?? "").Trim().ToLowerInvariant())
        {
            case "permission":
            case "permissions":
                return "Ключи";
            case "status":
            case "registration":
                return "Регистрация";
            case "update_status":
                return "Права админа";
            default:
                return string.IsNullOrWhiteSpace(rawType) ? "Заявка" : rawType;
        }
    }

    void DrawAdminMuseumSettingsTab()
    {
        GUILayout.BeginHorizontal();

        GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
        GUILayout.Label("СТАРТОВАЯ КОМНАТА МУЗЕЯ («ГЛАВНЫЙ ХОЛЛ»)", MuseumUITheme.HeaderBrass);
        GUILayout.Label("Любую комнату можно назначить стартовой — в неё попадают все посетители при запуске (кнопка также доступна в «Инструменты → Комнаты»).", MuseumUITheme.SmallCream);
        GUILayout.Space(8f);

        adminRoomsScroll = GUILayout.BeginScrollView(adminRoomsScroll, GUILayout.ExpandHeight(true));
        foreach (RoomInfo r in cachedRooms)
        {
            bool isStart = string.Equals(r.id, ContentStore.StartRoomId, StringComparison.OrdinalIgnoreCase);
            GUILayout.BeginHorizontal();
            Color prev = GUI.contentColor;
            GUI.contentColor = isStart ? MuseumUITheme.NasaRed : MuseumUITheme.InkBlack;
            GUILayout.Label((isStart ? "★  " : "    ") + r.title + $"  [{r.id}]", MuseumUITheme.BodyCream, GUILayout.ExpandWidth(true));
            GUI.contentColor = prev;

            GUI.enabled = !isStart;
            if (GUILayout.Button(isStart ? "★ СТАРТОВАЯ" : "СДЕЛАТЬ СТАРТОВОЙ", isStart ? MuseumUITheme.ButtonFilterActive : MuseumUITheme.ButtonSmall, GUILayout.Width(168f), GUILayout.Height(32f)))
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

        GUILayout.BeginVertical(GUILayout.Width(320f));
        DrawServerConfigControls();
        GUILayout.EndVertical();

        GUILayout.EndHorizontal();
    }

    // --- 7. Отдельное окно «Настройки сервера» ---

    void DrawServerSettingsModal(float w, float h)
    {
        Rect inner = BeginCenteredModal(w, h, 480f, 320f, "ПОДКЛЮЧЕНИЕ К СЕРВЕРУ");
        GUILayout.BeginArea(inner);
        DrawServerConfigControls();
        GUILayout.EndArea();
    }

    void DrawServerConfigControls()
    {
        GUILayout.Label("АДРЕС СЕРВЕРА (server_config.txt)", MuseumUITheme.HeaderBrass);
        GUILayout.Label("Внешний файл рядом с .exe — перенос на другой сервер не требует пересборки Unity.", MuseumUITheme.SmallCream);
        GUILayout.Space(8f);
        serverUrlInput = GUILayout.TextField(serverUrlInput, 180, MuseumUITheme.TextFieldDark, GUILayout.Height(36f));
        GUILayout.Space(8f);

        GUILayout.BeginHorizontal();
        GUI.enabled = !serverTesting;
        if (GUILayout.Button("ПРОВЕРИТЬ", MuseumUITheme.ButtonSmall, GUILayout.Height(36f)))
            Defer(() => _ = TestServerUrlAsync(serverUrlInput));
        GUILayout.Space(6f);
        if (GUILayout.Button("СОХРАНИТЬ", MuseumUITheme.PrimaryCtaButton, GUILayout.Height(36f)))
            Defer(() => _ = ApplyServerUrlAsync(serverUrlInput));
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(serverStatusMsg))
        {
            GUILayout.Space(8f);
            GUILayout.Label(serverStatusMsg, MuseumUITheme.BodyCream);
        }

        GUILayout.Space(8f);
        GUILayout.Label("FILE: " + AppConfig.ActiveConfigPath, dropdownEmailStyle);
    }

    static string ShortRole()
    {
        if (Session.IsAdmin) return "АДМИН";
        if (Session.IsModerator) return "МОДЕР";
        return "ГОСТЬ";
    }

    static string Truncate(string s, int maxLen)
    {
        if (string.IsNullOrEmpty(s) || s.Length <= maxLen) return s ?? "";
        return s.Substring(0, maxLen - 1) + "…";
    }
}
