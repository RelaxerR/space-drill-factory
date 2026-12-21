# Space Drill Factory

## Read first

- [Team workflow](docs/TeamWorkflow.md) — permanent roles, branch names, integration and file ownership.
- [Technical architecture](docs/TechnicalArchitecture.md), [Development plan](docs/DevelopmentPlan.md), [GDD](docs/GDD.md), [FeatureList](docs/FeatureList.md), [GitHub Project](https://github.com/users/RelaxerR/projects/8).
- Use Unity 6000.5.1f1. Work only on the task requested in your assigned role. Preserve other agents' changes and Unity .meta files.
- For substantive assigned work, divide independent parts among multiple GPT-6.3 Astra High subagents. The permanent chat coordinates, validates evidence, combines changes and owns the final PR.

## Work and integration

- Start from the current `integration` revision in an isolated branch/worktree named `<prefix>/<GitHub issue number>-<2–3 English words separated by hyphens>`. The specialist prefixes are `code/`, `2d/`, `3d/`, `music/`, `qa/`, `gd/`. The Unity integrator uses `unity/`; only its release branches use `release/`.
- After a task PR is confirmed MERGED, remove your own source branch locally (`git branch -d` after switching or releasing the worktree) and remotely if GitHub has not deleted it already. Check that your working tree is clean and the exact work has been merged. Never delete unmerged or other agents' branches, or permanent `main`, `integration`, `gh-pages`.
- Specialist agents open PRs into `integration`. The Unity integration agent reviews and merges those PRs, owns final scenes and prefab links, and opens the release PR into `main`. Never commit or push directly into protected branches, force-push or delete them.
- Run relevant Unity EditMode and PlayMode tests before opening a PR. Require a passing **Unity CI Required** check on the latest revision. Check actual artifacts and integrate only verified results. Update PR branch from its target when needed.
- Use GitHub issue numbers and the source task IDs and acceptance criteria in [ProjectBacklog](docs/ProjectBacklog.json). Update progress with evidence. For external assets preserve the source, license and commercial-use conditions.

## Version and release

The semantic version is `PlayerSettings.bundleVersion` in `ProjectSettings/ProjectSettings.asset`. Ordinary integration PRs keep it unchanged. Main release PRs increase it automatically.

- First release is **0.0.1**. Default release PR bump is patch. Apply `version:minor` for an intentional feature milestone, or `version:major` only after the owner approves a major release. A release PR must have at most one `version:*` label.
- Push the new `release/*` branch from current integration. Wait for **PR version** to prepare the patch and fast-forward to the remote branch before opening the draft PR. Apply any approved version label while still in draft, wait for the version commit, then mark ready. Verify **Unity CI Required** on the latest PR head. Do not hard-code or reset the version in gameplay code or setup tools. After release, sync main into integration via the Unity integrator PR with `sync:main`.
- Merge into main triggers signed Android APK publication to GitHub Releases and iOS export/sign/upload to TestFlight. Use a separate numeric build number. Production store submission is separate.
- See [CI/CD](docs/CI-CD.md). Never put signing keys, credentials or licenses in Git, logs, or task comments.
