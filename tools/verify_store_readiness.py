#!/usr/bin/env python3
from pathlib import Path
import re
import struct
import subprocess
import sys
import xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[1]
errors = []
warnings = []


def require(path):
    candidate = root / path
    if not candidate.exists():
        errors.append(f"Missing: {path}")
    return candidate


def git_list_paths(*arguments):
    """Return repository-relative paths reported by git.

    A ZIP/source snapshot without .git is supported through a filtered fallback.
    """
    try:
        completed = subprocess.run(
            ["git", "-C", str(root), *arguments, "-z"],
            check=True,
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
        )
        return [
            Path(value.decode("utf-8", errors="surrogateescape"))
            for value in completed.stdout.split(b"\0")
            if value
        ]
    except (FileNotFoundError, subprocess.CalledProcessError) as exc:
        warnings.append(
            "Git tracked-file inventory was unavailable; using a filtered "
            f"filesystem fallback: {exc}"
        )
        excluded = {
            ".git",
            ".vs",
            "bin",
            "obj",
            "apppackages",
            "bundleartifacts",
            "buildoutput",
        }
        return [
            path.relative_to(root)
            for path in root.rglob("*")
            if path.is_file()
            and not any(part.casefold() in excluded for part in path.parts)
        ]


required = [
    "LICENSE",
    "README.md",
    "PRIVACY.md",
    "SOURCE-CODE.md",
    "THIRD-PARTY-NOTICES.md",
    "BUILDING.md",
    "GITHUB_UPLOAD_INSTRUCTIONS.txt",
    "PARTNER_CENTER_VALUES.md",
    "STORE_SUBMISSION_CHECKLIST.md",
    "ScreenInkMaster.sln",
    "ScreenInkMaster/ScreenInkMaster.csproj",
    "ScreenInkMaster.Package/ScreenInkMaster.Package.wapproj",
    "ScreenInkMaster.Package/Package.appxmanifest",
    "ScreenInkMaster.Tests/ScreenInkMaster.Tests.csproj",
    "StoreSubmission/STORE_LISTING_FINAL.md",
    "StoreSubmission/CERTIFICATION_NOTES.txt",
    "StoreSubmission/BUILD_TEST_X86.ps1",
    "StoreSubmission/BUILD_STORE_PACKAGE.ps1",
    "StoreSubmission/GIT_UPLOAD_FINAL_CHANGES.txt",
    "StoreSubmission/NEXT_STEPS_FOR_USER.md",
    "StoreSubmission/NAMING_MAP.md",
    "StoreSubmission/PARTNER_CENTER_EXACT_VALUES.md",
    "StoreSubmission/VISUAL_STUDIO_INSTALL_CHECKLIST.md",
    "StoreSubmission/FREE_RELEASE_DECISION.md",
    "ScreenInkMaster/Configuration/StoreReleaseConfiguration.cs",
    "ScreenInkMaster.Tests/StoreReleaseConfigurationTests.cs",
    "StoreSubmission/WHATS_NEW_1.1.0.txt",
    "StoreSubmission/WHATS_NEW_1.2.0.txt",
]

for item in required:
    require(item)

for stale in [
    "Ink Canvas.sln",
    "Ink Canvas",
    "Ink Canvas Packaging",
    "Ink Canvas.Tests",
    "Ink Canvas for ARM Packaging",
    "Unsupported ARM packaging",
]:
    if (root / stale).exists():
        errors.append(f"Stale upstream project path remains: {stale}")

tracked_paths = git_list_paths("ls-files")
tracked_files = [
    root / relative
    for relative in tracked_paths
    if (root / relative).is_file()
]

generated_directory_names = {
    "bin",
    "obj",
    "apppackages",
    "bundleartifacts",
    "buildoutput",
    ".vs",
}

for relative in tracked_paths:
    folded_parts = {part.casefold() for part in relative.parts}
    if folded_parts & generated_directory_names:
        errors.append(
            f"Generated path must not be committed: {relative.as_posix()}"
        )
    if relative.suffix.casefold() in {".pfx", ".p12", ".snk", ".cer"}:
        errors.append(
            "Signing/certificate file must not be committed: "
            f"{relative.as_posix()}"
        )
    if relative.name.casefold() == "package.storeassociation.xml":
        errors.append(
            "Package.StoreAssociation.xml must remain local and uncommitted: "
            f"{relative.as_posix()}"
        )
    if relative.suffix.casefold() in {
        ".msix",
        ".msixbundle",
        ".msixupload",
        ".appxupload",
    }:
        errors.append(
            f"Generated Store package must not be committed: {relative.as_posix()}"
        )

