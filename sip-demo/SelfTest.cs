using Saarthi;

public static class SelfTest
{
    public static void Run(string root)
    {
        var data = MenuEngine.Load(Path.Combine(root, "menus.json"));
        int checks = 0;
        void Check(bool value, string name) { if (!value) throw new Exception("FAIL: " + name); checks++; }
        foreach (char branch in "123456789")
        {
            var e = new MenuEngine(data);
            e.Key(branch);
            Check(e.Node == "menu", "Main branch " + branch);
            Check(e.Key('#') == data.Menus[branch - '1'].Id, "Replay branch");
            foreach (char leaf in "123")
            {
                e = new MenuEngine(data); e.Key(branch); e.Key(leaf);
                Check(e.Node != "menu", "Leaf exists " + branch + leaf);
                e.Key('*'); Check(e.Node == "menu", "Back from leaf");
                e.Key('0'); Check(e.Node == "main", "Return main");
            }
        }
        var payment = new MenuEngine(data);
        foreach (var k in "411") payment.Key(k);
        Check(payment.Payment == "verified" && payment.Node == "retry", "Yes permits retry");
        payment.Key('1'); Check(payment.Payment == "approved", "Retry approves");
        payment.Key('1'); Check(payment.Payment == "approved", "Extra retry cannot charge again");
        payment.Key('0'); payment.Key('4'); payment.Key('1');
        Check(payment.Node == "result" && payment.Prompt == "payment-approved", "Already completed payment terminal");
        var rejected = new MenuEngine(data);
        foreach (var k in "412041") rejected.Key(k);
        Check(rejected.Payment == "blocked" && rejected.Node == "result", "Rejected payment cannot be verified again");
        var card = new MenuEngine(data);
        foreach (var k in "311") card.Key(k);
        Check(card.CardBlocked, "Card blocked after confirmation");
        var cancelled = new MenuEngine(data);
        foreach (var k in "312") cancelled.Key(k);
        Check(!cancelled.CardBlocked, "Card blocking cancellation");
        var errors = new MenuEngine(data);
        errors.Key('4'); errors.Key('9');
        Check(errors.Prompt == "payments" && errors.Key('#') == "payments", "Invalid preserves replay target");
        errors.Key('9'); errors.Key('9'); Check(errors.Finished, "Invalid limit ends call");
        var silent = new MenuEngine(data);
        silent.Timeout(); Check(!silent.Finished, "First silence retries");
        silent.Timeout(); Check(silent.Finished && silent.Payment == "held", "Silence never approves");
        var request = new MenuEngine(data);
        request.Key('1'); request.Key('3'); request.Key('#');
        Check(request.Requests == 1, "Replay doesn't duplicate a request");
        var previewIds = new HashSet<string>(data.Menus.Select(m => m.Id)) { "main", "navigation", "invalid", "timeout" };
        foreach (char branch in "123456789")
        {
            var preview = new MenuEngine(data, previewIds.Contains);
            preview.Key(branch);
            foreach (char leaf in "123")
            {
                Check(preview.Key(leaf) == "invalid" && preview.Node == "menu", "Unavailable voice keeps service menu");
                Check(preview.Payment == "held" && !preview.CardBlocked && preview.Requests == 0, "Unavailable voice causes no banking action");
            }
            Check(preview.Key('#') == data.Menus[branch - '1'].Id && !preview.Finished, "Preview replay after missing recordings");
        }
        previewIds.Add("balance-1");
        var availableLeaf = new MenuEngine(data, previewIds.Contains);
        availableLeaf.Key('2');
        Check(availableLeaf.Key('1') == "balance-1" && availableLeaf.Node == "result", "A newly installed recording is usable");
        var incompleteCard = new HashSet<string>(previewIds) { "confirm-card", "card-blocked" };
        var guarded = new MenuEngine(data, incompleteCard.Contains);
        guarded.Key('3');
        Check(guarded.Key('1') == "invalid" && !guarded.CardBlocked, "Incomplete confirmation path stays disabled");
        var fullPreview = new MenuEngine(data, _ => true);
        foreach (char digit in "4111") fullPreview.Key(digit);
        Check(fullPreview.Payment == "approved", "Completed voice pack enables payment workflow");
        Console.WriteLine($"PASS: {checks} menu/state assertions.");
    }
}
