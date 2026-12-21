"""Exercise the release PR transaction without network access or credentials."""
import base64
import unittest
from copy import deepcopy
from unittest.mock import patch

import version


class ReleasePRTests(unittest.TestCase):
    repo = "team/game"
    settings = "PlayerSettings:\n  bundleVersion: 0.0.3\n  productName: test\n"

    def setUp(self):
        self.pr = {
            "state": "open", "labels": [],
            "base": {"sha": "base", "ref": "main"},
            "head": {"sha": "head", "ref": "release/117-test-version", "repo": {"full_name": self.repo}},
        }
        self.head = self.settings
        self.writes = []
        self.reads = 0
        self.race = None
        self.integration = self.branch_tip = "head"
        self.open_prs = []
        client = patch.object(version, "api", side_effect=self.request)
        client.start()
        self.addCleanup(client.stop)

    def request(self, path, method="GET", payload=None, missing_ok=False):
        prefix = f"repos/{self.repo}/"
        if method != "GET":
            self.writes.append((method, path, payload))
            return {}
        if path == prefix + "pulls?state=open&base=main&head=team%3Arelease%2F117-test-version":
            return self.open_prs
        if path == prefix + "branches/main":
            return {"commit": {"sha": "base"}}
        if path == prefix + "branches/integration":
            return {"commit": {"sha": self.integration}}
        if path == prefix + "git/ref/heads/release/117-test-version":
            return {"object": {"sha": self.branch_tip}}
        if path == prefix + "pulls/117":
            self.reads += 1
            if self.reads == 2 and self.race:
                self.race()
            return deepcopy(self.pr)
        self.assertIn(path, [prefix + "contents/" + version.SETTINGS + "?ref=" + ref
                             for ref in ("base", "head")])
        text = self.head if path.endswith("=head") else self.settings
        return {"sha": "blob", "content": base64.b64encode(text.encode()).decode()}

    def test_branch_creation_prepares_patch_and_opening_pr_does_not_rewrite_it(self):
        version.prepare(self.repo, self.pr["head"]["ref"], "head")
        write, = self.writes
        self.head = version.decode(write[2])
        self.assertEqual(self.head, self.settings.replace("0.0.3", "0.0.4"))
        self.writes.clear()
        version.bump(self.repo, "117")
        self.assertEqual(self.writes, [])

    def test_creation_cannot_overwrite_an_existing_pr_or_advanced_branch(self):
        self.open_prs = [self.pr]
        version.prepare(self.repo, self.pr["head"]["ref"], "head")
        self.open_prs = []
        self.branch_tip = "another-commit"
        version.prepare(self.repo, self.pr["head"]["ref"], "head")
        self.integration = "newer-integration"
        with self.assertRaises(ValueError):
            version.prepare(self.repo, self.pr["head"]["ref"], "head")
        with self.assertRaises(ValueError):
            version.prepare(self.repo, "main", "head")
        self.assertEqual(self.writes, [])

    def test_patch_changes_only_settings_on_release_branch(self):
        version.bump(self.repo, "117")
        write, = self.writes
        self.assertEqual(write[:2], ("PUT", "repos/team/game/contents/" + version.SETTINGS))
        self.assertEqual(write[2]["branch"], self.pr["head"]["ref"])
        self.assertEqual(write[2]["sha"], "blob")
        self.assertEqual(version.decode(write[2]), self.settings.replace("0.0.3", "0.0.4"))

    def test_relabel_recomputes_from_base_and_repeat_does_not_increment_again(self):
        self.head = self.settings.replace("0.0.3", "0.0.4")
        self.pr["labels"] = [{"name": "version:minor"}]
        version.bump(self.repo, "117")
        self.head = version.decode(self.writes[0][2])
        self.assertEqual(version.read_version(self.head), "0.1.0")
        self.writes.clear()
        version.bump(self.repo, "117")
        self.assertEqual(self.writes, [])
        self.pr["labels"] = []
        version.bump(self.repo, "117")
        self.assertEqual(version.read_version(version.decode(self.writes[0][2])), "0.0.4")

    def test_forks_task_branches_and_other_targets_cannot_write(self):
        for source, branch, target in [
            ("fork/game", "release/117-test-version", "main"),
            (self.repo, "unity/117-test-version", "main"),
            (self.repo, "release/invalid", "main"),
            (self.repo, "release/117-test-version", "integration"),
        ]:
            with self.subTest(source=source, branch=branch, target=target):
                self.pr["head"]["repo"]["full_name"] = source
                self.pr["head"]["ref"] = branch
                self.pr["base"]["ref"] = target
                version.bump(self.repo, "117")
                self.assertEqual(self.writes, [])

    def test_concurrent_push_or_label_change_cancels_stale_update(self):
        for race in (lambda: self.pr["head"].update(sha="new"),
                     lambda: self.pr["labels"].append({"name": "version:minor"})):
            self.reads = 0
            self.pr["head"]["sha"] = "head"
            self.race = race
            with self.assertRaisesRegex(RuntimeError, "PR changed"):
                version.bump(self.repo, "117")
            self.assertEqual(self.writes, [])

    def test_conflict_or_unreadable_file_does_not_write(self):
        self.pr["labels"] = [{"name": "version:typo"}]
        with self.assertRaisesRegex(ValueError, "Unknown"):
            version.bump(self.repo, "117")
        self.pr["labels"] = [{"name": "version:major"}, {"name": "version:minor"}]
        with self.assertRaises(ValueError):
            version.bump(self.repo, "117")
        self.pr["labels"] = []
        self.head = "no settings"
        with self.assertRaises(ValueError):
            version.bump(self.repo, "117")
        self.assertEqual(self.writes, [])
