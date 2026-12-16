# UI guideline: text sizes, colours and small screens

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
6. Check the screen as described in "How the rule is checked" before you open the pull request.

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
| Large number on a stat card, decorative emoji | `--type-display` (25 px) | 800–900 | as its role (e.g. `--text-success`) |
| Text on the violet accent or a dark fill | as its role | as its role | `--text-inverse` (white, 5.7:1 on the accent) |
| Button | `--type-body` (16 px) | 700–800 | the `.btn` classes (unchanged) |
| Button kinds (15/12/2026) | – | – | after IBM Carbon: one filled primary per view (`.btn--primary`), filled secondary `.btn--filled`, outlined tertiary `.btn--outline`, icon only `.btn--icon-only` (44 px, with `aria-label`), Zalo `.btn--zalo`; at least 40 px high (44 px on phones). `.btn--secondary` (white on white) reads like a field: do not use it for new actions |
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
| `--text-inverse` | `#ffffff` | – | – | on the violet accent (5.7:1) and dark fills only |

Colours that are **fills only, never text**: the pink, amber, green and slate-400 accents (about 2.6:1, 1.7:1, 1.9:1
and 2.6:1 on white). Text on the pink fill is `--text-on-fill` (dark, 5.5:1), never white (2.6:1).

Two palette values were darkened on 08/12/2026 because the automated WCAG contrast check (axe) failed on them across every screen:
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

- **Applied to every screen on 08/12/2026:** all inline sizes and text colours, and the shared CSS, were moved to the
  role tokens; every route of every role passed an axe WCAG 2.2 AA check and the screen size check below.
- **Contrast and labels:** open the screen in Chrome, run Lighthouse ("Accessibility") or the axe DevTools extension,
  and fix every finding. Zoom to 200 % and check that nothing is cut off.
- **Screen size:** open the screen in the device toolbar (Ctrl+Shift+M) at the smallest size of its tier (see
  "Supported screen sizes"; phone screens also at 320 px wide). Scroll the whole page: nothing may stick out on the
  right. To be sure, run this in the DevTools console; it must print `false`:
  `document.scrollingElement.scrollWidth > window.innerWidth`.

## Small screens (responsive layout)

Added 08/12/2026 (user request): the login page was cut off on a 360 px phone (Samsung Galaxy S8+, 360 x 740), and
nothing checked the mobile rules of [UI_IMPROVEMENT_PLAN.md](UI_IMPROVEMENT_PLAN.md). They are now part of this rule.

### Supported screen sizes (decided 08/12/2026)

Only some screens are used on a phone. Each screen belongs to one tier and must work, with **no sideways page scroll**,
down to the smallest size of its tier:

| Tier | Screens | Smallest supported size | Also |
|---|---|---|---|
| **Phone** | Sign-in pages (login, forgot password, activation, change password), profile, the whole Parent portal (dashboard, children, attendance, leave requests, administrative requests, lunch, contact book), the Teacher's daily screens (dashboard, attendance, leave approval, contact book, homeroom roster, class lunch list) | **360 x 640** | Still fits at **320 px** wide (WCAG 1.4.10 Reflow); it may look compact there, but nothing is cut off and the page does not scroll sideways. |
| **Tablet** | Service Staff meal board (a kitchen tablet) | **768 x 1024** | |
| **Desktop** | Office Staff, School Board and System Administrator screens (students, imports, classes, requests, approvals, configuration, users, audit log, broadcast, staff, the read-only class contact book) | **1024 x 768** | On a phone it must not break: wide tables scroll in their own box. No card layout or phone design is needed. |

Why these sizes: 360 px is the narrowest common Android width (iPhones are 375–430 px); 640 px tall leaves room for the
on-screen keyboard, which hides about half the screen while a Parent or Teacher types. A new screen gets its tier when
it is added; moving a screen to another tier (for example, School Board approvals to phone) is a team decision.

The rules below apply to every tier; rules 2, 4 and 9 matter most on phone screens.

Rules for every layout you write or change:

1. **No fixed width wider than the phone.** A container gets `width: 100%` with a `max-width`, never a `width` or
   `min-width` above 320 px. A `min-width` on a wide table or calendar is allowed only inside a scroll wrapper (rule 4).
2. **Grid columns shrink.** Write `minmax(0, 1fr)` instead of `1fr`, and `repeat(auto-fit, minmax(min(100%, 220px),
   1fr))` for card grids. A plain `1fr` or `auto` column grows to its content (a long email, a wide table) and pushes
   the page wider than the screen; this was the login bug. A grid of two or more columns falls to one column at
   640 px (`.form-grid-2`, `.responsive-grid-2` already do).
