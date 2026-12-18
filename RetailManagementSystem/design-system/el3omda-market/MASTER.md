# El3omda Market — Design System (MASTER)

Source of truth for every Razor view. Page-specific overrides go in `pages/<page>.md`.
Generated with UI/UX Pro Max (`--design-system`, density 8, variance 3, motion 3) and then
reconciled with the existing brand and WCAG contrast checks (see "Decisions" at the end).

Stack: ASP.NET Core MVC + Razor + plain CSS + vanilla JS. No Bootstrap, no Tailwind, no React.

---

## 1. Direction

- **Pattern:** App shell — sidebar + topbar → page header → filter/search bar → KPI strip → data table/panels.
- **Style:** Minimalism / Swiss, light mode. Neutral surfaces, 1px borders, colour only for brand actions and status.
- **Density:** Dashboard-dense (8–32px spacing), optimised for scan speed and keyboard use.
- **Tone:** Calm, professional retail operations. No hero gradients on work pages, no glass/blur, no emoji icons.

## 2. Color tokens

All pairs below were contrast-checked (WCAG 2.x, normal text needs ≥ 4.5:1).

| Token | Hex | Use | Contrast |
|---|---|---|---|
| `--brand` | `#16734B` | Primary buttons, links, active nav, chart primary | white on it 5.85 · on white 5.85 |
| `--brand-hover` | `#115C3C` | Primary hover/pressed | — |
| `--brand-soft` | `#E8F4ED` | Selected rows, active nav bg (light), success badge bg | brand on it 5.18 |
| `--nav` | `#12251D` | Sidebar background | — |
| `--nav-text` | `#C9D6CF` | Sidebar links | 10.7 |
| `--nav-label` | `#8FA79B` | Sidebar group labels | 6.2 |
| `--nav-active` | `#1F3D31` | Sidebar active/hover item bg | — |
| `--bg` | `#F6F8F7` | Page background | — |
| `--surface` | `#FFFFFF` | Cards, panels, tables, inputs | — |
| `--surface-2` | `#F9FBFA` | Table header, subtle wells | — |
| `--border` | `#E3E8E5` | Card/table borders | — |
| `--border-strong` | `#CBD5CF` | Inputs | — |
| `--text` | `#14201B` | Body text, headings | 15.7 on bg |
| `--text-muted` | `#5B6B63` | Secondary text, labels, table headers | 5.6 on white · 5.3 on bg |
| `--success` / `--success-soft` | `#16734B` / `#E8F4ED` | In stock, completed | 5.18 |
| `--warning` / `--warning-soft` | `#92400E` / `#FEF3C7` | Low stock, pending | 6.37 |
| `--danger` / `--danger-soft` | `#B42318` / `#FEF3F2` | Out of stock, errors, delete | 6.05 |
| `--info` / `--info-soft` | `#1D4ED8` / `#EFF4FF` | Informational notices, in progress | 6.08 |
| `--focus` | `#16734B` | Focus ring (2px solid + 2px offset) | — |

Replaced from the old `site.css`: `#718078` (4.15:1) and `#839087` (3.33:1) both fail 4.5:1 and become `--text-muted`.

## 3. Typography

- **Headings:** Lexend 600/700. **Body/UI:** Source Sans 3 400/600/700 ("Corporate Trust" pairing, readability-first).
- **Arabic fallback (future RTL):** `"Noto Sans Arabic"` in both stacks.
- **Numbers:** `font-variant-numeric: tabular-nums` on KPIs, tables, totals, prices.

| Token | Size / line-height | Use |
|---|---|---|
| `--fs-xs` | 12px / 1.4 | Captions, badges, table headers (uppercase +0.04em). **Minimum size.** |
| `--fs-sm` | 13px / 1.45 | Secondary text, helper text |
| `--fs-base` | 14px / 1.5 | Body, table cells, inputs, buttons |
| `--fs-md` | 16px / 1.5 | Panel titles, POS cart lines |
| `--fs-lg` | 20px / 1.3 | Section titles |
| `--fs-xl` | 24px / 1.25 | Page title (topbar h1) |
| `--fs-kpi` | 28px / 1.1 | KPI values, POS total |

Inputs use 16px on screens < 768px (prevents iOS zoom).

## 4. Spacing, radius, shadow

