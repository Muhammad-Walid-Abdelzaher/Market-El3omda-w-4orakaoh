import { useEffect, useRef, useState } from "react";
import {
  USE_MOCK_DATA,
  createSale,
  fetchProductByBarcode,
  fetchSaleById,
} from "../api/posApi";
import BarcodeScanner from "./BarcodeScanner";
import CameraScannerModal from "./CameraScannerModal";
import OrderSummaryPayment from "./OrderSummaryPayment";
import ReceiptModal from "./ReceiptModal";
import ShoppingCart from "./ShoppingCart";
import {
  calculateTotal,
  calculateTotalItems,
  formatDateTime,
  roundMoney,
} from "./posUtils";
import "./cashier.css";

const CASHIER_NAME = "Cashier 1";

export default function CashierPage() {
  const [cartItems, setCartItems] = useState([]);
  const [barcodeInput, setBarcodeInput] = useState("");
  const [paymentMethod, setPaymentMethod] = useState("CASH");
  const [cashReceived, setCashReceived] = useState("");
  const [cardConfirmed, setCardConfirmed] = useState(false);

  const [errorMessage, setErrorMessage] = useState("");
  const [successMessage, setSuccessMessage] = useState("");
  const [isLoadingProduct, setIsLoadingProduct] = useState(false);
  const [isCameraOpen, setIsCameraOpen] = useState(false);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [receipt, setReceipt] = useState(null);
  const [currentTime, setCurrentTime] = useState(() => new Date());

  const barcodeInputRef = useRef(null);
  const submittingRef = useRef(false);

  // Keep the header clock updated every second
  useEffect(() => {
    const timer = setInterval(() => {
      setCurrentTime(new Date());
    }, 1000);

    return () => clearInterval(timer);
  }, []);

  // Automatically focus the barcode input on page load for USB scanner support
  useEffect(() => {
    focusBarcodeInput();
  }, []);

  function focusBarcodeInput() {
    if (barcodeInputRef.current) {
      barcodeInputRef.current.focus();
    }
  }

  function showError(message) {
    setSuccessMessage("");
    setErrorMessage(message);
  }

  function clearMessages() {
    setErrorMessage("");
    setSuccessMessage("");
  }

  // Feature 1: Shared product lookup and cart add logic (used by keyboard/USB scan and camera scan)
  async function lookupAndAddBarcode(rawBarcode) {
    clearMessages();

    const cleanBarcode = String(rawBarcode || "").trim();
    if (!cleanBarcode) {
      showError("Please scan or enter a barcode.");
      focusBarcodeInput();
      return;
    }

    setIsLoadingProduct(true);
    try {
      const product = await fetchProductByBarcode(cleanBarcode);

      // Only active products can be sold
      if (!product.isActive) {
        showError(`Product "${product.name}" is inactive and cannot be sold.`);
        return;
      }

      // Check available stock before adding
      if (product.quantityInStock <= 0) {
        showError(`Product "${product.name}" is currently out of stock.`);
        return;
      }

      const existingItem = cartItems.find(
        (item) => item.productId === product.id
      );

      if (existingItem) {
        const nextQuantity = existingItem.quantity + 1;
        if (nextQuantity > product.quantityInStock) {
          showError(
            `Insufficient stock for "${product.name}". Only ${product.quantityInStock} available.`
          );
          return;
        }

        // Increase quantity of existing cart row instead of adding a duplicate row
        setCartItems(
          cartItems.map((item) =>
            item.productId === product.id
              ? {
                  ...item,
                  unitPrice: product.price,
                  quantityInStock: product.quantityInStock,
                  quantity: nextQuantity,
                }
              : item
          )
        );
      } else {
        setCartItems([
          ...cartItems,
          {
            productId: product.id,
            name: product.name,
            barcode: product.barcode,
            unitPrice: product.price,
            quantity: 1,
            quantityInStock: product.quantityInStock,
          },
        ]);
      }

      // Reset card confirmation whenever the cart changes
      setCardConfirmed(false);
    } catch (error) {
      showError(error.message || "Failed to look up product barcode.");
    } finally {
      setIsLoadingProduct(false);
      setTimeout(focusBarcodeInput, 0);
    }
  }

  async function handleBarcodeScan(event) {
    event.preventDefault();
    await lookupAndAddBarcode(barcodeInput);
    setBarcodeInput("");
  }

  async function handleCameraBarcodeDetected(detectedBarcode) {
    setIsCameraOpen(false);
    await lookupAndAddBarcode(detectedBarcode);
  }

  // Feature 2: Update quantity for an item in the cart
  function updateQuantity(productId, newQuantity) {
    clearMessages();

    if (!Number.isInteger(newQuantity) || newQuantity <= 0) {
      showError("Quantity must be a positive integer (1 or more).");
      return;
    }

    const targetItem = cartItems.find((item) => item.productId === productId);
    if (!targetItem) {
      return;
    }

    if (newQuantity > targetItem.quantityInStock) {
      showError(
        `Cannot set quantity to ${newQuantity} for "${targetItem.name}". Only ${targetItem.quantityInStock} available in stock.`
      );
      return;
    }

    setCartItems(
      cartItems.map((item) =>
        item.productId === productId ? { ...item, quantity: newQuantity } : item
      )
    );
    setCardConfirmed(false);
  }

  // Feature 2: Remove a single item from the cart
  function removeItem(productId) {
    clearMessages();
    setCartItems(cartItems.filter((item) => item.productId !== productId));
    setCardConfirmed(false);
    focusBarcodeInput();
  }

  // Feature 2: Clear the entire cart
  function clearCart() {
    clearMessages();
    setCartItems([]);
    setCashReceived("");
    setCardConfirmed(false);
    focusBarcodeInput();
  }

  function handlePaymentMethodChange(method) {
    clearMessages();
    setPaymentMethod(method);
    setCardConfirmed(false);
  }

  // Feature 4 & 5: Validate payment, submit sale to backend, and load receipt
  async function completeSale() {
    if (submittingRef.current) {
      return;
    }

    clearMessages();

    if (cartItems.length === 0) {
      showError("Shopping cart is empty. Scan at least one product first.");
      focusBarcodeInput();
      return;
    }

    const totalAmount = calculateTotal(cartItems);
    const parsedCash = Number(cashReceived);

    if (paymentMethod === "CASH") {
      if (
        cashReceived.trim() === "" ||
        !Number.isFinite(parsedCash) ||
        parsedCash < 0
      ) {
        showError("Please enter a valid cash amount received.");
        return;
      }

      if (parsedCash < totalAmount) {
        showError(
          `Insufficient cash received. Total due is ${totalAmount.toFixed(2)} EGP.`
        );
        return;
      }
    } else if (paymentMethod === "CARD") {
      if (!cardConfirmed) {
        showError(
          "Please confirm the simulated card payment before completing the sale."
        );
        return;
      }
    }

    submittingRef.current = true;
    setIsSubmitting(true);

    try {
      const payload = {
        source: "POS",
        payment_method: paymentMethod,
        cash_received:
          paymentMethod === "CASH" ? roundMoney(parsedCash) : null,
        cashier_name: CASHIER_NAME,
        items: cartItems.map((item) => ({
          product_id: item.productId,
          quantity: item.quantity,
        })),
      };

      // Step 1: Complete sale in one backend SQL transaction
      const createdSale = await createSale(payload);

      // Step 2: Fetch the committed sale from the backend to generate the receipt
      const completedSale = await fetchSaleById(createdSale.id);

      const finalReceipt = {
        ...completedSale,
        cashReceived:
          completedSale.paymentMethod === "CASH"
            ? completedSale.cashReceived ?? roundMoney(parsedCash)
            : null,
        changeAmount:
          completedSale.paymentMethod === "CASH"
            ? completedSale.changeAmount ??
              roundMoney(parsedCash - completedSale.totalAmount)
            : null,
      };

      // Clear cart only after the backend confirms the transaction committed
      setReceipt(finalReceipt);
      setCartItems([]);
      setCashReceived("");
      setCardConfirmed(false);
      setSuccessMessage(`Sale #${finalReceipt.id} completed successfully.`);
    } catch (error) {
      // Preserve cart on failure so the cashier can retry
      showError(error.message || "Sale failed. Please try again.");
    } finally {
      submittingRef.current = false;
      setIsSubmitting(false);
    }
  }

  function startNewSale() {
    setReceipt(null);
    clearMessages();
    setCartItems([]);
    setCashReceived("");
    setCardConfirmed(false);
    setPaymentMethod("CASH");
    setTimeout(focusBarcodeInput, 0);
  }

  const totalItems = calculateTotalItems(cartItems);
  const totalAmount = calculateTotal(cartItems);

  return (
    <div className="pos-page">
      {/* Header */}
      <header className="pos-header">
        <div className="pos-brand">
          <div className="pos-logo" aria-hidden="true">
            ME
          </div>
          <div>
            <div className="pos-store-name">Market El3omda w 4orakaoh</div>
            <h1 className="pos-title">Cashier / POS</h1>
          </div>
        </div>

        <div className="pos-header-info">
          <div className="pos-info-chip">
            <span className="pos-info-label">Date &amp; Time:</span>
            <span suppressHydrationWarning>{formatDateTime(currentTime)}</span>
          </div>
          <div className="pos-info-chip">
            <span className="pos-info-label">Cashier:</span>
            <span>{CASHIER_NAME}</span>
          </div>
          {USE_MOCK_DATA && (
            <span className="pos-mode-badge">Mock Data Mode</span>
          )}
        </div>
      </header>

      {/* Feedback Messages */}
      {errorMessage && (
        <div className="pos-alert pos-alert-error" role="alert">
          <strong>Error:</strong> {errorMessage}
        </div>
      )}

      {successMessage && (
        <div className="pos-alert pos-alert-success" role="status">
          <strong>Success:</strong> {successMessage}
        </div>
      )}

      {/* Main Two-Column POS Content */}
      <main className="pos-main">
        <div className="pos-left">
          <BarcodeScanner
            barcodeInput={barcodeInput}
            onBarcodeChange={setBarcodeInput}
            onScanSubmit={handleBarcodeScan}
            onOpenCamera={() => {
              clearMessages();
              setIsCameraOpen(true);
            }}
            inputRef={barcodeInputRef}
            isLoading={isLoadingProduct}
            showMockHint={USE_MOCK_DATA}
          />

          <ShoppingCart
            items={cartItems}
            onUpdateQuantity={updateQuantity}
            onRemoveItem={removeItem}
            onClearCart={clearCart}
            onValidationError={showError}
          />
        </div>

        <div className="pos-right">
          <OrderSummaryPayment
            totalItems={totalItems}
            totalAmount={totalAmount}
            paymentMethod={paymentMethod}
            onPaymentMethodChange={handlePaymentMethodChange}
            cashReceived={cashReceived}
            onCashReceivedChange={setCashReceived}
            cardConfirmed={cardConfirmed}
            onConfirmCard={() => {
              clearMessages();
              setCardConfirmed(true);
            }}
            onCompleteSale={completeSale}
            isSubmitting={isSubmitting}
            cartEmpty={cartItems.length === 0}
          />
        </div>
      </main>

      {/* Front Camera Barcode Scanner Modal */}
      <CameraScannerModal
        isOpen={isCameraOpen}
        onClose={() => {
          setIsCameraOpen(false);
          setTimeout(focusBarcodeInput, 0);
        }}
        onBarcodeDetected={handleCameraBarcodeDetected}
      />

      {/* Printable Receipt Modal */}
      <ReceiptModal receipt={receipt} onNewSale={startNewSale} />
    </div>
  );
}
