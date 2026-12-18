# Multi-branch + roles update

## Run order (on a BACKUP COPY first)
1. `Database/04_MultiBranchAndRoles.sql` (additive, idempotent). Existing data is moved to the first branch ("Main Branch"), roles are renamed Owner->Admin and StockStaff->Employee.
2. Start the app. Roles Admin/Manager/Employee/Cashier/Delivery/Client are ensured at startup.
3. Existing users must sign in again (the branch is stored in the login cookie).

## Roles
| Role | Created by | Can use |
|---|---|---|
| Admin | first account on the site | total dashboard, per-branch dashboards (top-bar picker), create branches, create Manager accounts, choose the online-store branch, reports (all branches or one), audit log |
| Manager | Admin | own-branch dashboard, products (+image), categories, alerts, inventory, receive stock (assign to employee), restocking tasks, online orders (assign delivery), staff accounts, own-branch reports, suppliers, thresholds |
| Employee | Manager | My tasks (confirm receiving, do restocking tasks), Shelf Vision AI (only role allowed) |
| Cashier | Manager | POS, returns |
| Delivery | Manager | assigned online orders: start, delivered & paid, not delivered |
| Client | self-registration | online store of the branch marked "Online store", cart, cash/visa on delivery, own orders |

## Design decisions
- Products/categories/thresholds/suppliers are one shared catalog; **inventory, sales, alerts, tasks, shelf observations are per branch**.
- Online order stock is deducted from the online-store branch at order time; cancelling/failed delivery puts it back. Payment stays PENDING until the delivery person confirms.
- No card gateway: visa is collected on delivery; no card data is stored.
- StockVision client, AI endpoints and POS camera scanning were not changed (only who may open them).
