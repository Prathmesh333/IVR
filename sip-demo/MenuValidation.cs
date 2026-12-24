using Saarthi;

public static class MenuValidation
{
    public static void Check(MenuData data)
    {
        if (data.Tree == null) return;
        var tree = data.Tree;
        if (!tree.ContainsKey("main") || !tree.ContainsKey("support"))
            throw new InvalidDataException("Menu tree must contain main and support nodes.");
        foreach (var (id, node) in tree)
        {
            if (id.Length == 0 || id.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-')))
                throw new InvalidDataException($"Unsafe prompt ID: {id}");
            if (!tree.ContainsKey(node.Parent)) throw new InvalidDataException($"Missing parent for {id}: {node.Parent}");
            if (node.Leaf && node.Choices.Count != 0) throw new InvalidDataException($"Leaf {id} cannot contain choices.");
            foreach (var (key, target) in node.Choices)
            {
                if (key.Length != 1 || key[0] is < '1' or > '8')
                    throw new InvalidDataException($"{id}: choice keys must be 1 through 8; 0, 9, # and * are navigation.");
                if (!tree.ContainsKey(target)) throw new InvalidDataException($"{id}: missing target {target}");
                if (target == "main" || tree[target].Parent != id)
                    throw new InvalidDataException($"{id}: target {target} must name this node as its Parent.");
            }
            var seen = new HashSet<string>();
            for (var current = id; current != "main"; current = tree[current].Parent)
                if (!seen.Add(current)) throw new InvalidDataException($"Parent cycle at {id}");
        }
        var reached = new HashSet<string> { "main", "support" };
        void Visit(string id) { foreach (var target in tree[id].Choices.Values) if (reached.Add(target)) Visit(target); }
        Visit("main");
        var unreachable = tree.Keys.Where(id => !reached.Contains(id)).ToArray();
        if (unreachable.Length > 0) throw new InvalidDataException("Unreachable menu nodes: " + string.Join(", ", unreachable));
    }
}
