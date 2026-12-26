using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;

// Единое место, откуда игра берёт и куда кладёт контент (комнаты, тексты, картинки).
//
// JSON комнат живут на сервере (GET /getJSONs, POST /getJSON, /uploadJSONs, /deleteJSON).
// В папке контента лежат только их локальные копии (Content/Rooms/<id>.json):
//   - при старте и при открытии каталога копии синхронизируются с сервером (SyncRooms);
//   - при загрузке комнаты её JSON проверяется на сервере и при изменениях скачивается заново (RefreshRoom);
//   - при сохранении JSON пишется локально и сразу уходит на сервер (SaveRoom).
// Если сервер недоступен, игра работает с локальными копиями, а несохранённые на сервере правки
// помечаются файлом <id>.pending и отправляются при следующей синхронизации.
//
// Остальные файлы (картинки, тексты) читаются как раньше: сначала папка контента, потом StreamingAssets.
//
// Папка контента на Windows: C:\Users\<имя>\AppData\LocalLow\<Company>\<Product>\Content
// (в Unity: меню Museum -> Открыть папку контента)
public static class ContentStore
{
    class JsonItem
    {
        public string path;   // "files/hall.json"
        public string hash;   // sha1 содержимого
    }

    class JsonListResponse
    {
        public bool ok;
        public List<JsonItem> items;
    }

    class MuseumConfigPayload
    {
        public bool ok;
        public string startRoomId;
    }

    static readonly HttpClient http = AppConfig.Http;
    static readonly Dictionary<string, Task<bool>> pushChain = new Dictionary<string, Task<bool>>();

    // Быстрый RAM-кэш комнат (убирает чтение .json с диска внутри OnGUI — стабильные 120 FPS!)
    static List<RoomInfo> cachedRoomList;
    static readonly Dictionary<string, RoomData> cachedRoomData = new Dictionary<string, RoomData>(StringComparer.OrdinalIgnoreCase);

    public static void InvalidateRoomCache()
    {
        cachedRoomList = null;
        cachedRoomData.Clear();
    }

    // true, если список комнат хотя бы раз успешно получен с сервера. Тогда заводские комнаты из StreamingAssets не показываются.
    public static bool Synced { get; private set; }
    public static string StartRoomId { get; private set; } = "hall";

