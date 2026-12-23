public class SendPermissionsData
{
    public string[] permissions { get; set; }
    public string token { get; private set; } = GetUserData.UserData != null ? GetUserData.UserData.token : Data.Token;
}
