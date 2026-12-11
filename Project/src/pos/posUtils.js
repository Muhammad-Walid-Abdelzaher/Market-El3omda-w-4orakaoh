// Simple calculation and formatting helpers for the Cashier / POS page

export function roundMoney(value) {
  return Math.round((Number(value) + Number.EPSILON) * 100) / 100;
}

// Subtotal = Unit Price * Quantity
export function calculateSubtotal(unitPrice, quantity) {
  return roundMoney(Number(unitPrice) * Number(quantity));
}

// Total Amount = Sum of All Product Subtotals
export function calculateTotal(cartItems) {
  const sum = cartItems.reduce(
    (total, item) => total + calculateSubtotal(item.unitPrice, item.quantity),
    0
  );
  return roundMoney(sum);
}

// Total number of units across all cart rows
export function calculateTotalItems(cartItems) {
  return cartItems.reduce((count, item) => count + Number(item.quantity), 0);
}

export function formatCurrency(amount) {
  return `${Number(amount || 0).toFixed(2)} EGP`;
}

export function formatDateTime(dateInput) {
  const date = dateInput instanceof Date ? dateInput : new Date(dateInput);
  if (Number.isNaN(date.getTime())) {
    return "";
  }
  return date.toLocaleString("en-GB", {
    year: "numeric",
    month: "short",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
  });
}