- **Spacing (4px base, dense):** `--sp-1` 4 · `--sp-2` 8 · `--sp-3` 12 · `--sp-4` 16 · `--sp-5` 20 · `--sp-6` 24 · `--sp-8` 32.
- **Radius:** `--r-sm` 6px (inputs, badges, buttons) · `--r-md` 10px (cards, panels) · `--r-lg` 14px (dialogs) · `--r-full` 999px (pills).
- **Shadow (sharp, sparse):** `--shadow-1` `0 1px 2px rgba(20,32,27,.06)` (cards) · `--shadow-2` `0 4px 12px rgba(20,32,27,.08)` (dropdowns, drawers) · `--shadow-3` `0 12px 32px rgba(20,32,27,.16)` (dialogs).

## 5. Layout & breakpoints

| Breakpoint | Width | Behaviour |
|---|---|---|
| Mobile | < 768px | Sidebar becomes off-canvas drawer (menu button in topbar); 1-column; tables scroll horizontally inside `.table-wrap`; KPI grid 2 columns |
| Tablet | 768–1023px | Collapsed icon rail sidebar (72px) with tooltips; 2-column grids |
| Desktop | ≥ 1024px | Full sidebar 248px; KPI grid 4 columns; content max-width 1600px |

Checked widths: 375, 768, 1024, 1440. No horizontal page scroll at any width.

## 6. Components

**Sidebar** — brand block; nav grouped by role with group labels (e.g. Overview · Catalog · Stock · Sales · People · Admin); 20px stroke icon + label; active item = `--nav-active` bg + 3px brand bar + `aria-current="page"`; footer shows signed-in user + role + branch.

**Topbar** — page title + breadcrumb/eyebrow; right side: branch scope select (Admin, dashboard/reports only — existing form), open-alerts count link (Manager), user menu with Sign out. Removes the static "SYSTEM ONLINE" pill.

**Buttons** — height 36px (40px on touch), padding 0 14px, `--r-sm`, 14px/600.
Variants: `primary` (brand), `secondary` (white + border), `ghost` (no border), `danger` (danger fill), `link`, size `sm` (30px). States: hover darken, active translateY(1px), focus ring, `disabled` 50% opacity + `not-allowed`, loading = spinner + `aria-busy`.

**Inputs/selects/textarea** — 36px height, `--border-strong`, `--r-sm`; label above (12px/600 muted), helper below, error text in `--danger` directly under the field; focus = brand border + 3px `rgba(22,115,75,.15)` ring; invalid = danger border.

**Cards / panels** — `--surface`, 1px `--border`, `--r-md`, `--shadow-1`, padding 20px; header row = title (16px Lexend) + optional actions on the right.

**KPI card** — label (12px uppercase muted), value (`--fs-kpi`, tabular), delta/caption (13px), optional 20px icon in a soft-tinted square. Status colour on value only when it carries meaning (low/out/negative).

**Tables** — wrapped in `.table-wrap` (overflow-x:auto); header `--surface-2`, 12px uppercase muted; rows 44px, 14px text; row hover `--surface-2`; numbers right-aligned + tabular; actions column right-aligned; empty state row with icon + message + optional action.

**Badges** — pill, 12px/600, soft background + strong text, always with text (never colour only): In stock / Low / Out / Pending / Completed / Critical.

**Notices (flash messages)** — success / warning / danger / info with icon, `role="status"` (success/info) or `role="alert"` (error).

**Toolbar / filter bar** — search input with icon, filters (selects, segmented tabs), primary action right-aligned; wraps on mobile.

**Dialogs** — native `<dialog>` for confirmations (replacing `confirm()` where it improves UX), focus trapped, Esc closes, destructive button on the right.

**Icons** — inline SVG sprite (Lucide-style, 1.75 stroke, `currentColor`), `aria-hidden="true"` when decorative; icon-only buttons get `aria-label`.

## 7. Charts

Pure SVG (existing approach, no chart library). Brand green for primary series, danger for negative values, amber for returns. Every chart has a title, values on hover **and** keyboard focus, and a text summary (e.g. "Week total"). Never encode meaning with colour alone. Line/area for trends over ≥ 4 points; horizontal bars for ranked lists.

## 8. Motion — smooth everywhere (user requirement)

Every state change is animated; nothing snaps. Pure CSS transitions + a few lines of vanilla JS (no GSAP / no library).
Easing curves taken from the 21st "Dashboard Shell" reference.

