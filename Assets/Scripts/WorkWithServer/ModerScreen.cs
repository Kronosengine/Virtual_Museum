using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ModerScreen : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI name;
    [SerializeField] private TextMeshProUGUI email;
    [SerializeField] private GameObject prefab;
    [SerializeField] private Transform prefabsConteiner;
    [SerializeField] private Sprite okSprite;
    [SerializeField] private Sprite notSprite;
    [SerializeField] private Sprite blockSprite;
    [SerializeField] private Button toolsButton;
    [SerializeField] private Button upButton;
    [SerializeField] private Button sendButton;
    [SerializeField] private GameObject moderWindow;
    [SerializeField] private GameObject loginWindow;
    [SerializeField] private Button closeButton;
    private string[] currentKeys;
    List<string> selectedKeys;
    private void Start()
    {
        ButtonOnPanel.Instance.click += OpenWindowClick;
        upButton.onClick.AddListener(OnUpButtonClick);
        sendButton.onClick.AddListener(OnSendButtonClick);
        closeButton.onClick.AddListener(CloseAcc);
    }
    private void OnUpButtonClick()
    {
        _ = SendUpdateStatus();
    }
    private void OnSendButtonClick()
    {
        _ = SendPermissions();
    }
    private void CloseWindow()
    {
        ShowNotification.Instance?.Hide();
        moderWindow.SetActive(false);
        if (toolsButton != null)
        {
            toolsButton.gameObject.SetActive(Session.IsManager);
        }
    }
    private void Update()
    {
        if (moderWindow != null && moderWindow.activeSelf && Input.GetKeyDown(KeyCode.Escape))
        {
            CloseWindow();
        }
    }
    private void CloseAcc()
    {
        GetUserData.UserData = null;
        Data.IsInAccount = false;
        Session.Clear();
        RoomEditor.Instance?.OnAccountLogout();
        Login.ResetLoginButtonSprite();
        CloseWindow();
        loginWindow.SetActive(true);
    }
    private async void OpenWindowClick(bool open)
    {
        if (!open || GetUserData.UserData == null || !string.Equals(GetUserData.UserData.status, "moderator", StringComparison.OrdinalIgnoreCase)) { return; }
        Debug.Log(open);
        Debug.Log(GetUserData.UserData.status);
        if (toolsButton != null) toolsButton.gameObject.SetActive(false);
        name.text = GetUserData.UserData.name;
        email.text = GetUserData.UserData.email;
        selectedKeys = new List<string>();
        sendButton.gameObject.SetActive(false);
        moderWindow.SetActive(true);
        currentKeys = null;
        await LoadKeysWindow();
    }
    private async Task<PermissionsResponse> LoadAllKeys()
    {
        return await GetResponse.GetServerResponse<PermissionsResponse>("getAllKeys");
    }
    private async Task<PermissionsResponse> LoadCurrentKeys()
    {
        TokenData tokenData = new TokenData();
        return await GetResponse.FullResponse<TokenData, PermissionsResponse>("getPermissions", tokenData);
    }
    private async Task LoadKeysWindow()
    {
        try
        {
            sendButton.interactable = false;
            for (int i = prefabsConteiner.childCount - 1; i >= 0; i--)
            {
                Destroy(prefabsConteiner.GetChild(i).gameObject);
            }
            Debug.Log(GetUserData.UserData.token);
            PermissionsResponse allKeys = await LoadAllKeys();
            PermissionsResponse currentKeys = await LoadCurrentKeys();
            if (!allKeys.ok)
            {
                if (allKeys.res != null)
                {
                    await ShowNotification.Instance?.Show(allKeys.res);
                }
                return;
            }
            if (!currentKeys.ok)
            {
                if (currentKeys.res != null)
                {
                    await ShowNotification.Instance?.Show(currentKeys.res);
                }
                return;
            }
            Debug.Log($"hello: {allKeys.permission}");
            Debug.Log($"hello: {currentKeys.permission}");
            this.currentKeys = currentKeys.permission;
            Session.SetPermissions(currentKeys.permission);
            if (allKeys.permission == null) { return; }
            foreach (var key in allKeys.permission)
            {
                GameObject newPrefab = Instantiate(prefab, prefabsConteiner, false);
                KeyPrefabCode keyView = newPrefab.GetComponent<KeyPrefabCode>();
                keyView.Text = key;
                keyView.SetData(key, okSprite);
                if (currentKeys.permission != null)
                {
                    if (currentKeys.permission.Contains(key))
                    {
                        keyView.IsActive = false;
                        keyView.SetData(key, blockSprite);
                    }
                    else
                    {
                        keyView.IsActive = true;
                    }
                }
                keyView.click += KeyView_click;
            }
        }
        catch (Exception ex)
        {
            Debug.Log($"Request failed: {ex.Message} | Inner: {ex.InnerException?.Message}");
            await ShowNotification.Instance?.Show("Ошибка сервера");
        }
        finally
        {
            sendButton.interactable = true;
        }
    }
    private async Task SendPermissions()
    {
        try
        {
            StandartResponse response = await SendPermissionsAsk();
            if (!response.ok)
            {
                await ShowNotification.Instance?.Show(response.res);
                return;
            }
            await ShowNotification.Instance?.Show("Заявка отправлена");
        }
        catch (Exception ex)
        {
            Debug.Log($"Request failed: {ex.Message} | Inner: {ex.InnerException?.Message}");
            await ShowNotification.Instance?.Show("Ошибка сервера");
        }
    }
    private async Task SendUpdateStatus()
    {
        try
        {
            upButton.interactable = false;
            StandartResponse response = await SendUpdateStatusAsk();
            if (!response.ok)
            {
                await ShowNotification.Instance?.Show(response.res);
                return;
            }
            await ShowNotification.Instance?.Show("Заявка отправлена");
        }
        catch (Exception ex)
        {
            Debug.Log($"Request failed: {ex.Message} | Inner: {ex.InnerException?.Message}");
            await ShowNotification.Instance?.Show("Ошибка сервера");
        }
        finally
        {
            upButton.interactable = true;
        }
    }
    private async Task<StandartResponse> SendUpdateStatusAsk()
    {
        TokenData tokenData = new TokenData();
        return await GetResponse.FullResponse<TokenData, StandartResponse>("requestUpdateStatus", tokenData);
    }
    private async Task<StandartResponse> SendPermissionsAsk()
    {
        string[] newPermissions = (currentKeys ?? Array.Empty<string>())
                .Union(selectedKeys)
                .ToArray();
        SendPermissionsData send = new SendPermissionsData { permissions = newPermissions };
        return await GetResponse.FullResponse<SendPermissionsData, StandartResponse>("sendPermissions", send);
    }
    private void KeyView_click(KeyPrefabCode keyView)
    {
        if (keyView.IsActive)
        {
            keyView.IsSelected = !keyView.IsSelected;
            if (keyView.IsSelected)
            {
                selectedKeys.Add(keyView.Text);
                keyView.UpdateSprite(notSprite);
                sendButton.gameObject.SetActive(true);
            }
            else
            {
                if (selectedKeys.Contains(keyView.Text))
                {
                    selectedKeys.Remove(keyView.Text);
                }
                keyView.UpdateSprite(okSprite);
                if (selectedKeys.Count == 0)
                {
                    sendButton.gameObject.SetActive(false);
                }
            }
        }
    }
}
