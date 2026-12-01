# Forwardable Archive Sources Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Allow VNManager to dispatch supported archive files and volume parts to the Orchestrator without duplicating extraction policy.

**Architecture:** A small Domain policy recognizes only forwardable archive filename patterns. Initial install eligibility uses it; nested selection removes extension filtering but retains all containment, offered-member, existence, and reparse-point protections.

**Tech Stack:** C#/.NET, xUnit, Playnite SDK.

**Spec:** `docs/superpowers/specs/2026-12-01-forwardable-archive-sources-design.md`

## Global Constraints

- Accept `.rar`, `.zip`, `.7z`, `.zNN`, `.zip.NNN`, and `.7z.NNN` case-insensitively as forwardable.
- Do not group parts, inspect content, request passwords, or extract in VNManager.
- Do not change protocol, schema, Orchestrator, or interaction contracts.
- Nested selection uses `Todos os arquivos|*.*` and accepts only offered, contained, existing non-reparse members.
- Non-archive initial sources remain ineligible.

## Review Focus

- A normal `.exe` must remain ineligible; Task 1 pins it.
- Case variants and representative ZIP/7z volumes must dispatch; Task 1 pins each pattern.
- An offered ZIP/7z selection must pass while an unoffered file stays rejected; Task 2 pins both.
- A reparse point or path outside `InitialDirectory` must remain rejected after extension removal; Task 2 retains these tests.
- The file picker must not filter out a valid offered part; Task 2 pins the exact filter.

---

### Task 1: Forwardable Source Eligibility

**Files:**
- Create: `VNManager/PlayniteInstallation/Domain/ForwardableArchivePath.cs`
- Modify: `VNManager/PlayniteInstallation/Domain/InstallEligibility.cs`
- Modify: `VNManager/PlayniteInstallation.Tests/InstallEligibilityTests.cs`

**Interfaces:**
- Produces: `ForwardableArchivePath.IsSupported(string? path) -> bool`.
- Consumes: existing `GameInstallSnapshot`, `IFileProbe`, and workflow lookup.

- [ ] **Step 1: Write RED theories**

Add accepted examples: `Game.rar`, `Game.ZIP`, `Game.7z`, `Game.z01`, `Game.Z99`, `Game.zip.001`, and `Game.7Z.123`. Keep a rejected `Game.exe` case.

- [ ] **Step 2: Run the eligibility tests and confirm RED**

Run the repository's focused test command for `InstallEligibilityTests`; expect ZIP/7z/volume cases to be `UnsupportedSource`.

- [ ] **Step 3: Implement `ForwardableArchivePath.IsSupported`**

Use case-insensitive filename matching: exact main extensions; `.z` followed by exactly two digits; `.zip.` or `.7z.` followed by one or more digits. Return false for null/whitespace and other extensions. Replace only the `.rar` comparison in `InstallEligibility`.

- [ ] **Step 4: Verify GREEN and commit**

Run focused eligibility tests, then the applicable installation test suite. Commit:

```powershell
git add VNManager/PlayniteInstallation/Domain/ForwardableArchivePath.cs VNManager/PlayniteInstallation/Domain/InstallEligibility.cs VNManager/PlayniteInstallation.Tests/InstallEligibilityTests.cs
git commit -m "feat: forward archive source volumes"
```

Stop for user approval.

---

### Task 2: Format-Neutral Nested Selection

**Files:**
- Modify: `VNManager/PlayniteInstallation/Domain/NestedArchiveSelectionForm.cs`
- Modify: `VNManager/PlaynitePlugin/Installation/NestedArchiveSelectionDialog.cs`
- Modify: `VNManager/PlayniteInstallation.Tests/NestedArchiveSelectionFormTests.cs`
- Modify: `VNManager/PlaynitePlugin.Tests/PlayniteInteractionValidatorTests.cs`

**Interfaces:**
- Preserves: `NestedArchiveSelectionForm.Create`, `TrySelect`, `InteractionDialogResult`, and all protocol records.

- [ ] **Step 1: Write RED tests**

Add offered `.zip`, `.7z`, `.z01`, `.zip.001`, and `.7z.001` selection cases. Change the old non-RAR rejection test so it rejects only unoffered/missing/outside files. Assert the dialog passes exact filter `Todos os arquivos|*.*`.

- [ ] **Step 2: Run focused tests and confirm RED**

Run the form and dialog/interaction validator tests; expect supported offered non-RAR members to fail under the existing extension rule/filter.

- [ ] **Step 3: Remove extension policy from nested selection**

Rename `TryGetContainedRarPath` to a format-neutral containment helper, remove only its extension comparison, and update Portuguese validation messages to refer to arquivo/candidato offered rather than RAR. Change the dialog filter to `Todos os arquivos|*.*`.

- [ ] **Step 4: Verify GREEN and commit**

Run focused tests and the full VNManager suite. Commit:

```powershell
git add VNManager/PlayniteInstallation/Domain/NestedArchiveSelectionForm.cs VNManager/PlaynitePlugin/Installation/NestedArchiveSelectionDialog.cs VNManager/PlayniteInstallation.Tests/NestedArchiveSelectionFormTests.cs VNManager/PlaynitePlugin.Tests/PlayniteInteractionValidatorTests.cs
git commit -m "feat: select forwardable nested archives"
```

Stop for user approval.

---

### Task 3: Integration Gate and Manual Checkpoint

- [ ] Run the complete VNManager test suite and the cross-consumer gate.
- [ ] Verify no source/protocol/schema changes were introduced.
- [ ] Manually validate initial ZIP/7z dispatch and an offered nested ZIP/7z selection in Playnite; record this separately from automated evidence.
- [ ] Report any remaining multipart extraction failure as an Orchestrator limitation, not a plugin eligibility error.