for xml_file in [
    root / "ScreenInkMaster.Package/Package.appxmanifest",
    root / "ScreenInkMaster.Package/ScreenInkMaster.Package.wapproj",
    root / "ScreenInkMaster/ScreenInkMaster.csproj",
    root / "ScreenInkMaster.Tests/ScreenInkMaster.Tests.csproj",
]:
    try:
        ET.parse(xml_file)
    except Exception as exc:
        errors.append(f"Invalid XML {xml_file.relative_to(root)}: {exc}")

for xaml in tracked_files:
    try:
        relative = xaml.relative_to(root)
    except ValueError:
        continue
    if (
        xaml.suffix.casefold() == ".xaml"
        and relative.parts
        and relative.parts[0].casefold() == "screeninkmaster"
    ):
        try:
            ET.parse(xaml)
        except Exception as exc:
            errors.append(f"Invalid XAML XML {relative}: {exc}")

forbidden_exact = [
    "63265WXRIW.9875F4656CA2",
    "FD2EEB64-9B3F-4B12-B833-80497D4F956C",
    "ink.wxriw.cn:1957",
    "9NXJFDD97XJ3",
]

forbidden_url_patterns = [
    (
        re.compile(
            r'https?://[^\s"\'<>]*(?:ink\.wxriw\.cn|qq\.com|'
            r'tencent\.(?:com|cn)|masez)[^\s"\'<>]*',
            re.IGNORECASE,
        ),
        "old WXRIW/QQ/Tencent/MASEZ URL",
    ),
]

scan_ext = {
    ".cs",
    ".xaml",
    ".xml",
    ".config",
    ".manifest",
    ".csproj",
    ".wapproj",
    ".sln",
    ".ps1",
    ".yml",
    ".yaml",
    ".md",
    ".txt",
    ".json",
    ".props",
    ".targets",
    ".resx",
    ".settings",
}

runtime_ext = {
    ".cs",
    ".xaml",
    ".xml",
    ".config",
    ".manifest",
    ".resx",
    ".settings",
}

url_pattern = re.compile(r'https?://[^\s"\'<>]+', re.IGNORECASE)

standard_namespace_prefixes = tuple(
    value.casefold()
    for value in (
        "http://schemas.microsoft.com/",
        "https://schemas.microsoft.com/",
        "http://www.w3.org/",
        "https://www.w3.org/",
        "http://schemas.openxmlformats.org/",
        "https://schemas.openxmlformats.org/",
        "http://schemas.inkore.net/",
        "https://schemas.inkore.net/",
    )
)

approved_runtime_url_prefixes = tuple(
    value.casefold()
    for value in (
        "https://github.com/rishu856085/Screen-Ink-Master",
        "https://github.com/InkCanvas/Ink-Canvas",
        "https://docs.microsoft.com/",
    )
)

for path in tracked_files:
    if path.suffix.casefold() not in scan_ext:
        continue

    text = path.read_text(encoding="utf-8-sig", errors="ignore")
    lowered = text.casefold()
    relative = path.relative_to(root)

    for token in forbidden_exact:
        if token.casefold() in lowered:
            errors.append(
                f"Forbidden upstream identity/server token {token!r} in {relative}"
            )

    for pattern, label in forbidden_url_patterns:
        for match in pattern.finditer(text):
            errors.append(
                f"Forbidden {label} {match.group(0)!r} in {relative}"
            )

    if path.suffix.casefold() in runtime_ext:
        for match in url_pattern.finditer(text):
            url = match.group(0).rstrip(").,;")
            folded = url.casefold()
            if folded.startswith(standard_namespace_prefixes):
                continue
            if folded.startswith(approved_runtime_url_prefixes):
                continue
            warnings.append(
                f"Review unapproved runtime URL {url!r} in {relative}"
            )

