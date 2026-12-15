using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class ModerScreen : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI name;
    [SerializeField] private TextMeshProUGUI email;
    private void Start()
    {
        ButtonOnPanel.Instance.click += OpenWindowClick;
    }
    private void OpenWindowClick(bool open)
    {
        Debug.Log(open);
        if (!open) { return; }
        name.text = GetUserData.UserData.name;
        email.text = GetUserData.UserData.email;
    }
}
