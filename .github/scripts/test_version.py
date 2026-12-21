import unittest
from version import next_version, read_version, TASK_BRANCH, RELEASE_BRANCH


class VersionTests(unittest.TestCase):
    def test_initial(self):
        self.assertEqual(next_version("0.0.0", []), "0.0.1")
        self.assertEqual(next_version("0.0.0", ["version:minor"]), "0.0.1")

    def test_patch(self):
        self.assertEqual(next_version("0.0.9", []), "0.0.10")

    def test_minor(self):
        self.assertEqual(next_version("0.2.9", ["version:minor"]), "0.3.0")

    def test_major(self):
        self.assertEqual(next_version("0.2.9", ["version:major"]), "1.0.0")

    def test_conflicting_labels(self):
        with self.assertRaises(ValueError):
            next_version("0.0.1", ["version:patch", "version:minor"])

    def test_role_branch_names(self):
        for prefix in ("code", "2d", "3d", "music", "unity", "qa", "gd"):
            self.assertIsNotNone(TASK_BRANCH.fullmatch(f"{prefix}/9-test-scenario"))
        self.assertIsNone(TASK_BRANCH.fullmatch("feature/work"))
        self.assertIsNone(TASK_BRANCH.fullmatch("qa/9-single"))
        self.assertIsNotNone(RELEASE_BRANCH.fullmatch("release/3-initialize-foundation"))

    def test_read_settings(self):
        self.assertEqual(read_version("  bundleVersion: 0.0.1\n"), "0.0.1")
        with self.assertRaises(ValueError):
            read_version("  bundleVersion: 00.0.1\n")


if __name__ == "__main__":
    unittest.main()
