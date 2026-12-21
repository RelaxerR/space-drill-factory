import plistlib
import tempfile
import unittest
import zipfile
from pathlib import Path

from ios_compliance import APP_ID, KEY, configure, verify


class ComplianceTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.app = {"CFBundlePackageType": "APPL", "CFBundleIdentifier": APP_ID}
        self.plist = self.root / "Info.plist"

    def test_configure_unity_export(self):
        source = dict(self.app, CFBundleIdentifier="${PRODUCT_BUNDLE_IDENTIFIER}")
        self.plist.write_bytes(plistlib.dumps(source))
        project = self.root / "Unity-iPhone.xcodeproj" / "project.pbxproj"
        project.parent.mkdir()
        project.write_text("PRODUCT_BUNDLE_IDENTIFIER = another.app;")
        with self.assertRaises(ValueError):
            configure(self.plist)
        project.write_text(f"PRODUCT_BUNDLE_IDENTIFIER = {APP_ID};")
        configure(self.plist)
        configure(self.plist)
        result = plistlib.loads(self.plist.read_bytes())
        self.assertIs(result.pop(KEY), False)
        self.assertEqual(result, source)

    def test_existing_decisions_are_preserved(self):
        for answer in (True, 0, "false"):
            with self.subTest(answer=answer):
                raw = plistlib.dumps({**self.app, KEY: answer})
                self.plist.write_bytes(raw)
                with self.assertRaises(ValueError):
                    configure(self.plist)
                self.assertEqual(self.plist.read_bytes(), raw)

    def test_archive_and_ipa_require_same_app_and_boolean(self):
        archive = self.root / "game.xcarchive"
        app = archive / "Products/Applications/Game.app/Info.plist"
        app.parent.mkdir(parents=True)
        ipa = self.root / "game.ipa"
        valid = {**self.app, KEY: False}
        for bad in (self.app, {**valid, KEY: True}, {**valid, KEY: "false"},
                    {**valid, KEY: 0}, {**valid, "CFBundleIdentifier": "other.app"}):
            for in_archive in (True, False):
                with self.subTest(in_archive=in_archive, bad=bad):
                    app.write_bytes(plistlib.dumps(bad if in_archive else valid))
                    with zipfile.ZipFile(ipa, "w") as package:
                        package.writestr("Payload/Game.app/Info.plist",
                                         plistlib.dumps(valid if in_archive else bad))
                    with self.assertRaises(ValueError):
                        verify(archive, ipa)
        app.write_bytes(plistlib.dumps(valid))
        with zipfile.ZipFile(ipa, "w") as package:
            package.writestr("Payload/Game.app/Info.plist", plistlib.dumps(valid, fmt=plistlib.FMT_BINARY))
            package.writestr("Payload/Game.app/Frameworks/Unity.framework/Info.plist", b"ignore")
        verify(archive, ipa)
