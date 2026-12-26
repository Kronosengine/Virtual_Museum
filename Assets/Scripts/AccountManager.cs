using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;

// Быстрое переключение между несколькими профилями (как во ВКонтакте):
// Хранит список сохранённых аккаунтов (привязанных к конкретному адресу сервера serverUrl!)
// в persistentDataPath/saved_accounts.json.
// При каждом переключении ОБЯЗАТЕЛЬНО проверяет токен и актуальную роль на текущем сервере (POST /verifySession),
// поэтому локальный/чужой/заблокированный/подделанный аккаунт никогда не сможет войти на другой сервер.
public static class AccountManager
{
    [Serializable]
    public class SavedProfile
    {
        public string email;
        public string name;
        public string status;     // "admin" | "moderator"
        public string token;
        public string serverUrl;  // к какому именно серверу (AppConfig.URL) привязан этот профиль
    }

    [Serializable]
    class ProfileStoreFile
    {
        public string activeEmail;
        public List<SavedProfile> profiles = new List<SavedProfile>();
    }

    class VerifySessionResponse
    {
        public bool ok;
        public string res;
    }

    class VerifySessionOkResponse
    {
        public bool ok;
        public User res;
    }

    public static event Action AccountChanged;
    public static string LastError { get; private set; } = "";

    private static List<SavedProfile> profiles;
    private static bool loaded;

    static string StorePath => Path.Combine(Application.persistentDataPath, "saved_accounts.json");

    static string CurrentServerKey()
    {
        return (AppConfig.URL ?? "").Trim().TrimEnd('/').ToLowerInvariant();
    }

    static string NormalizeServer(string url)
    {
        return (url ?? "").Trim().TrimEnd('/').ToLowerInvariant();
    }

    // Возвращает ТОЛЬКО профили, привязанные к текущему серверу AppConfig.URL.
    // Профили от других серверов (или старые записи без serverUrl) никогда не показываются.
    public static IReadOnlyList<SavedProfile> Profiles
    {
        get
        {
            EnsureLoaded();
            string curSrv = CurrentServerKey();
            List<SavedProfile> filtered = new List<SavedProfile>();
            for (int i = 0; i < profiles.Count; i++)
            {
                SavedProfile p = profiles[i];
                if (p == null || string.IsNullOrWhiteSpace(p.serverUrl)) continue;
                if (string.Equals(NormalizeServer(p.serverUrl), curSrv, StringComparison.OrdinalIgnoreCase))
                    filtered.Add(p);
            }
            return filtered;
        }
    }

