using System;
using System.Linq;
using UnityEditor;

// MCP for Unity: stdio köprüsünü (port 6400) Editor açılınca otomatik başlatır.
[InitializeOnLoad]
static class McpStdioSetup
{
    const string HttpPref = "MCPForUnity.UseHttpTransport";

    static McpStdioSetup()
    {
        if (!EditorPrefs.GetBool(HttpPref, true)) return;
        EditorPrefs.SetBool(HttpPref, false);
        EditorApplication.delayCall += () =>
        {
            var host = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("MCPForUnity.Editor.Services.Transport.Transports.StdioBridgeHost"))
                .FirstOrDefault(t => t != null);
            host?.GetMethod("Start")?.Invoke(null, null);
        };
    }
}
