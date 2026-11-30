using System;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;

// Кто сейчас в приложении: обычный пользователь или менеджер.
// Пока всё локально: пароль менеджера лежит в Content/manager.pass (хранится хэш).
// Пароль по умолчанию: museum (создаётся при первом входе). Когда подключим сервер, вход будет через него, а интерфейс останется тот же.
public static class Session
{
    private const string DefaultPassword = "museum";

    public static bool IsManager { get; private set; }

    static string PassFile
    {
        get { return Path.Combine(ContentStore.Root, "manager.pass"); }
    }

    public static bool Login(string password)
    {
        try
        {
            EnsurePassFile();
            string[] lines = File.ReadAllLines(PassFile);
            byte[] salt = Convert.FromBase64String(lines[0]);
            if (Hash(password ?? "", salt) == lines[1].Trim())
            {
                IsManager = true;
                return true;
            }
        }
        catch (Exception e)
        {
            Debug.LogError("Ошибка при проверке пароля менеджера: " + e.Message);
        }
        return false;
    }

    public static void Logout()
    {
        IsManager = false;
    }

    static void EnsurePassFile()
    {
        if (File.Exists(PassFile)) return;

        Directory.CreateDirectory(ContentStore.Root);
        byte[] salt = new byte[16];
        using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
        File.WriteAllText(PassFile, Convert.ToBase64String(salt) + "\n" + Hash(DefaultPassword, salt));
    }

    static string Hash(string password, byte[] salt)
    {
        using (Rfc2898DeriveBytes kdf = new Rfc2898DeriveBytes(password, salt, 10000))
            return Convert.ToBase64String(kdf.GetBytes(32));
    }
}
