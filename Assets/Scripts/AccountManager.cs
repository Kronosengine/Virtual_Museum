using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;

// Быстрое переключение между несколькими профилями (как во ВКонтакте):
// Хранит список сохранённых аккаунтов (токен, имя, почта, роль) в persistentDataPath/saved_accounts.json.
// Позволяет в 1 клик переключаться между Администратором, несколькими Модераторами и режимом Гостя.
public static class AccountManager
{
    [Serializable]
    public class SavedProfile
    {
        public string email;
        public string name;
        public string status;   // "admin" | "moderator"
        public string token;
    }

    [Serializable]
    class ProfileStoreFile
    {
        public string activeEmail;
        public List<SavedProfile> profiles = new List<SavedProfile>();
    }

    public static event Action AccountChanged;

    private static List<SavedProfile> profiles;
    private static bool loaded;

    static string StorePath => Path.Combine(Application.persistentDataPath, "saved_accounts.json");

    public static IReadOnlyList<SavedProfile> Profiles
    {
        get
        {
            EnsureLoaded();
            return profiles;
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
                        if (p != null && !string.IsNullOrWhiteSpace(p.email) && !string.IsNullOrWhiteSpace(p.token))
                            profiles.Add(p);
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

        SavedProfile existing = FindByEmail(u.email);
        if (existing != null)
        {
            existing.name = u.name;
            existing.status = u.status;
            existing.token = u.token;
        }
        else
        {
            profiles.Add(new SavedProfile
            {
                email = u.email,
                name = u.name,
                status = u.status,
                token = u.token
            });
        }
        SaveToDisk();
        AccountChanged?.Invoke();
    }

    public static SavedProfile FindByEmail(string email)
    {
        EnsureLoaded();
        if (string.IsNullOrWhiteSpace(email)) return null;
        for (int i = 0; i < profiles.Count; i++)
            if (string.Equals(profiles[i].email, email, StringComparison.OrdinalIgnoreCase))
                return profiles[i];
        return null;
    }

    public static async Task<bool> SwitchToProfileAsync(SavedProfile profile)
    {
        if (profile == null || string.IsNullOrWhiteSpace(profile.token)) return false;
        EnsureLoaded();

        GetUserData.UserData = new User
        {
            email = profile.email,
            name = profile.name,
            status = profile.status,
            token = profile.token
        };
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
        bool wasActive = GetUserData.UserData != null &&
            string.Equals(GetUserData.UserData.email, email, StringComparison.OrdinalIgnoreCase);

        profiles.RemoveAll(p => string.Equals(p.email, email, StringComparison.OrdinalIgnoreCase));
        if (wasActive)
            SwitchToGuest();
        else
            SaveToDisk();

        AccountChanged?.Invoke();
    }
}
