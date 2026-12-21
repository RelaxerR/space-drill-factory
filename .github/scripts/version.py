"""SemVer for same-repository PRs and Unity mobile releases."""
import argparse
import base64
import json
import os
import re
import subprocess
from pathlib import Path
from urllib.parse import quote

SETTINGS = "ProjectSettings/ProjectSettings.asset"
VERSION_LINE = re.compile(r"(?m)^  bundleVersion: (\d+\.\d+\.\d+)$")
VERSION = re.compile(r"(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)")
TASK_BRANCH = re.compile(r"(code|2d|3d|music|unity|qa|gd)/[1-9]\d*-[a-z0-9]+(?:-[a-z0-9]+){1,2}")
RELEASE_BRANCH = re.compile(r"release/[1-9]\d*-[a-z0-9]+(?:-[a-z0-9]+){1,2}")


def read_version(settings):
    matches = VERSION_LINE.findall(settings)
    if len(matches) != 1 or VERSION.fullmatch(matches[0]) is None:
        raise ValueError("Expected exactly one numeric bundleVersion in ProjectSettings.asset")
    return matches[0]


def next_version(base, labels):
    bumps = {label for label in labels if label.startswith("version:")}
    if bumps - {"version:patch", "version:minor", "version:major"}:
        raise ValueError("Unknown version:* label")
    if len(bumps) > 1:
        raise ValueError("Only one version:* label may be selected")
    match = VERSION.fullmatch(base)
    if match is None:
        raise ValueError("Invalid base version")
    major, minor, patch = map(int, match.groups())
    if base == "0.0.0":
        return "0.0.1"
    if "version:major" in bumps:
        return f"{major + 1}.0.0"
    if "version:minor" in bumps:
        return f"{major}.{minor + 1}.0"
    return f"{major}.{minor}.{patch + 1}"


def api(path, method="GET", payload=None, missing_ok=False):
    args = ["gh", "api", "--method", method, path]
    if payload is not None:
        args += ["--input", "-"]
    result = subprocess.run(args, input=json.dumps(payload) if payload is not None else None,
                            text=True, capture_output=True)
    if result.returncode:
        if missing_ok and "HTTP 404" in result.stderr:
            return None
        raise RuntimeError(result.stderr.strip())
    return json.loads(result.stdout) if result.stdout else None


def contents(repo, ref, missing_ok=False):
    return api(f"repos/{repo}/contents/{SETTINGS}?ref={quote(ref, safe='')}", missing_ok=missing_ok)


def decode(file):
    return base64.b64decode(file["content"]).decode("utf-8")


def pull_request(repo, number):
    if not number.isdecimal():
        raise ValueError("Invalid PR number")
    pull = api(f"repos/{repo}/pulls/{number}")
    if pull["state"] != "open" or pull["base"]["ref"] not in {"main", "integration"}:
        raise ValueError("Expected an open PR targeting integration or main")
    return pull


def expected(repo, pull):
    file = contents(repo, pull["base"]["sha"], missing_ok=True)
    base = read_version(decode(file)) if file else "0.0.0"
    labels = {label["name"] for label in pull["labels"]}
    if pull["base"]["ref"] == "main":
        return next_version(base, labels)
    if any(label.startswith("version:") for label in labels):
        raise ValueError("version:* labels belong to a release PR targeting main")
    if "sync:main" in labels:
        if not pull["head"]["ref"].startswith("unity/"):
            raise ValueError("Main synchronization is owned by the Unity integrator")
        main_file = contents(repo, api(f"repos/{repo}/branches/main")["commit"]["sha"], missing_ok=True)
        return read_version(decode(main_file)) if main_file else base
    return base


def write_version(repo, branch, file, version):
    if not RELEASE_BRANCH.fullmatch(branch):
        raise ValueError("Only a release branch can receive a version commit")
    text = decode(file)
    if read_version(text) == version:
        print(f"PR version already {version}")
        return
    updated = VERSION_LINE.sub(f"  bundleVersion: {version}", text)
    api(f"repos/{repo}/contents/{SETTINGS}", method="PUT", payload={
        "message": f"chore: set game version {version}",
        "content": base64.b64encode(updated.encode()).decode(),
        "sha": file["sha"],
        "branch": branch
    })
    print(f"Updated {branch} to {version}")


