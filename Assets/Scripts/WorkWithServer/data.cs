public enum UserStatus
{
    Moderator,
    Admin
}
public enum WindowFrom
{
    Registration,
    Login
}
public static class Data
{
    public static string Token { get; set; } = null;
    public static UserStatus Status { get; set; } = UserStatus.Moderator;
    public static bool IsNotEndRegistration { get; set; } = false;
    public static UserStatus NeedStatus { get; set; } = UserStatus.Moderator;
    public static WindowFrom From { get; set; } = WindowFrom.Login;
    public static bool IsInAccount { get; set; } = false; 
}
