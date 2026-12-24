using System.Net;
using System.Text.Json;
namespace Saarthi;
public sealed record PackManifest(string Name = "Local IVR", string MenuFile = "menu.json", string AudioDirectory = "audio");
public sealed record LocalPack(string Directory, PackManifest Manifest, MenuData Menu, PromptStore Audio)
{
    public static LocalPack Load(string directory)
    {
        directory = Path.GetFullPath(directory);
        var manifest = JsonSerializer.Deserialize<PackManifest>(File.ReadAllText(Path.Combine(directory, "pack.json")), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException("Empty pack.json.");
        string Inside(string relative)
        {
            var path = Path.GetFullPath(Path.Combine(directory, relative));
            var child = Path.GetRelativePath(directory, path);
            if (Path.IsPathRooted(child) || child == ".." || child.StartsWith(".." + Path.DirectorySeparatorChar)) throw new InvalidDataException("Pack paths must stay inside the pack folder.");
            return path;
        }
        var menu = MenuEngine.Load(Inside(manifest.MenuFile));
        MenuValidation.Check(menu);
        return new(directory, manifest, menu, new PromptStore(Inside(manifest.AudioDirectory)));
    }
}
public static class LanNetwork
{
    public static bool IsLocal(IPAddress ip)
    {
        var b = ip.GetAddressBytes();
        return b.Length == 4 && (b[0] == 10 || b[0] == 127 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] is >= 16 and <= 31 || b[0] == 169 && b[1] == 254);
    }
    public static bool SameSubnet(IPAddress a, IPAddress b, int prefix)
    {
        var left = a.GetAddressBytes(); var right = b.GetAddressBytes();
        if (left.Length != 4 || right.Length != 4) return false;
        for (int bit = 0; bit < prefix; bit++) if ((left[bit / 8] & (1 << (7 - bit % 8))) != (right[bit / 8] & (1 << (7 - bit % 8)))) return false;
        return true;
    }
}
public sealed class PromptStore(string directory)
{
    public string PathFor(string id) => Path.Combine(directory, id + ".raw");
    public bool IsReady(string id) => File.Exists(PathFor(id)) && new FileInfo(PathFor(id)).Length >= 320 && new FileInfo(PathFor(id)).Length % 2 == 0;
    public string[] Missing(MenuData menu) => MenuValidation.PromptIds(menu).Where(id => !IsReady(id)).ToArray();
    public void Report(MenuData menu, bool required)
    {
        var missing = Missing(menu); var total = MenuValidation.PromptIds(menu).Count();
        Console.WriteLine($"Audio: {total - missing.Length}/{total} prompts ready.");
        if (missing.Length == 0) return;
        Console.WriteLine("Add your recordings for: " + string.Join(", ", missing));
        Console.WriteLine("See docs/CUSTOM-MENUS.md or the packaged CUSTOM-MENUS.md. No recordings are bundled.");
        if (required) throw new InvalidOperationException("Import the missing recordings before starting calls.");
    }
}
