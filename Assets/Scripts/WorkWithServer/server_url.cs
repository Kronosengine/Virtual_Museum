using System;
using System.Collections;
using System.Collections.Generic;
using System.Net.Http;
using UnityEngine;

public static class AppConfig
{
    private const string SERVER_LOCAL_URL = "http://127.0.0.1:3000";
    private const string SERVER_URL = "http://201.24.62.100:3000";
    private const string MODE = "";
    public static string URL
    {
        get
        {
            if (SERVER_LOCAL_URL != "" && MODE == "test" || SERVER_URL == "")
            {
                return SERVER_LOCAL_URL;
            }
            return SERVER_URL;
        }
    }
    public static readonly HttpClient Http = new HttpClient
    {
        Timeout = TimeSpan.FromSeconds(20)
    };
}
