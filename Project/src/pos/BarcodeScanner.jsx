// Barcode input component supporting USB barcode scanners (keyboard + Enter), manual input, and camera scan

export default function BarcodeScanner({
  barcodeInput,
  onBarcodeChange,
  onScanSubmit,
  onOpenCamera,
  inputRef,
  isLoading,
  showMockHint,
}) {
  return (
    <section className="pos-card scanner-card">
      <div className="pos-card-header">
        <h2>Scan Product Barcode</h2>
      </div>

      <form className="scanner-form" onSubmit={onScanSubmit}>
        <label htmlFor="barcode-input" className="sr-only">
          Product Barcode
        </label>
        <input
          id="barcode-input"
          ref={inputRef}
          type="text"
          className="scanner-input"
          placeholder="Scan barcode or type and press Enter..."
          value={barcodeInput}
          onChange={(event) => onBarcodeChange(event.target.value)}
          disabled={isLoading}
          autoComplete="off"
        />
        <button
          type="submit"
          className="btn btn-primary scanner-btn"
          disabled={isLoading}
        >
          {isLoading ? "Looking up..." : "Add Item"}
        </button>
        <button
          type="button"
          className="btn btn-secondary scanner-btn"
          onClick={onOpenCamera}
          disabled={isLoading}
        >
          Scan Item
        </button>
      </form>

      {showMockHint && (
        <p className="scanner-hint">
          Test barcodes: <code>6221000000011</code> (Big Chips),{" "}
          <code>6221000000013</code> (V-Cola توت),{" "}
          <code>6221000000014</code> (V-Cola كولا, 7 left),{" "}
          <code>0062210000000</code> (Out of stock),{" "}
          <code>6221000000088</code> (Inactive)
        </p>
      )}
    </section>
  );
}
