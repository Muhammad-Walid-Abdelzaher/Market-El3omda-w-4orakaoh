import { useState, type Dispatch, type FormEvent, type SetStateAction } from "react";
import {
  Activity,
  AlertTriangle,
  ArrowDownToLine,
  ArrowUpFromLine,
  BarChart3,
  Boxes,
  LayoutDashboard,
  Package,
  Plus,
  RotateCcw,
  Search,
  Store,
  Trash2,
  Truck,
  Warehouse,
  Pencil,
} from "lucide-react";
import { Button } from "@/components/ui/button";
import { getStockStatus, getAlertRecommendation } from "@/lib/inventory";

const navigation = [
  { name: "Dashboard", icon: LayoutDashboard },
  { name: "Products", icon: Package },
  { name: "Inventory", icon: Warehouse },
  { name: "Alerts", icon: AlertTriangle },
  { name: "Suppliers", icon: Truck },
  { name: "Returns", icon: RotateCcw },
  { name: "Reports", icon: BarChart3 },
];

const startingProducts = [
  { id: "0062210000000", name: "Molto Twist", company: "Edita", category: "Snacks", productionDate: "2026-11-19", expirationDate: "2027-08-19", price: "25.00", sold: "0" },
  { id: "0062210000001", name: "Twinkies - Double Cream", company: "Edita", category: "Snacks", productionDate: "2026-11-19", expirationDate: "2027-09-19", price: "25.00", sold: "1" },
  { id: "6221000000011", name: "Big Chips - Cheese", company: "Big Chips", category: "Snacks", productionDate: "2026-11-19", expirationDate: "2027-11-19", price: "10.00", sold: "1" },
  { id: "6221000000012", name: "Big Chips - Cheese", company: "Big Chips", category: "Snacks", productionDate: "2026-11-19", expirationDate: "2027-11-19", price: "10.00", sold: "0" },
  { id: "6221000000013", name: "V-Cola - توت", company: "Benefit Company for Healthy Food and Beverage", category: "Soft Drinks", productionDate: "2026-11-19", expirationDate: "2027-06-19", price: "15.00", sold: "0" },
  { id: "6221000000014", name: "V-Cola - كولا", company: "Benefit Company for Healthy Food and Beverage", category: "Soft Drinks", productionDate: "2026-11-19", expirationDate: "2027-07-19", price: "14.50", sold: "0" }
];

const startingInventory = [
  { productId: "0062210000000", name: "Molto Twist", currentQuantity: 42, minimumQuantity: 12 },
  { productId: "0062210000001", name: "Twinkies - Double Cream", currentQuantity: 8, minimumQuantity: 10 },
  { productId: "6221000000011", name: "Big Chips - Cheese", currentQuantity: 0, minimumQuantity: 8 },
  { productId: "6221000000012", name: "Big Chips - Cheese", currentQuantity: 27, minimumQuantity: 8 },
  { productId: "6221000000013", name: "V-Cola - توت", currentQuantity: 6, minimumQuantity: 10 },
  { productId: "6221000000014", name: "V-Cola - كولا", currentQuantity: 6, minimumQuantity: 10 }
];

const startingAlerts: ShelfAlert[] = [
  { productName: "Big Chips - Cheese", type: "Critical", shelfQuantity: 0, warehouseQuantity: 18, minimumQuantity: 8 },
  { productName: "Twinkies - Double Cream", type: "Minor", shelfQuantity: 8, warehouseQuantity: 18, minimumQuantity: 10 },
  { productName: "V-Cola - توت", type: "Minor", shelfQuantity: 6, warehouseQuantity: 12, minimumQuantity: 8 },
  { productName: "V-Cola - كولا", type: "Minor", shelfQuantity: 6, warehouseQuantity: 12, minimumQuantity: 8 },
];

const startingSuppliers = [
  { id: "SU-201", name: "Edita", phone: "(555) 013-2401", email: "orders@edita.example", address: "14 Market Road" },
  { id: "SU-202", name: "Big Chips", phone: "(555) 013-2402", email: "hello@bigchips.example", address: "82 Mill Street" },
  { id: "SU-203", name: "Benefit Company for Healthy Food and Beverage", phone: "(555) 013-2403", email: "sales@benefit.example", address: "9 Warehouse Lane" },
];

const emptyProduct = { id: "", name: "", company: "", category: "", productionDate: "", expirationDate: "", price: "", sold: "0" };
const emptySupplier = { id: "", name: "", phone: "", email: "", address: "" };

