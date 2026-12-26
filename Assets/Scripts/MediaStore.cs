using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

// Клиент медиатеки и загрузки файлов на сервер:
// - список картинок и видео (GET /getMediaList)
// - загрузка текстур с сервера (/media/images/...) с LRU-кэшем в RAM
// - прямые стриминг-URL для видео (/media/videos/...) с поддержкой HTTP Range
// - загрузка с ПК: картинки/видео (POST /uploadMedia), .glb в нужную папку (POST /uploadModel?folder=...),
//   и .blend-комнат с автоконвертацией в Docker+Blender (POST /uploadBlendRoom)
public static class MediaStore
{
    [Serializable]
    public class MediaItem
    {
        public string path;    // "/media/images/photo.jpg" или "/media/videos/clip.mp4"
        public string type;    // "image" | "video"
        public string name;
        public long size;
        public long mtime;
    }

    class MediaListResponse
    {
        public bool ok;
        public List<MediaItem> items;
    }

    public class UploadResult
    {
        public bool ok;
        public string res;
        public string path;
        public string modelPath;
        public string type;
        public string name;
        public string presetKey;
        public int lightsCount;
        public int emissivesCount;
        public bool hasSun;
        public long sizeBytes;
    }

    static readonly HttpClient uploadHttp = new HttpClient { Timeout = TimeSpan.FromMinutes(4) };
    static readonly Dictionary<string, Texture2D> imageCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
    static readonly Queue<string> imageOrder = new Queue<string>();
    const int MaxCachedImages = 48;

    public static List<MediaItem> CachedMedia { get; private set; } = new List<MediaItem>();

    // ---------- список медиафайлов ----------

    public static async Task<List<MediaItem>> LoadMediaListAsync()
    {
        using (ServerLoadingUI.Track("Обновление медиатеки..."))
        {
            try
            {
                MediaListResponse resp = await GetResponse.GetServerResponse<MediaListResponse>("getMediaList");
                if (resp != null && resp.ok && resp.items != null)
                {
                    CachedMedia = resp.items;
                    return CachedMedia;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MediaStore] Не удалось загрузить список медиа: " + e.Message);
            }
            return CachedMedia;
        }
    }

    public static List<MediaItem> GetByType(string type)
    {
        List<MediaItem> list = new List<MediaItem>();
        foreach (MediaItem it in CachedMedia)
            if (it != null && string.Equals(it.type, type, StringComparison.OrdinalIgnoreCase))
                list.Add(it);
        return list;
    }

    // ---------- URL и загрузка картинок / видео ----------

