# Space Drill Factory

## Work and integration

- Use Unity 6000.5.1f1 and the existing Core/Runtime/test assemblies. See [Technical architecture](docs/TechnicalArchitecture.md), [Development plan](docs/DevelopmentPlan.md), [GDD](docs/GDD.md) and [GitHub Project](https://github.com/users/RelaxerR/projects/8).
- Start each task from the current main revision (or the explicitly assigned integration revision) in its own branch/worktree. Follow the ownership boundaries in the technical architecture. Do not change another agent's files without coordinating.
- Main is protected, including for administrators. Never commit, push directly, force-push or delete main. Submit a PR to main and obtain a passing **Unity CI Required** check on the latest revision. Update the PR branch from main and rerun checks when needed.
- Run the relevant Unity EditMode and PlayMode tests before opening a PR. Include tests for changed gameplay rules and regressions. Do not disable checks or mark skipped/failed tests as passed.
- Use the source task IDs and acceptance criteria in [ProjectBacklog](docs/ProjectBacklog.json), and update verified progress with evidence. Keep gameplay, art and generated Unity files in their designated folders, including required .meta files.

## Versions and releases

The authoritative semantic version is `PlayerSettings.bundleVersion` in `ProjectSettings/ProjectSettings.asset`.

- First release is **0.0.1**. Default PR bump is patch. Apply `version:minor` for an intentional feature milestone, or `version:major` only after the owner approves a major release. A PR must have at most one `version:*` label.
- The PR version workflow computes and updates the version based on main and the selected label. CI checks the expected version. Do not hard-code or reset the version in gameplay code or setup tools. If a PR branch is stale, update it from main and let automation recalculate.
- Merge into main triggers Android signed APK publication to GitHub Releases and iOS export/sign/upload to TestFlight. Use a separate numeric build number from the release run and attempt. No store production submission occurs automatically.
- Workflows, credential setup and release acceptance are specified in [CI/CD](docs/CI-CD.md). Never put signing keys, credentials or licenses into Git, logs, or task comments.