type Product = typeof emptyProduct;
type InventoryItem = { productId: string; name: string; currentQuantity: number; minimumQuantity: number };
type ShelfAlert = { productName: string; type: "Critical" | "Minor"; shelfQuantity: number; warehouseQuantity: number; minimumQuantity: number };
type Supplier = typeof emptySupplier;
type StockHistoryEntry = { productId: string; name: string; quantity: number; reason: string; date: string };
type ReturnEntry = { productId: string; productName: string; quantity: number; reason: string; refund: number; restoreStock: boolean; date: string };
type ProductSet = Dispatch<SetStateAction<Product>>;
type SupplierSet = Dispatch<SetStateAction<Supplier>>;
type ReturnForm = Omit<ReturnEntry, "date" | "quantity" | "refund"> & { quantity: string; refund: string };

export function StorageApp() {
  const [section, setSection] = useState("Dashboard");
  const [products, setProducts] = useState<Product[]>(startingProducts);
  const [inventory, setInventory] = useState<InventoryItem[]>(startingInventory);
  const [alerts] = useState<ShelfAlert[]>(startingAlerts);
  const [suppliers, setSuppliers] = useState<Supplier[]>(startingSuppliers);
  const [returns, setReturns] = useState<ReturnEntry[]>([]);
  const [stockHistory, setStockHistory] = useState<StockHistoryEntry[]>([]);
  const [search, setSearch] = useState("");
  const [productForm, setProductForm] = useState(emptyProduct);
  const [editingProductId, setEditingProductId] = useState("");
  const [supplierForm, setSupplierForm] = useState(emptySupplier);
  const [editingSupplierId, setEditingSupplierId] = useState("");
  const [quantityDrafts, setQuantityDrafts] = useState<Record<string, string>>({});
  const [reasonDrafts, setReasonDrafts] = useState<Record<string, string>>({});
  const [returnForm, setReturnForm] = useState<ReturnForm>({ productId: "", productName: "", quantity: "1", reason: "", refund: "", restoreStock: true });

  const totalStock = inventory.reduce((sum, item) => sum + item.currentQuantity, 0);
  const lowStockCount = inventory.filter((item) => getStockStatus(item.currentQuantity, item.minimumQuantity) === "Low Stock").length;
  const outOfStockCount = inventory.filter((item) => item.currentQuantity === 0).length;
  const filteredProducts = products.filter((product) => `${product.name} ${product.id}`.toLowerCase().includes(search.toLowerCase()));

  function saveProduct(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (new Date(productForm.expirationDate) <= new Date(productForm.productionDate)) {
      window.alert("Expiration date must be after the production date.");
      return;
    }
    if (Number(productForm.price) < 0) {
      window.alert("Price cannot be negative.");
      return;
    }
    if (editingProductId) {
      setProducts(products.map((product) => product.id === editingProductId ? { ...productForm } : product));
    } else {
      if (products.some((product) => product.id.toLowerCase() === productForm.id.trim().toLowerCase())) {
        window.alert("That product ID is already in use.");
        return;
      }
      setProducts([{ ...productForm, id: productForm.id.trim() }, ...products]);
      setInventory([{ productId: productForm.id.trim(), name: productForm.name, currentQuantity: 0, minimumQuantity: 5 }, ...inventory]);
    }
    setProductForm(emptyProduct);
    setEditingProductId("");
  }

  function editProduct(product: Product) {
    setProductForm({ ...product });
    setEditingProductId(product.id);
    window.scrollTo({ top: 0, behavior: "smooth" });
  }

  function deleteProduct(product: Product) {
    if (!window.confirm(`Delete ${product.name}?`)) return;
    setProducts(products.filter((item) => item.id !== product.id));
    setInventory(inventory.filter((item) => item.productId !== product.id));
  }

  function recordStockChange(item: InventoryItem, newQuantity: number, reason: string) {
    if (!reason.trim()) {
      window.alert("Enter a reason for this stock change.");
      return;
    }
    if (!Number.isFinite(newQuantity) || newQuantity < 0) {
      window.alert("Stock quantity must be zero or more.");
      return;
    }
    setInventory(inventory.map((row) => row.productId === item.productId ? { ...row, currentQuantity: newQuantity } : row));
    setStockHistory([{ productId: item.productId, name: item.name, quantity: newQuantity, reason: reason.trim(), date: new Date().toLocaleDateString() }, ...stockHistory]);
    setReasonDrafts({ ...reasonDrafts, [item.productId]: "" });
  }

  function saveSupplier(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (editingSupplierId) {
      setSuppliers(suppliers.map((supplier) => supplier.id === editingSupplierId ? { ...supplierForm } : supplier));
    } else {
      if (suppliers.some((supplier) => supplier.id.toLowerCase() === supplierForm.id.trim().toLowerCase())) {
        window.alert("That supplier ID is already in use.");
        return;
      }
      setSuppliers([{ ...supplierForm, id: supplierForm.id.trim() }, ...suppliers]);
    }
    setSupplierForm(emptySupplier);
    setEditingSupplierId("");
  }

  function saveReturn(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const quantity = Number(returnForm.quantity);
    if (!returnForm.productId || !returnForm.reason.trim() || quantity <= 0) return;
    setReturns([{ ...returnForm, quantity, refund: Number(returnForm.refund || 0), date: new Date().toLocaleDateString() }, ...returns]);
    if (returnForm.restoreStock) {
      const row = inventory.find((item) => item.productId === returnForm.productId);
      if (row) recordStockChange(row, row.currentQuantity + quantity, `Customer return: ${returnForm.reason}`);
    }
    setReturnForm({ productId: "", productName: "", quantity: "1", reason: "", refund: "", restoreStock: true });
  }

  return (
    <div className="min-h-screen bg-background text-foreground md:flex">
      <aside className="flex w-full shrink-0 flex-col bg-sidebar text-sidebar-foreground md:sticky md:top-0 md:h-screen md:w-60">
        <div className="flex items-center gap-3 px-5 py-5">
          <span className="flex size-10 items-center justify-center rounded-lg bg-sidebar-primary text-sidebar-primary-foreground"><Store size={21} /></span>
          <div><p className="font-semibold">Storage</p><p className="text-xs text-sidebar-foreground/65">Market operations</p></div>
        </div>
        <p className="hidden px-5 pb-2 pt-5 text-[11px] font-semibold uppercase tracking-wider text-sidebar-foreground/55 md:block">Workspace</p>
        <nav aria-label="Main navigation" className="flex gap-1 overflow-x-auto px-3 pb-3 md:flex-1 md:flex-col md:overflow-x-visible">
          {navigation.map(({ name, icon: Icon }) => (
            <button key={name} type="button" onClick={() => setSection(name)} aria-current={section === name ? "page" : undefined} className={`flex shrink-0 items-center gap-3 rounded-md px-3 py-2.5 text-left text-sm transition-colors ${section === name ? "bg-sidebar-accent text-sidebar-accent-foreground" : "text-sidebar-foreground/75 hover:bg-sidebar-accent/70 hover:text-sidebar-foreground"}`}>
              <Icon size={17} strokeWidth={1.8} /><span>{name}</span>
              {name === "Alerts" && <span className="ml-auto hidden min-w-5 rounded-full bg-destructive px-1.5 text-center text-[11px] text-destructive-foreground md:inline-block">{alerts.length}</span>}
            </button>
          ))}
        </nav>
        <div className="hidden border-t border-sidebar-border px-5 py-4 md:block">
          <p className="text-xs text-sidebar-foreground/60">Storage management</p>
          
        </div>
      </aside>

      <main className="min-w-0 flex-1">
        <header className="flex min-h-16 items-center justify-between border-b border-border bg-card px-5 md:px-8">
          <div><p className="text-xs text-muted-foreground">Market operations / {section}</p><h1 className="mt-0.5 text-xl font-semibold">{section}</h1></div>
          <div className="hidden items-center gap-2 text-sm text-muted-foreground sm:flex"><span className="size-2 rounded-full bg-primary" />Inventory workspace</div>
        </header>
        <div className="mx-auto max-w-360 space-y-6 px-4 py-6 md:px-8 md:py-8">
          {section === "Dashboard" && <Dashboard products={products} inventory={inventory} alerts={alerts} totalStock={totalStock} lowStockCount={lowStockCount} outOfStockCount={outOfStockCount} onNavigate={setSection} />}
          {section === "Products" && <ProductsSection products={filteredProducts} search={search} setSearch={setSearch} productForm={productForm} setProductForm={setProductForm} editingProductId={editingProductId} onSave={saveProduct} onEdit={editProduct} onDelete={deleteProduct} onCancel={() => { setProductForm(emptyProduct); setEditingProductId(""); }} />}
          {section === "Inventory" && <InventorySection inventory={inventory} quantityDrafts={quantityDrafts} setQuantityDrafts={setQuantityDrafts} reasonDrafts={reasonDrafts} setReasonDrafts={setReasonDrafts} onChange={recordStockChange} history={stockHistory} />}
          {section === "Alerts" && <AlertsSection alerts={alerts} />}
          {section === "Suppliers" && <SuppliersSection suppliers={suppliers} form={supplierForm} setForm={setSupplierForm} editingId={editingSupplierId} setEditingId={setEditingSupplierId} onSave={saveSupplier} onDelete={(supplier) => { if (window.confirm(`Delete ${supplier.name}?`)) setSuppliers(suppliers.filter((item) => item.id !== supplier.id)); }} />}
          {section === "Returns" && <ReturnsSection products={products} inventory={inventory} form={returnForm} setForm={setReturnForm} onSave={saveReturn} returns={returns} />}
          {section === "Reports" && <ReportsSection products={products} inventory={inventory} history={stockHistory} />}
        </div>
      </main>
    </div>
  );
}

