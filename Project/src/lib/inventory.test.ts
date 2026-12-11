import { describe, expect, it } from "vitest";
import { getAlertRecommendation, getStockStatus } from "./inventory";

describe("inventory rules", () => {
  it("marks zero stock as out of stock", () => {
    expect(getStockStatus(0, 10)).toBe("Out of Stock");
  });

  it("marks quantities below the minimum as low stock", () => {
    expect(getStockStatus(9, 10)).toBe("Low Stock");
  });

  it("marks quantities at the minimum as in stock", () => {
    expect(getStockStatus(10, 10)).toBe("In Stock");
  });

  it("recommends moving available warehouse stock to an empty shelf", () => {
    expect(getAlertRecommendation({ shelfQuantity: 0, warehouseQuantity: 3, minimumQuantity: 5 })).toBe("Restock the shelf from the warehouse.");
  });

  it("recommends an order when shelf and warehouse are empty", () => {
    expect(getAlertRecommendation({ shelfQuantity: 0, warehouseQuantity: 0, minimumQuantity: 5 })).toBe("Order more stock.");
  });

  it("recommends replenishing a below-minimum shelf", () => {
    expect(getAlertRecommendation({ shelfQuantity: 2, warehouseQuantity: 3, minimumQuantity: 5 })).toBe("Replenish the shelf.");
  });
});