| Token | Value | Use |
|---|---|---|
| `--ease-out` | `cubic-bezier(0.23, 1, 0.32, 1)` | Default for entering/expanding (cards, dropdowns, bars filling) |
| `--ease-drawer` | `cubic-bezier(0.32, 0.72, 0, 1)` | Sidebar collapse, mobile drawer, dialogs |
| `--dur-fast` | 150ms | Hover/active colour, border, background, focus ring |
| `--dur-base` | 220ms | Dropdowns, tabs indicator, badges, notices appearing |
| `--dur-slow` | 260ms | Sidebar width collapse, drawer slide, dialog open |
| `--dur-chart` | 600ms | Bars/donut/stock bars growing on load |

Where it applies:
- **Page load:** main content fades in + rises 6px (`opacity`, `transform`), panels stagger by 40ms (max 6 items).
- **Sidebar:** width 248 ⇄ 72px over `--dur-slow`/`--ease-drawer`; labels fade; mobile drawer slides in with a fading backdrop.
- **Links/buttons/rows:** colour + background over `--dur-fast`; buttons press with `translateY(1px)`.
- **Inputs:** border colour + focus ring fade in over `--dur-fast`.
- **Flash notices:** slide down + fade in; dismiss fades out (exit faster than enter: 160ms).
- **Charts & stock bars:** grow from 0 on load over `--dur-chart`; hover highlight over `--dur-fast`.
- **Tabs / segmented filters:** active pill indicator slides between options.
- **Dialogs:** backdrop fade + panel scale 0.98→1 over `--dur-slow`.
- **Cross-page navigation:** CSS View Transitions (`@view-transition { navigation: auto; }`) for a soft cross-fade between MVC pages in browsers that support it; others load normally.

Rules: animate only `opacity`, `transform`, colours (and sidebar `width`, the one exception, isolated). Under `prefers-reduced-motion: reduce` all durations drop to ~0 and view transitions are disabled.

## 9. Accessibility checklist (pre-delivery)

- [ ] Text contrast ≥ 4.5:1 (tokens above), UI component contrast ≥ 3:1
- [ ] Visible focus ring on every interactive element; skip-to-content link
- [ ] Minimum text 12px; body 14px; inputs 16px on mobile
- [ ] Targets ≥ 24px (web) and ≥ 40px on touch layouts, 8px gaps
- [ ] Labels on every input (no placeholder-only); errors next to the field
- [ ] Status never by colour alone (badges have text, charts have labels)
- [ ] `aria-current` on active nav, `aria-label` on icon buttons, `aria-hidden` on decorative SVGs
- [ ] Responsive at 375 / 768 / 1024 / 1440 with no horizontal page scroll
- [ ] `prefers-reduced-motion` respected

## 10. Anti-patterns (avoid)

Dark "tech" theme for store staff · monospace headings · gradient heroes on work pages · glassmorphism/blur · emoji icons · inline `style=""` · per-page duplicated CSS · text < 12px · grey-on-grey labels · fake/static status indicators.

## 11. CSS file structure (Phase 4)

```
wwwroot/css/
  tokens.css      variables from this file
  base.css        reset, typography, focus, utilities
  layout.css      app shell, sidebar, topbar, grids, breakpoints
  components.css  buttons, inputs, cards, KPI, tables, badges, notices, toolbar, dialog
  site.css        page-specific: dashboard charts, POS, receipt, store, checkout, shelf vision
```
All five are linked directly from `_Layout.cshtml` in this order (no `@import` chains). Icons live in `Views/Shared/_Icons.cshtml` (inline SVG sprite); shell behaviour in `wwwroot/js/site.js`.

## Decisions (tool output vs. final)

| Tool suggested | Final | Why |
|---|---|---|
| Dark slate palette (`#0F172A` bg, `#22C55E` accent) | Light neutral + existing brand green `#16734B` | Store staff work in bright environments; keeps brand continuity; tool's own grocery palette agrees on "fresh green" |
| Grocery emerald `#059669` | `#16734B` | White text on `#059669` is 3.77:1 (fails); `#16734B` is 5.85:1 |
| Fira Code + Fira Sans | Lexend + Source Sans 3 | Monospace headings read as developer tooling; Lexend/Source Sans 3 is the tool's accessibility-focused pairing; tabular-nums covers number alignment |
| GSAP scroll reveal | CSS transitions + View Transitions | User asked for smooth transitions everywhere; CSS covers it without a library |
| Base 16px | 14px body, 16px inputs on mobile | Dense data tables; 12px floor replaces the current 9–10px text |
