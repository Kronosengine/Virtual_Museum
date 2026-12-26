using System;
using System.IO;
using System.Net.Http;
using System.Text;
using UnityEngine;

// Конфигурация адреса сервера:
// Читает URL из внешнего файла server_config.txt (рядом с .exe, в корне проекта, в persistentDataPath или StreamingAssets).
// Это позволяет перенести музей на любой другой сервер без пересборки Unity — достаточно поменять одну строчку в файле.
public static class AppConfig
{
    private const string DEFAULT_SERVER_URL = "http://201.24.62.100:3000";
    private const string CONFIG_FILE_NAME = "server_config.txt";

    private static string cachedUrl;
    private static string activeConfigPath;

    public static string URL
    {
        get
        {
            if (string.IsNullOrEmpty(cachedUrl))
                ReloadConfig();
            return cachedUrl;
        }
    }

    public static string ActiveConfigPath
    {
        get
        {
            if (string.IsNullOrEmpty(cachedUrl))
                ReloadConfig();
            return activeConfigPath;
        }
    }

    public static readonly HttpClient Http = new HttpClient
    {
        Timeout = TimeSpan.FromSeconds(30)
    };

    public static void ReloadConfig()
    {
        string[] candidates = GetCandidatePaths();
        for (int i = 0; i < candidates.Length; i++)
        {
            string p = candidates[i];
            if (string.IsNullOrEmpty(p) || !File.Exists(p)) continue;
            try
            {
                string[] lines = File.ReadAllLines(p, Encoding.UTF8);
                for (int k = 0; k < lines.Length; k++)
                {
                    string line = (lines[k] ?? "").Trim().Trim('\uFEFF');
                    if (string.IsNullOrEmpty(line) || line.StartsWith("#") || line.StartsWith("//")) continue;
                    if (line.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                        line.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    {
                        cachedUrl = line.TrimEnd('/');
                        activeConfigPath = p;
                        Debug.Log($"[AppConfig] Адрес сервера загружен из '{p}': {cachedUrl}");
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AppConfig] Не удалось прочитать '{p}': {e.Message}");
            }
        }

        cachedUrl = DEFAULT_SERVER_URL;
        activeConfigPath = candidates.Length > 0 ? candidates[0] : "";
        Debug.Log($"[AppConfig] Используется адрес сервера по умолчанию: {cachedUrl}");
    }

    public static bool SetServerUrl(string newUrl)
    {
        string clean = (newUrl ?? "").Trim().TrimEnd('/');
        if (!clean.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !clean.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return false;

        cachedUrl = clean;
        string targetPath = GetWritableConfigPath();
        try
        {
            string dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(targetPath, clean + "\n", new UTF8Encoding(false));
            activeConfigPath = targetPath;
            Debug.Log($"[AppConfig] Адрес сервера сохранён в '{targetPath}': {cachedUrl}");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[AppConfig] Не удалось записать server_config.txt: {e.Message}");
            return false;
        }
    }

    static string[] GetCandidatePaths()
    {
        string appRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        return new[]
        {
            Path.Combine(appRoot, CONFIG_FILE_NAME),
            Path.Combine(Application.persistentDataPath, CONFIG_FILE_NAME),
            Path.Combine(Application.streamingAssetsPath, CONFIG_FILE_NAME)
        };
    }

    static string GetWritableConfigPath()
    {
        string appRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string nextToExe = Path.Combine(appRoot, CONFIG_FILE_NAME);
        if (File.Exists(nextToExe)) return nextToExe;
        return Path.Combine(Application.persistentDataPath, CONFIG_FILE_NAME);
    }
}
