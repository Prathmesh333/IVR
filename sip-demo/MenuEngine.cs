using System.Text.Json;
namespace Saarthi;

public sealed record MenuNode(string Prompt, string Parent, Dictionary<string, string> Choices, string Label = "", bool AppendNavigation = false);
public sealed record CommonPrompts(string Invalid = "invalid", string Timeout = "timeout", string Goodbye = "goodbye", string? Navigation = null);
public sealed record MenuData(string Start, Dictionary<string, MenuNode> Nodes, Dictionary<string, string> Navigation, CommonPrompts Common);

public sealed class MenuEngine(MenuData data)
{
    public string Node { get; private set; } = data.Start;
    public string Prompt { get; private set; } = data.Nodes[data.Start].Prompt;
    public string Description => data.Nodes[Node].Label;
    public bool Finished { get; private set; }
    public int InvalidCount { get; private set; }
    public int IdleCount { get; private set; }
    public static MenuData Load(string path) => JsonSerializer.Deserialize<MenuData>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException("Empty menu file.");
    private string Select(string node) { Node = node; InvalidCount = 0; return Prompt = data.Nodes[node].Prompt; }
    public string Key(char key)
    {
        if (Finished) return Prompt;
        IdleCount = 0;
        if (data.Navigation.TryGetValue(key.ToString(), out var action)) return action switch
        {
            "repeat" => Prompt,
            "back" => Select(data.Nodes[Node].Parent),
            "home" => Select(data.Start),
            "end" => End(),
            _ => throw new InvalidDataException("Unknown navigation action")
        };
        if (data.Nodes[Node].Choices.TryGetValue(key.ToString(), out var next)) return Select(next);
        return ++InvalidCount >= 3 ? End() : data.Common.Invalid;
    }
    public string Timeout() => ++IdleCount >= 2 ? End() : data.Common.Timeout;
    public string End() { Finished = true; return Prompt = data.Common.Goodbye; }
}
