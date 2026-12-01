using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;

public class Registration : MonoBehaviour
{
    public TMP_InputField name;
    public TMP_InputField username;
    public TMP_InputField password;
    public TextMeshProUGUI status;
    public UnityEngine.UI.Button eye;
    public UnityEngine.UI.Button onLogin;
    public UnityEngine.UI.Button registration;
    public TextMeshProUGUI nameError;
    public TextMeshProUGUI usernameError;
    public TextMeshProUGUI passwordError;
    public GameObject windowLogin;
    public GameObject windowRegister;
    private readonly HttpClient _http = AppConfig.Http;
    private readonly Dictionary<string, string> parseResult = new Dictionary<string, string>
    {
        {"server error", "Ошибка сервера" },
        {"username or password are required", "Заполните все поля"},
        {"the user already exists", "Пользователь уже существует" },
        {"empty text", "Заполните это поле" }
    };
    private bool isVisible = false;
    private void ClearAll()
    {
        username.text = "";
        password.text = "";
        name.text = "";
        nameError.text = "";
        usernameError.text = "";
        passwordError.text = "";
    }
    private void OnRegistrationClick()
    {
        _ = RegistrationClick();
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
        windowRegister.SetActive(false);
        windowLogin.SetActive(true);
    }
    private void OnEnable()
    {
        registration.onClick.AddListener(OnRegistrationClick);
        onLogin.onClick.AddListener(OnLoginClick);
        eye.onClick.AddListener(EyeButtonClick);
    }
    private void OnDisable()
    {
        registration.onClick.RemoveListener(OnRegistrationClick);
        onLogin.onClick.RemoveListener(OnLoginClick);
        eye.onClick.RemoveListener(EyeButtonClick);
    }
    private async Task RegistrationClick()
    {
        bool textIsEmpty = false;
        nameError.text = "";
        usernameError.text = "";
        passwordError.text = "";
        if (name.text.Trim() == "")
        {
            nameError.text = parseResult["empty text"];
            textIsEmpty = true;
        }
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
        registration.interactable = false;
        try
        {
            RegistrationResponse response = await AskServer();
            if (response.ok)
            {
                OnLoginClick();
            }
            else
            {
                if (response.res == "the user already exists")
                {
                    usernameError.text = parseResult[response.res];
                }
                else
                {
                    nameError.text = parseResult[response.res];
                }
            }
        }
        catch (Exception ex)
        {
            Debug.Log($"status: 500, {ex.Message}");
            usernameError.text = parseResult["server error"];
        }
        finally
        {
            if (this != null && registration != null)
            {
                registration.interactable = true;
            }
        }
    }
    private async Task<RegistrationResponse> AskServer()
    {
        RegistrationData regData = new RegistrationData() { name = name.text, 
                                                        username = username.text, 
                                                        password = password.text, 
                                                        status = status.text.Replace("Модератор", "moderator").Replace("Админ", "admin") };
        string json = JsonConvert.SerializeObject(regData);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await _http.PostAsync($"{AppConfig.URL}/registration", content);
        string rawBody = await response.Content.ReadAsStringAsync();
        RegistrationResponse data = JsonConvert.DeserializeObject<RegistrationResponse>(rawBody);
        return data;
    }
}
