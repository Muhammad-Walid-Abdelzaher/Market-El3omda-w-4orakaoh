import { beforeEach, describe, expect, it } from "vitest";
import React from "react";
import { renderToString } from "react-dom/server";
import { resetMockPosData } from "../api/mockPosData";
import {
  createSale,
  fetchProductByBarcode,
  fetchSaleById,
} from "../api/posApi";
import CashierPage from "./CashierPage";
import CameraScannerModal from "./CameraScannerModal";
import ReceiptModal from "./ReceiptModal";
import {
  calculateSubtotal,
  calculateTotal,
  calculateTotalItems,
  formatCurrency,
} from "./posUtils";

describe("POS utility calculations", () => {
  it("calculates subtotals, total items, and total amount accurately", () => {
    const cart = [
      { productId: 1, unitPrice: 10.0, quantity: 2 },
      { productId: 3, unitPrice: 14.5, quantity: 1 },
    ];

    expect(calculateSubtotal(10.0, 2)).toBe(20.0);
    expect(calculateSubtotal(14.5, 1)).toBe(14.5);
    expect(calculateTotalItems(cart)).toBe(3);
    expect(calculateTotal(cart)).toBe(34.5);
    expect(formatCurrency(34.5)).toBe("34.50 EGP");
  });
});

describe("POS API mock workflow and database constraints", () => {
  beforeEach(() => {
    resetMockPosData();
  });

  it("looks up active, inactive, out-of-stock, and unknown barcodes", async () => {
    const chips = await fetchProductByBarcode("6221000000011");
    expect(chips.name).toBe("Big Chips - Cheese");
    expect(chips.isActive).toBe(true);
    expect(chips.quantityInStock).toBe(48);

    const inactive = await fetchProductByBarcode("6221000000088");
    expect(inactive.isActive).toBe(false);

    const outOfStock = await fetchProductByBarcode("0062210000000");
    expect(outOfStock.quantityInStock).toBe(0);

    await expect(fetchProductByBarcode("9999999999999")).rejects.toThrow(
      /No product found/i
    );
  });

  it("completes a CASH sale, deducts stock, and returns receipt data", async () => {
    const created = await createSale({
      source: "POS",
      payment_method: "CASH",
      cash_received: 50,
      cashier_name: "Cashier 1",
      items: [
        { product_id: 1, quantity: 2 },
        { product_id: 3, quantity: 1 },
      ],
    });

    expect(created.id).toBe(2);
    expect(created.total_amount).toBe(34.5);
    expect(created.source).toBe("POS");
    expect(created.payment_method).toBe("CASH");

    const receipt = await fetchSaleById(created.id);
    expect(receipt.items).toHaveLength(2);
    expect(receipt.cashReceived).toBe(50);
    expect(receipt.changeAmount).toBe(15.5);

    // Stock was deducted from 48 -> 46 and 7 -> 6
    const chipsAfter = await fetchProductByBarcode("6221000000011");
    const colaAfter = await fetchProductByBarcode("6221000000014");
    expect(chipsAfter.quantityInStock).toBe(46);
    expect(colaAfter.quantityInStock).toBe(6);
  });

  it("rejects overselling, inactive products, empty carts, and insufficient cash without deducting stock", async () => {
    await expect(
      createSale({ source: "POS", payment_method: "CASH", cash_received: 0, items: [] })
    ).rejects.toThrow(/empty/i);

    await expect(
      createSale({
        source: "POS",
        payment_method: "CASH",
        cash_received: 100,
        items: [{ product_id: 7, quantity: 1 }],
      })
    ).rejects.toThrow(/inactive/i);

    await expect(
      createSale({
        source: "POS",
        payment_method: "CASH",
        cash_received: 500,
        items: [{ product_id: 3, quantity: 8 }],
      })
    ).rejects.toThrow(/Insufficient stock/i);

    await expect(
      createSale({
        source: "POS",
        payment_method: "CASH",
        cash_received: 10,
        items: [{ product_id: 1, quantity: 2 }],
      })
    ).rejects.toThrow(/less than the total/i);

    // Ensure stock remained intact after rejected sales
    const chips = await fetchProductByBarcode("6221000000011");
    const cola = await fetchProductByBarcode("6221000000014");
    expect(chips.quantityInStock).toBe(48);
    expect(cola.quantityInStock).toBe(7);
  });
});

describe("POS components SSR rendering", () => {
  it("renders CashierPage sections and controls", () => {
    const html = renderToString(<CashierPage />);
    expect(html).toContain("Market El3omda w 4orakaoh");
    expect(html).toContain("Cashier / POS");
    expect(html).toContain("Scan Product Barcode");
    expect(html).toContain("Scan Item");
    expect(html).toContain("Shopping Cart");
    expect(html).toContain("Order Summary");
    expect(html).toContain("Complete Sale");
  });

  it("renders ReceiptModal with sale details and actions", () => {
    const html = renderToString(
      <ReceiptModal
        receipt={{
          id: 2,
          saleDate: "2026-12-11T18:30:00.000Z",
          totalAmount: 34.5,
          paymentMethod: "CASH",
          cashReceived: 50,
          changeAmount: 15.5,
          items: [
            {
              id: 201,
              productId: 1,
              productName: "Big Chips - Cheese",
              quantity: 2,
              unitPrice: 10.0,
              subtotal: 20.0,
            },
          ],
        }}
        onNewSale={() => {}}
      />
    );
    expect(html).toContain("Market El3omda w 4orakaoh");
    expect(html).toContain("#2");
    expect(html).toContain("Big Chips - Cheese");
    expect(html).toContain("50.00 EGP");
    expect(html).toContain("15.50 EGP");
    expect(html).toContain("Print Receipt");
    expect(html).toContain("New Sale");
  });

  it("renders CameraScannerModal when open and nothing when closed", () => {
    const closedHtml = renderToString(
      <CameraScannerModal
        isOpen={false}
        onClose={() => {}}
        onBarcodeDetected={() => {}}
      />
    );
    expect(closedHtml).toBe("");

    const openHtml = renderToString(
      <CameraScannerModal
        isOpen={true}
        onClose={() => {}}
        onBarcodeDetected={() => {}}
      />
    );
    expect(openHtml).toContain("Front Camera Barcode Scanner");
    expect(openHtml).toContain("Cancel");
  });
});
