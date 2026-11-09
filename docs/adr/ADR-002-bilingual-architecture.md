# ADR-002: Bilingual architecture (Arabic / English)

**Status:** Accepted (foundation in Phase 0)  
**Date:** 2026-11-09  
**Context:** [PROJECT_PLAN.md](../../PROJECT_PLAN.md) — confirmed Arabic and English with RTL/LTR.

## Decision

### Client (Phase 0 implemented)

- **i18next** + **react-i18next** for UI strings.
- Locales: `en` (LTR) and `ar` (RTL).
- On locale change, set **`document.documentElement.lang`** and **`document.documentElement.dir`** immediately.
- Persist language preference in **`localStorage`** until user profiles exist (Phase 1+).
- Use **logical CSS properties** (`margin-inline`, `padding-inline`, `text-align: start`, `border-inline-start`, etc.) to avoid layout duplicated for RTL/LTR.
- All user-visible chrome text in JSON translation resources (`src/client/src/i18n/locales/`).

### Server and content (later phases)

- **Accept-Language** on API for localized validation/errors where applicable.
- **Database-backed translations** for tender and other domain content (`TenderTranslation`, etc.)—not duplicated React component trees.
- Each implementation phase that adds UI must include **bilingual acceptance criteria** (strings in `en` and `ar`, RTL smoke checks per PROJECT_PLAN §9.5).

### Testing

- Phase 0: Vitest + Testing Library for locale switching, `lang`/`dir`, and persistence.
- Later: Playwright E2E for major flows in both locales.

## Alternatives considered

| Option | Rejected because |
|--------|------------------|
| Separate apps or routes per language | Duplicated maintenance; conflicts with single-app language switch |
| Mirroring entire UI trees per language | PROJECT_PLAN forbids; only content/i18n resources should differ |
| RTL-only CSS overrides with hardcoded left/right | Fragile; logical properties scale better |

## Consequences

- **Positive:** Consistent bilingual UX from project start; tender content can evolve independently of UI chrome.
- **Negative:** Every new screen requires two locale files and RTL verification.
- **Phase 0:** Frontend foundation only—no API localization beyond future hooks.

## References

- PROJECT_PLAN §9 Bilingual architecture  
- PROJECT_PLAN Phase 0 bilingual acceptance criteria
