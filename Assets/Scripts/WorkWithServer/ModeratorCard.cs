using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ModeratorCard : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI moderName;
    [SerializeField] private Button button;
    public event Action<ModeratorCard> click;
    private Image _image;
    public void Awake()
    {
        button.onClick.AddListener(() => click?.Invoke(this));
        _image = GetComponent<Image>();
    }
    public string Email { get; set; }
    public string Name { get { return moderName.text; } set { moderName.text = value; } }
    public string[] Permissions { get; set; }
    public bool IsBlocked { get; set; }
    public Sprite CurrentSprite
    {
        set
        {
            if (_image != null && value != null)
            {
                _image.sprite = value;
            }
        }
    }
    public void UpdateData(string email, string name, string[] permissions, bool isBlocked)
    {
        Email = email;
        Name = name;
        Permissions = permissions;
        IsBlocked = isBlocked;
    }
}