function Dashboard({ products, inventory, alerts, totalStock, lowStockCount, outOfStockCount, onNavigate }: { products: Product[]; inventory: InventoryItem[]; alerts: ShelfAlert[]; totalStock: number; lowStockCount: number; outOfStockCount: number; onNavigate: (section: string) => void }) {
  const metrics = [
    { label: "Total products", value: products.length, icon: Package, note: "Products in catalog" },
    { label: "Total stock", value: totalStock.toLocaleString(), icon: Boxes, note: "Units on hand" },
    { label: "Low stock", value: lowStockCount, icon: Activity, note: "Below minimum level", warning: true },
    { label: "Out of stock", value: outOfStockCount, icon: AlertTriangle, note: "Needs replenishment", critical: true },
  ];
  return <>
    <div className="flex flex-wrap items-end justify-between gap-3"><div><p className="text-sm text-muted-foreground">A quick look at today’s stock</p><h2 className="mt-1 text-2xl font-semibold">Store overview</h2></div><Button onClick={() => onNavigate("Products")}><Plus />Add product</Button></div>
    <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">{metrics.map(({ label, value, icon: Icon, note, warning, critical }) => <div key={label} className="rounded-lg border border-border bg-card p-5"><div className="flex items-center justify-between"><span className="text-sm text-muted-foreground">{label}</span><span className={`flex size-9 items-center justify-center rounded-md ${critical ? "bg-destructive/10 text-destructive" : warning ? "bg-warning/15 text-warning-foreground" : "bg-primary/10 text-primary"}`}><Icon size={18} /></span></div><p className="mt-4 text-3xl font-semibold tabular-nums">{value}</p><p className="mt-1 text-xs text-muted-foreground">{note}</p></div>)}</div>
    <div className="grid gap-6 xl:grid-cols-[minmax(0,1.6fr)_minmax(280px,0.8fr)]">
      <section className="min-w-0"><SectionHeading title="Recently added products" action="View products" onAction={() => onNavigate("Products")} /><div className="overflow-x-auto rounded-lg border border-border"><table className="data-table"><thead><tr><th>Product</th><th>Category</th><th>Company</th><th>Price</th></tr></thead><tbody>{products.slice(0, 5).map((product) => <tr key={product.id}><td><p className="font-medium">{product.name}</p><p className="text-xs text-muted-foreground">{product.id}</p></td><td>{product.category}</td><td>{product.company}</td><td>${Number(product.price).toFixed(2)}</td></tr>)}</tbody></table></div></section>
      <section><SectionHeading title="Recent alerts" action="All alerts" onAction={() => onNavigate("Alerts")} /><div className="divide-y divide-border rounded-lg border border-border bg-card">{alerts.slice(0, 4).map((alert) => <div key={alert.productName} className="flex gap-3 p-4"><span className={`mt-0.5 flex size-8 shrink-0 items-center justify-center rounded-md ${alert.type === "Critical" ? "bg-destructive/10 text-destructive" : "bg-warning/15 text-warning-foreground"}`}><AlertTriangle size={16} /></span><div className="min-w-0"><p className="text-sm font-medium">{alert.productName}</p><p className="mt-1 text-xs text-muted-foreground">{alert.type} · shelf quantity {alert.shelfQuantity}</p></div></div>)}{alerts.length === 0 && <p className="p-4 text-sm text-muted-foreground">No active alerts.</p>}</div></section>
    </div>
  </>;
}

