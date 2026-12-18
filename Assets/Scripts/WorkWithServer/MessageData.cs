
using System;

public class MessageData
{
    public int id { get; set; }
    public string name { get; set; }
    public string email { get; set; }
    public string message { get; set; }
    public DateTimeOffset created_at { get; set; }
    public string type { get; set; }
    public string[] need_permissions { get; set; }

}
