"""Apply the owner's declaration to the Unity export, then verify signed outputs."""
import argparse
import plistlib
import re
import zipfile
from pathlib import Path


KEY = "ITSAppUsesNonExemptEncryption"
APP_ID = "com.relaxerrgames.spacedrillfactory"


def configure(path):
    raw = path.read_bytes()
    info = plistlib.loads(raw)
    if not isinstance(info, dict) or info.get("CFBundlePackageType") != "APPL":
        raise ValueError("Expected the Unity application Info.plist")
    identifier = info.get("CFBundleIdentifier")
    if identifier in ("${PRODUCT_BUNDLE_IDENTIFIER}", "$(PRODUCT_BUNDLE_IDENTIFIER)"):
        project = path.parent / "Unity-iPhone.xcodeproj" / "project.pbxproj"
        if not re.search(r'PRODUCT_BUNDLE_IDENTIFIER\s*=\s*"?' + re.escape(APP_ID) + r'"?\s*;',
                         project.read_text()):
            raise ValueError("Unexpected Unity Xcode project identifier")
    elif identifier != APP_ID:
        raise ValueError("Unexpected application identifier")

    # Owner decision for the offline game (#94). Reassess when networking or crypto changes.
    if KEY in info:
        if info[KEY] is not False:
            raise ValueError(f"Conflicting {KEY}. Review with the owner before releasing")
        return
    info[KEY] = False
    fmt = plistlib.FMT_BINARY if raw.startswith(b"bplist") else plistlib.FMT_XML
    path.write_bytes(plistlib.dumps(info, fmt=fmt, sort_keys=False))


def verify_app(raw, label):
    info = plistlib.loads(raw)
    if info.get("CFBundleIdentifier") != APP_ID or info.get(KEY) is not False:
        raise ValueError(f"{label}: expected {APP_ID} and boolean {KEY}=false")
    print(f"{label}: verified {APP_ID} and {KEY}=false")


def verify(archive, ipa):
    # Only the top-level app is in scope. Never rewrite a signed package.
    plist, = (archive / "Products" / "Applications").glob("*.app/Info.plist")
    verify_app(plist.read_bytes(), "Xcode archive")
    with zipfile.ZipFile(ipa) as package:
        entry, = (p for p in package.namelist() if re.fullmatch(r"Payload/[^/]+\.app/Info\.plist", p))
        verify_app(package.read(entry), "IPA")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("path", type=Path, help="Export Info.plist, or .xcarchive with --verify-ipa")
    parser.add_argument("--verify-ipa", type=Path, metavar="IPA")
    args = parser.parse_args()
    if args.verify_ipa:
        verify(args.path, args.verify_ipa)
    else:
        configure(args.path)
