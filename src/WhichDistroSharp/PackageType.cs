namespace WhichDistroSharp;

/// <summary> The on disk format of a distribution's packages. </summary>
public enum PackageType
{
    /// <summary> No package format could be declared for this distro. </summary>
    Unknown,

    /// <summary> The Debian package format. </summary>
    Deb,

    /// <summary> The Arch package format. </summary>
    PkgTarXz,

    /// <summary> The FreeBSD and OmniOS package format. </summary>
    Pkg,

    /// <summary> The RPM package format, shared by every RPM based distribution. </summary>
    Rpm,

    /// <summary> The Gentoo binary package format. </summary>
    Tbz2,

    /// <summary> The Alpine package format. </summary>
    Apk,

    /// <summary> The Void Linux package format. </summary>
    Xbps,

    /// <summary> The Slackware package format. </summary>
    Txz,

    /// <summary> The Tiny Core package format. </summary>
    Tcz,

    /// <summary> The OpenWrt package format. </summary>
    Ipk,

    /// <summary> The Solus package format. </summary>
    Eopkg,
}

/// <summary> Converts a <see cref="PackageType"/> into the file extension it is published under. </summary>
public static class PackageTypeExtensions
{
    /// <summary>
    /// Returns the file extension for the given package type, including the leading dot.
    /// </summary>
    /// <remarks>
    /// The mapping is an explicit switch rather than a transformation of the member name.
    /// Deriving the extension from the name breaks the moment a member is renamed, and lowercasing
    /// through the current culture lowercases <c>I</c> to a dotless <c>ı</c> under a Turkish locale.
    /// </remarks>
    public static string GetPackageFileType(this PackageType packageType) => packageType switch
    {
        PackageType.Deb => ".deb",
        PackageType.PkgTarXz => ".pkg.tar.xz",
        PackageType.Pkg => ".pkg",
        PackageType.Rpm => ".rpm",
        PackageType.Tbz2 => ".tbz2",
        PackageType.Apk => ".apk",
        PackageType.Xbps => ".xbps",
        PackageType.Txz => ".txz",
        PackageType.Tcz => ".tcz",
        PackageType.Ipk => ".ipk",
        PackageType.Eopkg => ".eopkg",
        _ => ".unknown",
    };
}