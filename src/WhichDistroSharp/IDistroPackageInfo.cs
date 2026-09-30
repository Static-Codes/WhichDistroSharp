namespace WhichDistroSharp;

/// <summary>
/// The package manager facts of a single distribution.
/// </summary>
/// <remarks>
/// This is platform data. It describes how a distribution installs, removes and queries packages.
/// It deliberately carries no application dependency lists: the package that provides a given
/// library is a per ecosystem naming dialect, not a fact about the distribution.
/// </remarks>
public interface IDistroPackageInfo
{
    /// <summary> The ecosystem the package manager belongs to. Derived from <see cref="PackageManager"/> unless overridden. </summary>
    DistroFamily Family { get; }

    /// <summary> The identity of the package manager, for branching. </summary>
    PackageManager PackageManager { get; }

    /// <summary> The executable that drives the package manager, such as <c>apt-get</c>, <c>dnf</c> or <c>pacman</c>. </summary>
    string PackageManagerCommand { get; }

    /// <summary> The arguments that perform an install, appended to <see cref="PackageManagerCommand"/>. </summary>
    string InstallCommand { get; }

    /// <summary> The arguments that perform a removal, appended to <see cref="PackageManagerCommand"/>. </summary>
    string UninstallCommand { get; }

    /// <summary> The executable that queries whether a package is installed. </summary>
    string QueryCommand { get; }

    /// <summary> The arguments that make <see cref="QueryCommand"/> report on a single package. </summary>
    string QueryArguments { get; }

    /// <summary> The token a query must print to confirm installation, or <c>null</c> when the exit code alone is sufficient. </summary>
    string? InstallKeyword { get; }

    /// <summary> The on disk format of this distribution's packages. </summary>
    PackageType PackageType { get; }
}

/// <summary> Resolves a <see cref="PackageManager"/> to the <see cref="DistroFamily"/> it belongs to. </summary>
internal static class DistroFamilyResolver
{
    public static DistroFamily Resolve(PackageManager packageManager) => packageManager switch
    {
        PackageManager.Apt => DistroFamily.Debian,
        PackageManager.Dnf => DistroFamily.RHEL,
        PackageManager.Yum => DistroFamily.RHEL,
        PackageManager.Zypper => DistroFamily.SUSE,
        PackageManager.Pacman => DistroFamily.Arch,
        PackageManager.Pkg => DistroFamily.BSD,
        PackageManager.Apk => DistroFamily.Alpine,
        PackageManager.Emerge => DistroFamily.Gentoo,
        PackageManager.Nix => DistroFamily.NixOS,
        PackageManager.Xbps => DistroFamily.Void,
        PackageManager.Slackpkg => DistroFamily.Slackware,
        PackageManager.Eopkg => DistroFamily.Solus,
        PackageManager.Tce => DistroFamily.TinyCore,
        PackageManager.Opkg => DistroFamily.OpenWrt,

        // Managers with no wider ecosystem behind them.
        PackageManager.Epm => DistroFamily.Standalone,
        PackageManager.Tdnf => DistroFamily.Standalone,
        PackageManager.Swupd => DistroFamily.Standalone,

        _ => DistroFamily.Unknown,
    };
}

/// <summary> The zero value of <see cref="IDistroPackageInfo"/>, used when no package manager is declared. </summary>
/// <remarks>
/// The enums are <c>Unknown</c>, but every command is the empty string. Spawning a process
/// literally named <c>unknown</c> is never the intent, and an empty command fails loudly instead.
/// </remarks>
internal sealed class UnknownPackageInfo : IDistroPackageInfo
{
    public DistroFamily Family => DistroFamily.Unknown;
    public PackageManager PackageManager => PackageManager.Unknown;
    public string PackageManagerCommand => "";
    public string InstallCommand => "";
    public string UninstallCommand => "";
    public string QueryCommand => "";
    public string QueryArguments => "";
    public string? InstallKeyword => null;
    public PackageType PackageType => PackageType.Unknown;
}