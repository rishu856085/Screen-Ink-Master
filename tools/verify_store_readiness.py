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
    "ScreenInkMaster/Licensing/LicenseAccessState.cs",
    "ScreenInkMaster/Licensing/LicenseSnapshot.cs",
    "ScreenInkMaster/Licensing/LicenseEvaluationInput.cs",
    "ScreenInkMaster/Licensing/StoreLicenseEvaluator.cs",
    "ScreenInkMaster/Licensing/IStoreLicenseService.cs",
    "ScreenInkMaster/Licensing/LicenseStatusChangedEventArgs.cs",
    "ScreenInkMaster/Licensing/StoreContextWindowInterop.cs",
    "ScreenInkMaster/Licensing/MicrosoftStoreLicenseService.cs",
    "ScreenInkMaster/Licensing/LicenseStatusViewModel.cs",
    "ScreenInkMaster/Licensing/LicenseGateWindow.xaml",
    "ScreenInkMaster/Licensing/LicenseGateWindow.xaml.cs",
    "ScreenInkMaster/Licensing/LicenseWorkspacePolicy.cs",
    "ScreenInkMaster.Tests/StoreLicenseEvaluatorTests.cs",
    "ScreenInkMaster.Tests/LicenseWorkspacePolicyTests.cs",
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
        "first Store release remains x86-only."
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
        "for the first Store release."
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

expected_assets = {
    "LargeTile.scale-100.png": (310, 310),
    "SmallTile.scale-100.png": (71, 71),
    "SplashScreen.scale-100.png": (620, 300),
    "Square150x150Logo.scale-100.png": (150, 150),
    "Square44x44Logo.scale-100.png": (44, 44),
    "StoreLogo.scale-100.png": (50, 50),
    "Wide310x150Logo.scale-100.png": (310, 150),
}

asset_dir = root / "ScreenInkMaster.Package/Images"
for name, size in expected_assets.items():
    path = asset_dir / name
    if not path.exists():
        errors.append(f"Missing MSIX asset: {name}")
        continue
    try:
        with path.open("rb") as stream:
            header = stream.read(24)
        if len(header) < 24 or header[:8] != b"\x89PNG\r\n\x1a\n":
            raise ValueError("not a PNG")
        actual = struct.unpack(">II", header[16:24])
        if actual != size:
            errors.append(f"Wrong size {name}: {actual}, expected {size}")
    except Exception as exc:
        errors.append(f"Unreadable asset {name}: {exc}")

manifest = (
    root / "ScreenInkMaster.Package/Package.appxmanifest"
).read_text(encoding="utf-8-sig")

if "<DisplayName>Screen Ink Master</DisplayName>" not in manifest:
    errors.append("Store display name is not Screen Ink Master.")

if (
    'Name="PartnerCenter.Placeholder"' in manifest
    or 'Publisher="CN=PartnerCenterPlaceholder"' in manifest
):
    warnings.append(
        "Partner Center package identity is not associated yet. This is "
        "expected in source, but .msixupload generation must remain blocked."
    )

# =====================================================================
# Microsoft Store Licensing Verification
# =====================================================================
# Check that tracked application/test/project files use the required
# Store licensing APIs and do not use forbidden legacy APIs.

_licensing_scan_ext = {".cs", ".xaml", ".csproj", ".wapproj"}

_licensing_tracked_app_files = [
    path
    for path in tracked_files
    if path.suffix.casefold() in _licensing_scan_ext
    and path.is_file()
    and not any(
        part.casefold() in {"tools", "docs", "storesubmission", ".github"}
        for part in path.relative_to(root).parts
    )
]

_required_licensing_patterns = [
    (re.compile(r"Windows\.Services\.Store"), "Windows.Services.Store namespace usage"),
    (re.compile(r"StoreContext"), "StoreContext usage"),
    (re.compile(r"GetAppLicenseAsync"), "GetAppLicenseAsync call"),
    (re.compile(r"OfflineLicensesChanged"), "OfflineLicensesChanged subscription"),
    (re.compile(r"IInitializeWithWindow"), "IInitializeWithWindow HWND interop"),
]

_forbidden_licensing_patterns = [
    (
        re.compile(r"Windows\.ApplicationModel\.Store(?!\.)", re.IGNORECASE),
        "forbidden legacy Windows.ApplicationModel.Store API",
    ),
    (
        re.compile(r"CurrentAppSimulator", re.IGNORECASE),
        "forbidden CurrentAppSimulator API",
    ),
    (
        re.compile(
            r"(?:TrialStartDate|FirstRunDate|TrialDaysRemaining)",
            re.IGNORECASE,
        ),
        "forbidden custom local trial field",
    ),
]

# Aggregate all text from tracked app/test files for required pattern checks
_all_licensing_text = ""
for path in _licensing_tracked_app_files:
    try:
        _all_licensing_text += path.read_text(encoding="utf-8-sig", errors="ignore")
    except Exception:
        pass