operational_documents = [
    root / "BUILDING.md",
    root / "GITHUB_UPLOAD_INSTRUCTIONS.txt",
    root / "PARTNER_CENTER_VALUES.md",
    root / "StoreSubmission/GIT_UPLOAD_FINAL_CHANGES.txt",
    root / "StoreSubmission/NEXT_STEPS_FOR_USER.md",
    root / "StoreSubmission/PARTNER_CENTER_EXACT_VALUES.md",
    root / "StoreSubmission/VISUAL_STUDIO_INSTALL_CHECKLIST.md",
]

stale_operational_patterns = [
    (
        re.compile(r"Open\s+`Ink Canvas\.sln`", re.IGNORECASE),
        "stale Ink Canvas solution instruction",
    ),
    (
        re.compile(r"Right-click\s+`Ink Canvas Packaging`", re.IGNORECASE),
        "stale Ink Canvas packaging-project instruction",
    ),
    (
        re.compile(
            r"Select\s+`Release`\s+and\s+`x64`",
            re.IGNORECASE,
        ),
        "stale Release x64 instruction",
    ),
    (
        re.compile(
            r"Select Microsoft Store distribution,\s*`Release`,\s*and\s*`x64`",
            re.IGNORECASE,
        ),
        "stale Store x64 instruction",
    ),
    (
        re.compile(r"Run\s+the\s+`Ink Canvas`\s+project", re.IGNORECASE),
        "stale Ink Canvas launch instruction",
    ),
    (
        re.compile(r"Unsupported ARM packaging", re.IGNORECASE),
        "stale unsupported ARM packaging path",
    ),
    (
        re.compile(
            r"current online repository was incomplete",
            re.IGNORECASE,
        ),
        "obsolete incomplete-repository instruction",
    ),
    (
        re.compile(
            r"Replace the repository working tree with",
            re.IGNORECASE,
        ),
        "unsafe full-working-tree replacement instruction",
    ),
    (
        re.compile(
            r"Commit the generated `Package\.StoreAssociation\.xml` only if",
            re.IGNORECASE,
        ),
        "unsafe Store association commit instruction",
    ),
    (
        re.compile(
            r"commit `Package\.StoreAssociation\.xml` only if desired",
            re.IGNORECASE,
        ),
        "unsafe Store association commit instruction",
    ),
]

for document in operational_documents:
    if not document.exists():
        continue
    text = document.read_text(encoding="utf-8-sig", errors="ignore")
    for pattern, description in stale_operational_patterns:
        if pattern.search(text):
            errors.append(
                f"{description} in {document.relative_to(root)}"
            )

required_document_text = {
    "BUILDING.md": [
        "ScreenInkMaster.sln",
        "Release",
        "x86",
        r"StoreSubmission\BUILD_TEST_X86.ps1",
        r"ScreenInkMaster\bin\x86\Release\ScreenInkMaster.exe",
        "Do not commit it.",
    ],
    "GITHUB_UPLOAD_INSTRUCTIONS.txt": [
        "ScreenInkMaster.sln",
        "Do not replace the entire repository working tree",
        "Do not force-add or commit it.",
    ],
    "PARTNER_CENTER_VALUES.md": [
        "Do not commit `Package.StoreAssociation.xml`.",
        "Package Identity Name",
        "Publisher subject/CN",
    ],
    "StoreSubmission/GIT_UPLOAD_FINAL_CHANGES.txt": [
        "Do not replace the complete repository working tree",
        "Package.StoreAssociation.xml",
        "Do not force-add ignored Store files.",
    ],
    "StoreSubmission/NEXT_STEPS_FOR_USER.md": [
        "BUILD_TEST_X86.ps1",
        "Release x86",
        "Do not commit `Package.StoreAssociation.xml`",
    ],
    "StoreSubmission/PARTNER_CENTER_EXACT_VALUES.md": [
        "Do not commit `Package.StoreAssociation.xml`.",
        "Partner Center-assigned values",
    ],
    "StoreSubmission/VISUAL_STUDIO_INSTALL_CHECKLIST.md": [
        "Microsoft.VisualStudio.Workload.ManagedDesktop",
        "Microsoft.VisualStudio.ComponentGroup.MSIX.Packaging",
        "Microsoft.VisualStudio.Component.Windows11SDK.22621",
        "Microsoft.Net.Component.4.7.2.TargetingPack",
        "Release",
        "x86",
    ],
}