3. **Flex rows wrap.** Toolbars, filter bars and button rows use `flex-wrap: wrap` (`.responsive-filter-bar`,
   `.mobile-header-actions`). A flex child that holds text gets `min-width: 0`.
4. **Wide tables scroll inside their own box** (`.table-scroll-mobile` or `.table-scroll-cue`), never the page. A table
   of more than 4 columns shows cards on phones (`.desktop-only-table` with `.mobile-only-cards`). A box that scrolls
   gets `tabIndex={0}`, `role="region"` and an `aria-label`, so keyboard users can scroll it (axe checks this).
5. **Long unbroken text wraps.** Emails, codes, file names and links get `overflow-wrap: anywhere`. Use
   `white-space: nowrap` only on short labels (a badge, a date).
6. **Never hide overflow to make a page "fit".** `overflow: hidden` on a page or card cuts content off on phones. Use
   `overflow-x: clip` only for decorative shapes, and fix the element that is too wide.
7. **Use the existing breakpoints:** 480 px (small phones), 640 px (phones), 768 px (tables become cards), 1024 px
   (sidebar becomes a drawer). Do not invent new ones.
8. **Touch targets** are at least 24 x 24 px (WCAG 2.5.8, checked by axe), 44 x 44 px for main actions on touch
   screens (`@media (pointer: coarse)` in `components.css`).
9. **Popups and form pages** are full width below 640 px; a footer with the action buttons stays reachable (the popup
   body scrolls, not the page behind it). Since 16/12/2026 every `GeometricModal` popup fills the whole screen below
   640 px (no margin, no rounded corners, the floating round icon left out): its header with the close button stays at
   the top and only its body scrolls. Button rows inside a popup wrap (`flex-wrap: wrap`), because the popup body
   hides what sticks out sideways.

How to look at it by hand: Chrome DevTools, device toolbar (Ctrl+Shift+M), "Responsive", and type the smallest size
of the screen's tier (360 x 640 for a phone screen, then 320 wide; 768 x 1024; 1024 x 768). Nothing may need a
sideways scroll of the page.

## Modals and pages

Added 08/12/2026 (user request): popups lost typed data when a user clicked beside them, and the large forms did not
fit in a popup.

- **A large form or result is a page, not a popup.** Use a page when the form has more than one section, a table of
  rows, or a result the user reads at length: creating a student (`/students/new`), the student import
  (`/students/import`), the class placement import (`/classes/import?schoolYearId=…`), the staff import
  (`/admin/users/import`) and the student record (`/students/:studentId`). The page renders the same component as the
  popup did: wrap it in `<ModalPresentation.Provider value="page">` and `GeometricModal` draws a page with a
  "Quay lại" button instead of a popup.
- **A popup stays for a short, single task** (a confirmation, a reason, a few fields). A popup whose content is wide
  (a dish library, a weekly menu, a review with attachments) uses `maxWidth="full"`.
- **A popup never closes on a click outside it.** It closes with its X button, Esc, or its own buttons.
- **Typed input is never thrown away silently.** Once the user has typed or changed a field, X, Esc and "Quay lại" show
  the bar "Bạn đã nhập thông tin chưa lưu…" with "Tiếp tục chỉnh sửa" and "Bỏ thay đổi và thoát"; a second Esc closes
  the question. A page form also warns when the browser tab is closed or reloaded. `GeometricModal` does all of this;
  never build a popup without it.
- **Every popup and page has a name** (`role="dialog"` or a region named by its title), and every field has a
  `<label htmlFor>`. A dropdown (`CustomSelect`) without a label of its own gets `aria-label`.

## Checklist for agents and reviewers

- [ ] Every font size in the changed code is a `--type-*` token (or a `.btn` / `.badge` class).
- [ ] Every text colour is a `--text-*` token; pastel colours are used as fills only.
- [ ] Nothing below 12 px; helper text, badges and chips at least 14 px.
- [ ] Vietnamese UI text unchanged unless the change is about the text.
- [ ] At the smallest size of the screen's tier (phone 360 x 640 and 320 wide, tablet 768 x 1024, desktop 1024 x 768)
  the page does not scroll sideways; wide tables scroll in their own box or (phone screens) turn into cards.
- [ ] A new screen has a tier in the "Supported screen sizes" table.
- [ ] Grid columns use `minmax(0, 1fr)`, flex rows wrap, no fixed width above 320 px outside a scroll box.
- [ ] No popup closes on an outside click; typed input is kept until the user confirms leaving.
- [ ] Lighthouse or axe DevTools shows no accessibility finding on the screen.
