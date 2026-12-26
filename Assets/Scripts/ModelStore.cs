using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using GLTFast;
using Newtonsoft.Json;
using UnityEngine;

// Модели (.glb) берутся только с сервера и живут только в оперативной памяти: на диск ничего не пишется.
// Список моделей: GET /getManifest. Файл модели: POST /getModel { path }.
// Пути в JSON комнат остаются прежними ("Models/Items/chair.glb"), на сервере это "/models/Items/chair.glb".
public static class ModelStore
{
    class ManifestItem
    {
        public string key;
        public string title;
        public string path;   // "/models/Items/chair.glb"
    }

    static readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };

    static List<string> files;   // "Models/Items/chair.glb"
    static readonly Dictionary<string, byte[]> cache = new Dictionary<string, byte[]>();
    static readonly Queue<string> cacheOrder = new Queue<string>();
    static readonly Dictionary<string, Task<byte[]>> inflight = new Dictionary<string, Task<byte[]>>();
    static long cacheSize;
    const long CacheLimit = 256L * 1024 * 1024;   // потолок кэша в памяти, старые модели выбрасываются

    public static bool ManifestLoaded { get { return files != null; } }

    static string Norm(string rel)
    {
        string p = rel.Replace('\\', '/').TrimStart('/');
        if (p.StartsWith("models/", StringComparison.OrdinalIgnoreCase)) p = p.Substring(7);
        return p;
    }

    public static async Task<bool> LoadManifest()
    {
        try
        {
            List<ManifestItem> items = await GetResponse.GetServerResponse<List<ManifestItem>>("getManifest");
            if (items == null) return false;
            List<string> list = new List<string>();
            foreach (ManifestItem it in items)
                if (!string.IsNullOrEmpty(it.path)) list.Add("Models/" + Norm(it.path));
            list.Sort(string.CompareOrdinal);
            files = list;
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("Не удалось получить список моделей: " + e.Message);
            return false;
        }
    }

    public static Task<bool> ReloadManifest()
    {
        ClearCache();
        return LoadManifest();
    }

    // Модели ровно из одной папки (relDir вида "Models/Items"), без вложенных
    public static List<string> ListFiles(string relDir)
    {
        List<string> result = new List<string>();
        if (files == null || string.IsNullOrEmpty(relDir)) return result;
        string target = relDir.Replace('\\', '/').TrimEnd('/');
        foreach (string f in files)
        {
            int slash = f.LastIndexOf('/');
            if (slash < 0) continue;
            if (string.Equals(f.Substring(0, slash), target, StringComparison.OrdinalIgnoreCase))
                result.Add(f);
        }
        return result;
    }

    // Все подпапки первого уровня внутри Models (например "Models/Furniture", "Models/Awards")
    public static List<string> ListSubfolders()
    {
        HashSet<string> dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<string> ordered = new List<string>();
        if (files == null) return ordered;
        foreach (string f in files)
        {
            int slash = f.LastIndexOf('/');
            if (slash <= 0) continue;
            string dir = f.Substring(0, slash);
            if (string.Equals(dir, "Models", StringComparison.OrdinalIgnoreCase)) continue;
            if (dirs.Add(dir)) ordered.Add(dir);
        }
        ordered.Sort(StringComparer.OrdinalIgnoreCase);
        return ordered;
    }

    public static Task<byte[]> GetBytes(string rel)
    {
        string key = Norm(rel);
        byte[] b;
        if (cache.TryGetValue(key, out b)) return Task.FromResult(b);
        Task<byte[]> t;
        if (!inflight.TryGetValue(key, out t))
        {
            t = Download(key);
            inflight[key] = t;
        }
        return t;
    }

    static async Task<byte[]> Download(string key)
    {
        await Task.Yield();
        string fileLabel = key.Substring(key.LastIndexOf('/') + 1);
        using (ServerLoadingUI.Track("Загрузка 3D: " + fileLabel))
        {
            try
            {
                if (files == null) await LoadManifest();
                key = ResolveKey(key);
                string json = JsonConvert.SerializeObject(new { path = "/models/" + key });
                using (StringContent content = new StringContent(json, Encoding.UTF8, "application/json"))
                using (HttpResponseMessage resp = await http.PostAsync(AppConfig.URL + "/getModel", content))
                {
                    byte[] data = await resp.Content.ReadAsByteArrayAsync();
                    // Ошибку сервер отдаёт JSON-ом со статусом 200, поэтому проверяем сигнатуру glb ("glTF")
                    if (!resp.IsSuccessStatusCode || data.Length < 4 || data[0] != 'g' || data[1] != 'l' || data[2] != 'T' || data[3] != 'F')
                    {
                        string body = Encoding.UTF8.GetString(data, 0, Math.Min(data.Length, 200));
                        Debug.LogWarning("Сервер не отдал модель '" + key + "' (" + (int)resp.StatusCode + "): " + body);
                        return null;
                    }
                    Store(key, data);
                    return data;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Не удалось скачать модель '" + key + "': " + e.Message);
                return null;
            }
            finally
            {
                inflight.Remove(key);
            }
        }
    }

    // Если точного пути в манифесте нет, ищем единственный файл с тем же именем (например Models/hall.glb -> Rooms/hall.glb)
    static string ResolveKey(string key)
    {
        if (files == null || files.Contains("Models/" + key)) return key;
        string name = key.Substring(key.LastIndexOf('/') + 1);
        string found = null;
        foreach (string f in files)
        {
            if (!string.Equals(f.Substring(f.LastIndexOf('/') + 1), name, StringComparison.OrdinalIgnoreCase)) continue;
            if (found != null) return key;   // несколько совпадений, не гадаем
            found = f;
        }
        return found != null ? Norm(found) : key;
    }

    static void Store(string key, byte[] data)
    {
        cache[key] = data;
        cacheOrder.Enqueue(key);
        cacheSize += data.Length;
        while (cacheSize > CacheLimit && cacheOrder.Count > 1)
        {
            string old = cacheOrder.Dequeue();
            byte[] b;
            if (old != key && cache.TryGetValue(old, out b)) { cacheSize -= b.Length; cache.Remove(old); }
        }
    }

    public static void ClearCache()
    {
        cache.Clear();
        cacheOrder.Clear();
        cacheSize = 0;
    }

    // Загруженный GltfImport или null, если не вышло. Данные идут из памяти, файлов на диске нет.
    public static async Task<GltfImport> LoadGltf(string path)
    {
        GltfImport gltf = new GltfImport();
        bool ok = false;
        try
        {
            if (path.StartsWith("http://") || path.StartsWith("https://"))
            {
                using (ServerLoadingUI.Track("Загрузка 3D-модели..."))
                    ok = await gltf.Load(path);
            }
            else
            {
                byte[] data = await GetBytes(path);
                if (data != null)
                    ok = await gltf.LoadGltfBinary(data, new Uri(AppConfig.URL + "/models/" + Norm(path)));
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("Модель '" + path + "': " + e.Message);
        }
        if (!ok)
        {
            gltf.Dispose();
            return null;
        }
        return gltf;
    }
}
