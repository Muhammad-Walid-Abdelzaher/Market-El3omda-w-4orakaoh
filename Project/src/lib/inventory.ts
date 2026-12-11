export type StockStatus = "In Stock" | "Low Stock" | "Out of Stock";

export type ShelfAlert = {
  shelfQuantity: number;
  warehouseQuantity: number;
  minimumQuantity: number;
};

export function getStockStatus(quantity: number, minimumQuantity: number): StockStatus {
  if (quantity <= 0) return "Out of Stock";
  if (quantity < minimumQuantity) return "Low Stock";
  return "In Stock";
}

export function getAlertRecommendation(alert: ShelfAlert): string {
  if (alert.shelfQuantity === 0 && alert.warehouseQuantity > 0) {
    return "Restock the shelf from the warehouse.";
  }
  if (alert.shelfQuantity === 0 && alert.warehouseQuantity === 0) {
    return "Order more stock.";
  }
  if (alert.shelfQuantity < alert.minimumQuantity) {
    return "Replenish the shelf.";
  }
  return "No action needed.";
}