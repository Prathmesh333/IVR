using System.Net;
using Saarthi;
public static class SelfTest
{
    public static void Run(string root)
    {
        int checks = 0;
        void Check(bool value, string label) { if (!value) throw new Exception("FAIL: " + label); checks++; }
        var pack = LocalPack.Load(Path.Combine(root, "packs/starter")); var menu = pack.Menu;
        MenuValidation.Check(menu);
        Check(menu.Nodes.Count == 2, "Neutral starter tree");
        Check(pack.Audio.Missing(menu).Length == 5, "Starter contains no recordings");
        foreach (var node in menu.Nodes.Keys)
        {
            var e = new MenuEngine(menu); if (node != menu.Start) e.Key('1');
            Check(e.Node == node, "Route " + node);
            Check(e.Key('#') == menu.Nodes[node].Prompt, "Replay");
            Check(e.Key('*') == menu.Nodes[menu.Nodes[node].Parent].Prompt, "Back");
            e = new(menu); if (node != menu.Start) e.Key('1');
            Check(e.Key('0') == menu.Nodes[menu.Start].Prompt, "Home");
            e = new(menu); if (node != menu.Start) e.Key('1');
            Check(e.Key('8') == menu.Common.Invalid && e.Node == node, "Invalid preserves position");
            Check(e.Key('#') == menu.Nodes[node].Prompt, "Invalid preserves replay");
            e.Key('8'); Check(e.Key('8') == menu.Common.Goodbye && e.Finished, "Invalid limit");
        }
        var nested = menu with { Nodes = menu.Nodes.ToDictionary(x => x.Key, x => x.Value with { Choices = new(x.Value.Choices) }) };
        nested.Nodes["option_one"].Choices["2"] = "detail";
        nested.Nodes["detail"] = new("detail", "option_one", new(), "Detail");
        MenuValidation.Check(nested);
        var deep = new MenuEngine(nested); deep.Key('1');
        Check(deep.Key('2') == "detail", "Arbitrary nested menu");
        Check(deep.Key('*') == menu.Nodes["option_one"].Prompt, "Nested parent");
        Check(deep.Key('*') == menu.Nodes[menu.Start].Prompt, "Nested return to start");
        var idle = new MenuEngine(menu);
        Check(idle.Timeout() == menu.Common.Timeout && !idle.Finished, "First idle wait");
        Check(idle.Timeout() == menu.Common.Goodbye && idle.Finished, "Second idle ends call");
        var end = new MenuEngine(menu); Check(end.Key('9') == menu.Common.Goodbye && end.Finished, "End key");
        Check(end.Key('1') == menu.Common.Goodbye, "Ended call stays ended");
        var mapped = menu with { Navigation = new() { ["2"] = "repeat", ["*"] = "home", ["#"] = "end" } };
        MenuValidation.Check(mapped); var custom = new MenuEngine(mapped); custom.Key('1');
        Check(custom.Key('2') == menu.Nodes["option_one"].Prompt, "Custom repeat");
        Check(custom.Key('*') == menu.Nodes[menu.Start].Prompt, "Custom home");
        Check(custom.Key('#') == menu.Common.Goodbye, "Custom end");
        void Reject(Action<MenuData> change, string label)
        {
            var copy = menu with { Nodes = menu.Nodes.ToDictionary(x => x.Key, x => x.Value with { Choices = new(x.Value.Choices) }), Navigation = new(menu.Navigation) };
            change(copy); bool rejected = false;
            try { MenuValidation.Check(copy); } catch (InvalidDataException) { rejected = true; }
            Check(rejected, label);
        }
        Reject(m => m.Nodes["main"].Choices["#"] = "option_one", "Reserved key");
        Reject(m => m.Nodes["main"].Choices["2"] = "missing", "Missing target");
        Reject(m => m.Nodes["option_one"] = m.Nodes["option_one"] with { Parent = "missing" }, "Missing parent");
        Reject(m => m.Nodes["option_one"] = m.Nodes["option_one"] with { Parent = "option_one" }, "Parent cycle");
        Reject(m => m.Nodes["option_one"] = m.Nodes["option_one"] with { Prompt = "../outside" }, "Prompt path");
        Reject(m => m.Nodes["orphan"] = new("orphan", "main", new()), "Unreachable node");
        Reject(m => m.Navigation["7"] = "unsupported", "Unknown navigation");
        Reject(m => m.Nodes["option_one"] = m.Nodes["option_one"] with { AppendNavigation = true }, "Missing navigation prompt");
        foreach (var ip in new[] { "127.0.0.1", "10.2.3.4", "172.16.1.1", "172.31.1.1", "192.168.2.3", "169.254.1.2" }) Check(LanNetwork.IsLocal(IPAddress.Parse(ip)), "Local " + ip);
        foreach (var ip in new[] { "0.0.0.0", "8.8.8.8", "172.32.1.1", "::1" }) Check(!LanNetwork.IsLocal(IPAddress.Parse(ip)), "Unsupported " + ip);
        Check(LanNetwork.SameSubnet(IPAddress.Parse("192.168.1.2"), IPAddress.Parse("192.168.1.3"), 24), "Same subnet");
        Check(!LanNetwork.SameSubnet(IPAddress.Parse("192.168.2.2"), IPAddress.Parse("192.168.1.3"), 24), "Other subnet");
        Console.WriteLine($"PASS: {checks} modular menu and LAN assertions.");
    }
}