for relative_name, expected_values in required_document_text.items():
    document = root / relative_name
    if not document.exists():
        continue
    text = document.read_text(encoding="utf-8-sig", errors="ignore")
    for expected in expected_values:
        if expected not in text:
            errors.append(
                f"{relative_name} is missing required operational text: "
                f"{expected!r}"
            )

gitignore = (root / ".gitignore").read_text(
    encoding="utf-8-sig",
    errors="ignore",
)
for required_ignore in [
    "StoreSubmission/BuildOutput/",
    "Package.StoreAssociation.xml",
    "*.pfx",
    "*.msixupload",
    "*.appxupload",
]:
    if required_ignore not in gitignore:
        errors.append(f".gitignore is missing: {required_ignore}")

app_project = (
    root / "ScreenInkMaster/ScreenInkMaster.csproj"
).read_text(encoding="utf-8-sig")

for expected in [
    "<AssemblyName>ScreenInkMaster</AssemblyName>",
    "<RootNamespace>ScreenInkMaster</RootNamespace>",
    "<Platforms>x86</Platforms>",
    "<PlatformTarget>x86</PlatformTarget>",
    r"<ApplicationIcon>Resources\ScreenInkMaster.ico</ApplicationIcon>",
]:
    if expected not in app_project:
        errors.append(f"Main project missing expected setting: {expected}")

if re.search(
    r"<PlatformTarget>x64</PlatformTarget>|<Platforms>[^<]*x64",
    app_project,
    re.IGNORECASE,
):
    errors.append(
        "Main project still advertises an x64 build even though the "
        "current Store release remains x86-only."
    )

forbidden_package_patterns = [
    "Microsoft.Office.Interop.PowerPoint",
    "MicrosoftOfficeCore",
]
for pattern in forbidden_package_patterns:
    if pattern in app_project:
        errors.append(
            f"Main project must not reference forbidden package: {pattern}"
        )

for forbidden_binary in [
    "ScreenInkMaster/IACore.dll",
    "ScreenInkMaster/IALoader.dll",
    "ScreenInkMaster/IAWinFX.dll",
]:
    if (root / forbidden_binary).exists():
        errors.append(f"Legacy Ink Analysis binary must not remain: {forbidden_binary}")

for forbidden_source_token in [
    "Microsoft.Office.Interop.PowerPoint",
    "Microsoft.Office.Core",
    "MsoTriState",
]:
    hits = []
    for path in tracked_files:
        if path.suffix.casefold() not in {".cs", ".csproj"}:
            continue
        relative = path.relative_to(root)
        if relative.parts and relative.parts[0].casefold() == "tools":
            continue
        text = path.read_text(encoding="utf-8-sig", errors="ignore")
        if forbidden_source_token in text:
            hits.append(str(relative))
    if hits:
        errors.append(
            f"Forbidden Office interop token {forbidden_source_token!r} in: "
            + ", ".join(hits)
        )

for required_redistribution_file in [
    "ScreenInkMaster/Resources/OpenSourceNotices.txt",
    "StoreSubmission/ASSET_PROVENANCE.md",
    "ScreenInkMaster/PowerPoint/IPowerPointAutomation.cs",
    "ScreenInkMaster/PowerPoint/LateBoundPowerPointAutomation.cs",
    "ScreenInkMaster/PowerPoint/PowerPointStateTracker.cs",
    "ScreenInkMaster.Tests/PowerPointStateTrackerTests.cs",
    "ScreenInkMaster.Tests/GeometricInkRecognizerTests.cs",
    "StoreSubmission/MANUAL_SMOKE_TEST_STATUS.md",
]:
    require(required_redistribution_file)

for forbidden_ia_token in ["InkAnalyzer", "AnalysisAlternate", "InkDrawingNode", "IAWinFX", "IACore", "IALoader"]:
    hits = []
    for path in tracked_files:
        if path.suffix.casefold() not in {".cs", ".csproj"}:
            continue
        relative = path.relative_to(root)
        if relative.parts and relative.parts[0].casefold() in {"tools", "storesubmission"}:
            continue
        if relative.name.casefold() == "third-party-notices.md":
            continue
        text = path.read_text(encoding="utf-8-sig", errors="ignore")
        if forbidden_ia_token in text:
            hits.append(str(relative))
    if hits:
        errors.append(
            f"Forbidden legacy Ink Analysis token {forbidden_ia_token!r} in: "
            + ", ".join(hits)
        )

