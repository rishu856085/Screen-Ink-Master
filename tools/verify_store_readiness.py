#!/usr/bin/env python3
from pathlib import Path
import re, struct, sys, xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[1]
errors = []
warnings = []

def require(path):
    p = root / path
    if not p.exists():
        errors.append(f"Missing: {path}")
    return p

required = [
    'LICENSE', 'README.md', 'PRIVACY.md', 'SOURCE-CODE.md',
    'THIRD-PARTY-NOTICES.md', 'BUILDING.md', 'ScreenInkMaster.sln',
    'ScreenInkMaster/ScreenInkMaster.csproj',
    'ScreenInkMaster.Package/ScreenInkMaster.Package.wapproj',
    'ScreenInkMaster.Package/Package.appxmanifest',
    'ScreenInkMaster.Tests/ScreenInkMaster.Tests.csproj',
    'StoreSubmission/STORE_LISTING_FINAL.md',
    'StoreSubmission/CERTIFICATION_NOTES.txt',
    'StoreSubmission/BUILD_TEST_X86.ps1',
    'StoreSubmission/BUILD_STORE_PACKAGE.ps1',
    'StoreSubmission/NAMING_MAP.md',
]
for item in required:
    require(item)

for stale in ['Ink Canvas.sln', 'Ink Canvas', 'Ink Canvas Packaging', 'Ink Canvas.Tests', 'Ink Canvas for ARM Packaging']:
    if (root / stale).exists():
        errors.append(f"Stale upstream project path remains: {stale}")

for p in root.rglob('*'):
    if p.is_dir() and p.name.lower() in {'bin', 'obj', 'apppackages', '.vs'}:
        errors.append(f"Generated directory must not be committed: {p.relative_to(root)}")
    if p.is_file() and p.suffix.lower() in {'.pfx', '.p12', '.snk', '.cer'}:
        errors.append(f"Private signing/key file must not be committed: {p.relative_to(root)}")

for xml_file in [
    root / 'ScreenInkMaster.Package/Package.appxmanifest',
    root / 'ScreenInkMaster.Package/ScreenInkMaster.Package.wapproj',
    root / 'ScreenInkMaster/ScreenInkMaster.csproj',
    root / 'ScreenInkMaster.Tests/ScreenInkMaster.Tests.csproj',
]:
    try:
        ET.parse(xml_file)
    except Exception as exc:
        errors.append(f"Invalid XML {xml_file.relative_to(root)}: {exc}")

for xaml in (root / 'ScreenInkMaster').rglob('*.xaml'):
    try:
        ET.parse(xaml)
    except Exception as exc:
        errors.append(f"Invalid XAML XML {xaml.relative_to(root)}: {exc}")

forbidden_exact = [
    '63265WXRIW.9875F4656CA2',
    'FD2EEB64-9B3F-4B12-B833-80497D4F956C',
    'ink.wxriw.cn:1957',
    '9NXJFDD97XJ3',
]

forbidden_url_patterns = [
    (
        re.compile(
            r'https?://[^\s"\'<>]*(?:ink\.wxriw\.cn|qq\.com|'
            r'tencent\.(?:com|cn)|masez)[^\s"\'<>]*',
            re.IGNORECASE,
        ),
        'old WXRIW/QQ/Tencent/MASEZ URL',
    ),
]

scan_ext = {
    '.cs', '.xaml', '.xml', '.config', '.manifest', '.csproj', '.wapproj',
    '.sln', '.ps1', '.yml', '.yaml', '.md', '.txt', '.json', '.props',
    '.targets', '.resx', '.settings',
}

runtime_ext = {
    '.cs', '.xaml', '.xml', '.config', '.manifest', '.resx', '.settings',
}

url_pattern = re.compile(r'https?://[^\s"\'<>]+', re.IGNORECASE)

standard_namespace_prefixes = tuple(
    value.casefold()
    for value in (
        'http://schemas.microsoft.com/',
        'https://schemas.microsoft.com/',
        'http://www.w3.org/',
        'https://www.w3.org/',
        'http://schemas.openxmlformats.org/',
        'https://schemas.openxmlformats.org/',
    )
)

approved_runtime_url_prefixes = tuple(
    value.casefold()
    for value in (
        'https://github.com/rishu856085/Screen-Ink-Master',
        'https://github.com/InkCanvas/Ink-Canvas',
    )
)

for p in root.rglob('*'):
    if p.is_file() and p.suffix.lower() in scan_ext:
        text = p.read_text(encoding='utf-8-sig', errors='ignore')
        lowered = text.casefold()

        for token in forbidden_exact:
            if token.casefold() in lowered:
                errors.append(f"Forbidden upstream identity/server token {token!r} in {p.relative_to(root)}")

        for pattern, label in forbidden_url_patterns:
            for match in pattern.finditer(text):
                errors.append(
                    f"Forbidden {label} {match.group(0)!r} in {p.relative_to(root)}"
                )

        if p.suffix.lower() in runtime_ext:
            for match in url_pattern.finditer(text):
                url = match.group(0).rstrip(').,;')
                folded = url.casefold()
                if folded.startswith(standard_namespace_prefixes):
                    continue
                if folded.startswith(approved_runtime_url_prefixes):
                    continue
                warnings.append(
                    f"Review unapproved runtime URL {url!r} in {p.relative_to(root)}"
                )

