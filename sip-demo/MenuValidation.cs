using Saarthi;
public static class MenuValidation
{
    public static bool IsId(string id) => !string.IsNullOrWhiteSpace(id) && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');
    public static IEnumerable<string> PromptIds(MenuData data) => data.Nodes.Values.Select(n => n.Prompt).Concat(new[] { data.Common.Invalid, data.Common.Timeout, data.Common.Goodbye }).Concat(data.Common.Navigation == null ? [] : new[] { data.Common.Navigation }).Distinct();
    public static void Check(MenuData data)
    {
        if (data.Nodes == null || !data.Nodes.ContainsKey(data.Start)) throw new InvalidDataException("Start must name an existing node.");
        if (data.Navigation == null || data.Common == null) throw new InvalidDataException("Navigation and Common are required.");
        bool IsKey(string key) => key.Length == 1 && "0123456789*#".Contains(key[0]);
        foreach (var (key, action) in data.Navigation)
            if (!IsKey(key) || action is not ("repeat" or "back" or "home" or "end")) throw new InvalidDataException("Invalid navigation key/action: " + key);
        foreach (var (id, node) in data.Nodes)
        {
            if (!IsId(id) || node.Choices == null || !data.Nodes.ContainsKey(node.Parent)) throw new InvalidDataException("Invalid node or parent: " + id);
            foreach (var (key, target) in node.Choices)
                if (!IsKey(key) || data.Navigation.ContainsKey(key) || !data.Nodes.ContainsKey(target)) throw new InvalidDataException("Invalid or reserved choice in " + id + ": " + key);
        }
        if (data.Nodes[data.Start].Parent != data.Start) throw new InvalidDataException("Start node must be its own parent.");
        foreach (var id in data.Nodes.Keys)
        {
            var seen = new HashSet<string>();
            for (var node = id; node != data.Start; node = data.Nodes[node].Parent)
                if (!seen.Add(node)) throw new InvalidDataException("Parent cycle at " + id);
        }
        var reached = new HashSet<string> { data.Start };
        void Visit(string id) { foreach (var next in data.Nodes[id].Choices.Values) if (reached.Add(next)) Visit(next); }
        Visit(data.Start);
        if (data.Nodes.Keys.Any(id => !reached.Contains(id))) throw new InvalidDataException("Menu contains unreachable nodes.");
        if (PromptIds(data).Any(id => !IsId(id))) throw new InvalidDataException("Prompt IDs must use letters, digits, underscores or hyphens.");
        if (data.Common.Navigation == null && data.Nodes.Values.Any(n => n.AppendNavigation)) throw new InvalidDataException("AppendNavigation requires Common.Navigation.");
    }
}
