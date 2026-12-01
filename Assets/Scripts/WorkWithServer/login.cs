using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
public class Login : MonoBehaviour
{
    public TMP_InputField username;
    public TMP_InputField password;
    public UnityEngine.UI.Button eye;
    public UnityEngine.UI.Button login;
    public UnityEngine.UI.Button registration;
    public UnityEngine.UI.Button rewritePass;
    public TextMeshProUGUI usernameError;
    public TextMeshProUGUI passwordError;
    public GameObject windowLogin;
    public GameObject windowRegister;
    public GameObject windowForgot;
    private readonly HttpClient _http = AppConfig.Http;
    private readonly Dictionary<string, string> parseResult = new Dictionary<string, string>
    {
        {"server error", "Ошибка сервера" },
        {"username or password are required", "Заполните все поля"},
        {"the application is under review", "Заявка на рассмотрении" },
        {"the application has been rejected", "Заявка не подтверждена" },
        {"user not found", "Пользователь не найден" },
        {"empty text", "Заполните это поле" }
    };
    private void ClearAll()
    {
        username.text = "";
        password.text = "";
        usernameError.text = "";
        passwordError.text = "";
    }
    private bool isVisible = false;

    private void OnLoginClick()
    {
        _ = LoginClick();
    }
    private void OnRegClick()
    {
        ClearAll();
        windowLogin.SetActive(false);
        windowRegister.SetActive(true);
    }
    private void OnForgotClick()
    {
        ClearAll();
        windowLogin.SetActive(false);
        windowForgot.SetActive(true);
    }
    private void OnEnable()
    {
        login.onClick.AddListener(OnLoginClick);
        eye.onClick.AddListener(EyeButtonClick);
        registration.onClick.AddListener(OnRegClick);
        rewritePass.onClick.AddListener(OnForgotClick);
    }
    private void EyeButtonClick()
    {
        isVisible = !isVisible;
        password.contentType = isVisible
            ? TMP_InputField.ContentType.Standard
            : TMP_InputField.ContentType.Password;
        password.ForceLabelUpdate();
    }
    private void OnDisable()
    {
        login.onClick.RemoveListener(OnLoginClick);
        eye.onClick.RemoveListener(EyeButtonClick);
        registration.onClick.RemoveListener(OnRegClick);
        rewritePass.onClick.RemoveListener(OnForgotClick);

    }
    private async Task LoginClick()
    {
        usernameError.text = "";
        passwordError.text = "";
        bool textIsEmpty = false;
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
        login.interactable = false;
        try
        {
            AuthResponse answer = await AskServer(username.text, password.text);

            if (!answer.ok)
            {
                string key = answer.res?.ToString();
                if (key != null && parseResult.TryGetValue(key, out string errorMessage))
                {
                    usernameError.text = errorMessage;
                }
                else
                {
                    Debug.Log("unknown key");
                }
                return;
            }
            var data = answer.res;
            Data.Token = data?["token"]?.ToString();
            Data.Status = data?["status"]?.ToString();
        }
        catch (Exception ex)
        {
            Debug.Log($"status: 500, {ex.Message}");
            usernameError.text = parseResult["server error"];
        }
        finally
        {
            if (this != null && login != null)
            {
                login.interactable = true;
            }
        }
    }
    private async Task<AuthResponse> AskServer(string usernameTxt, string passwordTxt)
    {
        LoginData loginData = new LoginData() { username = usernameTxt, password = passwordTxt };
        string json = JsonConvert.SerializeObject(loginData);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await _http.PostAsync($"{AppConfig.URL}/login", content);
        string rawBody = await response.Content.ReadAsStringAsync();
        AuthResponse data = JsonConvert.DeserializeObject<AuthResponse>(rawBody);
        return data;
    }
}
