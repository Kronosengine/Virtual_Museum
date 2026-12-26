using Newtonsoft.Json;
using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

public static class GetResponse
{
    private static readonly HttpClient _http = AppConfig.Http;

    private static string LabelForPath(string path)
    {
        if (string.IsNullOrEmpty(path)) return "Запрос к серверу...";
        string p = path.ToLowerInvariant();
        if (p.Contains("login")) return "Вход в аккаунт...";
        if (p.Contains("registr")) return "Регистрация...";
        if (p.Contains("confirm")) return "Подтверждение кода...";
        if (p.Contains("forgot") || p.Contains("password")) return "Сброс пароля...";
        if (p.Contains("permission")) return "Проверка прав доступа...";
        if (p.Contains("getjsons")) return "Загрузка списка комнат...";
        if (p.Contains("getmanifest")) return "Загрузка каталога моделей...";
        if (p.Contains("lighting")) return "Загрузка освещения...";
        if (p.Contains("museumconfig")) return "Загрузка конфигурации музея...";
        if (p.Contains("media")) return "Загрузка медиатеки...";
        if (p.Contains("moder") || p.Contains("message") || p.Contains("ban")) return "Обмен с сервером...";
        return "Запрос к серверу...";
    }

    private static string CleanJson(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return raw;
        return raw.TrimStart('\uFEFF');
    }

    public static async void EmptyResponse<T>(string path, T jsonData)
    {
        using (ServerLoadingUI.Track(LabelForPath(path)))
        {
            try
            {
                string json = JsonConvert.SerializeObject(jsonData);
                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                using var response = await _http.PostAsync($"{AppConfig.URL}/{path}", content);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[GetResponse] EmptyResponse '{path}': {e.Message}");
            }
        }
    }

    public static async Task<TResponse> FullResponse<TRequest, TResponse>(string path, TRequest jsonData)
    {
        using (ServerLoadingUI.Track(LabelForPath(path)))
        {
            string json = JsonConvert.SerializeObject(jsonData);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await _http.PostAsync($"{AppConfig.URL}/{path}", content);
            string rawBody = CleanJson(await response.Content.ReadAsStringAsync());
            TResponse data = JsonConvert.DeserializeObject<TResponse>(rawBody);
            return data;
        }
    }

    public static async Task<TResponse> GetServerResponse<TResponse>(string path)
    {
        using (ServerLoadingUI.Track(LabelForPath(path)))
        {
            using var response = await _http.GetAsync($"{AppConfig.URL}/{path}");
            string rawBody = CleanJson(await response.Content.ReadAsStringAsync());
            TResponse data = JsonConvert.DeserializeObject<TResponse>(rawBody);
            return data;
        }
    }
}
