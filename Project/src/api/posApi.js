import {
  mockCreateSale,
  mockGetProductByBarcode,
  mockGetSaleById,
} from "./mockPosData";

// Set to false (or set VITE_USE_MOCK_API=false) when the real backend server is running.
export const USE_MOCK_DATA = import.meta.env.VITE_USE_MOCK_API !== "false";

const API_BASE_URL = "/api";

// Convert API/DB product fields into simple frontend property names
function normalizeProduct(raw) {
  return {
    id: raw.id,
    name: raw.name,
    barcode: raw.barcode,
    sku: raw.sku || "",
    price: Number(raw.price),
    brand: raw.brand || "",
    categoryId: raw.category_id ?? null,
    imagePath: raw.image_path || null,
    isActive: Boolean(raw.is_active),
    quantityInStock: Number(raw.quantity_in_stock ?? 0),
  };
}

// Convert API/DB sale fields into simple receipt property names
function normalizeSale(raw) {
  return {
    id: raw.id,
    saleDate: raw.sale_date,
    totalAmount: Number(raw.total_amount),
    source: raw.source,
    paymentMethod: raw.payment_method,
    cashReceived: raw.cash_received != null ? Number(raw.cash_received) : null,
    changeAmount: raw.change_amount != null ? Number(raw.change_amount) : null,
    items: Array.isArray(raw.items)
      ? raw.items.map((item) => ({
          id: item.id,
          productId: item.product_id,
          productName: item.product_name || item.name,
          barcode: item.barcode || "",
          quantity: Number(item.quantity),
          unitPrice: Number(item.unit_price),
          subtotal: Number(item.subtotal),
        }))
      : [],
  };
}

async function readErrorMessage(response, fallbackMessage) {
  try {
    const body = await response.json();
    if (body && (body.message || body.error)) {
      return body.message || body.error;
    }
  } catch {
    // Ignore JSON parse failures on non-JSON error responses
  }
  return fallbackMessage;
}

// GET /api/products/barcode/{barcode}
export async function fetchProductByBarcode(barcode) {
  const cleanBarcode = String(barcode || "").trim();
  if (!cleanBarcode) {
    throw new Error("Please scan or enter a barcode.");
  }

  if (USE_MOCK_DATA) {
    const mockProduct = await mockGetProductByBarcode(cleanBarcode);
    return normalizeProduct(mockProduct);
  }

  let response;
  try {
    response = await fetch(
      `${API_BASE_URL}/products/barcode/${encodeURIComponent(cleanBarcode)}`
    );
  } catch {
    throw new Error(
      "Unable to reach the backend server. Please check the connection."
    );
  }

  if (!response.ok) {
    const message = await readErrorMessage(
      response,
      `Product lookup failed (status ${response.status}).`
    );
    throw new Error(message);
  }

  const data = await response.json();
  return normalizeProduct(data);
}

// POST /api/sales
export async function createSale(salePayload) {
  if (USE_MOCK_DATA) {
    return mockCreateSale(salePayload);
  }

  let response;
  try {
    response = await fetch(`${API_BASE_URL}/sales`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
      },
      body: JSON.stringify(salePayload),
    });
  } catch {
    throw new Error(
      "Unable to reach the backend server to complete the sale."
    );
  }

  if (!response.ok) {
    const message = await readErrorMessage(
      response,
      `Sale could not be completed (status ${response.status}).`
    );
    throw new Error(message);
  }

  return response.json();
}

// GET /api/sales/{id}
export async function fetchSaleById(saleId) {
  if (USE_MOCK_DATA) {
    const mockSale = await mockGetSaleById(saleId);
    return normalizeSale(mockSale);
  }

  let response;
  try {
    response = await fetch(
      `${API_BASE_URL}/sales/${encodeURIComponent(saleId)}`
    );
  } catch {
    throw new Error(
      "Sale saved, but failed to load receipt details from the backend."
    );
  }

  if (!response.ok) {
    const message = await readErrorMessage(
      response,
      `Could not load sale #${saleId} (status ${response.status}).`
    );
    throw new Error(message);
  }

  const data = await response.json();
  return normalizeSale(data);
}
