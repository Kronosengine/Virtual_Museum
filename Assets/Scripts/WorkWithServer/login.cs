using Newtonsoft.Json;
using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
public class Login : MonoBehaviour
{
    [SerializeField] private TMP_InputField username;
    [SerializeField] private TMP_InputField password;
    [SerializeField] private UnityEngine.UI.Button eye;
    [SerializeField] private UnityEngine.UI.Button login;
    [SerializeField] private UnityEngine.UI.Button registration;
    [SerializeField] private UnityEngine.UI.Button rewritePass;
    [SerializeField] private TextMeshProUGUI usernameError;
    [SerializeField] private TextMeshProUGUI passwordError;
    [SerializeField] private GameObject windowLogin;
    [SerializeField] private GameObject windowRegister;
    [SerializeField] private GameObject windowForgot;
    [SerializeField] private Button tools;
    [SerializeField] private Sprite accImage;
    [SerializeField] private Button openLogin;
    private readonly string[] returns =
    {
        "Заполните это поле",
        "Ошибка сервера",
        "Неверный формат почты",
        "Пользователь уже существует"
    };
    private void ClearAll()
    {
        username.text = "";
        password.text = "";
        usernameError.text = "";
        passwordError.text = "";
    }
    private void OnLoginClick()
    {
        _ = LoginClick();
    }
    private void OnRegClick()
    {
        OnDisableWindow();
        windowRegister.SetActive(true);
    }
    private void OnForgotClick()
    {
        OnDisableWindow();
        windowForgot.SetActive(true);
    }
    private void OnEnable()
    {
        login.onClick.RemoveAllListeners();
        registration.onClick.RemoveAllListeners();
        rewritePass.onClick.RemoveAllListeners();
        login.onClick.AddListener(OnLoginClick);
        registration.onClick.AddListener(OnRegClick);
        rewritePass.onClick.AddListener(OnForgotClick);
    }
    private void OnDisableWindow()
    {
        ClearAll();
        CloseOrOpenPass.Instance?.ButtonParentClose(eye);
        ShowNotification.Instance?.Hide();
        windowLogin.SetActive(false);
    }
    private async Task LoginClick()
    {
        usernameError.text = "";
        passwordError.text = "";
        bool textIsEmpty = false;
        if (username.text.Trim() == "")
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
        login.interactable = false;
        try
        {
            AuthResponse answer = await AskServer(username.text, password.text);

            if (!answer.ok)
            {
                string err = answer.res?.ToString();
                if (err == "Неверный формат почты" || err == "Пользователь уже существует")
                {
                    usernameError.text = err;
                }
                else
                {
                    await ShowNotification.Instance?.Show(err);
                }
                return;
            }
            var data = answer.res;
            Data.Token = data?["token"]?.ToString();
            if (data?["status"]?.ToString() == "moderator")
            {
                Data.Status = UserStatus.Moderator;
            }
            else
            {
                Data.Status = UserStatus.Admin;
            }
            if (Data.Status == UserStatus.Moderator)
            {
                tools.gameObject.SetActive(true);
            }
            openLogin.GetComponent<Image>().sprite = accImage;
            OnDisableWindow();
        }
        catch (Exception ex)
        {
            Debug.Log($"Request failed: {ex.Message} | Inner: {ex.InnerException?.Message}");
            await ShowNotification.Instance?.Show(returns[1]);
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
        LoginData loginData = new LoginData() { email = usernameTxt, password = passwordTxt };
        return await GetResponse.FullResponse<LoginData, AuthResponse>("login", loginData);
    }
}
