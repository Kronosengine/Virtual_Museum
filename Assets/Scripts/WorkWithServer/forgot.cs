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
    [SerializeField] private TMP_InputField email;
    [SerializeField] private TMP_InputField password;
    [SerializeField] private UnityEngine.UI.Button onLogin;
    [SerializeField] private UnityEngine.UI.Button rewritePass;
    [SerializeField] private UnityEngine.UI.Button eye;
    [SerializeField] private TextMeshProUGUI emailError;
    [SerializeField] private TextMeshProUGUI passwordError;
    [SerializeField] private GameObject windowLogin;
    [SerializeField] private GameObject windowForgot;
    [SerializeField] private GameObject windowCode;
    private readonly string[] returns =
    {
        "Заполните это поле",
        "Ошибка сервера",
        "Неверный формат почты",
        "Пользователь не найден"
    };
    private void ClearAll()
    {
        email.text = "";
        password.text = "";
        emailError.text = "";
        passwordError.text = "";
    }
    private void OnForgotClick()
    {
        _ = ForgotClick();
    }
    private void OnLoginClick()
    {
        OnDisableWindow();
        windowLogin.SetActive(true);
    }
    private void OnEnable()
    {
        rewritePass.onClick.RemoveAllListeners();
        onLogin.onClick.RemoveAllListeners();
        rewritePass.onClick.AddListener(OnForgotClick);
        onLogin.onClick.AddListener(OnLoginClick);
    }
    private void OnDisableWindow()
    {
        ClearAll();
        CloseOrOpenPass.Instance?.ButtonParentClose(eye);
        ShowNotification.Instance?.Hide();
        windowForgot.SetActive(false);
    }
    private async Task ForgotClick()
    {
        bool textIsEmpty = false;
        emailError.text = "";
        passwordError.text = "";
        if (email.text.Trim() == "")
        {
            emailError.text = returns[0];
            textIsEmpty = true;
        }
        if (password.text.Trim() == "")
        {
            passwordError.text = returns[0];
            textIsEmpty = true;
        }
        if (textIsEmpty) { return; }
        rewritePass.interactable = false;
        try
        {
            StandartResponse response = await AskServer();
            if (response.ok)
            {
                OnDisableWindow();
                Data.Token = response.res;
                Data.IsNotEndRegistration = true;
                Data.From = WindowFrom.Login;
                windowCode.SetActive(true);
                ConfirmationEmail.Instance?.StartTimer(120);

            }
            else
            {
                if (response.res == "Неверный формат почты" || response.res == "Пользователь не найден")
                {
                    emailError.text = response.res;
                }
                else
                {
                    await ShowNotification.Instance?.Show(response.res);
                }
            }
        }
        catch (Exception ex)
        {
            Debug.Log($"Request failed: {ex.Message} | Inner: {ex.InnerException?.Message}");
            await ShowNotification.Instance?.Show(returns[1]);
        }
        finally
        {
            if (this != null && rewritePass != null)
            {
                rewritePass.interactable = true;
            }
        }
    }
    private async Task<StandartResponse> AskServer()
    {
        ForgotData forgotData = new ForgotData()
        {
            email = email.text,
            password = password.text,
        };
        return await GetResponse.FullResponse<ForgotData, StandartResponse>("updatePassword", forgotData);
    }
}
