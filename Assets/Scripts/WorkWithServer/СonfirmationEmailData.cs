
public class ConfirmationEmailData
{
    public string token { get; private set; } = Data.Token;
    public string code { get; set; }
    public string status { get; private set; } = Data.Status.ToString().ToLowerInvariant();
}