    public static string BuildMediaUrl(string relOrUrl)
    {
        if (string.IsNullOrWhiteSpace(relOrUrl)) return "";
        string p = relOrUrl.Trim().Replace('\\', '/');
        if (p.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            p.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return p;

        // Преобразуем старые пути вида "Images/ИВИТШ.jpg" -> "/media/images/ИВИТШ.jpg"
        if (p.StartsWith("Images/", StringComparison.OrdinalIgnoreCase))
            p = "/media/images/" + p.Substring(7);
        else if (p.StartsWith("Videos/", StringComparison.OrdinalIgnoreCase))
            p = "/media/videos/" + p.Substring(7);
        else if (!p.StartsWith("/"))
            p = "/" + p;

        // Аккуратно URL-кодируем каждый сегмент (важно для кириллицы вроде ИВИТШ.jpg!)
        string[] segs = p.Split('/');
        for (int i = 0; i < segs.Length; i++)
            if (!string.IsNullOrEmpty(segs[i]))
                segs[i] = Uri.EscapeDataString(segs[i]);

        return AppConfig.URL + string.Join("/", segs);
    }

    public static async Task<Texture2D> LoadImageAsync(string pathOrUrl)
    {
        if (string.IsNullOrWhiteSpace(pathOrUrl)) return null;
        string key = pathOrUrl.Trim().Replace('\\', '/');
        if (imageCache.TryGetValue(key, out Texture2D cached) && cached != null)
            return cached;

        // 1. Пробуем скачать с сервера (/media/images/... или прямой http URL)
        string url = BuildMediaUrl(key);
        Texture2D tex = await DownloadTextureAsync(url, "Загрузка изображения...");

        // 2. Резерв: если офлайн и файл есть локально в ContentStore / StreamingAssets
        if (tex == null && !key.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !key.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            string localRel = key.StartsWith("/media/images/", StringComparison.OrdinalIgnoreCase)
                ? "Images/" + key.Substring(14)
                : key.TrimStart('/');
            string localFile = ContentStore.Find(localRel);
            if (!string.IsNullOrEmpty(localFile))
                tex = await DownloadTextureAsync(new Uri(localFile).AbsoluteUri, null);
        }

        if (tex != null)
        {
            imageCache[key] = tex;
            imageOrder.Enqueue(key);
            while (imageOrder.Count > MaxCachedImages)
            {
                string old = imageOrder.Dequeue();
                if (old != key && imageCache.TryGetValue(old, out Texture2D oldTex))
                {
                    imageCache.Remove(old);
                    if (oldTex != null) UnityEngine.Object.Destroy(oldTex);
                }
            }
        }
        return tex;
    }

    static async Task<Texture2D> DownloadTextureAsync(string uri, string spinnerLabel)
    {
        IDisposable scope = spinnerLabel != null ? ServerLoadingUI.Track(spinnerLabel) : null;
        try
        {
            using (UnityWebRequest req = UnityWebRequestTexture.GetTexture(uri))
            {
                req.timeout = 20;
                UnityWebRequestAsyncOperation op = req.SendWebRequest();
                while (!op.isDone) await Task.Yield();
                if (req.result != UnityWebRequest.Result.Success) return null;
                return DownloadHandlerTexture.GetContent(req);
            }
        }
        catch
        {
            return null;
        }
        finally
        {
            if (scope != null) scope.Dispose();
        }
    }

    // ---------- загрузка файлов с ПК на сервер ----------

    public static Task<UploadResult> UploadMediaFileAsync(string localFilePath)
    {
        return UploadMultipartAsync("uploadMedia", localFilePath, "Загрузка медиа на сервер...");
    }

    public static Task<UploadResult> UploadModelFileAsync(string localFilePath, string folder = "load_models")
    {
        string ep = string.IsNullOrEmpty(folder) ? "uploadModel" : ("uploadModel?folder=" + Uri.EscapeDataString(folder));
        return UploadMultipartAsync(ep, localFilePath, "Загрузка 3D-модели...");
    }

    public static Task<UploadResult> UploadBlendRoomAsync(string localFilePath)
    {
        return UploadMultipartAsync("uploadBlendRoom", localFilePath, "Конвертация .blend и света на сервере...");
    }

    public static async Task<UploadResult> DeleteMediaFileAsync(string mediaPath)
    {
        if (string.IsNullOrWhiteSpace(mediaPath))
            return new UploadResult { ok = false, res = "Путь не указан" };

        using (ServerLoadingUI.Track("Удаление медиа с сервера..."))
        {
            try
            {
                string body = JsonConvert.SerializeObject(new { path = mediaPath });
                using (StringContent content = new StringContent(body, Encoding.UTF8, "application/json"))
                using (HttpResponseMessage resp = await uploadHttp.PostAsync($"{AppConfig.URL}/deleteMedia", content))
                {
                    string raw = await resp.Content.ReadAsStringAsync();
                    UploadResult parsed = null;
                    try { parsed = JsonConvert.DeserializeObject<UploadResult>(raw); } catch { }
                    bool ok = parsed != null ? parsed.ok : resp.IsSuccessStatusCode;
                    if (ok)
                    {
                        string key = mediaPath.Trim().Replace('\\', '/');
                        if (imageCache.TryGetValue(key, out Texture2D tex))
                        {
                            imageCache.Remove(key);
                            if (tex != null) UnityEngine.Object.Destroy(tex);
                        }
                        await LoadMediaListAsync();
                    }
                    return parsed ?? new UploadResult { ok = ok, res = ok ? "Файл удалён" : raw };
                }
            }
            catch (Exception e)
            {
                return new UploadResult { ok = false, res = "Ошибка сети: " + e.Message };
            }
        }
    }

    public static async Task<UploadResult> DeleteModelFileAsync(string modelRelPath)
    {
        if (string.IsNullOrWhiteSpace(modelRelPath))
            return new UploadResult { ok = false, res = "Путь к модели не указан" };

        using (ServerLoadingUI.Track("Удаление 3D-модели с сервера..."))
        {
            try
            {
                string body = JsonConvert.SerializeObject(new { path = modelRelPath });
                using (StringContent content = new StringContent(body, Encoding.UTF8, "application/json"))
                using (HttpResponseMessage resp = await uploadHttp.PostAsync($"{AppConfig.URL}/deleteModel", content))
                {
                    string raw = await resp.Content.ReadAsStringAsync();
                    UploadResult parsed = null;
                    try { parsed = JsonConvert.DeserializeObject<UploadResult>(raw); } catch { }
                    bool ok = parsed != null ? parsed.ok : resp.IsSuccessStatusCode;
                    if (ok)
                    {
                        ModelStore.ClearCache();
                        await ModelStore.ReloadManifest();
                    }
                    return parsed ?? new UploadResult { ok = ok, res = ok ? "Модель удалена" : raw };
                }
            }
            catch (Exception e)
            {
                return new UploadResult { ok = false, res = "Ошибка сети: " + e.Message };
            }
        }
    }

    static async Task<UploadResult> UploadMultipartAsync(string endpoint, string localFilePath, string label)
    {
        if (string.IsNullOrEmpty(localFilePath) || !File.Exists(localFilePath))
            return new UploadResult { ok = false, res = "Файл не найден" };

        using (ServerLoadingUI.Track(label))
        {
            try
            {
                byte[] fileBytes = File.ReadAllBytes(localFilePath);
                string fileName = Path.GetFileName(localFilePath);

                using (MultipartFormDataContent form = new MultipartFormDataContent())
                {
                    ByteArrayContent fileContent = new ByteArrayContent(fileBytes);
                    fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                    form.Add(fileContent, "file", fileName);

                    using (HttpResponseMessage resp = await uploadHttp.PostAsync($"{AppConfig.URL}/{endpoint}", form))
                    {
                        string raw = await resp.Content.ReadAsStringAsync();
                        UploadResult parsed = null;
                        try { parsed = JsonConvert.DeserializeObject<UploadResult>(raw); } catch { }
                        if (parsed != null) return parsed;
                        return new UploadResult
                        {
                            ok = resp.IsSuccessStatusCode,
                            res = resp.IsSuccessStatusCode ? "Готово" : $"Ошибка сервера ({(int)resp.StatusCode}): {raw}"
                        };
                    }
                }
            }
            catch (Exception e)
            {
                return new UploadResult { ok = false, res = "Ошибка сети: " + e.Message };
            }
        }
    }

    // ---------- нативный диалог выбора файла Windows ----------

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OpenFileName
    {
        public int lStructSize;
        public IntPtr hwndOwner;
        public IntPtr hInstance;
        public string lpstrFilter;
        public string lpstrCustomFilter;
        public int nMaxCustFilter;
        public int nFilterIndex;
        public string lpstrFile;
        public int nMaxFile;
        public string lpstrFileTitle;
        public int nMaxFileTitle;
        public string lpstrInitialDir;
        public string lpstrTitle;
        public int Flags;
        public short nFileOffset;
        public short nFileExtension;
        public string lpstrDefExt;
        public IntPtr lCustData;
        public IntPtr lpfnHook;
        public string lpTemplateName;
        public IntPtr pvReserved;
        public int dwReserved;
        public int FlagsEx;
    }

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetOpenFileNameW(ref OpenFileName lpofn);

    private const int OFN_PATHMUSTEXIST = 0x00000800;
    private const int OFN_FILEMUSTEXIST = 0x00001000;
    private const int OFN_NOCHANGEDIR = 0x00000008;
#endif

    public static string PickFileDialog(string title, string filter, string defaultExt)
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        var ofn = new OpenFileName();
        ofn.lStructSize = Marshal.SizeOf(ofn);
        ofn.lpstrFilter = filter;
        ofn.lpstrFile = new string('\0', 1024);
        ofn.nMaxFile = ofn.lpstrFile.Length;
        ofn.lpstrTitle = title;
        ofn.lpstrDefExt = defaultExt;
        ofn.Flags = OFN_PATHMUSTEXIST | OFN_FILEMUSTEXIST | OFN_NOCHANGEDIR;

        if (!GetOpenFileNameW(ref ofn)) return null;
        string p = ofn.lpstrFile.TrimEnd('\0');
        return string.IsNullOrEmpty(p) ? null : p;
#else
        return null;
#endif
    }
}