    static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;
        profiles = new List<SavedProfile>();
        try
        {
            if (File.Exists(StorePath))
            {
                string raw = File.ReadAllText(StorePath, Encoding.UTF8);
                ProfileStoreFile file = JsonConvert.DeserializeObject<ProfileStoreFile>(raw);
                if (file != null && file.profiles != null)
                {
                    foreach (SavedProfile p in file.profiles)
                    {
                        // Игнорируем старые/битые записи без serverUrl, чтобы не утекли между серверами
                        if (p != null
                            && !string.IsNullOrWhiteSpace(p.email)
                            && !string.IsNullOrWhiteSpace(p.token)
                            && !string.IsNullOrWhiteSpace(p.serverUrl))
                        {
                            p.serverUrl = NormalizeServer(p.serverUrl);
                            profiles.Add(p);
                        }
                    }
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[AccountManager] Ошибка чтения saved_accounts.json: " + e.Message);
        }
    }

    static void SaveToDisk()
    {
        EnsureLoaded();
        try
        {
            ProfileStoreFile file = new ProfileStoreFile
            {
                activeEmail = GetUserData.UserData != null ? GetUserData.UserData.email : "",
                profiles = profiles
            };
            string dir = Path.GetDirectoryName(StorePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(StorePath, JsonConvert.SerializeObject(file, Formatting.Indented), new UTF8Encoding(false));
        }
        catch (Exception e)
        {
            Debug.LogWarning("[AccountManager] Ошибка сохранения saved_accounts.json: " + e.Message);
        }
    }

    public static void RememberCurrentUser()
    {
        EnsureLoaded();
        User u = GetUserData.UserData;
        if (u == null || string.IsNullOrWhiteSpace(u.email) || string.IsNullOrWhiteSpace(u.token)) return;

        string curSrv = CurrentServerKey();
        if (string.IsNullOrEmpty(curSrv)) return;

        SavedProfile existing = FindByEmail(u.email, curSrv);
        if (existing != null)
        {
            existing.name = u.name;
            existing.status = u.status;
            existing.token = u.token;
            existing.serverUrl = curSrv;
        }
        else
        {
            profiles.Add(new SavedProfile
            {
                email = u.email,
                name = u.name,
                status = u.status,
                token = u.token,
                serverUrl = curSrv
            });
        }
        SaveToDisk();
        AccountChanged?.Invoke();
    }

    public static SavedProfile FindByEmail(string email, string serverUrl = null)
    {
        EnsureLoaded();
        if (string.IsNullOrWhiteSpace(email)) return null;
        string srv = string.IsNullOrEmpty(serverUrl) ? CurrentServerKey() : NormalizeServer(serverUrl);
        for (int i = 0; i < profiles.Count; i++)
        {
            if (string.Equals(profiles[i].email, email, StringComparison.OrdinalIgnoreCase)
                && string.Equals(NormalizeServer(profiles[i].serverUrl), srv, StringComparison.OrdinalIgnoreCase))
                return profiles[i];
        }
        return null;
    }

    public static async Task<bool> SwitchToProfileAsync(SavedProfile profile)
    {
        LastError = "";
        if (profile == null || string.IsNullOrWhiteSpace(profile.token))
        {
            LastError = "Профиль повреждён — войдите заново.";
            return false;
        }
        EnsureLoaded();

        string curSrv = CurrentServerKey();
        if (!string.Equals(NormalizeServer(profile.serverUrl), curSrv, StringComparison.OrdinalIgnoreCase))
        {
            LastError = "Этот профиль относится к другому серверу. Войдите по почте и паролю.";
            return false;
        }

        // Обязательная серверная проверка токена, блокировки и актуальной роли (POST /verifySession)
        User verifiedUser = null;
        using (ServerLoadingUI.Track("Проверка сессии на сервере..."))
        {
            try
            {
                string body = JsonConvert.SerializeObject(new { token = profile.token });
                using (StringContent content = new StringContent(body, Encoding.UTF8, "application/json"))
                using (HttpResponseMessage resp = await AppConfig.Http.PostAsync($"{AppConfig.URL}/verifySession", content))
                {
                    if (resp.StatusCode == HttpStatusCode.NotFound)
                    {
                        LastError = "Сервер не поддерживает быструю проверку сессии — войдите по почте и паролю.";
                        return false;
                    }

                    string raw = await resp.Content.ReadAsStringAsync();
                    if (!resp.IsSuccessStatusCode)
                    {
                        LastError = $"Сервер отклонил сессию (HTTP {(int)resp.StatusCode}). Войдите заново.";
                        return false;
                    }

                    // Сначала пробуем прочитать ok=true с объектом User, иначе — строку ошибки
                    VerifySessionOkResponse okParsed = null;
                    try { okParsed = JsonConvert.DeserializeObject<VerifySessionOkResponse>(raw); } catch { }

                    if (okParsed != null && okParsed.ok && okParsed.res != null && !string.IsNullOrWhiteSpace(okParsed.res.email))
                    {
                        verifiedUser = okParsed.res;
                        if (string.IsNullOrWhiteSpace(verifiedUser.token))
                            verifiedUser.token = profile.token;
                    }
                    else
                    {
                        VerifySessionResponse errParsed = null;
                        try { errParsed = JsonConvert.DeserializeObject<VerifySessionResponse>(raw); } catch { }
                        LastError = (errParsed != null && !string.IsNullOrEmpty(errParsed.res))
                            ? errParsed.res
                            : "Сессия недействительна на этом сервере. Войдите заново.";
                        return false;
                    }
                }
            }
            catch (Exception e)
            {
                LastError = "Сервер недоступен — не удалось подтвердить сессию (" + e.Message + ").";
                return false;
            }
        }

        // Берём имя и роль ТОЛЬКО из ответа сервера (подделать status в saved_accounts.json невозможно!)
        profile.name = verifiedUser.name;
        profile.email = verifiedUser.email;
        profile.status = verifiedUser.status;
        profile.token = verifiedUser.token;

        GetUserData.UserData = verifiedUser;
        Data.IsInAccount = true;

        await Session.RefreshPermissionsAsync();
        RoomEditor.Instance?.OnAccountLogin();
        SaveToDisk();
        AccountChanged?.Invoke();
        return true;
    }

    public static void SwitchToGuest()
    {
        EnsureLoaded();
        GetUserData.UserData = null;
        Data.IsInAccount = false;
        Session.Clear();
        RoomEditor.Instance?.OnAccountLogout();
        SaveToDisk();
        AccountChanged?.Invoke();
    }

    public static void RemoveProfile(string email)
    {
        EnsureLoaded();
        string curSrv = CurrentServerKey();
        bool wasActive = GetUserData.UserData != null &&
            string.Equals(GetUserData.UserData.email, email, StringComparison.OrdinalIgnoreCase);

        profiles.RemoveAll(p =>
            string.Equals(p.email, email, StringComparison.OrdinalIgnoreCase)
            && string.Equals(NormalizeServer(p.serverUrl), curSrv, StringComparison.OrdinalIgnoreCase));
        if (wasActive)
            SwitchToGuest();
        else
            SaveToDisk();

        AccountChanged?.Invoke();
    }
}