function ProductsSection({ products, search, setSearch, productForm, setProductForm, editingProductId, onSave, onEdit, onDelete, onCancel }: { products: Product[]; search: string; setSearch: (value: string) => void; productForm: Product; setProductForm: ProductSet; editingProductId: string; onSave: (event: FormEvent<HTMLFormElement>) => void; onEdit: (product: Product) => void; onDelete: (product: Product) => void; onCancel: () => void }) {
  function update(field: keyof Product, value: string) { setProductForm({ ...productForm, [field]: value }); }
  return <>
    <SectionHeading title={editingProductId ? "Edit product" : "Add a product"} subtitle="Keep product details and dates up to date." />
    <form onSubmit={onSave} className="rounded-lg border border-border bg-card p-5">
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <FormField label="Product ID"><input required disabled={Boolean(editingProductId)} value={productForm.id} onChange={(event) => update("id", event.target.value)} placeholder="e.g. PR-1006" /></FormField>
        <FormField label="Name"><input required value={productForm.name} onChange={(event) => update("name", event.target.value)} placeholder="Product name" /></FormField>
        <FormField label="Company"><input required value={productForm.company} onChange={(event) => update("company", event.target.value)} placeholder="Company" /></FormField>
        <FormField label="Category"><input required value={productForm.category} onChange={(event) => update("category", event.target.value)} placeholder="Category" /></FormField>
        <FormField label="Production date"><input required type="date" value={productForm.productionDate} onChange={(event) => update("productionDate", event.target.value)} /></FormField>
        <FormField label="Expiration date"><input required type="date" value={productForm.expirationDate} onChange={(event) => update("expirationDate", event.target.value)} /></FormField>
        <FormField label="Price"><input required min="0" step="0.01" type="number" value={productForm.price} onChange={(event) => update("price", event.target.value)} placeholder="0.00" /></FormField>
        <FormField label="Sold"><select value={productForm.sold} onChange={(event) => update("sold", event.target.value)}><option value="0">No</option><option value="1">Yes</option></select></FormField>
      </div>
      <div className="mt-5 flex flex-wrap gap-2"><Button type="submit">{editingProductId ? "Save changes" : <><Plus />Add product</>}</Button>{editingProductId && <Button type="button" variant="outline" onClick={onCancel}>Cancel</Button>}</div>
    </form>
    <section><div className="mb-3 flex flex-wrap items-end justify-between gap-3"><div><h2 className="text-lg font-semibold">Product list</h2><p className="text-sm text-muted-foreground">{products.length} products</p></div><label className="relative block w-full sm:w-72"><Search size={16} className="absolute left-3 top-1/2 -translate-y-1/2 text-muted-foreground" /><input aria-label="Search products" className="pl-9" placeholder="Search name or ID" value={search} onChange={(event) => setSearch(event.target.value)} /></label></div>
      <div className="overflow-x-auto rounded-lg border border-border"><table className="data-table min-w-262.5"><thead><tr><th>Product ID</th><th>Name</th><th>Company</th><th>Category</th><th>Production date</th><th>Expiration date</th><th>Price</th><th>Sold</th><th>Actions</th></tr></thead><tbody>{products.map((product) => <tr key={product.id}><td className="font-medium">{product.id}</td><td>{product.name}</td><td>{product.company}</td><td>{product.category}</td><td>{product.productionDate}</td><td>{product.expirationDate}</td><td>${Number(product.price).toFixed(2)}</td><td><StatusPill tone={product.sold === "1" ? "positive" : "neutral"}>{product.sold === "1" ? "Yes" : "No"}</StatusPill></td><td><div className="flex gap-1"><Button variant="ghost" size="icon" aria-label={`Edit ${product.name}`} title="Edit product" onClick={() => onEdit(product)}><Pencil /></Button><Button variant="ghost" size="icon" aria-label={`Delete ${product.name}`} title="Delete product" onClick={() => onDelete(product)}><Trash2 /></Button></div></td></tr>)}</tbody></table>{products.length === 0 && <p className="p-6 text-center text-sm text-muted-foreground">No products match your search.</p>}</div>
    </section>
  </>;
}

