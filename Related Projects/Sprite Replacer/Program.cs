using System.Runtime.InteropServices;
using UnitySpriteReplacer;

internal static class Program
{
    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int dwProcessId);

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 0 || (args.Length == 1 && !args[0].StartsWith('-') && File.Exists(args[0]) && !HasDefaultTargets()))
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm(args.Length == 1 ? args[0] : null));
            return 0;
        }

        AttachConsole(-1);

        if (!TryParseArgs(args, out var opts))
        {
            PrintUsage();
            return 1;
        }

        try
        {
            using var session = BundleSession.Open(opts.BundlePath, opts.AssetsName);
            if (opts.ListMode)
                return RunList(session, opts.Filter);

            if (!string.IsNullOrEmpty(opts.ExportPngPath))
                return RunExportPng(session, opts);

            if (!string.IsNullOrEmpty(opts.ExportChairPath))
                return RunExportChair(session, opts);

            return RunFix(session, opts);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            return 1;
        }
    }

    private static bool HasDefaultTargets() =>
        File.Exists(Path.Combine(AppContext.BaseDirectory, "targets.txt"));

    private static int RunList(BundleSession session, string? filter)
    {
        bool Matches(string s) =>
            string.IsNullOrEmpty(filter) || s.Contains(filter, StringComparison.OrdinalIgnoreCase);

        Console.WriteLine($"=== Texture2D ({session.Textures.Count} total) ===");
        int shownTex = 0;
        foreach (var t in session.Textures)
        {
            if (!Matches(t.Name) && !Matches(t.PathId.ToString())) continue;
            Console.WriteLine($"  {t.PathId,10}  {t.Width}x{t.Height,-6}  {t.Name}");
            shownTex++;
        }
        if (shownTex == 0) Console.WriteLine("  (none matching filter)");

        Console.WriteLine();
        Console.WriteLine($"=== Sprite ({session.Sprites.Count} total) ===");
        int shownSprites = 0;
        foreach (var s in session.Sprites)
        {
            if (!Matches(s.Name) && !Matches(s.TextureName) && !Matches(s.PathId.ToString()) && !Matches(s.TextureId.ToString()))
                continue;
            Console.WriteLine($"  {s.PathId,10}  {s.Name,-32}  tex={s.TextureId} ({s.TextureName})  rect={s.RectDisplay}  mesh={s.MeshDisplay}");
            shownSprites++;
        }
        if (shownSprites == 0) Console.WriteLine("  (none matching filter)");

        Console.WriteLine();
        Console.WriteLine($"Summary: {shownTex}/{session.Textures.Count} textures, {shownSprites}/{session.Sprites.Count} sprites shown.");
        return 0;
    }

    private static int RunFix(BundleSession session, CliOptions opts)
    {
        var rules = new List<TargetRule>();
        foreach (var tex in opts.Textures)
            rules.Add(TargetRule.Parse(tex));
        if (!string.IsNullOrEmpty(opts.TargetsPath))
            rules.AddRange(TargetRule.ParseFile(opts.TargetsPath));

        if (rules.Count == 0)
        {
            Console.Error.WriteLine("No target rules found.");
            return 1;
        }

        var matchedIds = session.Sprites
            .Where(s => rules.Any(r => r.Matches(s)))
            .Select(s => s.PathId)
            .ToList();

        foreach (var idRule in rules.Where(r => r.PathId.HasValue))
        {
            if (session.Sprites.All(s => s.PathId != idRule.PathId!.Value))
                Console.WriteLine($"SKIP {idRule.PathId}: not a sprite");
        }

        if (matchedIds.Count == 0)
        {
            Console.WriteLine("No matching sprites found.");
            return 0;
        }

        if (!opts.DryRun && !opts.AutoYes)
        {
            Console.Write($"Save {matchedIds.Count} sprites? (y/n) ");
            var answer = Console.ReadLine()?.Trim();
            if (!string.Equals(answer, "y", StringComparison.OrdinalIgnoreCase))
                return 0;
        }

        var report = session.PatchSprites(matchedIds, opts.DryRun);
        foreach (var item in report.Items)
        {
            var tag = item.Success ? (opts.DryRun ? "PLAN" : "OK  ") : "FAIL";
            Console.WriteLine($"{tag} {item.PathId,10}: {item.Name} [{item.TextureName}] ({item.Message})");
        }

        if (opts.DryRun)
            Console.WriteLine($"Dry run complete: {report.SpritesSucceeded} ready, {report.SpritesFailed} failed. No files modified.");
        else if (report.BackupPath != null)
            Console.WriteLine($"Saved. Backup: {report.BackupPath}");

        return report.SpritesFailed > 0 ? 1 : 0;
    }

    private static int RunExportPng(BundleSession session, CliOptions opts)
    {
        if (string.IsNullOrWhiteSpace(opts.AssetName))
        {
            Console.Error.WriteLine("--export-png requires --name <textureOrSpriteName>.");
            return 1;
        }

        string target = opts.AssetName.Trim();
        string kind = opts.AssetKind?.Trim().ToLowerInvariant() ?? "";

        TextureEntry? tex = null;
        SpriteEntry? spr = null;

        if (kind != "sprite")
            tex = session.Textures.FirstOrDefault(t => string.Equals(t.Name, target, StringComparison.OrdinalIgnoreCase));

        if (tex == null && kind != "texture")
            spr = session.Sprites.FirstOrDefault(s => string.Equals(s.Name, target, StringComparison.OrdinalIgnoreCase));

        if (tex == null && spr == null)
        {
            Console.Error.WriteLine($"Asset '{target}' not found in '{opts.AssetsName}'.");
            return 1;
        }

        string outDir = Path.GetDirectoryName(Path.GetFullPath(opts.ExportPngPath!)) ?? ".";
        Directory.CreateDirectory(outDir);

        if (spr != null)
        {
            using var sheet = session.GetEffectiveTextureBitmap(spr.TextureId);
            using var cropped = BundleSession.CropSpriteFromSheet(sheet, spr);
            cropped.Save(opts.ExportPngPath!, System.Drawing.Imaging.ImageFormat.Png);
            Console.WriteLine($"Exported Sprite '{spr.Name}' ({cropped.Width}x{cropped.Height}) -> {opts.ExportPngPath}");
        }
        else
        {
            using var sheet = session.GetEffectiveTextureBitmap(tex!.PathId);
            sheet.Save(opts.ExportPngPath!, System.Drawing.Imaging.ImageFormat.Png);
            Console.WriteLine($"Exported Texture2D '{tex.Name}' ({sheet.Width}x{sheet.Height}) -> {opts.ExportPngPath}");
        }

        return 0;
    }

    private static int RunExportChair(BundleSession session, CliOptions opts)
    {
        if (string.IsNullOrWhiteSpace(opts.PatchPath))
        {
            Console.Error.WriteLine("--export-chair requires --patch <file.usrpatch>.");
            return 1;
        }

        var importResult = session.ImportPatchPack(opts.PatchPath);
        foreach (var msg in importResult.Messages)
            Console.WriteLine(msg);

        var pending = session.GetPendingTextures();
        if (pending.Count == 0)
        {
            Console.Error.WriteLine("No matching textures were modified by the patch pack. Nothing exported.");
            return 1;
        }

        string outDir = Path.GetDirectoryName(Path.GetFullPath(opts.ExportChairPath!)) ?? ".";
        Directory.CreateDirectory(outDir);

        string author = string.IsNullOrWhiteSpace(opts.Author) ? Environment.UserName : opts.Author;
        string version = string.IsNullOrWhiteSpace(opts.Version) ? "1.0.0" : opts.Version;
        string packId = string.IsNullOrWhiteSpace(opts.PackId)
            ? Path.GetFileNameWithoutExtension(opts.ExportChairPath!)
            : opts.PackId;

        var drafts = ChairExportService.BuildDrafts(pending, author, packId);
        int atlasCount = ChairExportService.ExportChairPack(opts.ExportChairPath!, session, author, version, drafts);

        Console.WriteLine($"Exported {drafts.Count} skin(s) ({atlasCount} atlas PNG(s)) -> {opts.ExportChairPath}");
        Console.WriteLine($"Applied: {importResult.Applied}, Skipped: {importResult.Skipped} (bundle was not modified).");
        return 0;
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Usage:");
        Console.WriteLine("  UnitySpriteReplacer                                       (Launch GUI)");
        Console.WriteLine("  UnitySpriteReplacer <data.unity3d>                        (Launch GUI & open bundle)");
        Console.WriteLine("  UnitySpriteReplacer <data.unity3d> --list [--filter <text>] [--assets <name>]");
        Console.WriteLine("  UnitySpriteReplacer <data.unity3d> [targets.txt] [--texture <pattern>] [--dry-run] [--yes] [--assets <name>]");
        Console.WriteLine("  UnitySpriteReplacer <data.unity3d> --export-png <out.png> --name <texOrSprite> [--kind texture|sprite] [--assets <name>]");
        Console.WriteLine("  UnitySpriteReplacer <data.unity3d> --export-chair <out.chair> --patch <in.usrpatch> [--author <name>] [--version <ver>] [--pack <id>] [--assets <name>]");
    }

    private static bool TryParseArgs(string[] args, out CliOptions opts)
    {
        opts = new CliOptions();
        var positional = new List<string>();

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--list":
                case "-l":
                    opts.ListMode = true;
                    break;
                case "--filter":
                case "-f":
                    if (i + 1 >= args.Length) return false;
                    opts.Filter = args[++i];
                    break;
                case "--texture":
                case "-t":
                    if (i + 1 >= args.Length) return false;
                    opts.Textures.Add(args[++i]);
                    break;
                case "--dry-run":
                    opts.DryRun = true;
                    break;
                case "--yes":
                case "-y":
                    opts.AutoYes = true;
                    break;
                case "--assets":
                    if (i + 1 >= args.Length) return false;
                    opts.AssetsName = args[++i];
                    break;
                case "--export-png":
                    if (i + 1 >= args.Length) return false;
                    opts.ExportPngPath = args[++i];
                    break;
                case "--name":
                    if (i + 1 >= args.Length) return false;
                    opts.AssetName = args[++i];
                    break;
                case "--kind":
                    if (i + 1 >= args.Length) return false;
                    opts.AssetKind = args[++i];
                    break;
                case "--export-chair":
                    if (i + 1 >= args.Length) return false;
                    opts.ExportChairPath = args[++i];
                    break;
                case "--patch":
                    if (i + 1 >= args.Length) return false;
                    opts.PatchPath = args[++i];
                    break;
                case "--author":
                    if (i + 1 >= args.Length) return false;
                    opts.Author = args[++i];
                    break;
                case "--version":
                    if (i + 1 >= args.Length) return false;
                    opts.Version = args[++i];
                    break;
                case "--pack":
                    if (i + 1 >= args.Length) return false;
                    opts.PackId = args[++i];
                    break;
                case "--help":
                case "-h":
                    return false;
                default:
                    if (args[i].StartsWith('-')) return false;
                    positional.Add(args[i]);
                    break;
            }
        }

        if (opts.ListMode || !string.IsNullOrEmpty(opts.ExportPngPath) || !string.IsNullOrEmpty(opts.ExportChairPath))
        {
            if (positional.Count != 1) return false;
            opts.BundlePath = positional[0];
            return true;
        }

        if (positional.Count == 1)
        {
            opts.BundlePath = positional[0];
            if (opts.Textures.Count == 0)
            {
                var defaultTargets = Path.Combine(AppContext.BaseDirectory, "targets.txt");
                if (!File.Exists(defaultTargets)) return false;
                opts.TargetsPath = defaultTargets;
            }
            return true;
        }

        if (positional.Count == 2)
        {
            opts.BundlePath = positional[0];
            opts.TargetsPath = positional[1];
            return true;
        }

        return false;
    }

    private sealed class CliOptions
    {
        public string BundlePath { get; set; } = "";
        public string? TargetsPath { get; set; }
        public List<string> Textures { get; } = new();
        public string AssetsName { get; set; } = "resources.assets";
        public string? Filter { get; set; }
        public bool ListMode { get; set; }
        public bool DryRun { get; set; }
        public bool AutoYes { get; set; }
        public string? ExportPngPath { get; set; }
        public string? AssetName { get; set; }
        public string? AssetKind { get; set; }
        public string? ExportChairPath { get; set; }
        public string? PatchPath { get; set; }
        public string? Author { get; set; }
        public string? Version { get; set; }
        public string? PackId { get; set; }
    }
}
