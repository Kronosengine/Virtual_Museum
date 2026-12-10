using System;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ConfirmationEmail : MonoBehaviour
{
    [SerializeField] private TMP_InputField code;
    [SerializeField] private Button resend;
    [SerializeField] private Button resume;
    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private TextMeshProUGUI codeError;
    [SerializeField] private GameObject windowLogin;
    [SerializeField] private GameObject windowRegister;
    [SerializeField] private GameObject windowCode;
    [SerializeField] private Button goBack;
    public static ConfirmationEmail Instance { get; private set; }
    private readonly string[] returns =
    {
        "Заполните это поле",
        "Ошибка сервера",
        "Неверный формат кода",
        "Неверный код",
        "Поле кода должно быть заполнено"
    };
    private void Awake()
    {
        Instance = this;
    }
    private DateTimeOffset _expiresAt;
    private bool _active;

    public bool IsExpired => !_active || DateTimeOffset.UtcNow >= _expiresAt;

    public void StartTimer(int seconds)
    {
        _expiresAt = DateTimeOffset.UtcNow.AddSeconds(seconds);
        _active = true;
        timerText.gameObject.SetActive(true);
        resend.gameObject.SetActive(false);
    }

    private void ResetTimer(string resetText = "00:00")
    {
        _active = false;
        _expiresAt = DateTimeOffset.MinValue;
        if (timerText != null)
        {
            timerText.text = resetText;
        }
    }

    private void Update()
    {
        if (!_active) return;

        TimeSpan left = _expiresAt - DateTimeOffset.UtcNow;
        if (left <= TimeSpan.Zero)
        {
            ResetTimer("00:00");
            timerText.gameObject.SetActive(false);
            resend.gameObject.SetActive(true);
            return;
        }

        timerText.text = $"{(int)left.TotalMinutes:D2}:{left.Seconds:D2}";
    }
    private void ClearAll()
    {
        code.text = "";
        codeError.text = "";
    }
    private void OnDisableWindow()
    {
        ClearAll();
        ResetTimer();
        ShowNotification.Instance?.Hide();
        windowCode.SetActive(false);
    }
    private void OnGoBackClick()
    {
        OnDisableWindow();
        if (Data.From == WindowFrom.Registration)
        {
            windowRegister.SetActive(true);
        }
        else
        {
            windowLogin.SetActive(true);
        }
        GoBackClick();
    }
    private void OnResendClick()
    {
        _ = ResendClick();
    }
    private void OnResumeClick()
    {
        _ = ConfirmClick();
    }
    private void OnEnable()
    {
        resend.onClick.RemoveAllListeners();
        resume.onClick.RemoveAllListeners();
        goBack.onClick.RemoveAllListeners();
        resend.onClick.AddListener(OnResendClick);
        resume.onClick.AddListener(OnResumeClick);
        goBack.onClick.AddListener(OnGoBackClick);
    }
    private void GoBackClick()
    {
        TokenData tokenData = new TokenData();
        GetResponse.EmptyResponse("deleteWaiting", tokenData);
    }
    private async Task<ConfirmationEmailResponse> ResendCode()
    {
        TokenData tokenData = new TokenData();
        return await GetResponse.FullResponse<TokenData, ConfirmationEmailResponse>("updateCode", tokenData);
    }
    private async Task<ConfirmationEmailResponse> CheckCodeIfFromRegistration()
    {
        ConfirmationEmailData emailData = new ConfirmationEmailData { code = code.text };
        return await GetResponse.FullResponse<ConfirmationEmailData, ConfirmationEmailResponse>("registration/checkCode", emailData);

    }
    private async Task<ConfirmationEmailResponse> CheckCodeIfFromLogin()
    {
        UpdatePasswordData passwordData = new UpdatePasswordData { code = code.text };
        return await GetResponse.FullResponse<UpdatePasswordData, ConfirmationEmailResponse>("registration/updatePassword", passwordData);
    }
    private async Task ResendClick()
    {
        resend.interactable = false;
        try
        {
            ConfirmationEmailResponse result = await ResendCode();
            if (!result.ok)
            {
                await ShowNotification.Instance?.Show(result.res);
                return;
            }
            StartTimer(120);
        }
        catch (Exception ex)
        {
            Debug.Log($"Request failed: {ex.Message} | Inner: {ex.InnerException?.Message}");
            await ShowNotification.Instance?.Show(returns[1]);
        }
        finally
        {
            if (this != null && resend != null)
            {
                resend.interactable = true;
            }
        }
    }
    private async Task ConfirmClick()
    {
        bool textIsEmpty = false;
        codeError.text = "";
        if (code.text.Trim() == "")
        {
            codeError.text = returns[0];
            textIsEmpty = true;
        }
        if (textIsEmpty)
        {
            return;
        }
        resume.interactable = false;
        try
        {
            ConfirmationEmailResponse result = Data.From == WindowFrom.Registration
                ? await CheckCodeIfFromRegistration()
                : await CheckCodeIfFromLogin();
            if (!result.ok)
            {
                if (result.res == "Поле кода должно быть заполнено")
                {
                    codeError.text = returns[0];
                }
                else if (result.res == "Неверный код" || result.res == "Неверный формат кода" || result.res == "Код устарел")
                {
                    codeError.text = result.res;
                }
                else
                {
                    await ShowNotification.Instance?.Show(result.res);
                }
                return;
            }
            Data.IsNotEndRegistration = false;
            OnDisableWindow();
            windowLogin.SetActive(true);
        }
        catch (Exception ex)
        {
            Debug.Log($"Request failed: {ex.Message} | Inner: {ex.InnerException?.Message}");
            await ShowNotification.Instance?.Show(returns[1]);
        }
        finally
        {
            if (this != null && resume != null)
            {
                resume.interactable = true;
            }
        }
    }
}