if "GeometricInkRecognizer" not in app_project and "GeometricInkRecognizer" not in (
    root / "ScreenInkMaster/Helpers/InkRecognizeHelper.cs"
).read_text(encoding="utf-8-sig", errors="ignore"):
    errors.append("Managed geometric recognizer is missing from application source.")

third_party_notices = (root / "THIRD-PARTY-NOTICES.md").read_text(
    encoding="utf-8-sig",
    errors="ignore",
)
if "must be verified before distributing" in third_party_notices.casefold():
    errors.append(
        "THIRD-PARTY-NOTICES.md still contains unresolved pre-release checklist language."
    )
for removed_component in ["IACore.dll", "IALoader.dll", "IAWinFX.dll", "MicrosoftOfficeCore"]:
    shipped_section = third_party_notices.split("## Removed components", 1)[0]
    if removed_component in shipped_section:
        errors.append(
            f"THIRD-PARTY-NOTICES.md still lists removed component as shipped: {removed_component}"
        )

solution = (root / "ScreenInkMaster.sln").read_text(encoding="utf-8-sig")
if "Release|x86" not in solution or "Release|x64" in solution:
    errors.append(
        "Solution must expose Release|x86 and must not expose Release|x64 "
        "for the current Store release."
    )

package_project = (
    root / "ScreenInkMaster.Package/ScreenInkMaster.Package.wapproj"
).read_text(encoding="utf-8-sig")

if "<AppxBundlePlatforms>x86</AppxBundlePlatforms>" not in package_project:
    errors.append("Packaging project is not configured for x86.")

if r"..\ScreenInkMaster\ScreenInkMaster.csproj" not in package_project:
    errors.append(
        "Packaging project does not reference ScreenInkMaster.csproj."
    )

manifest = (
    root / "ScreenInkMaster.Package/Package.appxmanifest"
).read_text(encoding="utf-8-sig")

# =====================================================================
# MSIX visual asset audit
#
# Every asset is checked for presence, for a pixel size that matches its
# scale/targetsize qualifier, for a retained alpha channel, and for the
# per-file byte ceiling the Store package validator enforces.
# =====================================================================

MANIFEST_ASSET_LIMIT_BYTES = 204800
MANIFEST_ASSET_BUDGET_BYTES = 180000

asset_base_dimensions = {
    "LargeTile": (310, 310),
    "LockScreenLogo": (24, 24),
    "SmallTile": (71, 71),
    "SplashScreen": (620, 300),
    "Square150x150Logo": (150, 150),
    "Square44x44Logo": (44, 44),
    "StoreLogo": (50, 50),
    "Wide310x150Logo": (310, 150),
}

required_assets = [
    "LargeTile.scale-100.png",
    "SmallTile.scale-100.png",
    "SplashScreen.scale-100.png",
    "Square150x150Logo.scale-100.png",
    "Square44x44Logo.scale-100.png",
    "StoreLogo.scale-100.png",
    "Wide310x150Logo.scale-100.png",
]

# PNG colour types without an alpha channel.
_OPAQUE_PNG_COLOR_TYPES = {0, 2}

asset_dir = root / "ScreenInkMaster.Package/Images"


