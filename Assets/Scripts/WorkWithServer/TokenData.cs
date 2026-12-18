
public class TokenData
{
    public string token { get; private set; } = GetUserData.UserData.token == null ? Data.Token : GetUserData.UserData.token;
}
