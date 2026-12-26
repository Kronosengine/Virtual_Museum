using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

// Авторизация и права редактирования комнат на основе серверного аккаунта и ключей.
// - admin: модератор с привилегиями управления ключами и создания/удаления/назначения стартовых комнат (+ полный доступ ко всем залам).
// - moderator: редактирование только тех комнат, на которые администратор выдал ключи доступа (POST /getPermissions). Создавать и удалять комнаты не может.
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
        new[] { "uin", "yin", "yuin", "юин", "уин" },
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
                if (IsDeprecatedRoomAdminKey(trimmed)) continue;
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
            // Новый модератор без строки в таблице moderators получает ok:false — трактуем как 0 выданных ключей
            SetPermissions(Array.Empty<string>());
            return false;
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

    // Устаревшие ключи CREATE_ROOMS / DELETE_ROOMS: создание и удаление комнат —
    // исключительная привилегия администратора, чтобы исключить конфликт прав.
    public static bool IsDeprecatedRoomAdminKey(string rawKey)
    {
        if (string.IsNullOrWhiteSpace(rawKey)) return false;
        string u = rawKey.Trim().ToUpperInvariant();
        return u == "CREATE_ROOMS" || u == "DELETE_ROOMS" || u == "CREATE_ROOM" || u == "DELETE_ROOM";
    }

    public static bool CanCreateRooms()
    {
        return IsAdmin;
    }

    public static bool CanDeleteRoom(string roomId, string roomTitle = null)
    {
        return IsAdmin;
    }

    // Гарантирует наличие обязательных ключей (например EDIT_ROOM_HALL для Главного холла),
    // даже если на сервере в таблице keys их ещё не добавили.
    // Дубликаты и устаревшие ключи CREATE_ROOMS / DELETE_ROOMS исключаются.
    public static string[] EnsureMandatoryKeys(string[] serverKeys)
    {
        List<string> list = new List<string>();
        if (serverKeys != null)
        {
            foreach (string k in serverKeys)
            {
                if (string.IsNullOrWhiteSpace(k)) continue;
                string trimmed = k.Trim();
                if (IsDeprecatedRoomAdminKey(trimmed)) continue;
                if (!ContainsKeyIgnoreCase(list, trimmed))
                    list.Add(trimmed);
            }
        }

        if (!ContainsKeyIgnoreCase(list, "EDIT_ROOM_HALL"))
        {
            list.Insert(0, "EDIT_ROOM_HALL");
        }

        return list.ToArray();
    }

    static bool ContainsKeyIgnoreCase(List<string> list, string key)
    {
        for (int i = 0; i < list.Count; i++)
            if (string.Equals(list[i], key, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    // Человекочитаемое русское название ключа для отображения в ЛК модератора и админа
    // (при этом в запросы на сервер отправляется исходный строковый ключ).
    public static string FormatKeyDisplayName(string rawKey)
    {
        if (string.IsNullOrWhiteSpace(rawKey)) return "";
        string upper = rawKey.Trim().ToUpperInvariant();
        switch (upper)
        {
            case "EDIT_ROOM_IVITSH": return "Редактирование: ИВИТШ";
            case "EDIT_ROOM_IFMEN": return "Редактирование: ИФМЕН";
            case "EDIT_ROOM_UIN":
            case "EDIT_ROOM_YIN": return "Редактирование: ЮИН";
            case "EDIT_ROOM_IUEF": return "Редактирование: ИУЭФ";
            case "EDIT_ROOM_IGNIST": return "Редактирование: ИГНИСТ";
            case "EDIT_ROOM_IKI": return "Редактирование: ИКИ";
            case "EDIT_ROOM_IPTD": return "Редактирование: ИПТД";
            case "EDIT_ROOM_IPP": return "Редактирование: ИПП";
            case "EDIT_ROOM_HALL": return "Редактирование: Главный холл";
        }
        if (upper.StartsWith("EDIT_ROOM_"))
        {
            string suffix = rawKey.Trim().Substring(10);
            foreach (RoomInfo r in ContentStore.ListRooms())
            {
                if (r == null) continue;
                if (string.Equals(r.id, suffix, StringComparison.OrdinalIgnoreCase)
                    || MatchesRoomAlias(suffix, r.id, r.title))
                {
                    if (!string.IsNullOrWhiteSpace(r.title))
                        return "Редактирование: " + r.title;
                }
            }
            return "Редактирование: " + suffix;
        }
        return rawKey.Trim();
    }

    // Проверяет, соответствует ли запрос портала (например "ivitsh", "uin", "ифмен")
    // указанной комнате по её id, названию или имени файла .glb-модели (например room_8 -> "ивитш" / ivitsh.glb).
    public static bool MatchesRoomAlias(string query, string roomId, string roomTitle, string roomModel = null)
    {
        if (string.IsNullOrWhiteSpace(query)) return false;
        HashSet<string> queryTokens = BuildRoomTokens(query, null);
        if (queryTokens.Count == 0) return false;

        HashSet<string> roomTokens = BuildRoomTokens(roomId, roomTitle);
        if (!string.IsNullOrEmpty(roomModel))
        {
            string modelName = System.IO.Path.GetFileNameWithoutExtension(roomModel.Replace('\\', '/'));
            AddTokenAndAliases(roomTokens, modelName);
        }

        foreach (string qt in queryTokens)
        {
            if (roomTokens.Contains(qt)) return true;
        }
        return false;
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
        if (s.StartsWith("edit_room_")) s = s.Substring(10);
        else if (s.StartsWith("edit_")) s = s.Substring(5);
        else if (s.StartsWith("key_")) s = s.Substring(4);
        else if (s.StartsWith("access_")) s = s.Substring(7);
        else if (s.StartsWith("комната ")) s = s.Substring(8);
        if (s.StartsWith("room_")) s = s.Substring(5);

        StringBuilder sb = new StringBuilder(s.Length);
        foreach (char ch in s)
        {
            char c = ch == 'ё' ? 'е' : ch;
            if (char.IsLetterOrDigit(c) || c == '*') sb.Append(c);
        }
        return sb.ToString();
    }
}