function InventorySection({ inventory, quantityDrafts, setQuantityDrafts, reasonDrafts, setReasonDrafts, onChange, history }: { inventory: InventoryItem[]; quantityDrafts: Record<string, string>; setQuantityDrafts: Dispatch<SetStateAction<Record<string, string>>>; reasonDrafts: Record<string, string>; setReasonDrafts: Dispatch<SetStateAction<Record<string, string>>>; onChange: (item: InventoryItem, newQuantity: number, reason: string) => void; history: StockHistoryEntry[] }) {
  return <>
    <SectionHeading title="Inventory" subtitle="Update on-hand quantities and record why stock changed." />
    <div className="overflow-x-auto rounded-lg border border-border"><table className="data-table min-w-225"><thead><tr><th>Product ID</th><th>Product name</th><th>Current quantity</th><th>Minimum</th><th>Status</th><th>Reason for change</th><th>Actions</th></tr></thead><tbody>{inventory.map((item) => {
      const quantity = quantityDrafts[item.productId] ?? String(item.currentQuantity);
      const reason = reasonDrafts[item.productId] ?? "";
      const status = getStockStatus(item.currentQuantity, item.minimumQuantity);
      return <tr key={item.productId}><td className="font-medium">{item.productId}</td><td>{item.name}</td><td><input aria-label={`${item.name} quantity`} className="w-24" min="0" type="number" value={quantity} onChange={(event) => setQuantityDrafts({ ...quantityDrafts, [item.productId]: event.target.value })} /></td><td>{item.minimumQuantity}</td><td><StockPill status={status} /></td><td><input aria-label={`${item.name} stock change reason`} className="min-w-44" placeholder="Reason" value={reason} onChange={(event) => setReasonDrafts({ ...reasonDrafts, [item.productId]: event.target.value })} /></td><td><div className="flex gap-1"><Button size="sm" variant="outline" title="Increase by one" aria-label={`Increase ${item.name} by one`} onClick={() => onChange(item, item.currentQuantity + 1, reason || "Stock received")}><ArrowDownToLine />+1</Button><Button size="sm" variant="outline" title="Decrease by one" aria-label={`Decrease ${item.name} by one`} onClick={() => onChange(item, Math.max(0, item.currentQuantity - 1), reason || "Stock removed")}><ArrowUpFromLine />−1</Button><Button size="sm" onClick={() => onChange(item, Number(quantity), reason)}>Update</Button></div></td></tr>;
    })}</tbody></table></div>
    <section><SectionHeading title="Stock history" subtitle="Recent stock changes and their recorded reasons." /><div className="overflow-x-auto rounded-lg border border-border"><table className="data-table"><thead><tr><th>Date</th><th>Product</th><th>Updated quantity</th><th>Reason</th></tr></thead><tbody>{history.slice(0, 20).map((entry, index) => <tr key={`${entry.productId}-${index}`}><td>{entry.date}</td><td>{entry.name}</td><td>{entry.quantity}</td><td>{entry.reason}</td></tr>)}</tbody></table>{history.length === 0 && <p className="p-5 text-sm text-muted-foreground">Stock changes will appear here.</p>}</div></section>
  </>;
}

