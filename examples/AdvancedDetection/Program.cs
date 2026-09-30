using WhichDistroSharp;
using static WhichDistroSharp.WhichDistroSharp;

// Detecting the current distro.
Distro distro = Detect();

if (!distro.WasFound()) {
    Console.Error.WriteLine("Failed to detect the linux distro running on the current machine");
    Environment.Exit(1);
}

// Checking the basic detection status
Console.WriteLine($"Detected Distro: {distro}");
Console.WriteLine($"Was Found: {distro.WasFound()}");
Console.WriteLine();

// Each distro object has source generated Is* methods, where * represents a distro name.
Console.WriteLine($"Is Linux Mint: {distro.IsLinuxmint()}");
Console.WriteLine($"Is Ubuntu: {distro.IsUbuntu()}");
Console.WriteLine($"Is Ubuntu: {distro.IsDebian()}");
Console.WriteLine($"Is Fedora: {distro.IsFedora()}");
Console.WriteLine($"Is Raspbian: {distro.IsRaspbian()}");
Console.WriteLine();

// Method 1: Retrieving os-release info using the /etc/os-release file on the current machine.
IOsRelease? info = OsReleaseInfo.GetInfo(distro);

if (info == null) {
    Console.Error.WriteLine("Failed to detect the os-release information for the distro running on the current machine");
    Environment.Exit(1);
}

// Displaying OS Release info
Console.WriteLine($"OS Release Info (Method 1):");
Console.WriteLine($"  Name: {info.NAME}");
Console.WriteLine($"  Version: {info.VERSION_ID}");
Console.WriteLine($"  Pretty Name: {info.PRETTY_NAME}");
Console.WriteLine();


// Method 2: Parsing /etc/os-release without specifying a distro.
// This is mostly used for debugging purposes, although it may fit your specific needs.
IPlatform platform = DetectPlatform();


// Displaying OS Release info
Console.WriteLine($"OS Release Info (Method 2):");
Console.WriteLine($"  Name: {platform.Name}");
Console.WriteLine($"  ID: {platform.Id}");
Console.WriteLine($"  Version: {platform.VersionId}");
Console.WriteLine($"  Pretty Name: {platform.PrettyName}");
Console.WriteLine();




static void WritePackages(IDistroPackageInfo? packages, string? label = null, string indent = "  ")
{
    if (label != null) {
        Console.WriteLine($"{indent}{label}:");
    }

    if (packages == null) {
        Console.WriteLine($"{indent}  no data found in upstream");
        return;
    }

    Console.WriteLine($"{indent}  manager: {packages.PackageManager}");
    Console.WriteLine($"{indent}  family:  {packages.Family}");
    Console.WriteLine($"{indent}  install: {packages.PackageManagerCommand} {packages.InstallCommand}");
    Console.WriteLine($"{indent}  remove:  {packages.PackageManagerCommand} {packages.UninstallCommand}");
    Console.WriteLine($"{indent}  query:   {packages.QueryCommand} {packages.QueryArguments}");

    // Only dpkg needs a keyword for confirmation. 
    // The process exits with code 0 for a package that is known but not installed.
    Console.WriteLine($"{indent}  keyword: {(packages.InstallKeyword is null ? "(none)" : $"\"{packages.InstallKeyword}\"")}");
    Console.WriteLine($"{indent}  format:  {packages.PackageType.GetPackageFileType()}");
    Console.WriteLine();
}


// Most functions can be called with a single Distro parameter.
// Ubuntu package manager example
IDistroPackageInfo? UbuntuPackageInfo = PackageManagerInfo.GetInfo(Distro.Ubuntu);

if (UbuntuPackageInfo != null) {
    WritePackages(UbuntuPackageInfo, "Ubuntu package manager example");
}

// Some distros change manager between major versions, so the answer is version aware.
IDistroPackageInfo? centos7PackageInfo = PackageManagerInfo.GetInfo(Distro.Centos, "7");   // yum
IDistroPackageInfo? centos9PackageInfo = PackageManagerInfo.GetInfo(Distro.Centos, "9");   // dnf

if (centos7PackageInfo != null) {
    WritePackages(centos7PackageInfo, "CentOS 7 package manager example");
}

else if (centos9PackageInfo != null) {
    WritePackages(centos9PackageInfo, "CentOS 9 package manager example");
}

// A constant representing a distro that was not present in the os-release upstream archive.
IDistroPackageInfo nothing = PackageManagerInfo.Unknown;

// If a distro is not included in the upstream os-release archive, this fails loudly instead of spawning a process named "unknown".
WritePackages(nothing, label: "Example of an unresolved distro");

Environment.Exit(1);

// ---------------------------------------------------------------------------
// Package managers
// ---------------------------------------------------------------------------

Console.WriteLine($"Package Manager: (resolved using VERSION_ID \"{platform.VersionId}\")");


// The distro alone answers the question for most callers.
WritePackages(PackageManagerInfo.GetInfo(distro), indent: "  ");

Console.WriteLine();
Console.WriteLine("  WhichDistroSharp also handled edge cases where distro's switched their package manager between major releases.");

// In rare instances a distro will change their package manager between major versions.
// CentOS 7 ships with yum, whereas CentOS 9 ships with dnf, therefore a single default can never be guaranteed for both. 
// DetectPlatform().VersionId is the value passed/omitted.
// If omitted, the distro's default package manager is used (The one that is resolved first.)
// If provided, the appropriate package manager is resolved.
WritePackages(PackageManagerInfo.GetInfo(Distro.Centos, "7"), label: "CentOS 7", indent: "    ");
WritePackages(PackageManagerInfo.GetInfo(Distro.Centos, "9"), label: "CentOS 9", indent: "    ");

// If a distro is not included in the upstream os-release archive, this fails loudly instead of spawning a process named "unknown".
Console.WriteLine();
WritePackages(PackageManagerInfo.Unknown, label: "Example of an unresolved distro", indent: "  ");
