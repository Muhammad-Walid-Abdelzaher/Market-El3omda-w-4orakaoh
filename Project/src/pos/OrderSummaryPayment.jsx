import { formatCurrency, roundMoney } from "./posUtils";

// Right-hand panel: Order summary, Cash/Card payment selection, and Complete Sale button
export default function OrderSummaryPayment({
  totalItems,
  totalAmount,
  paymentMethod,
  onPaymentMethodChange,
  cashReceived,
  onCashReceivedChange,
  cardConfirmed,
  onConfirmCard,
  onCompleteSale,
  isSubmitting,
  cartEmpty,
}) {
  const parsedCash = Number(cashReceived);
  const hasCashInput = cashReceived.trim() !== "" && Number.isFinite(parsedCash);
  const changeAmount = hasCashInput ? roundMoney(parsedCash - totalAmount) : 0;
  const isCashInsufficient =
    paymentMethod === "CASH" && hasCashInput && parsedCash < totalAmount;

  return (
    <aside className="pos-card payment-card">
      <div className="pos-card-header">
        <h2>Order Summary &amp; Payment</h2>
      </div>

      {/* Order Summary */}
      <div className="summary-box">
        <div className="summary-row">
          <span>Total Items</span>
          <strong>{totalItems}</strong>
        </div>
        <div className="summary-row summary-total-row">
          <span>Total Amount</span>
          <strong className="summary-total-value">
            {formatCurrency(totalAmount)}
          </strong>
        </div>
      </div>

      {/* Payment Method Selection */}
      <div className="payment-section">
        <p className="section-label">Payment Method</p>
        <div className="payment-methods">
          <button
            type="button"
            className={`payment-method-btn ${
              paymentMethod === "CASH" ? "active" : ""
            }`}
            onClick={() => onPaymentMethodChange("CASH")}
          >
            Cash
          </button>
          <button
            type="button"
            className={`payment-method-btn ${
              paymentMethod === "CARD" ? "active" : ""
            }`}
            onClick={() => onPaymentMethodChange("CARD")}
          >
            Card
          </button>
        </div>
      </div>

      {/* Cash Payment Details */}
      {paymentMethod === "CASH" && (
        <div className="payment-details">
          <div className="summary-row">
            <span>Total Due</span>
            <strong>{formatCurrency(totalAmount)}</strong>
          </div>

          <label htmlFor="cash-received-input" className="field-label">
            Amount Received (EGP)
          </label>
          <input
            id="cash-received-input"
            type="number"
            min="0"
            step="0.01"
            className="cash-input"
            placeholder="0.00"
            value={cashReceived}
            onChange={(event) => onCashReceivedChange(event.target.value)}
            disabled={isSubmitting}
          />

          <div className="change-box">
            <span>Change</span>
            <strong
              className={
                isCashInsufficient ? "text-danger" : "change-amount-value"
              }
            >
              {isCashInsufficient
                ? "Insufficient cash"
                : hasCashInput && !cartEmpty
                ? formatCurrency(changeAmount)
                : formatCurrency(0)}
            </strong>
          </div>
        </div>
      )}

      {/* Card Payment Details (Simulated confirmation only) */}
      {paymentMethod === "CARD" && (
        <div className="payment-details">
          <div className="summary-row">
            <span>Total Due</span>
            <strong>{formatCurrency(totalAmount)}</strong>
          </div>

          <button
            type="button"
            className={`btn btn-card-confirm ${
              cardConfirmed ? "confirmed" : ""
            }`}
            onClick={onConfirmCard}
            disabled={cartEmpty || isSubmitting}
          >
            {cardConfirmed
              ? "Card Payment Confirmed (Simulated)"
              : "Confirm Card Payment (Simulated)"}
          </button>

          <p className="card-note">
            Simulated confirmation for POS testing. No real bank transaction
            occurs and no card details are collected.
          </p>
        </div>
      )}

      {/* Complete Sale Button */}
      <button
        type="button"
        className="btn btn-complete-sale"
        onClick={onCompleteSale}
        disabled={isSubmitting}
      >
        {isSubmitting ? "Processing Sale..." : "Complete Sale"}
      </button>
    </aside>
  );
}
