using System;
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
    private static Login _instance;
    private Sprite _defaultLoginSprite;
    private readonly string[] returns =
    {
        "Заполните это поле",
        "Ошибка сервера",
        "Неверный формат почты",
        "Пользователь уже существует"
    };
    private void Awake()
    {
        _instance = this;
        if (openLogin != null)
        {
            var img = openLogin.GetComponent<Image>();
            if (img != null) _defaultLoginSprite = img.sprite;
        }
    }
    public static void ResetLoginButtonSprite()
    {
        if (_instance == null || _instance.openLogin == null || _instance._defaultLoginSprite == null) return;
        var img = _instance.openLogin.GetComponent<Image>();
        if (img != null) img.sprite = _instance._defaultLoginSprite;
    }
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
                string err = answer.err?.ToString();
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
            GetUserData.UserData = data;
            Data.Token = null;
            Data.IsInAccount = true;
            await Session.RefreshPermissionsAsync();
            AccountManager.RememberCurrentUser();
            if (tools != null)
            {
                tools.gameObject.SetActive(Session.IsManager);
            }
            RoomEditor.Instance?.OnAccountLogin();
            if (openLogin != null && accImage != null)
            {
                openLogin.GetComponent<Image>().sprite = accImage;
            }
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
