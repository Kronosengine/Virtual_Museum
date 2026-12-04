using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;

public class Forgot : MonoBehaviour
{
    public TMP_InputField username;
    public TMP_InputField password;
    public UnityEngine.UI.Button eye;
    public UnityEngine.UI.Button onLogin;
    public UnityEngine.UI.Button rewritePass;
    public TextMeshProUGUI usernameError;
    public TextMeshProUGUI passwordError;
    public GameObject windowLogin;
    public GameObject windowForgot;
    private readonly HttpClient _http = AppConfig.Http;
    private readonly Dictionary<string, string> parseResult = new Dictionary<string, string>
    {
        {"server error", "Ошибка сервера" },
        {"username or password are required", "Заполните все поля"},
        {"the user does not exist", "Пользователь с таким именем не существует" },
        {"empty text", "Заполните это поле" }
    };
    private bool isVisible = false;
    private void ClearAll()
    {
        username.text = "";
        password.text = "";
        usernameError.text = "";
        passwordError.text = "";
    }
    private void OnForgotClick()
    {
        _ = ForgotClick();
    }
    private void EyeButtonClick()
    {
        isVisible = !isVisible;
        password.contentType = isVisible
            ? TMP_InputField.ContentType.Standard
            : TMP_InputField.ContentType.Password;
        password.ForceLabelUpdate();
    }
    private void OnLoginClick()
    {
        ClearAll();
        windowForgot.SetActive(false);
        windowLogin.SetActive(true);
    }
    private void OnEnable()
    {
        rewritePass.onClick.AddListener(OnForgotClick);
        onLogin.onClick.AddListener(OnLoginClick);
        eye.onClick.AddListener(EyeButtonClick);
    }
    private void OnDisable()
    {
        rewritePass.onClick.RemoveListener(OnForgotClick);
        onLogin.onClick.RemoveListener(OnLoginClick);
        eye.onClick.RemoveListener(EyeButtonClick);
    }
    private async Task ForgotClick()
    {
        bool textIsEmpty = false;
        usernameError.text = "";
        passwordError.text = "";
        if (username.text.Trim() == "")
        {
            usernameError.text = parseResult["empty text"];
            textIsEmpty = true;
        }
        if (password.text.Trim() == "")
        {
            passwordError.text = parseResult["empty text"];
            textIsEmpty = true;
        }
        if (textIsEmpty) { return; }
        rewritePass.interactable = false;
        try
        {
            ForgotResponse response = await AskServer();
            if (response.ok)
            {
                OnLoginClick();
            }
            else
            {
                usernameError.text = parseResult[response.res];
            }
        }
        catch (Exception ex)
        {
            Debug.Log($"status: 500, {ex.Message}");
            usernameError.text = parseResult["server error"];
        }
        finally
        {
            if (this != null && rewritePass != null)
            {
                rewritePass.interactable = true;
            }
        }
    }
    private async Task<ForgotResponse> AskServer()
    {
        ForgotData forgotData = new ForgotData()
        {
            username = username.text,
            password = password.text,
        };
        string json = JsonConvert.SerializeObject(forgotData);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await _http.PostAsync($"{AppConfig.URL}/rewritePass", content);
        string rawBody = await response.Content.ReadAsStringAsync();
        ForgotResponse data = JsonConvert.DeserializeObject<ForgotResponse>(rawBody);
        return data;
    }
}
