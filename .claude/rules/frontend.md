---
paths:
  - "frontend/**"
---

# Frontend rules

- TypeScript strict. No `any`, no `@ts-ignore`.
- A feature never imports from another feature. Shared code goes to `shared/`.
- Server data lives in TanStack Query. Do not copy it into other state.
- API types come from `bun run api:types`. Never edit the generated file.
- All visible text uses `t('feature.screen.item')`. Dates and numbers use `Intl` with the chosen language and Asia/Kolkata.
- Colours, sizes and spacing use tokens.
- Controls are real `button`, `a`, `input` and `label` elements. Touch targets are 48 px or more. Focus is always visible.
- Colour is never the only sign of a status.
- Layout must hold at 320 px and with text that is 40 percent longer.
- No personal data or token in localStorage, web addresses, analytics or console.
- Do not show a booking or hold as done before the server confirms it.
