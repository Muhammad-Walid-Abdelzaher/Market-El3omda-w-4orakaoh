// TEMPORARY MOCK-DATA MODE FOR UI TESTING ONLY.
// Keep this separated from the React UI components.
// When the real backend API is connected, set USE_MOCK_DATA = false in src/api/posApi.js.

const INITIAL_MOCK_PRODUCTS = [
  {
    id: 1,
    name: "Big Chips - Cheese",
    barcode: "6221000000011",
    sku: "BC-CHS",
    price: 10.0,
    brand: "Big Chips",
    category_id: 1,
    image_path: null,
    is_active: true,
    quantity_in_stock: 48,
  },
  {
    id: 2,
    name: "V-Cola - توت",
    barcode: "6221000000013",
    sku: "VC-BRY",
    price: 15.0,
    brand: "Benefit Company for Healthy Food and Beverage",
    category_id: 2,
    image_path: null,
    is_active: true,
    quantity_in_stock: 30,
  },
  {
    id: 3,
    name: "V-Cola - كولا",
    barcode: "6221000000014",
    sku: "VC-COL",
    price: 14.5,
    brand: "Benefit Company for Healthy Food and Beverage",
    category_id: 2,
    image_path: null,
    is_active: true,
    quantity_in_stock: 7,
  },
  {
    id: 4,
    name: "Molto Twist",
    barcode: "0062210000000",
    sku: "MT-001",
    price: 25.0,
    brand: "Edita",
    category_id: 1,
    image_path: null,
    is_active: true,
    quantity_in_stock: 0,
  },
  {
    id: 5,
    name: "Twinkies - Double Cream",
    barcode: "0062210000001",
    sku: "TW-DBL",
    price: 25.0,
    brand: "Edita",
    category_id: 1,
    image_path: null,
    is_active: true,
    quantity_in_stock: 20,
  },
  {
    id: 6,
    name: "Fresh Milk 1L",
    barcode: "6221000000099",
    sku: "MLK-1L",
    price: 40.0,
    brand: "Local Dairy",
    category_id: 3,
    image_path: null,
    is_active: true,
    quantity_in_stock: 12,
  },
  {
    id: 7,
    name: "Discontinued Juice 250ml",
    barcode: "6221000000088",
    sku: "JCE-OLD",
    price: 12.0,
    brand: "Local Drinks",
    category_id: 2,
    image_path: null,
    is_active: false,
    quantity_in_stock: 5,
  },
];

let mockProducts = INITIAL_MOCK_PRODUCTS.map((product) => ({ ...product }));
let mockSales = [];
let nextSaleId = 2;

function roundMoney(amount) {
  return Math.round((amount + Number.EPSILON) * 100) / 100;
}

// Reset helper used by automated tests
export function resetMockPosData() {
  mockProducts = INITIAL_MOCK_PRODUCTS.map((product) => ({ ...product }));
  mockSales = [];
  nextSaleId = 2;
}

export async function mockGetProductByBarcode(barcode) {
  const cleanBarcode = String(barcode || "").trim();
  const product = mockProducts.find((item) => item.barcode === cleanBarcode);

  if (!product) {
    throw new Error(`No product found for barcode "${cleanBarcode}".`);
  }

  return { ...product };
}

export async function mockCreateSale(saleRequest) {
  const items = saleRequest?.items || [];
  const paymentMethod = saleRequest?.payment_method;

  if (!Array.isArray(items) || items.length === 0) {
    throw new Error("Cannot complete sale: shopping cart is empty.");
  }

  if (paymentMethod !== "CASH" && paymentMethod !== "CARD") {
    throw new Error("Invalid payment method. Choose CASH or CARD.");
  }

  // Validate every requested item against current mock stock before deducting anything
  const validatedItems = items.map((cartItem) => {
    const product = mockProducts.find((p) => p.id === cartItem.product_id);
    if (!product) {
      throw new Error(`Product ID ${cartItem.product_id} was not found.`);
    }
    if (!product.is_active) {
      throw new Error(`Product "${product.name}" is inactive and cannot be sold.`);
    }
    if (!Number.isInteger(cartItem.quantity) || cartItem.quantity <= 0) {
      throw new Error(`Invalid quantity for "${product.name}".`);
    }
    if (product.quantity_in_stock < cartItem.quantity) {
      throw new Error(
        `Insufficient stock for "${product.name}". Available: ${product.quantity_in_stock}.`
      );
    }

    const subtotal = roundMoney(product.price * cartItem.quantity);
    return {
      product,
      quantity: cartItem.quantity,
      unit_price: product.price,
      subtotal,
    };
  });

  const totalAmount = roundMoney(
    validatedItems.reduce((sum, entry) => sum + entry.subtotal, 0)
  );

  if (paymentMethod === "CASH") {
    const cashReceived = Number(saleRequest.cash_received);
    if (!Number.isFinite(cashReceived) || cashReceived < totalAmount) {
      throw new Error("Cash received is less than the total amount.");
    }
  }

  // Deduct mock stock only after all validations pass
  for (const entry of validatedItems) {
    entry.product.quantity_in_stock -= entry.quantity;
  }

  const saleId = nextSaleId;
  nextSaleId += 1;

  const saleRecord = {
    id: saleId,
    sale_date: new Date().toISOString(),
    total_amount: totalAmount,
    source: "POS",
    payment_method: paymentMethod,
    cash_received:
      paymentMethod === "CASH" ? roundMoney(Number(saleRequest.cash_received)) : null,
    change_amount:
      paymentMethod === "CASH"
        ? roundMoney(Number(saleRequest.cash_received) - totalAmount)
        : null,
    items: validatedItems.map((entry, index) => ({
      id: saleId * 100 + index + 1,
      sale_id: saleId,
      product_id: entry.product.id,
      product_name: entry.product.name,
      barcode: entry.product.barcode,
      quantity: entry.quantity,
      unit_price: entry.unit_price,
      subtotal: entry.subtotal,
    })),
  };

  mockSales.push(saleRecord);

  return {
    id: saleRecord.id,
    sale_date: saleRecord.sale_date,
    total_amount: saleRecord.total_amount,
    source: saleRecord.source,
    payment_method: saleRecord.payment_method,
  };
}

export async function mockGetSaleById(saleId) {
  const sale = mockSales.find((item) => item.id === Number(saleId));
  if (!sale) {
    throw new Error(`Sale #${saleId} was not found.`);
  }
  return {
    ...sale,
    items: sale.items.map((item) => ({ ...item })),
  };
}
