using UnityEngine;

public class UpdatePasswordData
{
    public string token { get; private set; } = Data.Token;
    public string code { get; set; } = "";
}
