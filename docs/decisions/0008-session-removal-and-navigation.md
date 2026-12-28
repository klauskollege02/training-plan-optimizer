# Decision 0008: Confirm session removal and preserve session navigation

- **Status:** Accepted
- **Date:** 2026-12-28
- **Context:** Sessions are the primary navigation and analysis boundary. Adding and renaming are available, but users cannot remove an obsolete session from the workspace. A destructive action must not happen accidentally, and removing one session must not disturb the order or data of the others.
- **Decision:** Keep session switching as horizontally scrollable, native buttons in the labeled navigation region. Expose removal as a contextual action for the currently selected session, separate from switching, and require native confirmation before calling the existing session-delete API. After deletion, reopen the first remaining session in stored order; if none remain, show the existing add-session empty state. Keep add and rename controls unchanged.
- **Consequences:** Long session labels remain reachable through horizontal scrolling and keyboard focus. Removal is explicit and preserves other sessions' order. The browser test covers narrow viewport overflow, cancellation, confirmation, and keyboard session switching.
