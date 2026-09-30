namespace WhichDistroSharp;

/// <summary> The primary package manager a distribution ships with. </summary>
public enum PackageManager
{
    /// <summary> No package manager could be declared for this distro. </summary>
    Unknown,

    /// <summary> APT, invoked through the script stable <c>apt-get</c> interface. </summary>
    Apt,

    /// <summary> DNF, the Fedora package manager. </summary>
    Dnf,

    /// <summary> Yum, the pre DNF Red Hat package manager. </summary>
    Yum,

    /// <summary> Zypper, the SUSE and openSUSE package manager. </summary>
    Zypper,

    /// <summary> Pacman, the Arch package manager. </summary>
    Pacman,

    /// <summary> EPM, the ALT Linux package manager. </summary>
    Epm,

    /// <summary> APK, the Alpine package manager. </summary>
    Apk,

    /// <summary> Portage, invoked through <c>emerge</c>. </summary>
    Emerge,

    /// <summary> Nix, the NixOS package manager. </summary>
    Nix,

    /// <summary> XBPS, the Void Linux package manager. </summary>
    Xbps,

    /// <summary> Slackpkg, the Slackware package manager. </summary>
    Slackpkg,

    /// <summary> Pkg, the FreeBSD and OmniOS package manager. </summary>
    Pkg,

    /// <summary> Eopkg, the Solus package manager. </summary>
    Eopkg,

    /// <summary> TCE, the Tiny Core package manager. </summary>
    Tce,

    /// <summary> Opkg, the OpenWrt package manager. </summary>
    Opkg,

    /// <summary> Tdnf, the Microsoft CBL-Mariner and TencentOS package manager. </summary>
    Tdnf,

    /// <summary> swupd, the Clear Linux update manager. </summary>
    Swupd,
}

/// <summary> The ecosystem a distribution's package manager belongs to. </summary>
public enum DistroFamily
{
    /// <summary> The family could not be resolved. </summary>
    Unknown,

    /// <summary> Debian and Ubuntu derivatives, driven by APT. </summary>
    Debian,

    /// <summary> Red Hat derivatives, driven by DNF or Yum. </summary>
    RHEL,

    /// <summary> Arch derivatives, driven by Pacman. </summary>
    Arch,

    /// <summary> SUSE derivatives, driven by Zypper. </summary>
    SUSE,

    /// <summary> BSD derivatives, driven by Pkg. </summary>
    BSD,

    /// <summary> Gentoo derivatives, driven by Portage. </summary>
    Gentoo,

    /// <summary> Alpine derivatives, driven by APK. </summary>
    Alpine,

    /// <summary> NixOS, driven by Nix. </summary>
    NixOS,

    /// <summary> Void Linux, driven by XBPS. </summary>
    Void,

    /// <summary> Slackware, driven by Slackpkg. </summary>
    Slackware,

    /// <summary> Solus, driven by Eopkg. </summary>
    Solus,

    /// <summary> Tiny Core Linux, driven by TCE. </summary>
    TinyCore,

    /// <summary> OpenWrt, driven by Opkg. </summary>
    OpenWrt,

    /// <summary> A distribution that shares no ecosystem conventions with any other. </summary>
    Standalone,
}