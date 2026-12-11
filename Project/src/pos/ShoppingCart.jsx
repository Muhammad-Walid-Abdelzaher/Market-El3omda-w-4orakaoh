import { useState } from "react";
import { calculateSubtotal, formatCurrency } from "./posUtils";

// Shopping cart table with quantity controls, subtotal calculation, remove, and clear cart
export default function ShoppingCart({
  items,
  onUpdateQuantity,
  onRemoveItem,
  onClearCart,
  onValidationError,
}) {
  // Store temporary text while the cashier types a quantity manually
  const [quantityDrafts, setQuantityDrafts] = useState({});

  function handleManualQuantityChange(item, rawValue) {
    setQuantityDrafts({ ...quantityDrafts, [item.productId]: rawValue });

    // Let the cashier clear the field temporarily before typing a new number
    if (rawValue.trim() === "") {
      return;
    }

    const parsed = Number(rawValue);
    if (!Number.isInteger(parsed) || parsed <= 0) {
      onValidationError("Quantity must be a positive integer (1 or more).");
      return;
    }

    onUpdateQuantity(item.productId, parsed);
  }

  function handleQuantityBlur(item) {
    const draft = quantityDrafts[item.productId];
    if (draft !== undefined) {
      const nextDrafts = { ...quantityDrafts };
      delete nextDrafts[item.productId];
      setQuantityDrafts(nextDrafts);

      if (draft.trim() === "") {
        onValidationError("Quantity cannot be empty. Restored previous value.");
      }
    }
  }

  return (
    <section className="pos-card cart-card">
      <div className="pos-card-header cart-header">
        <h2>Shopping Cart ({items.length})</h2>
        {items.length > 0 && (
          <button
            type="button"
            className="btn btn-outline-danger btn-sm"
            onClick={onClearCart}
          >
            Clear Cart
          </button>
        )}
      </div>

      {items.length === 0 ? (
        <div className="cart-empty">
          <p>No items in the cart yet.</p>
          <p className="cart-empty-sub">
            Scan a product barcode above to begin a sale.
          </p>
        </div>
      ) : (
        <div className="cart-table-wrapper">
          <table className="cart-table">
            <thead>
              <tr>
                <th>Product</th>
                <th>Barcode</th>
                <th>Unit Price</th>
                <th>Quantity</th>
                <th>Subtotal</th>
                <th>Remove</th>
              </tr>
            </thead>
            <tbody>
              {items.map((item) => {
                const inputValue =
                  quantityDrafts[item.productId] !== undefined
                    ? quantityDrafts[item.productId]
                    : String(item.quantity);
                const subtotal = calculateSubtotal(item.unitPrice, item.quantity);

                return (
                  <tr key={item.productId}>
                    <td>
                      <div className="cart-product-name">{item.name}</div>
                      <div className="cart-stock-note">
                        In stock: {item.quantityInStock}
                      </div>
                    </td>
                    <td className="mono-text">{item.barcode}</td>
                    <td>{formatCurrency(item.unitPrice)}</td>
                    <td>
                      <div className="qty-controls">
                        <button
                          type="button"
                          className="btn btn-qty"
                          aria-label={`Decrease quantity of ${item.name}`}
                          onClick={() =>
                            onUpdateQuantity(item.productId, item.quantity - 1)
                          }
                          disabled={item.quantity <= 1}
                        >
                          -
                        </button>
                        <input
                          type="number"
                          min="1"
                          step="1"
                          className="qty-input"
                          aria-label={`Quantity of ${item.name}`}
                          value={inputValue}
                          onChange={(event) =>
                            handleManualQuantityChange(item, event.target.value)
                          }
                          onBlur={() => handleQuantityBlur(item)}
                        />
                        <button
                          type="button"
                          className="btn btn-qty"
                          aria-label={`Increase quantity of ${item.name}`}
                          onClick={() =>
                            onUpdateQuantity(item.productId, item.quantity + 1)
                          }
                        >
                          +
                        </button>
                      </div>
                    </td>
                    <td className="cart-subtotal">{formatCurrency(subtotal)}</td>
                    <td>
                      <button
                        type="button"
                        className="btn btn-remove"
                        aria-label={`Remove ${item.name}`}
                        onClick={() => onRemoveItem(item.productId)}
                      >
                        Remove
                      </button>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}