function AlertsSection({ alerts }: { alerts: ShelfAlert[] }) {
  return <><SectionHeading title="Shelf alerts" subtitle="Sample alerts while shelf detection is not yet connected." /><div className="grid gap-3 lg:grid-cols-2">{alerts.map((alert) => <article key={alert.productName} className={`rounded-lg border bg-card p-5 ${alert.type === "Critical" ? "border-destructive/35" : "border-warning/40"}`}><div className="flex items-start justify-between gap-3"><div><p className="text-lg font-semibold">{alert.productName}</p><p className="mt-1 text-sm text-muted-foreground">Shelf quantity {alert.shelfQuantity} · Warehouse quantity {alert.warehouseQuantity}</p></div><StatusPill tone={alert.type === "Critical" ? "critical" : "warning"}>{alert.type} alert</StatusPill></div><div className="mt-4 grid grid-cols-2 gap-3 border-y border-border py-3 text-sm"><div><p className="text-muted-foreground">Minimum shelf level</p><p className="mt-1 font-medium">{alert.minimumQuantity} units</p></div><div><p className="text-muted-foreground">Current shelf level</p><p className="mt-1 font-medium">{alert.shelfQuantity} units</p></div></div><p className="mt-3 text-sm"><span className="font-medium">Recommended action: </span>{getAlertRecommendation(alert)}</p></article>)}</div>{alerts.length === 0 && <p className="rounded-lg border border-border p-6 text-sm text-muted-foreground">No active alerts.</p>}</>;
}

