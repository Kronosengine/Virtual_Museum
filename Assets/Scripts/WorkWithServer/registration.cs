using Newtonsoft.Json;
using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;

public class Registration : MonoBehaviour
{
    [SerializeField] private TMP_InputField name;
    [SerializeField] private TMP_InputField email;
    [SerializeField] private TMP_InputField password;
    [SerializeField] private TextMeshProUGUI status;
    [SerializeField] private UnityEngine.UI.Button eye;
    [SerializeField] private UnityEngine.UI.Button onLogin;
    [SerializeField] private UnityEngine.UI.Button registration;
    [SerializeField] private TextMeshProUGUI nameError;
    [SerializeField] private TextMeshProUGUI usernameError;
    [SerializeField] private TextMeshProUGUI passwordError;
    [SerializeField] private GameObject windowLogin;
    [SerializeField] private GameObject windowRegister;
    [SerializeField] private GameObject windowCode;
    private readonly string[] returns =
    {
        "Заполните это поле",
        "Ошибка сервера",
        "Неверный формат почты",
        "Пользователь уже существует"
    };
    private void ClearAll()
    {
        email.text = "";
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
    private void OnLoginClick()
    {
        OnDisableWindow();
        windowLogin.SetActive(true);
    }
    private void OnEnable()
    {
        registration.onClick.RemoveAllListeners();
        onLogin.onClick.RemoveAllListeners();
        registration.onClick.AddListener(OnRegistrationClick);
        onLogin.onClick.AddListener(OnLoginClick);
    }
    private void OnDisableWindow()
    {
        ClearAll();
        CloseOrOpenPass.Instance?.ButtonParentClose(eye);
        ShowNotification.Instance?.Hide();
        windowRegister.SetActive(false);
    }
    private async Task RegistrationClick()
    {
        bool textIsEmpty = false;
        nameError.text = "";
        usernameError.text = "";
        passwordError.text = "";
        if (name.text.Trim() == "")
        {
            nameError.text = returns[0];
            textIsEmpty = true;
        }
        if (email.text.Trim() == "")
        {
            usernameError.text = returns[0];
            textIsEmpty = true;
        }
        if (password.text.Trim() == "")
        {
            passwordError.text = returns[0];
            textIsEmpty = true;
        }
        if (textIsEmpty) { return; }
        registration.interactable = false;
        try
        {
            RegistrationResponse response = await AskServer();
            if (!response.ok)
            {
                if (response.res == "Неверный формат почты" || response.res == "Пользователь уже существует")
                {
                    usernameError.text = response.res;
                }
                await ShowNotification.Instance?.Show(response.res);
                return;
            }
            OnDisableWindow();
            Data.Token = response.res;
            Data.IsNotEndRegistration = true;
            if (status.text == "moderator")
            {
                Data.NeedStatus = UserStatus.Moderator;
            }
            else
            {
                Data.NeedStatus = UserStatus.Admin;
            }
            Data.From = WindowFrom.Registration;
            windowCode.SetActive(true);
            ConfirmationEmail.Instance?.StartTimer(120);
        }
        catch (Exception ex)
        {
            Debug.Log($"Request failed: {ex.Message} | Inner: {ex.InnerException?.Message}");
            await ShowNotification.Instance?.Show(returns[1]);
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
                                                        email = email.text, 
                                                        password = password.text, 
                                                        status = status.text.Replace("Модератор", "moderator").Replace("Админ", "admin") };
        return await GetResponse.FullResponse<RegistrationData, RegistrationResponse>("registration", regData);
    }
}
