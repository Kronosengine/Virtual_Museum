using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

// Авторизация и права редактирования комнат на основе серверного аккаунта и ключей.
// - admin: полный доступ ко всем комнатам, созданию и удалению комнат.
// - moderator: доступ к редактированию только тех комнат, на которые выданы ключи на сервере (POST /getPermissions).
// - гость: только просмотр.
public static class Session
{
    private static readonly HashSet<string> grantedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> normalizedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    // Синонимы ID и русских названий корпусов КГУ, чтобы ключ с сервера (на русском или латинице)
    // всегда однозначно сопоставлялся с комнатой.
    private static readonly string[][] RoomAliasGroups =
    {
        new[] { "hall", "главныйхолл", "холл", "главныйзал", "зал" },
        new[] { "iuef", "иуэф" },
        new[] { "ivitsh", "ивитш", "витш" },
        new[] { "iki", "ики" },
        new[] { "iptd", "иптд" },
        new[] { "ipp", "ипп" },
        new[] { "uin", "yin", "yuin", "юин" },
        new[] { "ifmen", "ифмен" },
        new[] { "ignist", "игнист" }
    };

    public static bool IsLoggedIn
    {
        get { return Data.IsInAccount && GetUserData.UserData != null; }
    }

    public static bool IsAdmin
    {
        get { return IsLoggedIn && string.Equals(GetUserData.UserData.status, "admin", StringComparison.OrdinalIgnoreCase); }
    }

    public static bool IsModerator
    {
        get { return IsLoggedIn && string.Equals(GetUserData.UserData.status, "moderator", StringComparison.OrdinalIgnoreCase); }
    }

    public static bool IsManager
    {
        get { return IsAdmin || IsModerator; }
    }

    public static bool PermissionsLoaded { get; private set; }

    public static IReadOnlyCollection<string> Permissions
    {
        get { return grantedKeys; }
    }

    public static string RoleLabel
    {
        get
        {
            if (IsAdmin) return "Администратор";
            if (IsModerator) return "Модератор";
            return "Гость";
        }
    }

    public static void SetPermissions(IEnumerable<string> keys)
    {
        grantedKeys.Clear();
        normalizedKeys.Clear();
        if (keys != null)
        {
            foreach (string raw in keys)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string trimmed = raw.Trim();
                grantedKeys.Add(trimmed);
                string norm = NormalizeKey(trimmed);
                if (!string.IsNullOrEmpty(norm)) normalizedKeys.Add(norm);
            }
        }
        PermissionsLoaded = true;
    }

    // Запрашивает актуальные ключи модератора с сервера (POST /getPermissions).
    public static async Task<bool> RefreshPermissionsAsync()
    {
        if (!IsLoggedIn)
        {
            Clear();
            return false;
        }

        if (IsAdmin)
        {
            PermissionsLoaded = true;
            return true;
        }

        if (!IsModerator)
        {
            Clear();
            return false;
        }

        try
        {
            TokenData tokenData = new TokenData();
            if (string.IsNullOrEmpty(tokenData.token)) return false;

            PermissionsResponse resp = await GetResponse.FullResponse<TokenData, PermissionsResponse>("getPermissions", tokenData);
            if (resp != null && resp.ok)
            {
                SetPermissions(resp.permission);
                return true;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("Не удалось получить ключи доступа с сервера: " + e.Message);
        }
        return false;
    }

    public static bool HasKey(string key)
    {
        if (IsAdmin) return true;
        if (!IsModerator || string.IsNullOrWhiteSpace(key)) return false;
        string norm = NormalizeKey(key);
        return normalizedKeys.Contains(norm) || HasWildcardKey();
    }

    public static bool CanCreateRooms()
    {
        return IsAdmin || HasKey("create_room") || HasKey("rooms");
    }

    public static bool CanDeleteRoom(string roomId, string roomTitle = null)
    {
        return IsAdmin;
    }

    // Проверяет, имеет ли текущий пользователь право редактировать указанную комнату.
    public static bool CanEditRoom(string roomId, string roomTitle = null)
    {
        if (IsAdmin) return true;
        if (!IsModerator) return false;
        if (HasWildcardKey()) return true;
        if (normalizedKeys.Count == 0) return false;

        HashSet<string> roomTokens = BuildRoomTokens(roomId, roomTitle);
        foreach (string key in normalizedKeys)
        {
            if (roomTokens.Contains(key)) return true;
        }
        return false;
    }

    public static string GetRoomAccessDeniedMessage(string roomTitle)
    {
        string name = string.IsNullOrEmpty(roomTitle) ? "этой комнате" : "комнате «" + roomTitle + "»";
        return "Нет ключа доступа к " + name + ". Запросите ключ в личном кабинете.";
    }

    public static void Clear()
    {
        grantedKeys.Clear();
        normalizedKeys.Clear();
        PermissionsLoaded = false;
    }

    // Оставлено для обратной совместимости
    public static bool Login(string password)
    {
        return IsManager;
    }

    public static void Logout()
    {
        Clear();
    }

    static bool HasWildcardKey()
    {
        return normalizedKeys.Contains("*")
            || normalizedKeys.Contains("all")
            || normalizedKeys.Contains("все")
            || normalizedKeys.Contains("всекомнаты");
    }

    static HashSet<string> BuildRoomTokens(string roomId, string roomTitle)
    {
        HashSet<string> tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        AddTokenAndAliases(tokens, roomId);
        AddTokenAndAliases(tokens, roomTitle);
        return tokens;
    }

    static void AddTokenAndAliases(HashSet<string> tokens, string raw)
    {
        string norm = NormalizeKey(raw);
        if (string.IsNullOrEmpty(norm)) return;
        tokens.Add(norm);

        foreach (string[] group in RoomAliasGroups)
        {
            bool match = false;
            foreach (string alias in group)
            {
                if (string.Equals(alias, norm, StringComparison.OrdinalIgnoreCase))
                {
                    match = true;
                    break;
                }
            }
            if (match)
            {
                foreach (string alias in group) tokens.Add(alias);
            }
        }
    }

    static string NormalizeKey(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        string s = raw.Trim().ToLowerInvariant().Replace('\\', '/');
        if (s == "*") return "*";

        if (s.StartsWith("files/")) s = s.Substring(6);
        if (s.StartsWith("rooms/")) s = s.Substring(6);
        if (s.EndsWith(".json")) s = s.Substring(0, s.Length - 5);
        if (s.StartsWith("room_")) s = s.Substring(5);
        if (s.StartsWith("key_")) s = s.Substring(4);
        if (s.StartsWith("комната ")) s = s.Substring(8);

        StringBuilder sb = new StringBuilder(s.Length);
        foreach (char ch in s)
        {
            char c = ch == 'ё' ? 'е' : ch;
            if (char.IsLetterOrDigit(c) || c == '*') sb.Append(c);
        }
        return sb.ToString();
    }
}
