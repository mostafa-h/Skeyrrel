using System.Text.Json;

namespace Skeyrrel.Smoke;

/// <summary>Records results. Only text invented by these checks is stored.</summary>
internal sealed class Report
{
    private readonly List<object> _results = new();
    public int Failures { get; private set; }
    public int Count => _results.Count;
    public List<string> Messages { get; } = new();

    public void Check(string name, bool passed, string? text = null)
    {
        _results.Add(new { name, passed, text, messages = Messages.ToArray() });
        if (!passed) Failures++;
        Console.WriteLine($"{(passed ? "PASS" : "FAIL")}  {name}" + (passed ? "" : $"  text=[{text?.ReplaceLineEndings("\\n")}] messages=[{string.Join(" | ", Messages)}]"));
        Messages.Clear();
    }

    public void Skip(string name) { _results.Add(new { name, skipped = true }); Console.WriteLine($"SKIP  {name}"); }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, JsonSerializer.Serialize(new { success = Failures == 0, results = _results },
            new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    }
}
