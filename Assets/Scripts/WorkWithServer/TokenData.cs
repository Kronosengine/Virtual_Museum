public class TokenData
{
    public string token { get; private set; } = GetUserData.UserData != null && GetUserData.UserData.token != null
        ? GetUserData.UserData.token
        : Data.Token;
}
