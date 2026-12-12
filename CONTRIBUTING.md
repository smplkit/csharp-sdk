# Contributing

Thank you for your interest in contributing to smplkit. This guide covers this repository; the
organization-wide policies live in [smplkit/.github](https://github.com/smplkit/.github/blob/main/CONTRIBUTING.md).

## Before you start

- For anything larger than a small fix, open an issue first so we can agree on the approach.
- Security problems: do not open an issue. Follow [SECURITY.md](https://github.com/smplkit/.github/blob/main/SECURITY.md).
- Everyone participating is expected to follow the [Code of Conduct](https://github.com/smplkit/.github/blob/main/CODE_OF_CONDUCT.md).

## Contributor License Agreement

Contributions require signing the smplkit Individual Contributor License Agreement
([CLA.md](https://github.com/smplkit/.github/blob/main/CLA.md), also published at https://gist.github.com/notmikegorman/baeb7455920b6878dcd50b3d0c469145). When you open your first pull request, the
CLA Assistant bot comments with a link. Sign once and it covers every smplkit repository. We can't
merge a pull request until the CLA is signed.

## Building and testing

Requirements: the .NET SDK version listed in the CI workflow (`.github/workflows/ci-cd.yml`).

```bash
dotnet restore
dotnet format --verify-no-changes
dotnet build --no-restore
dotnet test --no-build /p:CollectCoverage=true /p:ExcludeByFile="**/Internal/Generated/**" /p:Threshold=100 /p:ThresholdType=line /p:ThresholdStat=total
```

Line coverage of the hand-written SDK layer must stay at 100%. The client code under
`src/Smplkit/Internal/Generated/` is generated from the OpenAPI specs in `openapi/`. Don't edit it by
hand; change the spec and regenerate instead.

## Commit messages

We use [Conventional Commits](https://www.conventionalcommits.org/). Releases are cut automatically from commit messages, so the prefix matters: `fix:` for changes that should ship in a release, `docs:`, `chore:`, `test:` and `refactor:` for everything else.

## Pull requests

- Keep each pull request focused on one change.
- Add or update tests for any behavior you change.
- Make sure lint and tests pass locally before you push.
- New source files start with an SPDX license header for this repository's license
  (`MIT`), for example `# SPDX-License-Identifier: MIT`.
