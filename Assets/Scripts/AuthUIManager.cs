using UnityEngine;
using UnityEngine.UI;

public class AuthUIManager : MonoBehaviour
{
    [Header("Окна и затемнение")]
    [SerializeField] private GameObject windowLogin;
    [SerializeField] private GameObject windowRegister;
    [SerializeField] private GameObject windowForgot;
    [SerializeField] private GameObject dimBackground; // Объект Dim

    [Header("Кнопки переключения")]
    [SerializeField] private Button topPanelLoginButton;  // Кнопка "Вход" на верхней панели (в Panel)
    [SerializeField] private Button buttonToRegister;     // В WindowLogin -> ButtonReg
    [SerializeField] private Button buttonToForgot;       // В WindowLogin -> ButtonForgot
    [SerializeField] private Button buttonRegisterToLog;  // В WindowRegister -> ButtonToLog
    [SerializeField] private Button buttonForgotToLog;    // В WindowForgot -> ButtonBackToLog

    private void Start()
    {
        if (topPanelLoginButton != null)
            topPanelLoginButton.onClick.AddListener(OpenLogin);

        if (buttonToRegister != null)
            buttonToRegister.onClick.AddListener(OpenRegister);

        if (buttonToForgot != null)
            buttonToForgot.onClick.AddListener(OpenForgot);

        if (buttonRegisterToLog != null)
            buttonRegisterToLog.onClick.AddListener(OpenLogin);

        if (buttonForgotToLog != null)
            buttonForgotToLog.onClick.AddListener(OpenLogin);

        // При старте ничего не открываем — ждём нажатия на кнопку в верхней панели
        CloseAllWindows();
    }

    private void Update()
    {
        // Если нажали Escape и при этом открыто хотя бы одно из окон — закрываем всё
        if (Input.GetKeyDown(KeyCode.Escape) && IsAnyWindowOpen())
        {
            CloseAllWindows();
        }
    }

    public bool IsAnyWindowOpen()
    {
        return (windowLogin != null && windowLogin.activeSelf) ||
               (windowRegister != null && windowRegister.activeSelf) ||
               (windowForgot != null && windowForgot.activeSelf);
    }

    public void OpenLogin()
    {
        SetActiveWindow(windowLogin);
    }

    public void OpenRegister()
    {
        SetActiveWindow(windowRegister);
    }

    public void OpenForgot()
    {
        SetActiveWindow(windowForgot);
    }

    public void CloseAllWindows()
    {
        if (windowLogin != null) windowLogin.SetActive(false);
        if (windowRegister != null) windowRegister.SetActive(false);
        if (windowForgot != null) windowForgot.SetActive(false);
        if (dimBackground != null) dimBackground.SetActive(false);
    }

    private void SetActiveWindow(GameObject targetWindow)
    {
        if (windowLogin != null) windowLogin.SetActive(windowLogin == targetWindow);
        if (windowRegister != null) windowRegister.SetActive(windowRegister == targetWindow);
        if (windowForgot != null) windowForgot.SetActive(windowForgot == targetWindow);

        if (dimBackground != null) dimBackground.SetActive(targetWindow != null);
    }
}