# Working in wenta

Read too: [CONTRIBUTING.md](CONTRIBUTING.md), [README.md](README.md).

## The factory

This repository is run by an agent pipeline: it decides, writes the code and configuration, and sets up what the
work needs. `factory/` says how: read your role's page in `factory/roles/` and the page in `factory/workflows/` that
fits the work. Start it with `claude --agent lead`.

- A second agent, `wenta-csharp-reviewer`, reviews every change before it merges.
- After you open a pull request, fix failed checks and answer comments until it is merged.
- The lead decides the merge: once the checks are green, the review has nothing open and GitHub shows it clean.

## Ask first

The lead settles the approach, configuration, labels and repository settings without a question. Ask the owner only
before:

- deleting data that cannot be rebuilt, or anything you did not create;
- entering, creating or changing passwords, keys or who has access;
- spending money, or sending anything outside the organisation;
- a change to the frozen CSV vectors;
- a force-push.

Never skip hooks (`--no-verify`).

## Product principles

Ductwork design that gives an engineer the right number, inside ZWCAD.

## Design principles

Only C#. No formula without a source, and its tests come first. The CSV vectors are frozen.

## Security principles

The repository is public: no keys and no customer drawings.

## Check your work

From PowerShell, not Git Bash:

```powershell
cmd /c csharp\build.cmd; .\csharp\bin\Wenta.Core.Tests.exe
cmd /c zwcad-plugin\build.cmd   # needs ZWCAD 2021
```
