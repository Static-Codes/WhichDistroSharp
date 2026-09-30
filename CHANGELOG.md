# Changelog

All notable changes to WhichDistroSharp are documented here.

The format follows [Keep a Changelog v1.1.0](https://keepachangelog.com/en/1.1.0/), and this project
adheres to [Semantic Versioning v2.0.0](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

- Nothing

## [1.0.1] - 2026-09-30

Detection was wrong for a handful of distros, and support for package manager resolution was missing.

### Fixed

- **A derivative could hijack its base's identity.** `DistroMap.Map` was built using every data sample
  in the archive, including the derivatives (i.e, Ubuntu deriving from Debian). During this process it was noted that a derivative's `os-release` reports the *base* `ID`; This caused `ubuntu` to resolve to `Distro.Bodhi`, `antergos` to `Distro.Discontinued`, and several other distros were dropped entirely due an erroneous race condition. A mapping entry will now only be ignore when a sample's `ID` matches its own archive directory.

  The affected `Distro` members are unchanged and still reachable through `OsReleaseInfo`; they simply cannot claim an `ID` that belongs to another distro.

- **Editing `package-managers.json` removes stale code artifacts.** The table is now an added via an
  `AdditionalFiles` input, so the compile operation is invalidated after the table changes. Prior to this, the generator's output was left unchecked and a corrected row would keep building against the previously generated classes.

### Added

- **`PackageManagerInfo`**: Exposes each Distro object's package manager, install/uninstall/query
  commands, query arguments, install keyword, package format and distro family. 
  
  This data is generated on a per-distro basis using the data from `Distros/package-managers.json` in `DistroMapSourceGenerator`.

  ```csharp
  IDistroPackageInfo? packages = PackageManagerInfo.GetInfo(Distro.Ubuntu);
  ```

- **`IDistroPackageInfo`**, `PackageManager`, `DistroFamily` and `PackageType`, plus
  `PackageTypeExtensions.GetPackageFileType()`.

- **`PackageManagerInfo.GetInfo(Distro, string? versionId)`.** Although rare, it has been documented that distros may change package managers between major releases. For example, `CentOS 7` ships with `yum` whereas `CentOS 9` ships with `dnf`. The new nullable parameter `versionId` is optional, when omitted, the distro's default package manager is returned.

- **`Distros/package-managers.json`**, covering every directory in the upstream [os-release](https://github.com/which-distro/os-release) archive. The source generator validates the content at build time and will fail when presented with a missing entry ( throws `DSG006`), a version key with no sample data (throws `DSG007`), an unparseable enum (throws `DSG008`), or an unsupported override (throws `DSG009`).

- **`examples/AdvancedDetection`**, extended to cover the package manager API.

### Changed

- `PackageManager` and `PackageManagerCommand` were separated into their own members.

- `PackageManagerInfo.Unknown` reported `Unknown` for both enums but `string.Empty` for every
  command. As such, when invoked via cli this will never spawn a process, since `"unknown"` doesn't resolve to a system binary.

- Implementations of `IDistroPackageInfo` remain value-equal but are no longer reference-equal. `GetInfo()`
  returns a fresh instance each call, effectively mirroring the behavior of `OsReleaseInfo`.  For future reference, starting with `v1.0.1`, comparison operations using ReferenceEquals will result in a thrown `Exception`.

## [1.0.0] - 2026-09-24

- Initial release: `Detect()`, `DetectPlatform()`, `OsReleaseInfo`, `DistroMap`, and the source-generated `Is*` extensions.
- Added the CI runner that tests against net6.0 and net8.0 and publishes to NuGet.

[Unreleased]: https://github.com/static-codes/WhichDistroSharp/compare/v1.0.1...HEAD
[1.0.1]: https://github.com/static-codes/WhichDistroSharp/compare/v1.0.0...v1.0.1
[1.0.0]: https://github.com/static-codes/WhichDistroSharp/releases/tag/v1.0.0