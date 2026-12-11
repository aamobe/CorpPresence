using System.Reflection;
using System.Runtime.Loader;

if (args.Length < 2 || args.Length > 3) throw new ArgumentException("Usage: Checks <GameManaged> <mod folder> [--require-none | --check-game-version]");
var managed = Path.GetFullPath(args[0]);
var folder = Path.GetFullPath(args[1]);
// Load the installed game's scanner without starting Unity or executing mod code.
AssemblyLoadContext.Default.Resolving += (_, name) =>
{
    var path = Path.Combine(managed, name.Name + ".dll");
    return File.Exists(path) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(path) : null;
};
var game = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(managed, "Assembly-CSharp.dll"));
var loader = game.GetType("ModLoader", true)!;
var parseArgs = new object[] { folder, null };
var manifest = loader.GetMethod("ParseManifestForTools")!.Invoke(null, parseArgs)
    ?? throw new InvalidDataException($"Invalid mod manifest: {parseArgs[1]}");
var manifestType = manifest.GetType();
if (args.Length == 3 && args[2] == "--check-game-version")
{
    var versionApi = game.GetType("ModGameVersion");
    if (versionApi == null)
    {
        Console.WriteLine("Legacy loader uses Unity Application.version; native version API unavailable.");
        return 0;
    }
    var check = versionApi.GetMethod("Check", new[] { typeof(string) })!;
    var current = versionApi.GetProperty("Current")!.GetValue(null);
    var versions = (List<string>)manifestType.GetField("GameVersions")!.GetValue(manifest)!;
    if (!versions.Any(v => check.Invoke(null, new object[] { v })?.ToString() == "Yes"))
        throw new InvalidOperationException($"No manifest version covers game {current}: {string.Join(", ", versions)}");
    Console.WriteLine($"Manifest covers game {current}: {string.Join(", ", versions)}");
    return 0;
}
var declared = ((List<string>)manifestType.GetField("Capabilities")!.GetValue(manifest)!).ToArray();
// Unity normally fills this set at startup. In this isolated checker only the
// target player's Managed tree supplies game assemblies, including Facades.
var shipped = (HashSet<string>)loader.GetField("gameAssemblyNames", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
foreach (var path in Directory.EnumerateFiles(managed, "*.dll", SearchOption.AllDirectories))
    shipped.Add(Path.GetFileNameWithoutExtension(path));
var activePaths = loader.GetMethod("ListedAssemblyPaths")!.Invoke(null, new object[] { folder, manifest });
var allowed = loader.GetMethod("ListedAssemblyNames", BindingFlags.Static | BindingFlags.NonPublic)!
    .Invoke(null, new object[] { manifest });
var scanner = game.GetType("ModScanner", true)!;
var scanBuilds = scanner.GetMethod("ScanWithInactiveBuilds");
var result = scanBuilds == null
    ? scanner.GetMethod("Scan")!.Invoke(null, new object[] { activePaths, allowed, folder, false })!
    : scanBuilds.Invoke(null, new object[] { activePaths, allowed, folder, false,
        loader.GetMethod("InactiveAssemblyPaths")!.Invoke(null, new object[] { folder, manifest }) })!;
var resultType = result.GetType();
var detected = ((IEnumerable<string>)resultType.GetField("Capabilities")!.GetValue(result)!).ToArray();
var capability = game.GetType("ModCapability")!;
var unknown = declared.Where(c => !(bool)capability.GetMethod("IsKnown")!.Invoke(null, new object[] { c })!).ToArray();
var missing = ((IEnumerable<string>)capability.GetMethod("Undeclared")!.Invoke(null, new object[] { detected, declared })!).ToArray();
var pending = (resultType.GetField("Pending")?.GetValue(result) as System.Collections.IEnumerable)?.Cast<object>().ToArray() ?? Array.Empty<object>();
Console.WriteLine($"Pending findings: {pending.Length}");
foreach (var finding in pending)
{
    var type = finding.GetType();
    Console.WriteLine($"Pending: {type.GetField("Kind")?.GetValue(finding)}: {type.GetField("Location")?.GetValue(finding)} -> {type.GetField("Target")?.GetValue(finding)}");
}
Console.WriteLine($"Methods scanned: {resultType.GetField("MethodsScanned")!.GetValue(result)}");
Console.WriteLine($"Detected: {string.Join(", ", detected)}; declared: {string.Join(", ", declared)}");
Console.WriteLine($"Unknown declarations: {unknown.Length}; undeclared capabilities: {missing.Length}");
Console.WriteLine($"Refused: {resultType.GetProperty("Refused")!.GetValue(result)}; error: {resultType.GetField("Error")!.GetValue(result) ?? "none"}");
Console.WriteLine(resultType.GetMethod("FormatFindings")!.Invoke(result, new object[] { 12 }));
bool requireNone = args.Length == 3 && args[2] == "--require-none";
if (requireNone) Console.WriteLine($"Zero-permission check: {(detected.Length == 0 && declared.Length == 0 && pending.Length == 0 ? "PASS" : "FAIL")}");
return (bool)resultType.GetProperty("Refused")!.GetValue(result)! || missing.Length > 0 || unknown.Length > 0 ||
    (requireNone && (detected.Length > 0 || declared.Length > 0 || pending.Length > 0)) ? 1 : 0;