function SuppliersSection({ suppliers, form, setForm, editingId, setEditingId, onSave, onDelete }: { suppliers: Supplier[]; form: Supplier; setForm: SupplierSet; editingId: string; setEditingId: (id: string) => void; onSave: (event: FormEvent<HTMLFormElement>) => void; onDelete: (supplier: Supplier) => void }) {
  function update(field: keyof Supplier, value: string) { setForm({ ...form, [field]: value }); }
  function edit(supplier: Supplier) { setForm({ ...supplier }); setEditingId(supplier.id); }
  function cancel() { setForm(emptySupplier); setEditingId(""); }
  return <><SectionHeading title="Suppliers" subtitle="Manage supplier contact information." /><form onSubmit={onSave} className="rounded-lg border border-border bg-card p-5"><div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-5"><FormField label="Supplier ID"><input required disabled={Boolean(editingId)} value={form.id} onChange={(event) => update("id", event.target.value)} placeholder="e.g. SU-204" /></FormField><FormField label="Supplier name"><input required value={form.name} onChange={(event) => update("name", event.target.value)} placeholder="Name" /></FormField><FormField label="Phone number"><input required value={form.phone} onChange={(event) => update("phone", event.target.value)} placeholder="Phone" /></FormField><FormField label="Email"><input required type="email" value={form.email} onChange={(event) => update("email", event.target.value)} placeholder="name@example.com" /></FormField><FormField label="Address"><input required value={form.address} onChange={(event) => update("address", event.target.value)} placeholder="Address" /></FormField></div><div className="mt-4 flex gap-2"><Button type="submit">{editingId ? "Save changes" : <><Plus />Add supplier</>}</Button>{editingId && <Button type="button" variant="outline" onClick={cancel}>Cancel</Button>}</div></form><div className="overflow-x-auto rounded-lg border border-border"><table className="data-table"><thead><tr><th>Supplier ID</th><th>Supplier name</th><th>Phone number</th><th>Email</th><th>Address</th><th>Actions</th></tr></thead><tbody>{suppliers.map((supplier) => <tr key={supplier.id}><td className="font-medium">{supplier.id}</td><td>{supplier.name}</td><td>{supplier.phone}</td><td>{supplier.email}</td><td>{supplier.address}</td><td><div className="flex gap-1"><Button variant="ghost" size="icon" aria-label={`Edit ${supplier.name}`} onClick={() => edit(supplier)}><Pencil /></Button><Button variant="ghost" size="icon" aria-label={`Delete ${supplier.name}`} onClick={() => onDelete(supplier)}><Trash2 /></Button></div></td></tr>)}</tbody></table></div></>;
}

function ReturnsSection({ products, inventory, form, setForm, onSave, returns }: { products: Product[]; inventory: InventoryItem[]; form: ReturnForm; setForm: Dispatch<SetStateAction<ReturnForm>>; onSave: (event: FormEvent<HTMLFormElement>) => void; returns: ReturnEntry[] }) {
  function chooseProduct(productId: string) { const product = products.find((item) => item.id === productId); setForm({ ...form, productId, productName: product?.name || "" }); }
  return <><SectionHeading title="Returns" subtitle="Record returned products and choose whether to restore stock." /><form onSubmit={onSave} className="rounded-lg border border-border bg-card p-5"><div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3"><FormField label="Product ID"><select required value={form.productId} onChange={(event) => chooseProduct(event.target.value)}><option value="">Select a product</option>{products.map((product) => <option key={product.id} value={product.id}>{product.id} — {product.name}</option>)}</select></FormField><FormField label="Product name"><input readOnly value={form.productName} placeholder="Selected product" /></FormField><FormField label="Returned quantity"><input required min="1" type="number" value={form.quantity} onChange={(event) => setForm({ ...form, quantity: event.target.value })} /></FormField><FormField label="Return reason"><input required value={form.reason} onChange={(event) => setForm({ ...form, reason: event.target.value })} placeholder="Reason for return" /></FormField><FormField label="Refund amount"><input min="0" step="0.01" type="number" value={form.refund} onChange={(event) => setForm({ ...form, refund: event.target.value })} placeholder="0.00" /></FormField><label className="flex items-center gap-2 self-end pb-2 text-sm"><input className="size-4 accent-primary" type="checkbox" checked={form.restoreStock} onChange={(event) => setForm({ ...form, restoreStock: event.target.checked })} />Restore stock</label></div><div className="mt-4"><Button type="submit"><RotateCcw />Process return</Button></div></form><section><SectionHeading title="Previous returns" /><div className="overflow-x-auto rounded-lg border border-border"><table className="data-table"><thead><tr><th>Date</th><th>Product ID</th><th>Product name</th><th>Quantity</th><th>Reason</th><th>Refund</th><th>Stock restored</th></tr></thead><tbody>{returns.map((entry, index) => <tr key={`${entry.productId}-${index}`}><td>{entry.date}</td><td>{entry.productId}</td><td>{entry.productName}</td><td>{entry.quantity}</td><td>{entry.reason}</td><td>${Number(entry.refund).toFixed(2)}</td><td>{entry.restoreStock ? "Yes" : "No"}</td></tr>)}</tbody></table>{returns.length === 0 && <p className="p-5 text-sm text-muted-foreground">Processed returns will appear here.</p>}</div></section><p className="text-xs text-muted-foreground">Current inventory counts: {inventory.map((item) => `${item.name} ${item.currentQuantity}`).join(" · ")}</p></>;
}

