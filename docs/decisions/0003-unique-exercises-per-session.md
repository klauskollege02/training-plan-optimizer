# 0003: Prevent duplicate exercise selections within a session

- **Status:** Accepted
- **Date:** 2026-12-26

## Context

The MVP analyzes muscle contributions by summing each selected exercise's contribution within a session and capping each muscle at 1.0 (Decision 0002). The product intentionally does not capture sets, repetitions, load, or other volume information. Allowing the same exercise to be selected multiple times in one session would therefore multiply its contribution without any way to distinguish intentional volume from an accidental duplicate.

## Decision

- An exercise may be selected at most once in a given session.
- The same exercise may be selected in multiple different sessions.
- Attempting to add an exercise already present in the selected session is rejected with a clear, non-destructive explanation.
- Users who want to represent a different exercise variant should select or create a distinct exercise entry with its own mapping; the MVP does not model repeated sets or exercise volume.

## Consequences

- Session coverage cannot be inflated by accidental duplicate selections.
- The rule is simple to explain and enforce in the session editing workflow.
- This is a product-input constraint, not a claim that repeating an exercise in real training is invalid. The optimizer does not model sets or repetitions.
