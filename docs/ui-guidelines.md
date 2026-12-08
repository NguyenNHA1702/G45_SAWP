# UI guideline: text sizes and colours

Status: in force from 08/12/2026 (Jira SSAWP-589). It is the rule for text sizes and colours on every screen.
[UI_IMPROVEMENT_PLAN.md](UI_IMPROVEMENT_PLAN.md) stays the plan for layout and mobile work.

## Why this guideline exists

The committee's feedback was that the UI is hard to read. The causes in the code were:

- small text: 23 places used `11px`, and some used `10px`;
- light grey or pastel text on light backgrounds: pink, amber and green text, and `--color-muted-fg` grey on grey
  panels;
- a different size or colour for the same kind of text on each page.

## What we chose and why

- **The standard is WCAG 2.2 level AA.** It is the accessibility standard most schools and public services use. It
  gives measurable limits (contrast ratios, zoom), so a check can be automated and nobody has to argue about taste.
- **The role names follow IBM's Carbon design system** (type roles such as "heading" and "helper", text colour roles
  such as `text-primary` and `text-secondary`). Carbon is a well-documented, free design system. Role names say what a
  piece of text *is*, so a new team member picks the right token without knowing the colour values.
- **The look stays "Playful Geometric".** The team decided not to redesign (see UI_IMPROVEMENT_PLAN.md). Only role
  tokens and minimums were added to `src/styles/tokens.css`. They map to the colours and sizes the app already used.

## The rule

Whoever changes a screen's UI code makes that screen follow this guideline in the same change:

1. Use the role tokens below for every text size and text colour. No raw `px` or `rem` font sizes and no raw hex text
   colours in components.
2. Keep text contrast at **4.5:1 or more** (WCAG 1.4.3). Large text (24 px, or 18.66 px bold, and up) may use 3:1.
3. Keep borders, icons that carry meaning and focus rings at **3:1 or more** against their background (WCAG 1.4.11).
4. The page still works at **200 % zoom** (WCAG 1.4.4) and when text spacing is increased (WCAG 1.4.12): no fixed
   heights that clip text.
5. **Nothing smaller than 12 px** (`--type-min`), and 12 px only for dense table metadata. Body and table text is
   16 px; helper text, badges and chips are at least 14 px.
6. Have the screen added to the readability system test (see "How the rule is checked").

## Role table

| Element | Size token | Weight | Colour token |
|---|---|---|---|
| Page title | `--type-heading-1` (31 px, heading font) | 800 | `--text-primary` |
| Section or card title | `--type-heading-2` (20 px) | 800 | `--text-primary` |
| Body text, table cell | `--type-body` (16 px) | 400–600 | `--text-primary` |
| Secondary column, caption | `--type-helper` (14 px) | 600 | `--text-secondary` |
| Table header | `--type-label` (14 px) | 700–800 | `--text-primary` |
| Form label | `--type-label` (14 px) | 600–700 | `--text-primary` |
| Input text | `--type-body` (16 px) | 400–600 | `--text-primary` |
| Placeholder | `--type-body` (16 px) | 400 | `--text-placeholder` (white inputs only) |
| Helper text under a field | `--type-helper` (14 px) | 400–600 | `--text-secondary` |
| Error text | `--type-helper` (14 px) | 600 | `--text-error` |
| Warning text | `--type-helper` (14 px) | 600 | `--text-warning` |
| Success text | `--type-helper` (14 px) | 600 | `--text-success` |
| Badge, chip, tag | `--type-helper` (14 px) | 700–800 | `--text-on-fill` on its fill |
| Button | `--type-body` (16 px) | 700–800 | the `.btn` classes (unchanged) |
| Link, small violet text | as the text around it | 600–700 | `--text-link` |
| Toast | `--type-helper` (14 px) | 600 | `--text-primary` |
| Disabled control | as its enabled form | as enabled | `--text-disabled` (WCAG exempts disabled controls) |
| Dense table metadata only | `--type-min` (12 px) | 600 | `--text-secondary` |

## Measured contrast of the colours

Measured with the WCAG formula, on white (`#ffffff`) and on the lightest soft fill (`--color-accent-soft`, `#ede9fe`),
so nobody has to measure them again.

| Token | Value | On white | On the soft fill | Use |
|---|---|---|---|---|
| `--text-primary` | `#1e293b` | 14.6:1 | 12.3:1 | all main text |
| `--text-secondary` | `#475569` | 7.6:1 | 6.4:1 | helper text, captions; any background |
| `--text-placeholder` | `#64748b` | 4.8:1 | 4.0:1 (fails) | placeholders in white inputs only |
| `--color-muted-fg` | `#475569` | 7.6:1 | 6.4:1 | older code's grey text; same as `--text-secondary` |
| `--color-accent` | `#7c3aed` | 5.7:1 | 4.8:1 | violet buttons and tabs (white text on it 5.7:1) |
| `--text-link` | `#6d28d9` | 7.1:1 | 6.0:1 | links, small violet text |
| `--text-error` | `#b91c1c` | 6.5:1 | 5.5:1 | errors |
| `--text-warning` | `#92400e` | 7.1:1 | 6.0:1 | warnings |
| `--text-success` | `#047857` | 5.5:1 | 4.6:1 | success |
| `--text-disabled` | `#94a3b8` | 2.6:1 | – | disabled controls only, never content |

Colours that are **fills only, never text**: the pink, amber, green and slate-400 accents (about 2.6:1, 1.7:1, 1.9:1
and 2.6:1 on white). Text on the pink fill is `--text-on-fill` (dark, 5.5:1), never white (2.6:1).

Two palette values were darkened on 08/12/2026 because the readability test failed on them across every screen:
`--color-accent` from `#8b5cf6` (white text on it 4.2:1, on the soft violet fill 3.6:1) to `#7c3aed`, and
`--color-muted-fg` from `#64748b` (4.3:1 on the grey and pink panels) to `#475569`. The look is the same violet and
grey, one step darker. Faded content (for example `opacity: 0.6` on a day cell) also fails; mark such cells with a
background or a label instead.

## Examples

Right:

```tsx
<p style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
  Hạn đăng ký: 08:15 trong ngày.
</p>
<span className="badge badge--pink" style={{ fontSize: 'var(--type-helper)', color: 'var(--text-on-fill)' }}>
  Đã hủy
</span>
```

Wrong:

```tsx
<p style={{ fontSize: '11px', color: '#94a3b8' }}>Hạn đăng ký: 08:15 trong ngày.</p>  {/* too small, 2.6:1 */}
<span style={{ color: '#FB7185' }}>Đã hủy</span>                                       {/* pink text, 2.6:1 */}
```

## How the rule is checked

- **Automated:** the system tests run axe (`@axe-core/playwright`) with the WCAG 2.2 AA rules on each covered screen,
  and fail on any visible text smaller than 12 px. When you change a screen, ask the test owner to add it to the
  readability test, or tell them its address and the account that opens it.
- **By hand:** open the screen in Chrome, run Lighthouse ("Accessibility") or the axe DevTools extension, and fix every
  contrast finding. Zoom to 200 % and check that nothing is cut off.

## Checklist for agents and reviewers

- [ ] Every font size in the changed code is a `--type-*` token (or a `.btn` / `.badge` class).
- [ ] Every text colour is a `--text-*` token; pastel colours are used as fills only.
- [ ] Nothing below 12 px; helper text, badges and chips at least 14 px.
- [ ] Vietnamese UI text unchanged unless the change is about the text.
- [ ] The screen is listed in the readability test, and the test passes.
