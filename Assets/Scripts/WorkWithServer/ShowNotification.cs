using System;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;

public class ShowNotification : MonoBehaviour
{
    [SerializeField] private GameObject notification;
    [SerializeField] private TMP_Text notificationLabel;
    public static ShowNotification Instance { get; private set; }

    private CancellationTokenSource _cts;
    private void Awake()
    {
        Instance = this;
    }
    public async Task Show(string text)
    {
        CloseToken();
        _cts = new CancellationTokenSource();

        var token = _cts.Token;

        notificationLabel.text = text;
        notification.SetActive(true);

        try
        {
            await Task.Delay(3000, token);
            notification.SetActive(false);
        }
        catch (OperationCanceledException)
        {
        }
    }

    public void Hide()
    {
        CloseToken();
        notification.SetActive(false);
    }

    private void OnDestroy()
    {
        CloseToken();
    }
    private void CloseToken()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }
}