def prepare(repo, branch, sha):
    # A bot push to an *open* PR requires approval to run its synchronize checks.
    # Prepare the new branch first so opening the PR runs real checks on this commit.
    if not RELEASE_BRANCH.fullmatch(branch):
        raise ValueError("Expected a release branch")
    owner = repo.split("/")[0]
    path = f"repos/{repo}/pulls?state=open&base=main&head={quote(owner + ':' + branch, safe='')}"
    if api(path):
        print("PR already exists, leaving version selection to the PR event")
        return
    base = api(f"repos/{repo}/branches/main")["commit"]["sha"]
    version = next_version(read_version(decode(contents(repo, base))), [])
    if api(f"repos/{repo}/branches/integration")["commit"]["sha"] != sha:
        raise ValueError("Create the release branch from current integration")
    file = contents(repo, sha)
    current = api(f"repos/{repo}/git/ref/heads/{branch}")["object"]["sha"]
    if current != sha:
        print("Release branch has advanced, skipping stale creation event")
        return
    write_version(repo, branch, file, version)


def bump(repo, number):
    # Both writers run from protected integration and read candidate files only as data.
    pull = pull_request(repo, number)
    if pull["base"]["ref"] != "main" or pull["head"]["repo"]["full_name"] != repo or not RELEASE_BRANCH.fullmatch(pull["head"]["ref"]):
        print("Only same-repository release branches targeting main can be versioned")
        return
    version = expected(repo, pull)
    file = contents(repo, pull["head"]["sha"])
    text = decode(file)
    if read_version(text) == version:
        print(f"PR version already {version}")
        return
    head = pull["head"]["ref"]
    current = pull_request(repo, number)
    if (current["base"]["ref"] != "main" or current["base"]["sha"] != pull["base"]["sha"]
            or current["head"]["repo"]["full_name"] != repo or current["head"]["ref"] != head
            or current["head"]["sha"] != pull["head"]["sha"] or expected(repo, current) != version):
        raise RuntimeError("PR changed while calculating version; rerun on newest revision")
    write_version(repo, head, file, version)


def check(repo, number, dispatch):
    pull = pull_request(repo, number)
    branch = pull["head"]["ref"]
    target = pull["base"]["ref"]
    if pull["head"]["repo"]["full_name"] != repo:
        raise ValueError("Use a reviewed branch in this repository for CI")
    pattern = RELEASE_BRANCH if target == "main" else TASK_BRANCH
    if not pattern.fullmatch(branch):
        raise ValueError(f"Invalid branch name for PR targeting {target}: {branch}")
    if target == "integration" and any(label["name"] == "sync:main" for label in pull["labels"]):
        main_sha = api(f"repos/{repo}/branches/main")["commit"]["sha"]
        if subprocess.run(["git", "merge-base", "--is-ancestor", main_sha, "HEAD"]).returncode:
            raise ValueError("Sync branch must contain the current main revision")
    version = expected(repo, pull)
    actual = read_version(Path(SETTINGS).read_text())
    if dispatch:
        sha = subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip()
        if sha != pull["head"]["sha"]:
            raise ValueError("Dispatch does not target the current PR head")
        result = subprocess.run(["git", "merge-base", "--is-ancestor", pull["base"]["sha"], sha])
        if result.returncode:
            raise ValueError("Update the PR branch from main before testing")
    if actual != version:
        raise ValueError(f"Expected version {version}; found {actual}. Update branch/version and rerun.")
    print(f"Verified PR version {actual}")
    summary = os.environ.get("GITHUB_STEP_SUMMARY")
    if summary:
        with open(summary, "a") as file:
            file.write(f"## Game version\n\nVersion to release: **{actual}**\n")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("command", choices=("prepare", "bump", "check", "release", "local"))
    parser.add_argument("--pr", default="")
    parser.add_argument("--dispatch", action="store_true")
    parser.add_argument("--base")
    parser.add_argument("--label", action="append", default=[])
    args = parser.parse_args()
    if args.command == "local":
        if args.base is None:
            parser.error("--base is required for local")
        version = next_version(args.base, args.label)
        path = Path(SETTINGS)
        text = path.read_text()
        read_version(text)
        path.write_text(VERSION_LINE.sub(f"  bundleVersion: {version}", text))
        print(version)
    elif args.command == "release":
        version = read_version(Path(SETTINGS).read_text())
        run = int(os.environ["GITHUB_RUN_NUMBER"])
        attempt = int(os.environ["GITHUB_RUN_ATTEMPT"])
        if not 1 <= attempt < 100:
            raise ValueError("Invalid release attempt")
        build = run * 100 + attempt
        if not 0 < build < 2100000000:
            raise ValueError("Build number outside Android range")
        with open(os.environ["GITHUB_OUTPUT"], "a") as file:
            file.write(f"version={version}\nbuild={build}\n")
    elif args.command == "prepare":
        prepare(os.environ["GITHUB_REPOSITORY"], os.environ["GITHUB_REF_NAME"], os.environ["GITHUB_SHA"])
    elif args.command == "bump":
        bump(os.environ["GITHUB_REPOSITORY"], args.pr)
    else:
        check(os.environ["GITHUB_REPOSITORY"], args.pr, args.dispatch)


if __name__ == "__main__":
    main()
