# RULES.md — NON-DESTRUCTIVE TROLL VIRUSES

## 1. Project Purpose

Develop harmless troll programs that imitate virus-like behavior for entertainment, humor, and experimentation.

**The goal is to create the illusion of a virus, never its consequences.**

Safety and victim recovery always take priority over the prank.

## 2. Programming Languages

- **C# and C++:** Mandatory for all main source code and prank functionality.
- **PowerShell:** Allowed for automation, builds, testing, and cleanup.
- **Batch (.bat/.cmd):** Allowed for launchers and automation.
- JSON, XML, YAML, HTML, and CSS are allowed when needed.

Supporting scripts must follow the same safety requirements.

## 3. Absolute Safety Rules

NEVER implement functionality that:

- Deletes, encrypts, corrupts, or damages personal files.
- Damages Windows system settings.
- Permanently blocks keyboard, mouse, or user control.
- Steals or transmits personal information.
- Spreads automatically to other devices.
- Causes excessive CPU, GPU, RAM, or disk consumption.

## 4. Recovery Is Mandatory

Every prank MUST have a reliable recovery mechanism.

- Provide an emergency exit.
- Restore all modified settings and visual elements.
- Clean up temporary files and processes.
- Support recovery after crashes or unexpected termination.
- Never depend exclusively on the main application for recovery.
- Preserve the original state rather than assuming Windows defaults.
- Recovery must not require an internet connection.
- Recovery must be safe to execute multiple times.

**The victim must always be able to regain control of their computer.**

## 5. Execution Rules

- Only execute in authorized or controlled environments.
- Never execute on other computers without authorization.
- Prefer temporary and application-scoped effects over system-wide changes.

## 6. Code Quality

- Write clean, modular, and maintainable C#/C++ code.
- Separate prank logic, UI, configuration, and recovery.
- Handle exceptions and unexpected termination.
- Avoid unnecessary dependencies.
- Properly manage processes and system resources.

## 7. Testing Requirements

Before completing any project, verify:

1. Normal execution works correctly.
2. Emergency exit works.
3. Recovery works independently.
4. Recovery works after application crashes.
5. All modifications can be reversed.
6. No personal data is affected.
7. No unwanted persistence or spreading exists.
8. Resource consumption remains reasonable.

Prefer testing inside a Windows virtual machine.

## 8. Agent Instructions

The agent must:

- Prioritize safety over feature completeness.
- Evaluate the risks of every system-level operation.
- Never assume an action is harmless without verification.
- Reject destructive or irreversible implementations.
- Propose safer alternatives when necessary.
- Never weaken these rules to implement a requested feature.

## FINAL PRINCIPLE

**CREATE THE ILLUSION OF A COMPUTER VIRUS, NOT THE CONSEQUENCES OF ONE.**

Every prank must be reversible, recoverable, and harmless. No exceptions.
