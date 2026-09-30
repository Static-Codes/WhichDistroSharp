namespace WhichDistroSharp.SourceGenerators;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using WhichDistroSharp.SourceGenerators.Json;

#pragma warning disable RS1035
[Generator]
public class DistroMapSourceGenerator : ISourceGenerator
#pragma warning restore RS1035
{
    private static readonly string[] OsReleaseSpecFields =
    [
        "ID", "NAME", "VERSION_ID", "PRETTY_NAME", "HOME_URL", "BUG_REPORT_URL",
        "VERSION", "CPE_NAME", "BUILD_ID",
        "ID_LIKE", "VENDOR_NAME", "VENDOR_URL", "SUPPORT_URL",
        "PRIVACY_POLICY_URL", "VERSION_CODENAME", "ANSI_COLOR"
    ];

    private static readonly HashSet<string> OsReleaseRequiredFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "ID", "NAME", "VERSION_ID", "PRETTY_NAME", "HOME_URL", "BUG_REPORT_URL"
    };

    private const string FedoraDistroId = "fedora";
    private const string UbuntuDistroId = "ubuntu";
    private const string PackageManagerTableFileName = "package-managers.json";

    // Mirrors of the library's enums. The generator cannot reference WhichDistroSharp: the
    // generated code is an input to that assembly, so referencing it back would be a cycle.
    private static readonly string[] KnownPackageManagers =
    [
        "Unknown", "Apt", "Dnf", "Yum", "Zypper", "Pacman", "Epm", "Apk", "Emerge",
        "Nix", "Xbps", "Slackpkg", "Pkg", "Eopkg", "Tce", "Opkg", "Tdnf", "Swupd",
    ];

    private static readonly string[] KnownPackageTypes =
    [
        "Unknown", "Deb", "PkgTarXz", "Pkg", "Rpm", "Tbz2", "Apk", "Xbps", "Txz", "Tcz", "Ipk", "Eopkg",
    ];

    private static readonly string[] KnownDistroFamilies =
    [
        "Unknown", "Debian", "RHEL", "Arch", "SUSE", "BSD", "Gentoo", "Alpine", "NixOS",
        "Void", "Slackware", "Solus", "TinyCore", "OpenWrt", "Standalone",
    ];

    private static readonly string[] FedoraSpecificFields =
    [
        "PLATFORM_ID", "DEFAULT_HOSTNAME", "DOCUMENTATION_URL",
        "REDHAT_BUGZILLA_PRODUCT", "REDHAT_BUGZILLA_PRODUCT_VERSION",
        "REDHAT_SUPPORT_PRODUCT", "REDHAT_SUPPORT_PRODUCT_VERSION",
        "SUPPORT_END", "VARIANT", "VARIANT_ID"
    ];

    public void Initialize(GeneratorInitializationContext context) {}

    public void Execute(GeneratorExecutionContext context)
    {
        var projectPath = GetProjectPath(context);
        if (projectPath == null) {
            ReportDiagnostic(
                context, 
                "DSG002", 
                "DistroMapSourceGenerator",
                "Could not determine project file path.", 
                DiagnosticSeverity.Warning
            );
            return;
        }

        var distrosPath = Path.Combine(projectPath, "Distros");

        if (!Directory.Exists(distrosPath)) {
            ReportDiagnostic(
                context, 
                "DSG003", 
                "DistroMapSourceGenerator",
                $"Distros directory not found at {distrosPath}. Distro generation skipped.",
                DiagnosticSeverity.Warning
            );
            return;
        }

        var distros = ParseDistros(distrosPath, context);

        if (distros.Count == 0) {
            ReportDiagnostic(
                context, 
                "DSG004", 
                "DistroMapSourceGenerator",
                "No distro entries found in Distros directory.", 
                DiagnosticSeverity.Warning
            );
            return;
        }

        var packageManagers = ParsePackageManagers(distrosPath, context);

        if (packageManagers == null) { return; }

        var code = GenerateCode(distros, packageManagers);
        context.AddSource("DistroMap.g.cs", SourceText.From(code, Encoding.UTF8));
    }

    private static string? GetProjectPath(GeneratorExecutionContext context)
    {
        var syntaxTree = context.Compilation.SyntaxTrees.FirstOrDefault();
        
        if (syntaxTree?.FilePath == null) { return null; }

        return Path.GetDirectoryName(syntaxTree.FilePath);
    }

    private bool IsNotRepoArtifact(string filePath)
    {
        string[] artifacts = ["README.md", "LICENSE", ".gitignore"];
        return !artifacts.Contains(Path.GetFileName(filePath), StringComparer.OrdinalIgnoreCase);
    }

    private List<DistroEntry> ParseDistros(string distrosPath, GeneratorExecutionContext context)
    {
        var entries = new List<DistroEntry>();
        var seenEnumNames = new HashSet<string>();

        foreach (var dir in Directory.GetDirectories(distrosPath))
        {
            var dirName = Path.GetFileName(dir);
            var files = Directory.GetFiles(dir)
                                 .Where(f => IsNotRepoArtifact(f))
                                 .ToArray();

            if (files.Length == 0)
            {
                files = [.. FindFilesRecursive(dir).Where(f => IsNotRepoArtifact(f))];
                if (files.Length == 0) { continue; }
            }

            var osReleaseFile = files.FirstOrDefault(f => Path.GetFileNameWithoutExtension(f) == dirName)
                                ?? SelectLatestVersionFile(files);

            Dictionary<string, string> fields;

            try { fields = ParseOsRelease(osReleaseFile); }

            catch (Exception ex)
            {
                ReportDiagnostic(
                    context,
                    "DSG005",
                    "DistroMapSourceGenerator",
                    $"Failed to parse {osReleaseFile}: {ex.Message}",
                    DiagnosticSeverity.Warning
                );
                continue;
            }

            if (!fields.TryGetValue("ID", out var id)) { continue; }

            var enumName = ToPascalCase(dirName);

            if (!seenEnumNames.Add(enumName)) { continue; }

            entries.Add(
                new DistroEntry(dirName, id, enumName, fields)
            );
        }

        entries.Sort((a, b) => string.Compare(a.EnumName, b.EnumName, StringComparison.Ordinal));
        
        entries.Add(
            new DistroEntry("", "", "Unknown", [])
        );

        return entries;
    }

    /// <summary>
    /// Reads Distros/package-managers.json and validates it against the archive on disk.
    /// </summary>
    /// <returns>The parsed table, or <c>null</c> when it is unusable and generation must stop.</returns>
    private static Dictionary<string, PackageManagerEntry>? ParsePackageManagers(string distrosPath, GeneratorExecutionContext context)
    {
        var tablePath = Path.Combine(distrosPath, PackageManagerTableFileName);

        if (!File.Exists(tablePath))
        {
            ReportDiagnostic(
                context,
                "DSG006",
                "DistroMapSourceGenerator",
                $"Package manager table not found at {tablePath}. Every distro in the archive needs an entry.",
                DiagnosticSeverity.Error
            );
            return null;
        }

        JsonValue? table;

        try
        {
            table = JsonValue.Parse(File.ReadAllText(tablePath)).GetObject("distros");
        }

        catch (FormatException ex)
        {
            ReportDiagnostic(
                context,
                "DSG006",
                "DistroMapSourceGenerator",
                $"Failed to parse {tablePath}: {ex.Message}",
                DiagnosticSeverity.Error
            );
            return null;
        }

        if (table == null)
        {
            ReportDiagnostic(
                context,
                "DSG006",
                "DistroMapSourceGenerator",
                $"{tablePath} has no 'distros' object.",
                DiagnosticSeverity.Error
            );
            return null;
        }

        var reader = new PackageManagerTableReader(distrosPath, table, context);
        var entries = reader.Read();

        return reader.HasErrors ? null : entries;
    }

    private static bool TryParseEnum(string? value, string[] known, out string? canonical)
    {
        canonical = null;

        if (value == null) { return false; }

        canonical = known.FirstOrDefault(knownName => knownName.Equals(value, StringComparison.OrdinalIgnoreCase));

        return canonical != null;
    }

    private static string[] FindFilesRecursive(string directory)
    {
        var result = new List<string>();
        try
        {
            result.AddRange(Directory.GetFiles(directory));
            foreach (var subdir in Directory.GetDirectories(directory))
            {
                result.AddRange(FindFilesRecursive(subdir));
            }
        }
        catch { }
        result.Sort(StringComparer.Ordinal);
        return [.. result];
    }

    private static string SelectLatestVersionFile(string[] files)
    {
        var versionFiles = new List<(string path, double version)>();
        var nonVersionFiles = new List<string>();

        foreach (var file in files)
        {
            var fileName = Path.GetFileNameWithoutExtension(file);
            if (double.TryParse(fileName, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var version))
            {
                versionFiles.Add((file, version));
            }
            else
            {
                nonVersionFiles.Add(file);
            }
        }

        if (versionFiles.Count > 0)
        {
            versionFiles.Sort((a, b) => b.version.CompareTo(a.version));
            return versionFiles[0].path;
        }

        nonVersionFiles.Sort(StringComparer.Ordinal);
        return nonVersionFiles[0];
    }

    private static Dictionary<string, string> ParseOsRelease(string path)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in File.ReadLines(path))
        {
            var eqIndex = line.IndexOf('=');
            if (eqIndex <= 0) { continue; }

            // Handling missing System.Range and System.Index (applies to Net Standard 2.0) 
            #if NET6_0_OR_GREATER
                var key = line[..eqIndex].Trim();
                var value = line[(eqIndex + 1)..].Trim();
            #else 
                var key = line.Substring(0, eqIndex).Trim();
                var value = line.Substring(eqIndex + 1).Trim();
            #endif

            // Handling error CS1503: Argument 1: cannot convert from 'char' to 'string' in Net Standard 2.0
            # if NET6_0_OR_GREATER
                var quoteValue = '"';
            # else
                var quoteValue = "\"";
            #endif
            
            if (value.StartsWith(quoteValue) && value.EndsWith(quoteValue) && value.Length >= 2) {
                #if NET6_0_OR_GREATER
                    value = value[1..^1];
                #else 
                    value = value.Substring(1, value.Length - 2);
                #endif
            }

            result[key] = value;
        }
        return result;
    }

    // private static readonly Dictionary<string, string> KnownPascalCaseTerms = new(StringComparer.OrdinalIgnoreCase)
    // {
    //     { "linuxmint", "LinuxMint" },
    // };

    private static string ToPascalCase(string? input)
    {
        if (string.IsNullOrEmpty(input)) { return ""; }

        // if (KnownPascalCaseTerms.TryGetValue(input!, out var known)) {
        //     return known;
        // }

        var parts = input!.Split(['-', '_', ' ', '.', '/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        var result = new StringBuilder();

        foreach (var part in parts)
        {
            if (part.Length == 0) { continue; }

            result.Append(char.ToUpper(part[0]));

            if (part.Length > 1) { result.Append(part.Substring(1)); }
        }

        return result.ToString();
    }

    private static string GenerateCode(List<DistroEntry> distros, Dictionary<string, PackageManagerEntry> packageManagers)
    {
        var sb = new StringBuilder();

        // Suppressing code generation warnings related to warning CS8669:
        // The annotation for nullable reference types should only be used in code within a '#nullable' annotations context.
        // Auto-generated code requires an explicit '#nullable' directive in source.
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("namespace WhichDistroSharp;");
        sb.AppendLine();


        var generators = new Action<StringBuilder>[]
        {
            s => GenerateEnum(s, distros),
            s => GenerateInterface(s),
            
            // Previously this was a static/hardcoded DistroMap Dictionary.
            // The current implementation works dynamically using the upstream data from which-distro/os-release
            s => GenerateDistroMap(s, distros),

            // Generating the class info for every mapped distro.
            s => { 
                foreach (var entry in distros) { 
                    if (entry.EnumName == "Unknown") { continue; } 
                    
                    GenerateDistroInfoClass(s, entry); 
                } 
            },
            s => GenerateOsReleaseInfo(s, distros),
            s => GenerateIsExtensions(s, distros),
            s => GeneratePackageManagerInfo(s, distros, packageManagers),
        };

        for (int i = 0; i < generators.Length; i++)
        {
            generators[i](sb);
            sb.AppendLine();
        }

        return sb.ToString();
    }

    private static void GenerateEnum(StringBuilder sb, List<DistroEntry> distros)
    {
        sb.AppendLine("/// <summary>");
        sb.AppendLine("/// Represents a Linux distribution.");
        sb.AppendLine("/// Generated from os-release directory names.");
        sb.AppendLine("/// </summary>");
        sb.AppendLine("public enum Distro");
        sb.AppendLine("{");
        
        foreach (var entry in distros) {
            sb.AppendLine($"    {entry.EnumName},");
        }

        sb.AppendLine("}");
    }

    private static void GenerateInterface(StringBuilder sb)
    {
        sb.AppendLine("/// <summary>");
        sb.AppendLine("/// Provides OS-release specification fields.");
        sb.AppendLine("/// </summary>");
        sb.AppendLine("public interface IOsRelease");
        sb.AppendLine("{");

        foreach (var field in OsReleaseSpecFields)
        {
            var isRequired = OsReleaseRequiredFields.Contains(field);
            var type = isRequired ? "string" : "string?";
            sb.AppendLine($"    {type} {field} {{ get; }}");
        }

        sb.AppendLine("}");
    }

    private static void GenerateDistroMap(StringBuilder sb, List<DistroEntry> distros)
    {
        sb.AppendLine("/// <summary>");
        sb.AppendLine("/// Maps distro ID strings to <see cref=\"Distro\"/> values.");
        sb.AppendLine("/// </summary>");
        sb.AppendLine("public static class DistroMap");
        sb.AppendLine("{");
        sb.AppendLine("    /// <summary>");
        sb.AppendLine("    /// Maps distro ID strings to <see cref=\"Distro\"/> values.");
        sb.AppendLine("    /// </summary>");
        sb.AppendLine("    /// <remarks>");
        sb.AppendLine("    /// Only samples whose ID matches their own archive directory are mapped.");
        sb.AppendLine("    /// A derivative reports its base's ID, so mapping it would let Bodhi claim ubuntu and");
        sb.AppendLine("    /// VanillaOS claim it again. Those distros are still described by Distro.Bodhi and");
        sb.AppendLine("    /// Distro.Vanillaos through OsReleaseInfo; they simply cannot hijack a base's identity.");
        sb.AppendLine("    /// </remarks>");
        sb.AppendLine("    public static readonly Dictionary<string, Distro> Map = new(StringComparer.OrdinalIgnoreCase)");
        sb.AppendLine("    {");
        var seenMapIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in distros)
        {
            if (entry.EnumName == "Unknown") { continue; }

            // A derivative sample's ID names its base, not itself.
            if (!entry.Id.Equals(entry.DirName, StringComparison.OrdinalIgnoreCase)) { continue; }
            if (!seenMapIds.Add(entry.Id)) { continue; }

            sb.AppendLine($"        {{ \"{entry.Id}\", Distro.{entry.EnumName} }},");
        }
        sb.AppendLine("    };");
        sb.AppendLine("}");
    }

    private static void GenerateDistroInfoClass(StringBuilder sb, DistroEntry entry)
    {
        bool isFedora = entry.Id.Equals(FedoraDistroId, StringComparison.OrdinalIgnoreCase);
        string className = isFedora ? "FedoraDistroInfo" : $"{entry.EnumName}Info";

        sb.AppendLine($"/// <summary>");
        sb.AppendLine($"/// OS-release information for {entry.EnumName}.");
        sb.AppendLine($"/// </summary>");
        sb.AppendLine($"public sealed class {className} : IOsRelease");
        sb.AppendLine("{");

        foreach (var field in OsReleaseSpecFields)
        {
            var value = entry.Fields.TryGetValue(field, out var v) ? EscapeString(v) : "";
            sb.AppendLine($"    public string {field} => \"{value}\";");
        }

        if (isFedora)
        {
            sb.AppendLine();
            foreach (var field in FedoraSpecificFields)
            {
                var value = entry.Fields.TryGetValue(field, out var v) ? EscapeString(v) : "";
                sb.AppendLine($"    public string {field} => \"{value}\";");
            }
        }

        sb.AppendLine("}");
    }

    private static void GenerateOsReleaseInfo(StringBuilder sb, List<DistroEntry> distros)
    {
        sb.AppendLine("/// <summary>");
        sb.AppendLine("/// Provides OS-release information for <see cref=\"Distro\"/> values.");
        sb.AppendLine("/// </summary>");
        sb.AppendLine("public static class OsReleaseInfo");
        sb.AppendLine("{");
        sb.AppendLine("    /// <summary>");
        sb.AppendLine("    /// Gets the <see cref=\"IOsRelease\"/> data for the specified distro.");
        sb.AppendLine("    /// </summary>");
        sb.AppendLine("    public static IOsRelease? GetInfo(Distro distro) => distro switch");
        sb.AppendLine("    {");
        foreach (var entry in distros)
        {
            if (entry.EnumName == "Unknown") continue;
            string className = entry.Id.Equals(FedoraDistroId, StringComparison.OrdinalIgnoreCase) ? "FedoraDistroInfo" : $"{entry.EnumName}Info";
            sb.AppendLine($"        Distro.{entry.EnumName} => new {className}(),");
        }
        sb.AppendLine("        _ => null");
        sb.AppendLine("    };");
        sb.AppendLine("}");
    }

    private static void GenerateIsExtensions(StringBuilder sb, List<DistroEntry> distros)
    {
        sb.AppendLine("/// <summary>");
        sb.AppendLine("/// Provides <c>Is*</c> extension methods for each <see cref=\"Distro\"/> value.");
        sb.AppendLine("/// </summary>");
        sb.AppendLine("public static class DistroIsExtensions");
        sb.AppendLine("{");

        sb.AppendLine("    public static bool IsUbuntu(this Distro distro) => distro == Distro.Ubuntu;");
        sb.AppendLine("    public static bool IsFedora(this Distro distro) => distro == Distro.Fedora;");

        foreach (var entry in distros)
        {
            if (entry.EnumName == "Unknown") continue;
            if (entry.Id.Equals(FedoraDistroId, StringComparison.OrdinalIgnoreCase)) continue;
            if (entry.Id.Equals(UbuntuDistroId, StringComparison.OrdinalIgnoreCase)) continue;
            sb.AppendLine($"    public static bool Is{entry.EnumName}(this Distro distro) => distro == Distro.{entry.EnumName};");
        }

        sb.AppendLine("    public static bool WasFound(this Distro distro) => distro != Distro.Unknown;");

        sb.AppendLine("}");
    }

    private static void GeneratePackageManagerInfo(
        StringBuilder sb,
        List<DistroEntry> distros,
        Dictionary<string, PackageManagerEntry> packageManagers)
    {
        sb.AppendLine("/// <summary>");
        sb.AppendLine("/// Provides package manager data for <see cref=\"Distro\"/> values, generated from Distros/package-managers.json.");
        sb.AppendLine("/// </summary>");
        sb.AppendLine("public static class PackageManagerInfo");
        sb.AppendLine("{");

        sb.AppendLine("    /// <summary>");
        sb.AppendLine("    /// The zero value, used when a distro declares no package manager.");
        sb.AppendLine("    /// </summary>");
        sb.AppendLine("    /// <remarks>");
        sb.AppendLine("    /// The enums are Unknown, but every command is empty, so a caller that builds a command line");
        sb.AppendLine("    /// from this never spawns a process literally named \"unknown\".");
        sb.AppendLine("    /// </remarks>");
        sb.AppendLine("    public static IDistroPackageInfo Unknown { get; } = new UnknownPackageInfo();");
        sb.AppendLine();

        sb.AppendLine("    /// <summary>");
        sb.AppendLine("    /// Gets the <see cref=\"IDistroPackageInfo\"/> data for the specified distro.");
        sb.AppendLine("    /// </summary>");
        sb.AppendLine("    /// <param name=\"distro\">The distro to look up.</param>");
        sb.AppendLine("    /// <param name=\"versionId\">");
        sb.AppendLine("    /// The distro's VERSION_ID, when it changes the answer. CentOS 7 ships yum while CentOS 9 ships dnf,");
        sb.AppendLine("    /// and no single default can be right for both.");
        sb.AppendLine("    /// </param>");
        sb.AppendLine("    public static IDistroPackageInfo? GetInfo(Distro distro, string? versionId = null) => distro switch");
        sb.AppendLine("    {");

        foreach (var entry in distros)
        {
            if (entry.EnumName == "Unknown") { continue; }

            if (!packageManagers.TryGetValue(entry.DirName, out var info)) { continue; }

            string className = $"{entry.EnumName}PackageInfo";
            string construction = info.Versions.Count > 0 ? $"new {className}(versionId)" : $"new {className}()";

            sb.AppendLine($"        Distro.{entry.EnumName} => {construction},");
        }

        sb.AppendLine("        _ => null");
        sb.AppendLine("    };");
        sb.AppendLine("}");

        foreach (var entry in distros)
        {
            if (entry.EnumName == "Unknown") { continue; }

            if (!packageManagers.TryGetValue(entry.DirName, out var info)) { continue; }

            GeneratePackageInfoClass(sb, entry, info);
        }
    }

    private static void GeneratePackageInfoClass(StringBuilder sb, DistroEntry entry, PackageManagerEntry info)
    {
        string className = $"{entry.EnumName}PackageInfo";

        sb.AppendLine();
        sb.AppendLine($"/// <summary>");
        sb.AppendLine($"/// Package manager information for {entry.EnumName}, declared in Distros/package-managers.json.");
        sb.AppendLine($"/// </summary>");

        bool hasVersions = info.Versions.Count > 0;

        if (hasVersions)
        {
            sb.AppendLine($"public sealed class {className} : IDistroPackageInfo");
            sb.AppendLine("{");
            sb.AppendLine("    private readonly string? versionId;");
            sb.AppendLine();
            sb.AppendLine($"    public {className}(string? versionId = null)");
            sb.AppendLine("    {");
            sb.AppendLine("        this.versionId = versionId;");
            sb.AppendLine("    }");
        }
        
        else {
            sb.AppendLine($"public sealed class {className} : IDistroPackageInfo");
            sb.AppendLine("{");
        }

        sb.AppendLine();

        if (info.Family != null) {
            sb.AppendLine($"    public DistroFamily Family => DistroFamily.{info.Family};");
        }

        else {
            sb.AppendLine($"    public DistroFamily Family => DistroFamilyResolver.Resolve(PackageManager);");
        }

        AppendVersionedMember(sb, info, "PackageManager", "PackageManager", "global::WhichDistroSharp.PackageManager.");
        AppendVersionedMember(sb, info, "PackageManagerCommand", "string", "");
        AppendVersionedMember(sb, info, "InstallCommand", "string", "");
        AppendVersionedMember(sb, info, "UninstallCommand", "string", "");
        AppendVersionedMember(sb, info, "QueryCommand", "string", "");
        AppendVersionedMember(sb, info, "QueryArguments", "string", "");

        AppendVersionedMember(sb, info, "InstallKeyword", "string?", "null");
        AppendVersionedMember(sb, info, "PackageType", "PackageType", "global::WhichDistroSharp.PackageType.");

        sb.AppendLine("}");
    }

    /// <summary>
    /// Emits one property, switching over versionId when any version overrides its value.
    /// </summary>
    /// <param name="name">The member name on <see cref="IDistroPackageInfo"/>.</param>
    /// <param name="type">The C# type of the member.</param>
    /// <param name="prefix">
    /// A prefix for enum values, needed because a property named PackageManager shadows the
    /// PackageManager enum inside its own declaring type.
    /// </param>
    private static void AppendVersionedMember(StringBuilder sb, PackageManagerEntry info, string name, string type, string prefix)
    {
        var (defaultValue, overridden) = info.GetValue(name, prefix);

        if (!overridden) {
            sb.AppendLine($"    public {type} {name} => {defaultValue};");
            return;
        }

        sb.AppendLine($"    public {type} {name} => versionId switch");
        sb.AppendLine("    {");

        foreach (var version in info.Versions) {
            var (value, _) = version.Value.GetValue(name, prefix);
            sb.AppendLine($"        \"{EscapeString(version.Key)}\" => {value},");
        }

        sb.AppendLine($"        _ => {defaultValue}");
        sb.AppendLine("    };");
    }

    private static string EscapeString(string value) {
        return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }

    private static void ReportDiagnostic(GeneratorExecutionContext context, string id, string title, string message, DiagnosticSeverity severity)
    {
        var descriptor = new DiagnosticDescriptor(id, title, message, "WhichDistroSharp", severity, true);
        var diagnostic = Diagnostic.Create(descriptor, Location.None);
        context.ReportDiagnostic(diagnostic);
        Debug.Print(message);
    }

    private class DistroEntry(string dirName, string id, string enumName, Dictionary<string, string> fields)
    {
        public string DirName { get; } = dirName;
        public string Id { get; } = id;
        public string EnumName { get; } = enumName;
        public Dictionary<string, string> Fields { get; } = fields;
    }

    /// <summary>One row of Distros/package-managers.json, already validated.</summary>
    private class PackageManagerEntry
    {
        public string PackageManager = "Unknown";
        public string PackageManagerCommand = "";
        public string InstallCommand = "";
        public string UninstallCommand = "";
        public string QueryCommand = "";
        public string QueryArguments = "";
        public string InstallKeyword = "";
        public bool HasInstallKeyword;
        public string PackageType = "Unknown";
        public string? Family;
        public string FamilyReason = "";
        public string UnknownReason = "";

        /// <summary>
        /// The interface members this row states outright, as opposed to inheriting a value.
        /// A version override must only replace what it names; anything it omits falls back to
        /// the distro's default.
        /// </summary>
        public HashSet<string> Declared = new(StringComparer.Ordinal);

        /// <summary>Per version overrides, keyed by the sample's file or directory name.</summary>
        public Dictionary<string, PackageManagerEntry> Versions = new(StringComparer.Ordinal);

        /// <summary>
        /// Returns the literal for one interface member, and whether any version overrides it.
        /// </summary>
        public (string Value, bool Overridden) GetValue(string name, string prefix)
        {
            bool overridden = Versions.Values.Any(version => version.Declared.Contains(name));

            return (Render(name, prefix), overridden);
        }

        private string Render(string name, string prefix) => name switch
        {
            "PackageManager" => prefix + PackageManager,
            "PackageManagerCommand" => $"\"{EscapeString(PackageManagerCommand)}\"",
            "InstallCommand" => $"\"{EscapeString(InstallCommand)}\"",
            "UninstallCommand" => $"\"{EscapeString(UninstallCommand)}\"",
            "QueryCommand" => $"\"{EscapeString(QueryCommand)}\"",
            "QueryArguments" => $"\"{EscapeString(QueryArguments)}\"",
            "InstallKeyword" => HasInstallKeyword ? $"\"{EscapeString(InstallKeyword)}\"" : "null",
            "PackageType" => prefix + PackageType,
            _ => "null",
        };
    }

    /// <summary>
    /// Validates Distros/package-managers.json against the archive on disk and turns it into rows.
    /// </summary>
    /// <remarks>
    /// Every failure here is a build error, not a warning. A distro that was forgotten (DSG006) and a
    /// distro that is genuinely unknown (an explicit Unknown plus a reason) must never look the same.
    /// </remarks>
    private class PackageManagerTableReader(string distrosPath, JsonValue table, GeneratorExecutionContext context)
    {
        private const string MissingEntryId = "DSG006";
        private const string MissingSampleId = "DSG007";
        private const string MalformedId = "DSG008";
        private const string MissingReasonId = "DSG009";

        /// <summary>The interface members a row may state, and the JSON key that carries each.</summary>
        private static readonly (string Member, string Key)[] OptionalMembers =
        [
            ("PackageManagerCommand", "packageManagerCommand"),
            ("InstallCommand", "installCommand"),
            ("UninstallCommand", "uninstallCommand"),
            ("QueryCommand", "queryCommand"),
            ("QueryArguments", "queryArguments"),
            ("InstallKeyword", "installKeyword"),
        ];

        public bool HasErrors { get; private set; }

        public Dictionary<string, PackageManagerEntry> Read()
        {
            var entries = new Dictionary<string, PackageManagerEntry>(StringComparer.Ordinal);

            foreach (string dirName in table.MemberNames)
            {
                var distroDir = Path.Combine(distrosPath, dirName);

                if (!Directory.Exists(distroDir))
                {
                    Error(MissingEntryId, $"'{dirName}' in {PackageManagerTableFileName} has no matching directory under Distros/.");
                    continue;
                }

                entries[dirName] = ReadEntry(dirName, Path.Combine("distros", dirName), table.GetObject(dirName), distroDir, fallbackPackageType: null);
            }

            foreach (var dir in Directory.GetDirectories(distrosPath))
            {
                var dirName = Path.GetFileName(dir);

                if (entries.ContainsKey(dirName)) { continue; }

                Error(
                    MissingEntryId,
                    $"'{dirName}' has no entry in {PackageManagerTableFileName}. Declare its package manager, " +
                    "or PackageManager.Unknown with an unknownReason."
                );
            }

            return entries;
        }

        private PackageManagerEntry ReadEntry(
            string dirName,
            string path,
            JsonValue? json,
            string distroDir,
            string? fallbackPackageType)
        {
            var entry = new PackageManagerEntry();

            if (json == null)
            {
                Error(MalformedId, $"'{path}' must be an object.");
                return entry;
            }

            entry.PackageManager = ReadRequiredEnum(json, path, "packageManager", KnownPackageManagers, "Unknown")!;
            entry.PackageType = ReadString(json, path, "packageType", required: false)
                ?? fallbackPackageType
                ?? "Unknown";

            if (!TryParseEnum(entry.PackageType, KnownPackageTypes, out string? packageType))
            {
                Error(MalformedId, $"'{path}.packageType' must be one of: {string.Join(", ", KnownPackageTypes)}.");
                packageType = "Unknown";
            }

            entry.PackageType = packageType!;
            entry.Declared.Add("PackageManager");
            entry.Declared.Add("PackageType");

            foreach (var (member, key) in OptionalMembers)
            {
                string value = ReadString(json, path, key, required: false) ?? "";
                SetMember(entry, member, value);

                if (value.Length > 0) { entry.Declared.Add(member); }
            }

            var family = ReadString(json, path, "family", required: false);

            if (family != null)
            {
                if (TryParseEnum(family, KnownDistroFamilies, out string? familyName))
                {
                    entry.Family = familyName;
                    entry.FamilyReason = ReadRequiredReason(json, path, "familyReason", "a family override");
                }

                else
                {
                    Error(MalformedId, $"'{path}.family' must be one of: {string.Join(", ", KnownDistroFamilies)}.");
                }
            }

            if (entry.PackageManager == "Unknown")
            {
                entry.UnknownReason = ReadRequiredReason(json, path, "unknownReason", "PackageManager.Unknown");
            }

            var versions = ReadObject(json, path, "versions");

            if (versions == null) { return entry; }

            foreach (string versionId in versions.MemberNames)
            {
                string versionPath = $"{path}.versions.{versionId}";

                if (!HasSample(distroDir, versionId))
                {
                    Error(MissingSampleId, $"'{versionPath}' has no matching entry in Distros/{dirName}/.");
                    continue;
                }

                entry.Versions[versionId] = ReadEntry(
                    dirName, versionPath, versions.GetObject(versionId), distroDir, entry.PackageType);
            }

            return entry;
        }

        private static void SetMember(PackageManagerEntry entry, string member, string value)
        {
            switch (member)
            {
                case "PackageManagerCommand": entry.PackageManagerCommand = value; break;
                case "InstallCommand": entry.InstallCommand = value; break;
                case "UninstallCommand": entry.UninstallCommand = value; break;
                case "QueryCommand": entry.QueryCommand = value; break;
                case "QueryArguments": entry.QueryArguments = value; break;

                case "InstallKeyword":
                    entry.InstallKeyword = value;
                    entry.HasInstallKeyword = value.Length > 0;
                    break;
            }
        }

        /// <summary>Reports whether the distro directory holds a sample named versionId.</summary>
        private static bool HasSample(string distroDir, string versionId)
        {
            try
            {
                return Directory.GetFileSystemEntries(distroDir).Any(
                    entry => Path.GetFileName(entry).Equals(versionId, StringComparison.Ordinal));
            }

            catch
            {
                return false;
            }
        }

        private string ReadRequiredEnum(JsonValue json, string path, string key, string[] known, string fallback)
        {
            var value = ReadString(json, path, key, required: false);

            if (value != null && TryParseEnum(value, known, out string? canonical)) { return canonical!; }

            Error(MalformedId, $"'{path}.{key}' must be one of: {string.Join(", ", known)}.");
            return fallback;
        }

        /// <summary>Reads a required reason that explains why a value deviates from the default.</summary>
        private string ReadRequiredReason(JsonValue json, string path, string key, string subject)
        {
            var reason = ReadString(json, path, key, required: false);

            if (reason != null && !string.IsNullOrWhiteSpace(reason)) { return reason; }

            Error(MissingReasonId, $"'{path}' declares {subject} but no '{key}' explaining it.");
            return "";
        }

        /// <summary>Reads a string member, reporting a type mismatch as a malformed value.</summary>
        private string? ReadString(JsonValue json, string path, string key, bool required = true)
        {
            JsonValue? member;

            try
            {
                member = json.GetMember(key);
            }

            catch (FormatException ex)
            {
                Error(MalformedId, $"'{path}.{key}' {ex.Message}");
                return null;
            }

            if (member == null)
            {
                if (required)
                {
                    Error(MalformedId, $"'{path}.{key}' is required.");
                }

                return null;
            }

            try
            {
                return json.GetString(key);
            }

            catch (FormatException ex)
            {
                Error(MalformedId, $"'{path}.{key}' {ex.Message}");
                return null;
            }
        }

        private JsonValue? ReadObject(JsonValue json, string path, string key)
        {
            try
            {
                return json.GetObject(key);
            }

            catch (FormatException ex)
            {
                Error(MalformedId, $"'{path}.{key}' {ex.Message}");
                return null;
            }
        }

        private void Error(string id, string message)
        {
            HasErrors = true;
            ReportDiagnostic(context, id, "DistroMapSourceGenerator", message, DiagnosticSeverity.Error);
        }
    }
}
