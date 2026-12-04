using System;
using Newtonsoft.Json.Linq;

[Serializable]
public class AuthResponse
{
    public bool ok;
    public JToken res;
}
