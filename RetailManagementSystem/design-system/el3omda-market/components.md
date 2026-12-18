# 21st.dev references → Razor adaptation (Phase 3)

The references are React + Tailwind. **No React code is copied.** Each is rebuilt as Razor markup +
classes from `MASTER.md` tokens + small vanilla JS. Data always comes from the existing view models.

## Code fetched (2 of 2 free daily fetches used)

### 1. Dashboard Shell — https://21st.dev/@isaiahbjork/components/app-dashboard-shell
Used for: `_Layout.cshtml` (sidebar, topbar), KPI card shape, table header/rows.

| Reference detail | Our version |
|---|---|
| Sidebar 244px ⇄ 64px, `transition-[width] 260ms cubic-bezier(0.32,0.72,0,1)` | 248px ⇄ 72px, same curve (`--ease-drawer`, `--dur-slow`); collapse state saved in `localStorage` |
| Becomes a drawer on narrow widths | < 768px: off-canvas drawer + backdrop, opened by a menu button in the topbar; Esc / backdrop click closes; focus returns to the button |
| Active link: soft surface + 3px accent bar on the left, `aria-current="page"` | Same, computed in Razor from current controller/action |
| Nav items 36px high, 13.5px, hover bg 150ms | 36px, 14px, `--dur-fast` |
| Section labels ("WORKSPACE") | Role groups: Overview · Catalog · Stock · Sales · People · Admin (only links the role already has) |
| User card at the bottom | Signed-in user name + role + branch (from existing claims); Sign out form unchanged |
| Header search box with ⌘K | Not added — there is no global search endpoint |
| KPI card: 16px radius, label / big number / caption, optional sparkline | Our KPI card (`--r-md`), no sparklines unless the view model already has the series (dashboard 7-day data) |
| Sortable headers with `aria-sort` | Only where the controller already sorts; no fake client sorting of server-paged data |
| Count badge on a nav item | Open alerts count on "Alerts" (Manager) — needs a tiny query in the layout (already injects `RetailDbContext`) |

### 2. Inventory Table — https://21st.dev/@arihantcodes_1f7b8c4d/components/inventory-table
Used for: `Inventory/Index`, `Reports/Inventory`, `Products/Index`, dashboard "Products to review".

| Reference detail | Our version |
|---|---|
| Product cell: 32px icon tile + name + SKU underneath | Product image thumbnail (or icon tile if no image) + name + SKU/barcode |
| Stock cell: 64×6px bar + number, coloured by state | Same; bar fill = `qty / (MinStockLevel × 3)` capped at 100%, because the schema has no "capacity" column; animates from 0 over `--dur-chart` |
| States in / low / out with dot + label | Existing `StockState.Of(qty, min)` → badge with dot + text (never colour only) |
| Footer total units | Total units row on inventory pages (sum of rows shown) |
| Client-side search | Keep the existing server-side `?q=` search form |

## Used visually only (no code fetched)

| Reference | Used for |
|---|---|
| Stat Card (chatcn) — https://21st.dev/@aadixc0de/components/stat-card | KPI value + caption + good/bad tone (profit, returns) |
| Business Metrics Bar — https://21st.dev/@shadcnspace/components/statistics-02 | Joined KPI strip variant for compact pages (reports, POS header) |
| Orders Table — https://21st.dev/@infiniterraetincelle/components/orders-table | Filter tabs with counts (Alerts Open/Resolved, Inventory report statuses, Orders) |
| Table with Filters — https://21st.dev/@felipemenezes098/components/table-12 | Search + select filter toolbar (Sales report, Products) |
| Checkout Cart — https://21st.dev/@infiniterraetincelle/components/checkout-cart | POS: cart lines with −/+ quantity, remove icon, sticky summary with large total |
| Table / cnippet — https://21st.dev/@cnippet-dev/components/cnippet-table | Badge styling for stock states |

## Rejected

Dark / glass / illustrated results (Checkout Till, Glass Checkout Card, Warehouse Floor, Coupon Dust Checkout, Credit Shop): they conflict with the light, dense, high-contrast direction in `MASTER.md`.

## Validation

After each page is built, the Razor markup + CSS go through 21st `check` (motion, responsive, typography, tokens, interaction, accessibility) and the MASTER pre-delivery checklist.
