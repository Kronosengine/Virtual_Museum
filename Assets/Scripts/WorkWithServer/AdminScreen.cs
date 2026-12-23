using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using Unity.Burst.Intrinsics;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

public class AdminScreen : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI nameInfo;
    [SerializeField] private TextMeshProUGUI emailInfo;
    [SerializeField] private GameObject userPrefab;
    [SerializeField] private Transform usersPrefabsConteiner;
    [SerializeField] private GameObject keysPrefab;
    [SerializeField] private Transform keysPrefabsConteiner;
    [SerializeField] private Button save;
    [SerializeField] private Button ban;
    [SerializeField] private GameObject adminScreen;
    [SerializeField] private GameObject loginScreen;
    [SerializeField] private Sprite activeCard;
    [SerializeField] private Sprite passiveCard;
    [SerializeField] private Sprite okSprite;
    [SerializeField] private Sprite notSprite;
    [SerializeField] private Button openEmail;
    [SerializeField] private GameObject emailObject;
    [SerializeField] private Transform onlyMessages;
    [SerializeField] private GameObject emailPrefab;
    [SerializeField] private GameObject emailInfoObject;
    [SerializeField] private TextMeshProUGUI infoText;
    [SerializeField] private Button infoYes;
    [SerializeField] private Button infoNo;
    [SerializeField] private Sprite mailActive;
    [SerializeField] private Sprite mailPassive;
    [SerializeField] private GameObject infoModerBlock;
    [SerializeField] private Sprite banSprite;
    [SerializeField] private Sprite notBanSprite;
    [SerializeField] private Button closeAcc;
    [SerializeField] private TextMeshProUGUI adminName;
    [SerializeField] private TextMeshProUGUI adminEmail;
    private bool isEmailOpen = false;
    private ModeratorCard currentCard = null;
    private MailCard currentMail = null;
    private string[] keys;
    private List<string> currentPermissions;
    private ModeratorCard updatedCard = null;
    private ModeratorCard isBanCard = null;
    private GameObject infoAdminPanel;
    private GameObject listKeyPanel;
    private const float InfoAdminSideX = 544f;
    private const float InfoAdminSideY = -42f;
    private const float InfoAdminScale = 1.22f;

    private void UpdateInfoAdminPosition()
    {
        if (infoAdminPanel == null) return;
        RectTransform rt = infoAdminPanel.GetComponent<RectTransform>();
        if (rt == null) return;

        rt.localScale = new Vector3(InfoAdminScale, InfoAdminScale, 1f);

        float targetX = InfoAdminSideX;
        RectTransform canvasRt = adminScreen != null ? adminScreen.transform.parent as RectTransform : null;
        if (canvasRt != null)
        {
            float halfCanvasW = canvasRt.rect.width * 0.5f;
            float baseW = rt.rect.width > 1f ? rt.rect.width : 212f;
            float halfCardW = baseW * 0.5f * InfoAdminScale;
            float maxX = halfCanvasW - halfCardW - 12f;
            if (maxX > 133f)
                targetX = Mathf.Min(InfoAdminSideX, maxX);
        }

        rt.anchoredPosition = new Vector2(targetX, InfoAdminSideY);
    }

    private void EnsurePanelRefs()
    {
        if (adminScreen == null) return;
        if (infoAdminPanel == null)
        {
            Transform t = adminScreen.transform.Find("infoAdmin");
            if (t != null) infoAdminPanel = t.gameObject;
        }
        if (listKeyPanel == null)
        {
            Transform t = adminScreen.transform.Find("ListKey");
            if (t != null) listKeyPanel = t.gameObject;
        }
    }

    private void EnsureVerticalFitter(Transform container)
    {
        if (container == null) return;
        var fitter = container.GetComponent<ContentSizeFitter>();
        if (fitter == null) fitter = container.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }
    private void CloseWindow()
    {
        ShowNotification.Instance?.Hide();
        adminScreen.SetActive(false);
        RoomEditor.Instance?.SetToolsButtonVisible(Session.IsManager);
    }
    private void Update()
    {
        if (adminScreen != null && adminScreen.activeSelf && Input.GetKeyDown(KeyCode.Escape))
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
        loginScreen.SetActive(true);
    }
    private async void OpenEmailClick()
    {
        EnsurePanelRefs();
        if (!isEmailOpen)
        {
            emailObject.SetActive(true);
            emailObject.transform.SetAsLastSibling();
            openEmail.GetComponent<RectTransform>().localEulerAngles = new Vector3(0f, 0f, 0f);
            isEmailOpen = true;
            UpdateInfoAdminPosition();
            ClearEmailPanel();
            await WriteEmails();
        }
        else
        {
            emailObject.SetActive(false);
            openEmail.GetComponent<RectTransform>().localEulerAngles = new Vector3(0f, 0f, 180f);
            isEmailOpen = false;
            UpdateInfoAdminPosition();
        }
    }
    private void ClearEmailPanel()
    {
        ClearObject(onlyMessages);
        infoText.text = "";
        emailInfoObject.SetActive(false);
    }
    private async Task WriteEmails()
    {
        try
        {
            MessageResponse response = await GetAllEmail();
            if (!response.ok)
            {
                if (response.err != null)
                {
                    await ShowNotification.Instance?.Show(response.err);
                }
                return;
            }
            if (response.res == null) { return; }
            foreach (var element in response.res)
            {
                CreateMailCard(element);
            }
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            await ShowNotification.Instance?.Show("Ошибка загрузки почты");
        }
    }
    private void CreateMailCard(MessageData message)
    {
        GameObject newPrefab = Instantiate(emailPrefab, onlyMessages, false);
        MailCard card = newPrefab.GetComponent<MailCard>();
        card.CreateMail(message.id, message.name, message.email, message.message, message.created_at, message.type, message.need_permissions, mailPassive);
        card.click += MailCard_Click;
    }

    private void MailCard_Click(MailCard arg1, string arg2)
    {
        if (currentMail == arg1)
        {
            if (currentMail != null)
            {
                currentMail.CurrentSprite = mailPassive;
            }
            currentMail = null;
            emailInfoObject.SetActive(false);
            infoText.text = "";
        }
        else
        {
            if (currentMail != null)
            {
                currentMail.CurrentSprite = mailPassive;
            }
            currentMail = arg1;
            currentMail.CurrentSprite = mailActive;
            infoText.text = arg2;
            emailInfoObject.SetActive(true);
        }
    }

    private async Task<MessageResponse> GetAllEmail()
    {
        return await GetResponse.GetServerResponse<MessageResponse>("getAllMail");
    }
    private void Start()
    {
        ButtonOnPanel.Instance.click += OpenWindowClick;
        save.onClick.AddListener(OnUpdateClick);
        openEmail.onClick.AddListener(OpenEmailClick);
        infoNo.onClick.AddListener(InfoNoClick);
        infoYes.onClick.AddListener(InfoYesClick);
        ban.onClick.AddListener(OnBanClick);
        closeAcc.onClick.AddListener(CloseAcc);
    }
    private void DestroyMessage()
    {
        Destroy(currentMail.gameObject);
        currentMail = null;
        infoText.text = "";
        emailInfoObject.SetActive(false);
    }
    private async void InfoNoClick()
    {
        try
        {
            StandartResponse response = await InfoNo();
            if (!response.ok)
            {
                await ShowNotification.Instance?.Show(response.res);
                return;
            }
            DestroyMessage();
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            await ShowNotification.Instance?.Show("Ошибка сервера");
        }
    }
    private async void OnBanClick()
    {
        try
        {
            isBanCard = currentCard;
            ban.interactable = false;
            StandartResponse response = await BanClickAsk();
            if (!response.ok)
            {
                await ShowNotification.Instance?.Show(response.res);
                return;
            }
            isBanCard.IsBlocked = !isBanCard.IsBlocked;
            ban.GetComponent<Image>().sprite = isBanCard.IsBlocked ? notBanSprite : banSprite;
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            await ShowNotification.Instance?.Show("Ошибка сервера");
        }
        finally
        {
            isBanCard = null;
            ban.interactable = true;
        }
    }
    private async Task<StandartResponse> BanClickAsk()
    {
        BanData data = new BanData { email = currentCard.Email, isBan = !isBanCard.IsBlocked };
        return await GetResponse.FullResponse<BanData, StandartResponse>("ban", data);
    }
    private async Task<StandartResponse> InfoNo()
    {
        Debug.Log(currentMail.Id.ToString() + "  " + currentMail.Type);
        MessageSendData data = new MessageSendData { id = currentMail.Id, messType = currentMail.Type };
        return await GetResponse.FullResponse<MessageSendData, StandartResponse>("notConfirm", data);
    }
    private async void InfoYesClick()
    {
        try
        {
            StandartResponse response = await InfoYes();
            if (!response.ok)
            {
                await ShowNotification.Instance?.Show(response.res);
                return;
            }
            DestroyMessage();
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            await ShowNotification.Instance?.Show("Ошибка сервера");
        }
    }
    private async Task<StandartResponse> InfoYes()
    {
        ConfirmData data = new ConfirmData { id = currentMail.Id, messType = currentMail.Type, permissions = currentMail.NeedPermissions };
        return await GetResponse.FullResponse<ConfirmData, StandartResponse>("confirm", data);
    }
    private async void OpenWindowClick(bool open)
    {
        if (!open || GetUserData.UserData == null || !string.Equals(GetUserData.UserData.status, "admin", StringComparison.OrdinalIgnoreCase)) { return; }
        EnsurePanelRefs();
        EnsureVerticalFitter(usersPrefabsConteiner);
        EnsureVerticalFitter(keysPrefabsConteiner);
        EnsureVerticalFitter(onlyMessages);
        RoomEditor.Instance?.SetToolsButtonVisible(false);
        adminScreen.SetActive(true);
        currentCard = null;
        currentPermissions = null;
        CloseInfo();
        save.gameObject.SetActive(false);
        ClearObject(obj: keysPrefabsConteiner);
        if (infoAdminPanel != null) infoAdminPanel.SetActive(true);
        if (listKeyPanel != null) listKeyPanel.SetActive(false);
        isEmailOpen = false;
        UpdateInfoAdminPosition();
        if (openEmail != null) openEmail.GetComponent<RectTransform>().localEulerAngles = new Vector3(0f, 0f, 180f);
        emailObject.SetActive(false);
        adminName.text = GetUserData.UserData.name;
        adminEmail.text = GetUserData.UserData.email;
        await LoadModers();
        await CheckKeys();
    }
    private void ClearObject(Transform obj)
    {
        for (int i = obj.childCount - 1; i >= 0; i--)
        {
            Destroy(obj.GetChild(i).gameObject);
        }
    }
    private async Task LoadModers()
    {
        try
        {
            ClearObject(usersPrefabsConteiner);
            GetModersResponse response = await GetModers();
            if (!response.ok)
            {
                if (response.err != null)
                {
                    await ShowNotification.Instance?.Show(response.err);
                }
                return;
            } 
            if (response.res == null) { return; }
            foreach (var element in response.res)
            {
                CreateNewModerCards(element.email, element.name, element.permissions, element.is_blocked);
            }
        }
        catch (Exception ex)
        {
            Debug.Log($"Request failed: {ex.Message} | Inner: {ex.InnerException?.Message}");
            await ShowNotification.Instance?.Show("Ошибка сервера");
        }
    }
    private void CreateNewModerCards(string email, string name, string[] permissions, bool block)
    {
        GameObject newPrefab = Instantiate(userPrefab, usersPrefabsConteiner, false);
        ModeratorCard card = newPrefab.GetComponent<ModeratorCard>();
        card.CurrentSprite = passiveCard;
        card.UpdateData(email, name, permissions, block);
        card.click += Card_click;

    }

    private void Card_click(ModeratorCard obj)
    {
        EnsurePanelRefs();
        if (currentCard == obj)
        {
            currentCard.CurrentSprite = passiveCard;
            currentCard = null;
            currentPermissions = null;
            save.gameObject.SetActive(false);
            CloseInfo();
            ClearObject(obj: keysPrefabsConteiner);
            if (listKeyPanel != null) listKeyPanel.SetActive(false);
            if (infoAdminPanel != null) infoAdminPanel.SetActive(true);
        }
        else
        {
            if (currentCard != null)
            {
                currentCard.CurrentSprite = passiveCard;
            }
            currentCard = obj;
            obj.CurrentSprite = activeCard;
            save.gameObject.SetActive(false);
            if (infoAdminPanel != null) infoAdminPanel.SetActive(true);
            if (listKeyPanel != null) listKeyPanel.SetActive(true);
            UpdateInfoAdminPosition();
            OpenInfo();
            nameInfo.text = currentCard.Name;
            emailInfo.text = currentCard.Email;
            ban.GetComponent<Image>().sprite = currentCard.IsBlocked ? notBanSprite : banSprite;
            currentPermissions = (currentCard.Permissions ?? Array.Empty<string>()).ToList();
            ClearObject(obj: keysPrefabsConteiner);
            CreateKeysContainer();
        }
    }
    private void CreateKeysContainer()
    {
        if (keys == null) return;
        EnsureVerticalFitter(keysPrefabsConteiner);
        foreach (var key in keys)
        {
            GameObject newPrefab = Instantiate(keysPrefab, keysPrefabsConteiner, false);
            KeyPrefabCode keyView = newPrefab.GetComponent<KeyPrefabCode>();
            string displayName = Session.FormatKeyDisplayName(key);
            keyView.Text = key;
            keyView.SetData(displayName, okSprite);
            if (currentPermissions != null)
            {
                if (currentPermissions.Contains(key, StringComparer.OrdinalIgnoreCase))
                {
                    keyView.UpdateSprite(notSprite);
                }
                else
                {
                    keyView.UpdateSprite(okSprite);
                }
            }
            keyView.click += KeyView_click;
        }
        if (keysPrefabsConteiner is RectTransform rt)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
        }
    }
    private void KeyView_click(KeyPrefabCode obj)
    {
        if (updatedCard != null) { return; }
        if (currentPermissions.Contains(obj.Text))
        {
            currentPermissions.Remove(obj.Text);
            obj.UpdateSprite(okSprite);
        }
        else
        {
            currentPermissions.Add(obj.Text);
            obj.UpdateSprite(notSprite);
        }
        var original = currentCard.Permissions ?? Array.Empty<string>();
        bool changed = currentPermissions.Count != original.Length
            || !currentPermissions.OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
                .SequenceEqual(original.OrderBy(k => k, StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase);
        save.gameObject.SetActive(changed);
    }
    private async Task CheckKeys()
    {
        try
        {
            PermissionsResponse response = await LoadAllKeys();
            if (!response.ok)
            {
                if (response.res != null)
                {
                    await ShowNotification.Instance?.Show(response.res);
                }
                return;
            }
            keys = Session.EnsureMandatoryKeys(response.permission);
        }
        catch (Exception ex)
        {
            Debug.Log($"Request failed: {ex.Message} | Inner: {ex.InnerException?.Message}");
            await ShowNotification.Instance?.Show("Ошибка сервера");
        }
    }
    private void OnUpdateClick()
    {
        _ = UpdateClick();
    }
    private async Task UpdateClick()
    {
        try
        {
            updatedCard = currentCard;
            save.interactable = false;
            StandartResponse response = await UpdatePermissions();
            if (!response.ok)
            {
                await ShowNotification.Instance?.Show(response.res);
                return;
            }
            currentCard.Permissions = currentPermissions.ToArray();
            save.gameObject.SetActive(false);
            await ShowNotification.Instance?.Show("Успешное обновление");
        }
        catch (Exception ex)
        {
            Debug.Log($"Request failed: {ex.Message} | Inner: {ex.InnerException?.Message}");
            await ShowNotification.Instance?.Show("Ошибка сервера");
        }
        finally
        {
            save.interactable = true;
            updatedCard = null;
        }
    }
    private async Task<PermissionsResponse> LoadAllKeys()
    {
        return await GetResponse.GetServerResponse<PermissionsResponse>("getAllKeys");
    }
    private void CloseInfo()
    {
        nameInfo.gameObject.SetActive(false);
        emailInfo.gameObject.SetActive(false);
        ban.gameObject.SetActive(false);
    }
    private void OpenInfo()
    {
        nameInfo.gameObject.SetActive(true);
        emailInfo.gameObject.SetActive(true);
        ban.gameObject.SetActive(true);
    }
    private async Task<GetModersResponse> GetModers()
    {
        return await GetResponse.GetServerResponse<GetModersResponse>("getModers");
    }
    private async Task<StandartResponse> UpdatePermissions()
    {
        UpdatePermissionsData data = new UpdatePermissionsData { email = currentCard.Email, permissions = currentPermissions.ToArray() };
        return await GetResponse.FullResponse<UpdatePermissionsData, StandartResponse>("updatePermissions", data);
    }
}
