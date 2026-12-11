import { describe, it, expect } from "vitest";
import React from "react";
import { renderToString } from "react-dom/server";
import App from "./App";
import { StorageApp } from "./routes/index";

describe("App rendering", () => {
  it("renders Cashier / POS page by default without crashing", () => {
    const html = renderToString(<App />);
    expect(html).toContain("Market El3omda w 4orakaoh");
    expect(html).toContain("Cashier / POS");
  });

  it("keeps existing StorageApp rendering without crashing", () => {
    const html = renderToString(<StorageApp />);
    expect(html).toContain("Storage");
    expect(html).toContain("Store overview");
  });
});
