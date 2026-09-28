using System.Runtime.InteropServices.JavaScript;

public static class Program
{
    public static void Main() { }
}

/// <summary>The single entry point the web frontend calls: a method name and JSON arguments in, JSON out.</summary>
public static partial class Api
{
    [JSExport]
    internal static string Call(string method, string args) => IronFront.Web.WebGame.Dispatch(method, args);
}
