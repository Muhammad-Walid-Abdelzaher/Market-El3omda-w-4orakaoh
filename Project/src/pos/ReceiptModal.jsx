import { formatCurrency, formatDateTime } from "./posUtils";

// Printable receipt modal generated from the completed sale returned by the backend
export default function ReceiptModal({ receipt, onNewSale }) {
  if (!receipt) {
    return null;
  }

  function handlePrint() {
    window.print();
  }

  return (
    <div
      className="receipt-overlay"
      role="dialog"
      aria-modal="true"
      aria-labelledby="receipt-title"
    >
      <div className="receipt-card">
        <div className="receipt-header">
          <h2 id="receipt-title">Market El3omda w 4orakaoh</h2>
          <p className="receipt-subtitle">Official POS Receipt</p>
        </div>

        <div className="receipt-meta">
          <div className="receipt-meta-row">
            <span>Sale ID:</span>
            <strong>{`#${receipt.id}`}</strong>
          </div>
          <div className="receipt-meta-row">
            <span>Date &amp; Time:</span>
            <span>{formatDateTime(receipt.saleDate)}</span>
          </div>
          <div className="receipt-meta-row">
            <span>Payment Method:</span>
            <strong>{receipt.paymentMethod}</strong>
          </div>
        </div>

        <table className="receipt-table">
          <thead>
            <tr>
              <th>Item</th>
              <th>Qty</th>
              <th>Price</th>
              <th>Subtotal</th>
            </tr>
          </thead>
          <tbody>
            {receipt.items.map((item) => (
              <tr key={item.id || item.productId}>
                <td>{item.productName}</td>
                <td>{item.quantity}</td>
                <td>{formatCurrency(item.unitPrice)}</td>
                <td>{formatCurrency(item.subtotal)}</td>
              </tr>
            ))}
          </tbody>
        </table>

        <div className="receipt-totals">
          <div className="receipt-total-row receipt-grand-total">
            <span>Total Amount</span>
            <strong>{formatCurrency(receipt.totalAmount)}</strong>
          </div>

          {receipt.paymentMethod === "CASH" && (
            <>
              <div className="receipt-total-row">
                <span>Cash Received</span>
                <span>{formatCurrency(receipt.cashReceived)}</span>
              </div>
              <div className="receipt-total-row">
                <span>Change</span>
                <span>{formatCurrency(receipt.changeAmount)}</span>
              </div>
            </>
          )}
        </div>

        <p className="receipt-footer-note">Thank you for shopping with us!</p>

        <div className="receipt-actions">
          <button
            type="button"
            className="btn btn-primary"
            onClick={handlePrint}
          >
            Print Receipt
          </button>
          <button
            type="button"
            className="btn btn-secondary"
            onClick={onNewSale}
          >
            New Sale
          </button>
        </div>
      </div>
    </div>
  );
}
