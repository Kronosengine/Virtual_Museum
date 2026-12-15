using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ButtonOnPanel : MonoBehaviour
{
    [SerializeField] private Button panelAcc;
    [SerializeField] private GameObject loginScreen;
    [SerializeField] private GameObject moderScreen;
    public static ButtonOnPanel Instance { get; private set; }
    private void Awake()
    {
        Instance = this;
    }
    public event Action<bool> click;
    private void Start()
    {
        panelAcc.onClick.AddListener(ButtonClick);
    }
    private void ButtonClick()
    {
        if (Data.IsInAccount)
        {
            moderScreen.SetActive(true);
            click?.Invoke(true);
        }
        else
        {
            loginScreen.SetActive(true);
            click?.Invoke(false);
        }
    }
}