def read_png_header(path):
    """Return (width, height, bit_depth, colour_type) from a PNG IHDR."""
    with path.open("rb") as stream:
        header = stream.read(26)
    if len(header) < 26 or header[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError("not a PNG")
    if header[12:16] != b"IHDR":
        raise ValueError("missing IHDR chunk")
    width, height = struct.unpack(">II", header[16:24])
    return width, height, header[24], header[25]


def parse_asset_qualifiers(name):
    """Split an MSIX asset file name into (logical stem, scale, targetsize)."""
    stem, _, qualifier_text = name[: -len(".png")].partition(".")
    scale = None
    targetsize = None
    for qualifier in qualifier_text.split("_") if qualifier_text else []:
        key, _, value = qualifier.partition("-")
        if not value.isdigit():
            continue
        if key.casefold() == "scale":
            scale = int(value)
        elif key.casefold() == "targetsize":
            targetsize = int(value)
    return stem, scale, targetsize


def expected_asset_dimensions(stem, scale, targetsize):
    """Resolve the pixel sizes a qualified asset is allowed to have."""
    if targetsize is not None:
        return {(targetsize, targetsize)}
    base = asset_base_dimensions.get(stem)
    if base is None:
        return None
    if scale is None:
        return {base}
    # Windows scales the 100% asset and rounds; accept round-half-up as well
    # as ceiling, which is what the asset generator may produce.
    rounded = tuple((edge * scale + 50) // 100 for edge in base)
    ceiled = tuple(-((-edge * scale) // 100) for edge in base)
    return {rounded, ceiled}


for name in required_assets:
    if not (asset_dir / name).exists():
        errors.append(f"Missing MSIX asset: {name}")

manifest_asset_stems = {
    Path(value.replace("\\", "/")).stem
    for value in re.findall(r'Images\\[^"<>]+?\.png', manifest)
}

if not manifest_asset_stems:
    errors.append("Package manifest declares no Images\\*.png visual assets.")

asset_files = sorted(asset_dir.glob("*.png"))
present_asset_stems = set()

for path in asset_files:
    name = path.name
    stem, scale, targetsize = parse_asset_qualifiers(name)
    present_asset_stems.add(stem)

    try:
        width, height, _bit_depth, color_type = read_png_header(path)
    except Exception as exc:
        errors.append(f"Unreadable MSIX asset {name}: {exc}")
        continue

    if stem not in asset_base_dimensions:
        warnings.append(f"Unrecognized MSIX asset name: {name}")
    else:
        allowed = expected_asset_dimensions(stem, scale, targetsize)
        if allowed and (width, height) not in allowed:
            expected_text = " or ".join(
                f"{edge[0]}x{edge[1]}" for edge in sorted(allowed)
            )
            errors.append(
                f"MSIX asset {name} is {width}x{height}; its qualifier "
                f"requires {expected_text}."
            )

    if color_type in _OPAQUE_PNG_COLOR_TYPES:
        errors.append(
            f"MSIX asset {name} lost its alpha channel "
            f"(PNG colour type {color_type})."
        )

    size_bytes = path.stat().st_size
    if size_bytes >= MANIFEST_ASSET_LIMIT_BYTES:
        errors.append(
            f"MSIX asset {name} is {size_bytes} bytes, which is not smaller "
            f"than the {MANIFEST_ASSET_LIMIT_BYTES} byte Store package "
            "asset ceiling."
        )
    elif size_bytes > MANIFEST_ASSET_BUDGET_BYTES:
        warnings.append(
            f"MSIX asset {name} is {size_bytes} bytes, above the "
            f"{MANIFEST_ASSET_BUDGET_BYTES} byte optimization budget."
        )

for stem in sorted(manifest_asset_stems - present_asset_stems):
    errors.append(
        f"Package manifest references Images\\{stem}.png but no qualified "
        "variant exists on disk."
    )

if "<DisplayName>Screen Ink Master</DisplayName>" not in manifest:
    errors.append("Store display name is not Screen Ink Master.")

if 'Version="1.2.0.0"' not in manifest:
    errors.append(
        "Package manifest Version must be 1.2.0.0 for the current Store update."
    )

_target_device_families = re.findall(
    r'TargetDeviceFamily\s+Name="([^"]+)"',
    manifest,
)
if len(_target_device_families) != 1:
    errors.append(
        "Package manifest must declare exactly one TargetDeviceFamily; "
        f"found {len(_target_device_families)}: {_target_device_families!r}"
    )
elif _target_device_families[0] != "Windows.Desktop":
    errors.append(
        "Package manifest TargetDeviceFamily must be Windows.Desktop only."
    )

if 'Name="Windows.Universal"' in manifest:
    errors.append(
        "Package manifest must not declare Windows.Universal TargetDeviceFamily."
    )

if not re.search(
    r'<TargetDeviceFamily\s+Name="Windows\.Desktop"\s+'
    r'MinVersion="10\.0\.14393\.0"\s+MaxVersionTested="10\.0\.22621\.0"\s*/>',
    manifest,
):
    errors.append(
        "Package manifest must declare Windows.Desktop with "
        'MinVersion="10.0.14393.0" and MaxVersionTested="10.0.22621.0".'
    )

# =====================================================================
# Free Microsoft Store release verification
# =====================================================================

_free_config_path = root / "ScreenInkMaster/Configuration/StoreReleaseConfiguration.cs"
if not _free_config_path.exists():
    errors.append("Missing StoreReleaseConfiguration.cs")
else:
    _free_config_text = _free_config_path.read_text(
        encoding="utf-8-sig", errors="ignore"
    )
    for const_name, expected in [
        ("IsFree", "true"),
        ("RequiresPurchase", "false"),
        ("HasTrial", "false"),
        ("HasSubscription", "false"),
        ("HasAddOns", "false"),
    ]:
        pattern = re.compile(
            rf"public const bool {const_name}\s*=\s*{expected}\s*;",
            re.IGNORECASE,
        )
        if not pattern.search(_free_config_text):
            errors.append(
                f"StoreReleaseConfiguration.{const_name} must be {expected}"
            )

_deleted_licensing_files = [
    "ScreenInkMaster/Licensing/LicenseAccessState.cs",
    "ScreenInkMaster/Licensing/LicenseSnapshot.cs",
    "ScreenInkMaster/Licensing/LicenseEvaluationInput.cs",
    "ScreenInkMaster/Licensing/StoreLicenseEvaluator.cs",
    "ScreenInkMaster/Licensing/IStoreLicenseService.cs",
    "ScreenInkMaster/Licensing/MicrosoftStoreLicenseService.cs",
    "ScreenInkMaster/Licensing/StoreContextWindowInterop.cs",
    "ScreenInkMaster/Licensing/LicenseStatusChangedEventArgs.cs",
    "ScreenInkMaster/Licensing/LicenseStatusViewModel.cs",
    "ScreenInkMaster/Licensing/LicenseGateWindow.xaml",
    "ScreenInkMaster/Licensing/LicenseGateWindow.xaml.cs",
    "ScreenInkMaster/Licensing/LicenseWorkspacePolicy.cs",
    "ScreenInkMaster.Tests/StoreLicenseEvaluatorTests.cs",
    "ScreenInkMaster.Tests/LicenseWorkspacePolicyTests.cs",
]

for relative_name in _deleted_licensing_files:
    if (root / relative_name).exists():
        errors.append(f"Paid/trial licensing file must be removed: {relative_name}")

if "SHANKARLALYADAV.ScreenInkMaster" not in manifest:
    errors.append(
        "Package identity Name must remain SHANKARLALYADAV.ScreenInkMaster."
    )

if "CN=E4C552B4-D211-47D3-A707-F7A651F279AE" not in manifest:
    errors.append(
        "Package publisher CN must remain CN=E4C552B4-D211-47D3-A707-F7A651F279AE."
    )

if (
    'Name="PartnerCenter.Placeholder"' in manifest
    or 'Publisher="CN=PartnerCenterPlaceholder"' in manifest
):
    errors.append(
        "Package identity is still placeholder; Store association is required."
    )

_free_release_scan_ext = {".cs", ".xaml", ".csproj", ".wapproj"}

_free_release_tracked_app_files = [
    path
    for path in tracked_files
    if path.suffix.casefold() in _free_release_scan_ext
    and path.is_file()
    and not any(
        part.casefold() in {"tools", "docs", ".github"}
        for part in path.relative_to(root).parts
    )
]

_forbidden_free_release_patterns = [
    (re.compile(r"Windows\.Services\.Store"), "Windows.Services.Store namespace"),
    (re.compile(r"StoreContext"), "StoreContext usage"),
    (re.compile(r"GetAppLicenseAsync"), "GetAppLicenseAsync call"),
    (re.compile(r"RequestPurchaseAsync"), "RequestPurchaseAsync call"),
    (re.compile(r"\bIsTrial\b"), "IsTrial usage"),
    (re.compile(r"Buy Full Version", re.IGNORECASE), "Buy Full Version UI text"),
    (re.compile(r"LicenseGateWindow"), "LicenseGateWindow reference"),
    (re.compile(r"TrialActive"), "TrialActive usage"),
    (re.compile(r"LicenseRequired"), "LicenseRequired usage"),
    (re.compile(r"15-day", re.IGNORECASE), "15-day trial wording"),
    (re.compile(r"15 day", re.IGNORECASE), "15 day trial wording"),
    (re.compile(r"time-limited trial", re.IGNORECASE), "time-limited trial wording"),
    (re.compile(r"paid app", re.IGNORECASE), "paid app wording"),
    (re.compile(r"one-time purchase", re.IGNORECASE), "one-time purchase wording"),
]

for path in _free_release_tracked_app_files:
    try:
        text = path.read_text(encoding="utf-8-sig", errors="ignore")
    except Exception:
        continue
    relative = path.relative_to(root)
    for pattern, description in _forbidden_free_release_patterns:
        if pattern.search(text):
            errors.append(f"Free release: {description} found in {relative}")

_free_release_current_docs = [
    root / "README.md",
    root / "PRIVACY.md",
    root / "BUILDING.md",
    root / "StoreSubmission/STORE_LISTING_FINAL.md",
    root / "StoreSubmission/CERTIFICATION_NOTES.txt",
    root / "StoreSubmission/PARTNER_CENTER_EXACT_VALUES.md",
]

for doc_path in _free_release_current_docs:
    if not doc_path.exists():
        continue
    doc_text = doc_path.read_text(encoding="utf-8-sig", errors="ignore")
    relative = doc_path.relative_to(root)
    for pattern, description in _forbidden_free_release_patterns:
        if pattern.search(doc_text):
            errors.append(
                f"Free release documentation: {description} found in {relative}"
            )

for doc_path in [
    root / "StoreSubmission/STORE_LISTING_FINAL.md",
    root / "StoreSubmission/CERTIFICATION_NOTES.txt",
]:
    if not doc_path.exists():
        continue
    doc_text = doc_path.read_text(encoding="utf-8-sig", errors="ignore")
    relative = doc_path.relative_to(root)
    if "free to download and use" not in doc_text.casefold():
        errors.append(
            f"{relative} must state the app is free to download and use."
        )

_main_window_source = root / "ScreenInkMaster/MainWindow.xaml.cs"
if _main_window_source.exists():
    _main_window_text = _main_window_source.read_text(
        encoding="utf-8-sig", errors="ignore"
    )
    for forbidden in [
        "_licenseService",
        "_licenseViewModel",
        "_licenseLifetimeCts",
        "_licenseGateOpen",
        "InitializeLicensingAsync",
        "ShowLicenseGate",
        "ApplyLicenseSnapshot",
    ]:
        if forbidden in _main_window_text:
            errors.append(
                f"MainWindow.xaml.cs still contains licensing artifact: {forbidden!r}"
            )

if "Microsoft.Windows.SDK.Contracts" in app_project:
    errors.append(
        "Microsoft.Windows.SDK.Contracts must be removed for the free release."
    )

_whats_new_path = root / "StoreSubmission/WHATS_NEW_1.1.0.txt"
if _whats_new_path.exists():
    _expected_whats_new = (
        "Added a compact pen thickness stepper for faster pen-size "
        "adjustments and refreshed Microsoft Store visual assets."
    )
    _actual_whats_new = _whats_new_path.read_text(
        encoding="utf-8-sig", errors="ignore"
    ).strip()
    if _actual_whats_new != _expected_whats_new:
        errors.append(
            "StoreSubmission/WHATS_NEW_1.1.0.txt does not match the approved "
            "feature-update text."
        )

_whats_new_1_2_path = root / "StoreSubmission/WHATS_NEW_1.2.0.txt"
if _whats_new_1_2_path.exists():
    _expected_whats_new_1_2 = (
        "New: Lasso eraser - draw a loop to erase every stroke it touches. "
        "New: Configurable keyboard shortcuts with optional system-wide hotkeys. "
        "Improved: Pen thickness is now adjustable from the colour swatch long-press menu."
    )
    _actual_whats_new_1_2 = _whats_new_1_2_path.read_text(
        encoding="utf-8-sig", errors="ignore"
    ).strip()
    if _actual_whats_new_1_2 != _expected_whats_new_1_2:
        errors.append(
            "StoreSubmission/WHATS_NEW_1.2.0.txt does not match the approved "
            "feature-update text."
        )

print("Screen Ink Master Store-readiness static verification")
print("=" * 55)

for item in warnings:
    print("WARNING:", item)

for item in errors:
    print("ERROR:", item)

if errors:
    print(f"FAILED: {len(errors)} error(s), {len(warnings)} warning(s)")
    sys.exit(1)

print(f"PASSED: 0 errors, {len(warnings)} warning(s)")
