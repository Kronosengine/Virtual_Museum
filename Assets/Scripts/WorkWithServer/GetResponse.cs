using Newtonsoft.Json;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

public static class GetResponse
{
    private static readonly HttpClient _http = AppConfig.Http;
    public static async void EmptyResponse<T>(string path, T jsonData)
    {
        string json = JsonConvert.SerializeObject(jsonData);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await _http.PostAsync($"{AppConfig.URL}/{path}", content);
    }
    public static async Task<TResponse> FullResponse<TRequest, TResponse>(string path, TRequest jsonData)
    {
        string json = JsonConvert.SerializeObject(jsonData);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await _http.PostAsync($"{AppConfig.URL}/{path}", content);
        string rawBody = await response.Content.ReadAsStringAsync();
        TResponse data = JsonConvert.DeserializeObject<TResponse>(rawBody);
        return data;
    }
    public static async Task<TResponse> GetServerResponse<TResponse>(string path)
    {
        using var response = await _http.GetAsync($"{AppConfig.URL}/{path}");
        string rawBody = await response.Content.ReadAsStringAsync();
        TResponse data = JsonConvert.DeserializeObject<TResponse>(rawBody);
        return data;
    }
}
