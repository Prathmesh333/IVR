using System.Text.Json;

namespace Saarthi;

public sealed record BankMenu(string Id, string Name, string En, List<List<string>> Items);
public sealed record TreeNode(string Parent, Dictionary<string, string> Choices, bool Leaf = false);
public sealed record MenuData(List<BankMenu> Menus, Dictionary<string, string> Captions, Dictionary<string, TreeNode>? Tree = null);

/// <summary>Pure keypad rules. No LLM, audio device, or bank API is involved.</summary>
public sealed class MenuEngine(MenuData data, Func<string, bool>? hasPrompt = null)
{
    public string Node { get; private set; } = "main";
    public BankMenu? Branch { get; private set; }
    public string Payment { get; private set; } = "held";
    public bool CardBlocked { get; private set; }
    public int Requests { get; private set; }
    public string Prompt { get; private set; } = "main";
    public string Description { get; private set; } = "Main menu";
    public bool Finished => Node == "end";
    public int InvalidCount { get; private set; }
    public int IdleCount { get; private set; }

    public static MenuData Load(string path) => JsonSerializer.Deserialize<MenuData>(
        File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
        ?? throw new InvalidDataException("menus.json is empty.");

    private string Set(string node, string prompt, string description)
    {
        Node = node;
        Prompt = prompt;
        Description = description;
        return prompt;
    }

    public string Key(char key)
    {
        if (Finished) return Prompt;
        IdleCount = 0;
        if (data.Tree != null) return TreeKey(key);
        if (key == '#') return Prompt;
        if (key == '0') return Set("main", "main", "Main menu");
        if (key == '*') return Node is "result" or "confirm-card" or "confirm-payment" or "retry"
            ? Set("menu", Branch!.Id, Branch.En)
            : Set("main", "main", "Main menu");

        if (Node == "main" && key is >= '1' and <= '9')
        {
            Branch = data.Menus[key - '1'];
            InvalidCount = 0;
            return Set("menu", Branch.Id, Branch.En);
        }
        if (Node == "menu" && key is >= '1' and <= '3')
        {
            var item = Branch!.Items[key - '1'];
            InvalidCount = 0;
            // A voice preview must not perform an action it cannot announce.
            // Enable confirmation workflows only when their whole voice path exists.
            string[] required = item[2] switch
            {
                "block" => ["confirm-card", "card-blocked", "cancelled"],
                "verify" => ["confirm-payment", "payment-verified", "payment-blocked", "payment-approved", "cancelled"],
                _ => [$"{Branch.Id}-{key}"]
            };
            if (hasPrompt != null && required.Any(id => !hasPrompt(id)))
            {
                Description = "English preview: recording not yet available for " + item[1];
                return "invalid";
            }
            if (item[2] == "block") return CardBlocked
                ? Set("result", "card-blocked", "Card already blocked")
                : Set("confirm-card", "confirm-card", "Confirm blocking demo card 4821");
            if (item[2] == "verify") return Payment switch
            {
                "held" => Set("confirm-payment", "confirm-payment", "Did you initiate the 2500 demo payment?"),
                "verified" => Set("retry", "payment-verified", "Press 1 to retry this verified payment"),
                "approved" => Set("result", "payment-approved", "Payment already approved once"),
                _ => Set("result", "payment-blocked", "Payment blocked")
            };
            if (item[2] == "request") Requests++;
            return Set("result", $"{Branch.Id}-{key}", item[1] + (item[2] == "request" ? $" (demo request SR-{Requests:0000})" : ""));
        }
        if (Node == "confirm-card" && key is '1' or '2')
        {
            InvalidCount = 0;
            if (key == '1') CardBlocked = true;
            return Set("result", key == '1' ? "card-blocked" : "cancelled", key == '1' ? "Demo card blocked" : "Card blocking cancelled");
        }
        if (Node == "confirm-payment" && key is '1' or '2')
        {
            InvalidCount = 0;
            Payment = key == '1' ? "verified" : "blocked";
            return key == '1'
                ? Set("retry", "payment-verified", "Payment verified; press 1 to retry")
                : Set("result", "payment-blocked", "Payment rejected and blocked");
        }
        if (Node == "retry" && key is '1' or '2')
        {
            InvalidCount = 0;
            if (key == '1')
            {
                // Exactly one transition: later inputs cannot process a second payment.
                Payment = "approved";
                return Set("result", "payment-approved", "Demo payment approved exactly once");
            }
            return Set("result", "cancelled", "Retry cancelled; confirmation retained for this call");
        }
        InvalidCount++;
        if (InvalidCount >= 3) return End("Three invalid keys");
        // Error prompts do not replace the selected menu or its replay target.
        return "invalid";
    }

    private readonly Stack<string> supportReturn = new();

    private string TreeKey(char key)
    {
        var tree = data.Tree!;
        string Select(string target)
        {
            InvalidCount = 0;
            return Set(target, target, data.Captions.GetValueOrDefault(target, target));
        }
        if (key is '9' or '#') return Prompt;
        if (key == '*') return Select(Node == "support" && supportReturn.Count > 0
            ? supportReturn.Pop() : tree[Node].Parent);
        if (key == '0')
        {
            if (Node != "support") supportReturn.Push(Node);
            return Select("support");
        }
        if (tree[Node].Choices.TryGetValue(key.ToString(), out var next)) return Select(next);
        if (++InvalidCount >= 3) return End("Three invalid keys");
        return "invalid";
    }

    public string Timeout()
    {
        if (++IdleCount >= 2) return End("No answer after two waits");
        return "timeout";
    }

    public string End(string reason) => Set("end", "goodbye", reason);
}
