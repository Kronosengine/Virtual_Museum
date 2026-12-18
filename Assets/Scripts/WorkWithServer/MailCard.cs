
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MailCard : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI mailHead;
    [SerializeField] private TextMeshProUGUI time;
    [SerializeField] private Button mail;
    public event Action<MailCard, string> click;
    private Image _image;
    public void Awake()
    {
        mail.onClick.AddListener(() => click?.Invoke(this, Message));
        _image = GetComponent<Image>();
    }
    public int Id { get; set; }
    public string Name { get; set; }
    public string Email { get; set; }
    public string Message { get; set; }
    public string CreatedAt
    {
        get { return time.text; }
        set { time.text = value; }
    }
    public string Type { get; set; }
    public string[] NeedPermissions { get; set; }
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
    public void CreateMail(int id, string name, string email, string message, DateTimeOffset createdAt, string type, string[] permissions, Sprite sprite)
    {
        Id = id;
        mailHead.text = $"{name} ({email})";
        Name = name;
        Email = email;
        Message = message;
        CreatedAt = createdAt.ToString();
        Type = type;
        NeedPermissions = permissions;
        CurrentSprite = sprite;
    }
}
