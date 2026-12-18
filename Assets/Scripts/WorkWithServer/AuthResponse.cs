using System;
using Newtonsoft.Json.Linq;

[Serializable]
public class AuthResponse
{
    public bool ok { get; set; }
    public string err { get; set; }
    public User res { get; set; }
}
