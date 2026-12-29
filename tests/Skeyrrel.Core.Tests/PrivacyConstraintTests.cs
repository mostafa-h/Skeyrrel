namespace Skeyrrel.Core.Tests;

public class PrivacyConstraintTests
{
    [Fact]
    public void Shipping_source_has_no_keyboard_hooks_or_network_clients()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "Skeyrrel.sln"))) root = root.Parent;
        Assert.NotNull(root);
        var banned = new[] { "SetWindowsHookEx", "WH_KEYBOARD_LL", "HttpClient", "WebClient", "System.Net.Sockets", "WebRequest" };
        var files = Directory.EnumerateFiles(Path.Combine(root!.FullName, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(p => !p.Split(Path.DirectorySeparatorChar).Any(s => s is "obj" or "bin"));
        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            foreach (var token in banned) Assert.DoesNotContain(token, text);
        }
    }
}