app_project = (root / 'ScreenInkMaster/ScreenInkMaster.csproj').read_text(encoding='utf-8-sig')
for expected in [
    '<AssemblyName>ScreenInkMaster</AssemblyName>',
    '<RootNamespace>ScreenInkMaster</RootNamespace>',
    '<Platforms>x86</Platforms>',
    '<PlatformTarget>x86</PlatformTarget>',
    r'<ApplicationIcon>Resources\ScreenInkMaster.ico</ApplicationIcon>',
]:
    if expected not in app_project:
        errors.append(f"Main project missing expected setting: {expected}")
if re.search(r'<PlatformTarget>x64</PlatformTarget>|<Platforms>[^<]*x64', app_project, re.I):
    errors.append('Main project still advertises an x64 build even though IAWinFX.dll is 32-bit-required.')

solution = (root / 'ScreenInkMaster.sln').read_text(encoding='utf-8-sig')
if 'Release|x86' not in solution or 'Release|x64' in solution:
    errors.append('Solution must expose Release|x86 and must not expose Release|x64 for the first Store release.')

package_project = (root / 'ScreenInkMaster.Package/ScreenInkMaster.Package.wapproj').read_text(encoding='utf-8-sig')
if '<AppxBundlePlatforms>x86</AppxBundlePlatforms>' not in package_project:
    errors.append('Packaging project is not configured for x86.')
if r'..\ScreenInkMaster\ScreenInkMaster.csproj' not in package_project:
    errors.append('Packaging project does not reference ScreenInkMaster.csproj.')

expected_assets = {
    'LargeTile.scale-100.png': (310, 310),
    'SmallTile.scale-100.png': (71, 71),
    'SplashScreen.scale-100.png': (620, 300),
    'Square150x150Logo.scale-100.png': (150, 150),
    'Square44x44Logo.scale-100.png': (44, 44),
    'StoreLogo.scale-100.png': (50, 50),
    'Wide310x150Logo.scale-100.png': (310, 150),
}
asset_dir = root / 'ScreenInkMaster.Package/Images'
for name, size in expected_assets.items():
    p = asset_dir / name
    if not p.exists():
        errors.append(f"Missing MSIX asset: {name}")
        continue
    try:
        with p.open('rb') as fh:
            header = fh.read(24)
        if len(header) < 24 or header[:8] != b'\x89PNG\r\n\x1a\n':
            raise ValueError('not a PNG')
        actual = struct.unpack('>II', header[16:24])
        if actual != size:
            errors.append(f"Wrong size {name}: {actual}, expected {size}")
    except Exception as exc:
        errors.append(f"Unreadable asset {name}: {exc}")

manifest = (root / 'ScreenInkMaster.Package/Package.appxmanifest').read_text(encoding='utf-8-sig')
if '<DisplayName>Screen Ink Master</DisplayName>' not in manifest:
    errors.append('Store display name is not Screen Ink Master.')
if 'Name="PartnerCenter.Placeholder"' in manifest or 'Publisher="CN=PartnerCenterPlaceholder"' in manifest:
    warnings.append('Partner Center package identity is not associated yet. This is expected in source, but .msixupload generation must remain blocked.')

# Validate that the architecture reason still exists, so a future dependency change is noticed.
def clr_flags(path):
    data = path.read_bytes()
    pe = struct.unpack_from('<I', data, 0x3C)[0]
    coff = pe + 4
    _, sections, _, _, _, opt_size, _ = struct.unpack_from('<HHIIIHH', data, coff)
    opt = coff + 20
    magic = struct.unpack_from('<H', data, opt)[0]
    directories = opt + (96 if magic == 0x10B else 112)
    cli_rva, _ = struct.unpack_from('<II', data, directories + 14 * 8)
    section_table = opt + opt_size
    for i in range(sections):
        off = section_table + i * 40
        virtual_size, virtual_address, raw_size, raw_ptr = struct.unpack_from('<IIII', data, off + 8)
        if virtual_address <= cli_rva < virtual_address + max(virtual_size, raw_size):
            cli = raw_ptr + (cli_rva - virtual_address)
            return struct.unpack_from('<I', data, cli + 16)[0]
    raise ValueError('CLR header not found')

ia = root / 'ScreenInkMaster/IAWinFX.dll'
if ia.exists():
    try:
        flags = clr_flags(ia)
        if not (flags & 0x2):
            warnings.append('IAWinFX.dll is no longer marked 32-bit-required; reconsider whether an x64 migration is now possible.')
    except Exception as exc:
        errors.append(f"Could not inspect IAWinFX.dll architecture: {exc}")

print('Screen Ink Master Store-readiness static verification')
print('=' * 55)
for item in warnings:
    print('WARNING:', item)
for item in errors:
    print('ERROR:', item)
if errors:
    print(f'FAILED: {len(errors)} error(s), {len(warnings)} warning(s)')
    sys.exit(1)
print(f'PASSED: 0 errors, {len(warnings)} warning(s)')