function ReportsSection({ products, inventory, history }: { products: Product[]; inventory: InventoryItem[]; history: StockHistoryEntry[] }) {
  const lowStock = inventory.filter((item) => getStockStatus(item.currentQuantity, item.minimumQuantity) === "Low Stock");
  const outOfStock = inventory.filter((item) => item.currentQuantity === 0);
  const topSellers = [{ name: "Molto Twist", units: 42 }, { name: "Twinkies - Double Cream", units: 36 }, { name: "V-Cola - توت", units: 31 }];
  const slowMovers = [{ name: "Big Chips - Cheese", units: 3 }, { name: "V-Cola - كولا", units: 5 }];
  return <><SectionHeading title="Reports" subtitle="Stock health and sample movement figures for this prototype." /><section><h2 className="mb-3 text-lg font-semibold">Current stock levels</h2><div className="overflow-x-auto rounded-lg border border-border"><table className="data-table"><thead><tr><th>Product ID</th><th>Product</th><th>Quantity</th><th>Minimum</th><th>Status</th></tr></thead><tbody>{inventory.map((item) => <tr key={item.productId}><td>{item.productId}</td><td>{item.name}</td><td className="font-semibold tabular-nums">{item.currentQuantity}</td><td>{item.minimumQuantity}</td><td><StockPill status={getStockStatus(item.currentQuantity, item.minimumQuantity)} /></td></tr>)}</tbody></table></div></section><div className="grid gap-6 lg:grid-cols-2"><ReportList title="Low-stock products" items={lowStock.map((item) => `${item.name} · ${item.currentQuantity} on hand`)} empty="No products below minimum." /><ReportList title="Out-of-stock products" items={outOfStock.map((item) => item.name)} empty="No products are out of stock." /><ReportList title="Top-selling products · sample" items={topSellers.map((item) => `${item.name} · ${item.units} units`)} /><ReportList title="Slow-moving products · sample" items={slowMovers.map((item) => `${item.name} · ${item.units} units`)} /></div><section><SectionHeading title="Restock history" /><div className="overflow-x-auto rounded-lg border border-border"><table className="data-table"><thead><tr><th>Date</th><th>Product</th><th>Quantity after change</th><th>Reason</th></tr></thead><tbody>{history.map((entry, index) => <tr key={`${entry.productId}-${index}`}><td>{entry.date}</td><td>{entry.name}</td><td>{entry.quantity}</td><td>{entry.reason}</td></tr>)}</tbody></table>{history.length === 0 && <p className="p-5 text-sm text-muted-foreground">Stock updates will appear here.</p>}</div></section><p className="text-xs text-muted-foreground">Sales figures are sample data. Product records: {products.length}.</p></>;
}

function ReportList({ title, items, empty = "No sample entries." }: { title: string; items: string[]; empty?: string }) {
  return <section><h2 className="mb-3 text-lg font-semibold">{title}</h2><div className="divide-y divide-border rounded-lg border border-border bg-card">{items.length ? items.map((item) => <div key={item} className="flex items-center gap-3 px-4 py-3 text-sm"><span className="size-2 rounded-full bg-primary" />{item}</div>) : <p className="p-4 text-sm text-muted-foreground">{empty}</p>}</div></section>;
}

function SectionHeading({ title, subtitle, action, onAction }: { title: string; subtitle?: string; action?: string; onAction?: () => void }) {
  return <div className="mb-3 flex flex-wrap items-end justify-between gap-3"><div><h2 className="text-lg font-semibold">{title}</h2>{subtitle && <p className="mt-1 text-sm text-muted-foreground">{subtitle}</p>}</div>{action && <Button variant="outline" size="sm" onClick={onAction}>{action}</Button>}</div>;
}

function FormField({ label, children }: { label: string; children: React.ReactNode }) {
  return <label className="block space-y-1.5 text-sm font-medium">{label}{children}</label>;
}

function StatusPill({ children, tone = "neutral" }: { children: React.ReactNode; tone?: "positive" | "critical" | "warning" | "neutral" }) {
  const tones = { positive: "bg-primary/10 text-primary", critical: "bg-destructive/10 text-destructive", warning: "bg-warning/15 text-warning-foreground", neutral: "bg-muted text-muted-foreground" };
  return <span className={`inline-flex whitespace-nowrap rounded-full px-2.5 py-1 text-xs font-medium ${tones[tone]}`}>{children}</span>;
}

function StockPill({ status }: { status: "In Stock" | "Low Stock" | "Out of Stock" }) {
  return <StatusPill tone={status === "Out of Stock" ? "critical" : status === "Low Stock" ? "warning" : "positive"}>{status}</StatusPill>;
}
