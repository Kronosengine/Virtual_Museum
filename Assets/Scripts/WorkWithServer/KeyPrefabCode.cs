using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class KeyPrefabCode : MonoBehaviour
{
    [SerializeField] private TMP_Text _titleText;
    [SerializeField] private Image _iconImage;
    [SerializeField] private Button button;
    public event Action<KeyPrefabCode> click;
    public void Awake()
    {
        button.onClick.AddListener(() => click?.Invoke(this));
    }
    public void OnDestroy()
    {
        button.onClick.RemoveAllListeners();
    }
    public bool IsActive { get; set; } = true;
    public string Text { get; set; }
    public bool IsSelected { get; set; } = false;
    public void SetData(string title, Sprite icon)
    {
        Debug.Log(title);
        if (_titleText != null)
            Debug.Log(_titleText.text);
            _titleText.text = title;

        if (_iconImage != null)
            _iconImage.sprite = icon;
    }
    public void UpdateSprite(Sprite sprite)
    {
        _iconImage.sprite = sprite;
    }
}