for pattern, description in _required_licensing_patterns:
    if not pattern.search(_all_licensing_text):
        errors.append(f"Licensing: missing required {description} in tracked app/test files")

# Check forbidden patterns per file
for path in _licensing_tracked_app_files:
    try:
        text = path.read_text(encoding="utf-8-sig", errors="ignore")
    except Exception:
        continue
    relative = path.relative_to(root)
    for pattern, description in _forbidden_licensing_patterns:
        if pattern.search(text):
            errors.append(f"Licensing: {description} found in {relative}")

# Verify documentation mentions 15-day full-feature trial
_doc_files_for_trial_check = [
    root / "StoreSubmission/STORE_LISTING_FINAL.md",
    root / "StoreSubmission/CERTIFICATION_NOTES.txt",
    root / "PRIVACY.md",
]

for doc_path in _doc_files_for_trial_check:
    if not doc_path.exists():
        continue
    doc_text = doc_path.read_text(encoding="utf-8-sig", errors="ignore")
    if "15-day" not in doc_text.lower() and "15 day" not in doc_text.lower():
        relative = doc_path.relative_to(root)
        errors.append(
            f"Licensing documentation: {relative} does not mention "
            "15-day full-feature trial"
        )

# =====================================================================
# Startup and license-gate hardening verification
# =====================================================================
# Checks are scoped to exact source files so the verifier never matches
# its own pattern strings.


def _read_source(relative_name):
    path = root / relative_name
    if not path.exists():
        errors.append(f"Licensing hardening: missing source {relative_name}")
        return None
    return path.read_text(encoding="utf-8-sig", errors="ignore")


_main_window_source = _read_source("ScreenInkMaster/MainWindow.xaml.cs")

if _main_window_source is not None:
    for expected, description in [
        ("await InitializeLicensingAsync", "awaited initial license evaluation"),
        (
            "Main_Grid.IsHitTestVisible = false",
            "startup workspace input block",
        ),
        (
            "LicenseWorkspacePolicy.ShouldEnableWorkspace",
            "workspace access policy usage",
        ),
        (
            "LicenseWorkspacePolicy.ShouldOpenGate",
            "gate policy usage",
        ),
        ("_licenseGateOpen", "single-gate reentrancy guard"),
        ("_licenseLifetimeCts", "application-lifetime cancellation source"),
    ]:
        if expected not in _main_window_source:
            errors.append(
                "MainWindow.xaml.cs is missing required "
                f"{description}: {expected!r}"
            )

    if "_ = InitializeLicensingAsync" in _main_window_source:
        errors.append(
            "MainWindow.xaml.cs still uses a fire-and-forget licensing call "
            "('_ = InitializeLicensingAsync'); the initial entitlement "
            "evaluation must be awaited."
        )

_gate_sources = {
    "ScreenInkMaster/Licensing/LicenseGateWindow.xaml.cs": [
        ("CreateLinkedTokenSource", "linked gate-operation cancellation"),
        ("OperationCanceledException", "cancellation handling"),
    ],
    "ScreenInkMaster/Licensing/LicenseGateWindow.xaml": [
        ("PreviewKeyDown", "deterministic keyboard handling hook"),
        ('IsCancel="True"', "Escape-exits cancel button"),
    ],
}

for relative_name, expectations in _gate_sources.items():
    gate_text = _read_source(relative_name)
    if gate_text is None:
        continue
    for expected, description in expectations:
        if expected not in gate_text:
            errors.append(
                f"{relative_name} is missing required {description}: "
                f"{expected!r}"
            )


def clr_flags(path):
    data = path.read_bytes()
    pe_offset = struct.unpack_from("<I", data, 0x3C)[0]
    coff = pe_offset + 4
    _, sections, _, _, _, optional_size, _ = struct.unpack_from(
        "<HHIIIHH",
        data,
        coff,
    )
    optional = coff + 20
    magic = struct.unpack_from("<H", data, optional)[0]
    directories = optional + (96 if magic == 0x10B else 112)
    cli_rva, _ = struct.unpack_from("<II", data, directories + 14 * 8)
    section_table = optional + optional_size

    for index in range(sections):
        offset = section_table + index * 40
        virtual_size, virtual_address, raw_size, raw_pointer = (
            struct.unpack_from("<IIII", data, offset + 8)
        )
        section_size = max(virtual_size, raw_size)
        if virtual_address <= cli_rva < virtual_address + section_size:
            cli = raw_pointer + (cli_rva - virtual_address)
            return struct.unpack_from("<I", data, cli + 16)[0]

    raise ValueError("CLR header not found")


ia = root / "ScreenInkMaster/IAWinFX.dll"
if ia.exists():
    try:
        flags = clr_flags(ia)
        if not (flags & 0x2):
            warnings.append(
                "IAWinFX.dll is no longer marked 32-bit-required; reconsider "
                "whether an x64 migration is now possible."
            )
    except Exception as exc:
        errors.append(f"Could not inspect IAWinFX.dll architecture: {exc}")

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