    public static async Task<string> SyncMuseumConfigAsync()
    {
        try
        {
            MuseumConfigPayload cfg = await GetResponse.GetServerResponse<MuseumConfigPayload>("getMuseumConfig");
            if (cfg != null && !string.IsNullOrWhiteSpace(cfg.startRoomId) && IsSafeId(cfg.startRoomId))
            {
                StartRoomId = cfg.startRoomId;
                WriteText("museum_config.json", JsonConvert.SerializeObject(new { startRoomId = StartRoomId }, Formatting.Indented));
                return StartRoomId;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[ContentStore] Не удалось загрузить museum_config с сервера: " + e.Message);
        }

        try
        {
            string cached = ReadText("museum_config.json");
            if (!string.IsNullOrWhiteSpace(cached))
            {
                MuseumConfigPayload local = JsonConvert.DeserializeObject<MuseumConfigPayload>(cached.TrimStart('\uFEFF'));
                if (local != null && !string.IsNullOrWhiteSpace(local.startRoomId) && IsSafeId(local.startRoomId))
                    StartRoomId = local.startRoomId;
            }
        }
        catch (Exception) { }

        return StartRoomId;
    }

    public static async Task<bool> SetStartRoomAsync(string roomId)
    {
        if (!IsSafeId(roomId)) return false;
        try
        {
            MuseumConfigPayload resp = await GetResponse.FullResponse<object, MuseumConfigPayload>(
                "setMuseumConfig",
                new { startRoomId = roomId });
            if (resp != null && resp.ok)
            {
                StartRoomId = roomId;
                WriteText("museum_config.json", JsonConvert.SerializeObject(new { startRoomId = StartRoomId }, Formatting.Indented));
                return true;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[ContentStore] Не удалось сохранить стартовую комнату: " + e.Message);
        }
        return false;
    }

    public static string Root
    {
        get { return Path.Combine(Application.persistentDataPath, "Content"); }
    }

    // ---------- чтение файлов ----------

    // Полный путь к существующему файлу (rel вида "Images/a.jpg") или null
    public static string Find(string rel)
    {
        string p = Path.Combine(Root, rel);
        if (File.Exists(p)) return p;

        p = Path.Combine(Application.streamingAssetsPath, rel);
        return File.Exists(p) ? p : null;
    }

    public static string ReadText(string rel)
    {
        // Комнаты после синхронизации берём только из локальной копии серверных данных
        if (IsRoomJson(rel) && Synced)
        {
            string local = Path.Combine(Root, rel);
            return File.Exists(local) ? File.ReadAllText(local) : null;
        }

        string p = Find(rel);
        return p == null ? null : File.ReadAllText(p);
    }

    // Адрес для загрузки картинок и моделей (file:///...). Если файла нет, адрес всё равно строится, и загрузка честно упадёт с ошибкой.
    public static string ToUri(string rel)
    {
        string p = Find(rel) ?? Path.Combine(Application.streamingAssetsPath, rel);
        return new Uri(p).AbsoluteUri;
    }

    public static void WriteText(string rel, string text)
    {
        string p = Path.Combine(Root, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(p));
        File.WriteAllText(p, text, new UTF8Encoding(false));
        if (IsRoomJson(rel)) InvalidateRoomCache();
    }

    // ---------- комнаты: список (кэшируется в RAM, сбрасывается при Sync/Save/Delete) ----------

    public static RoomData ReadRoomDataCached(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        if (cachedRoomData.TryGetValue(id, out RoomData cached))
            return cached;

        string json = ReadText("Rooms/" + id + ".json");
        if (string.IsNullOrEmpty(json))
        {
            cachedRoomData[id] = null;
            return null;
        }
        try
        {
            RoomData d = JsonUtility.FromJson<RoomData>(json.TrimStart('\uFEFF'));
            if (d != null && d.objects != null)
                foreach (ObjectData o in d.objects)
                    if (o != null) o.EnsureInteractionDefaults();
            cachedRoomData[id] = d;
            return d;
        }
        catch
        {
            cachedRoomData[id] = null;
            return null;
        }
    }

    public static List<RoomInfo> ListRooms()
    {
        if (cachedRoomList != null)
            return new List<RoomInfo>(cachedRoomList);

        HashSet<string> ids = new HashSet<string>();
        CollectRoomIds(Path.Combine(Root, "Rooms"), ids);
        if (!Synced) CollectRoomIds(Path.Combine(Application.streamingAssetsPath, "Rooms"), ids);   // сервера не было, показываем заводские

        List<RoomInfo> result = new List<RoomInfo>();
        foreach (string id in ids)
        {
            string title = id;
            RoomData d = ReadRoomDataCached(id);
            if (d != null && !string.IsNullOrEmpty(d.title)) title = d.title;
            result.Add(new RoomInfo { id = id, title = title });
        }
        result.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
        cachedRoomList = result;
        return new List<RoomInfo>(cachedRoomList);
    }

    static void CollectRoomIds(string dir, HashSet<string> ids)
    {
        if (!Directory.Exists(dir)) return;
        foreach (string f in Directory.GetFiles(dir, "*.json"))
        {
            string id = Path.GetFileNameWithoutExtension(f);
            if (!IsSystemJsonId(id)) ids.Add(id);
        }
    }

    // Файлы из папки (relDir вида "Images") и из контента, и из StreamingAssets, без повторов.
    // Возвращает пути вида "Images/a.jpg".
    public static List<string> ListFiles(string relDir, string pattern)
    {
        HashSet<string> names = new HashSet<string>();
        foreach (string root in new string[] { Root, Application.streamingAssetsPath })
        {
            string dir = Path.Combine(root, relDir);
            if (!Directory.Exists(dir)) continue;
            foreach (string f in Directory.GetFiles(dir, pattern))
                names.Add(relDir + "/" + Path.GetFileName(f));
        }
        List<string> result = new List<string>(names);
        result.Sort(string.CompareOrdinal);
        return result;
    }

    // ---------- комнаты: синхронизация с сервером ----------

    // Приводит локальные копии в соответствие с сервером. Возвращает false, если сервер недоступен (тогда всё остаётся как было).
    public static async Task<bool> SyncRooms()
    {
        using (ServerLoadingUI.Track("Синхронизация комнат..."))
        {
            JsonListResponse list;
            try
            {
                list = await GetResponse.GetServerResponse<JsonListResponse>("getJSONs");
            }
            catch (Exception e)
            {
                Debug.LogWarning("Не удалось получить список комнат с сервера: " + e.Message);
                return false;
            }
            if (list == null || !list.ok || list.items == null) return false;

            Dictionary<string, string> remote = new Dictionary<string, string>();   // id -> hash
            foreach (JsonItem it in list.items)
            {
                string id = IdFromPath(it.path);
                if (id != null) remote[id] = it.hash;
            }

            // Первый запуск после перехода на сервер: комнаты, которые есть только у вас локально, отправляем на сервер, а не теряем
            bool firstRun = !File.Exists(MigrationMark);
            if (firstRun)
                foreach (string id in LocalRoomIds())
                    if (!remote.ContainsKey(id)) MarkPending(id);

            // 1. Правки, которые не успели уйти на сервер
            HashSet<string> keep = new HashSet<string>();
            foreach (string id in PendingIds())
            {
                keep.Add(id);
                await PushRoom(id);
            }

            // 2. Скачиваем то, что на сервере новее или отличается
            foreach (KeyValuePair<string, string> kv in remote)
            {
                if (keep.Contains(kv.Key)) continue;
                string p = LocalRoomPath(kv.Key);
                if (File.Exists(p) && HashFile(p) == kv.Value) continue;
                await RefreshRoom(kv.Key);
            }

            // 3. Комнат, которых на сервере нет (удалили другие), локально тоже не держим. Копия уходит в _history.
            foreach (string id in LocalRoomIds())
            {
                if (remote.ContainsKey(id) || keep.Contains(id) || HasPending(id)) continue;
                ArchiveLocal(id, ".removed");
                File.Delete(LocalRoomPath(id));
            }

            try { Directory.CreateDirectory(Root); File.WriteAllText(MigrationMark, "ok"); } catch (Exception) { }
            Synced = true;
            InvalidateRoomCache();
            return true;
        }
    }

    // Проверяет одну комнату на сервере и при изменениях скачивает новую версию. Вызывается перед загрузкой комнаты.
    // true: локальная копия актуальна (или обновлена); false: сервер не ответил или комнаты там нет.
    public static async Task<bool> RefreshRoom(string id)
    {
        if (!IsSafeId(id) || IsSystemJsonId(id)) return false;
        if (HasPending(id)) return await PushRoom(id);   // локальная версия новее серверной, сначала отправляем её

        using (ServerLoadingUI.Track("Проверка зала..."))
        {
            string p = LocalRoomPath(id);
            string hash = File.Exists(p) ? HashFile(p) : null;
            try
            {
                string body = JsonConvert.SerializeObject(new { path = "files/" + id + ".json", hash = hash });
                using (StringContent content = new StringContent(body, Encoding.UTF8, "application/json"))
                using (HttpResponseMessage resp = await http.PostAsync(AppConfig.URL + "/getJSON", content))
                {
                    if (resp.StatusCode == HttpStatusCode.NotModified) return true;

                    if (resp.StatusCode == HttpStatusCode.NotFound)
                    {
                        // На сервере комнаты нет: удалена другим пользователем
                        if (File.Exists(p)) { ArchiveLocal(id, ".removed"); File.Delete(p); }
                        return false;
                    }

                    if (!resp.IsSuccessStatusCode)
                    {
                        Debug.LogWarning("Сервер не отдал комнату '" + id + "' (" + (int)resp.StatusCode + ")");
                        return false;
                    }

                    byte[] data = await resp.Content.ReadAsByteArrayAsync();
                    if (!LooksLikeJson(data))
                    {
                        Debug.LogWarning("Сервер вернул не JSON для комнаты '" + id + "'");
                        return false;
                    }

                    if (File.Exists(p) && HashBytes(data) != hash) ArchiveLocal(id, ".replaced");
                    WriteBytes(p, data);   // байты пишем как есть, чтобы хэш копии совпал с серверным
                    InvalidateRoomCache();
                    return true;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Не удалось обновить комнату '" + id + "' с сервера: " + e.Message);
                return false;
            }
        }
    }

    // ---------- комнаты: сохранение и удаление ----------

    // Сохраняет комнату локально (прежняя версия уходит в Content/_history) и отправляет на сервер.
    // Возвращает задачу отправки: true = сервер принял. Если false, правка помечена и уйдёт при следующей синхронизации.
    public static Task<bool> SaveRoom(string id, string json)
    {
        string existing = LocalRoomPath(id);
        if (File.Exists(existing)) ArchiveLocal(id, "");
        WriteText("Rooms/" + id + ".json", json);

        MarkPending(id);
        return PushRoom(id);
    }

    // Удаляет комнату на сервере и локально. false: сервер не ответил, комната осталась.
    public static async Task<bool> DeleteRoom(string id)
    {
        if (!IsSafeId(id) || IsSystemJsonId(id)) return false;
        using (ServerLoadingUI.Track("Удаление комнаты..."))
        {
            try
            {
                string body = JsonConvert.SerializeObject(new { path = "files/" + id + ".json" });
                using (StringContent content = new StringContent(body, Encoding.UTF8, "application/json"))
                using (HttpResponseMessage resp = await http.PostAsync(AppConfig.URL + "/deleteJSON", content))
                {
                    if (!resp.IsSuccessStatusCode && resp.StatusCode != HttpStatusCode.NotFound)
                    {
                        Debug.LogWarning("Сервер не удалил комнату '" + id + "' (" + (int)resp.StatusCode + ")");
                        return false;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Не удалось удалить комнату '" + id + "' на сервере: " + e.Message);
                return false;
            }
        }

        string p = LocalRoomPath(id);
        if (File.Exists(p)) { ArchiveLocal(id, ".deleted"); File.Delete(p); }
        ClearPending(id);
        InvalidateRoomCache();
        return true;
    }

    // Отправки одной комнаты идут строго по очереди, иначе две быстрые правки могут прийти на сервер в обратном порядке
    static Task<bool> PushRoom(string id)
    {
        Task<bool> prev;
        pushChain.TryGetValue(id, out prev);
        Task<bool> next = PushAfter(prev, id);
        pushChain[id] = next;
        return next;
    }

    static async Task<bool> PushAfter(Task<bool> prev, string id)
    {
        if (prev != null)
        {
            try { await prev; } catch (Exception) { }
        }
        return await PushNow(id);
    }

    static async Task<bool> PushNow(string id)
    {
        string p = LocalRoomPath(id);
        if (!File.Exists(p)) { ClearPending(id); return true; }

        using (ServerLoadingUI.Track("Сохранение комнаты..."))
        {
            try
            {
                byte[] data = File.ReadAllBytes(p);
                using (MultipartFormDataContent form = new MultipartFormDataContent())
                {
                    ByteArrayContent part = new ByteArrayContent(data);
                    part.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                    form.Add(part, "file", id + ".json");

                    using (HttpResponseMessage resp = await http.PostAsync(AppConfig.URL + "/uploadJSONs", form))
                    {
                        if (resp.IsSuccessStatusCode)
                        {
                            ClearPending(id);
                            return true;
                        }
                        string body = await resp.Content.ReadAsStringAsync();
                        Debug.LogWarning("Сервер не принял комнату '" + id + "' (" + (int)resp.StatusCode + "): " + body);
                        return false;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Не удалось отправить комнату '" + id + "' на сервер: " + e.Message);
                return false;
            }
        }
    }

    // ---------- вспомогательное ----------

    static string MigrationMark { get { return Path.Combine(Root, "Rooms", ".server-sync"); } }

    static bool IsRoomJson(string rel)
    {
        return rel.StartsWith("Rooms/") && rel.EndsWith(".json");
    }

    static bool IsSafeId(string id)
    {
        if (string.IsNullOrEmpty(id) || id.Length > 64) return false;
        foreach (char c in id)
            if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') && !(c >= '0' && c <= '9') && c != '_' && c != '-') return false;
        return true;
    }

    static bool IsSystemJsonId(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        return string.Equals(id, "lighting_presets", StringComparison.OrdinalIgnoreCase)
            || string.Equals(id, "museum_config", StringComparison.OrdinalIgnoreCase);
    }

    // "files/hall.json" -> "hall"
    static string IdFromPath(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        string name = path.Replace('\\', '/');
        name = name.Substring(name.LastIndexOf('/') + 1);
        if (!name.EndsWith(".json")) return null;
        string id = name.Substring(0, name.Length - 5);
        return (IsSafeId(id) && !IsSystemJsonId(id)) ? id : null;
    }

    static string LocalRoomPath(string id)
    {
        return Path.Combine(Root, "Rooms", id + ".json");
    }

    static List<string> LocalRoomIds()
    {
        List<string> ids = new List<string>();
        string dir = Path.Combine(Root, "Rooms");
        if (!Directory.Exists(dir)) return ids;
        foreach (string f in Directory.GetFiles(dir, "*.json"))
        {
            string id = Path.GetFileNameWithoutExtension(f);
            if (IsSafeId(id) && !IsSystemJsonId(id)) ids.Add(id);
        }
        return ids;
    }

    static string PendingMark(string id)
    {
        return Path.Combine(Root, "Rooms", id + ".pending");
    }

    static bool HasPending(string id)
    {
        return File.Exists(PendingMark(id));
    }

    static void MarkPending(string id)
    {
        Directory.CreateDirectory(Path.Combine(Root, "Rooms"));
        File.WriteAllText(PendingMark(id), "pending");
    }

    static void ClearPending(string id)
    {
        string m = PendingMark(id);
        if (File.Exists(m)) File.Delete(m);
    }

    static List<string> PendingIds()
    {
        List<string> ids = new List<string>();
        string dir = Path.Combine(Root, "Rooms");
        if (!Directory.Exists(dir)) return ids;
        foreach (string f in Directory.GetFiles(dir, "*.pending"))
        {
            string id = Path.GetFileNameWithoutExtension(f);
            if (IsSafeId(id)) ids.Add(id);
        }
        return ids;
    }

    // Копия текущего локального файла комнаты в Content/_history
    static void ArchiveLocal(string id, string tag)
    {
        string p = LocalRoomPath(id);
        if (!File.Exists(p)) return;
        string hist = Path.Combine(Root, "_history");
        Directory.CreateDirectory(hist);
        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        File.Copy(p, Path.Combine(hist, id + "." + stamp + tag + ".json"), true);
    }

    static void WriteBytes(string p, byte[] data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(p));
        File.WriteAllBytes(p, data);
    }

    static bool LooksLikeJson(byte[] data)
    {
        int i = 0;
        if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF) i = 3;   // BOM
        while (i < data.Length && (data[i] == ' ' || data[i] == '\t' || data[i] == '\r' || data[i] == '\n')) i++;
        return i < data.Length && data[i] == '{';
    }

    static string HashFile(string p)
    {
        return HashBytes(File.ReadAllBytes(p));
    }

    static string HashBytes(byte[] data)
    {
        using (SHA1 sha = SHA1.Create())
        {
            byte[] h = sha.ComputeHash(data);
            StringBuilder sb = new StringBuilder(h.Length * 2);
            foreach (byte b in h) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }
}

public class RoomInfo
{
    public string id;
    public string title;
}
