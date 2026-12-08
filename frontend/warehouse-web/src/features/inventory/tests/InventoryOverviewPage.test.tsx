import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router-dom";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { i18n } from "../../../shared/i18n/i18n";
import { InventoryOverviewPage } from "../pages/InventoryOverviewPage";

const {
  useProductCategoriesMock,
  useWarehousesMock,
  useInventoryOverviewMock,
} = vi.hoisted(() => ({
  useProductCategoriesMock: vi.fn(),
  useWarehousesMock: vi.fn(),
  useInventoryOverviewMock: vi.fn(),
}));

vi.mock("../../products/api/useProductCategories", () => ({
  useProductCategories: useProductCategoriesMock,
}));
vi.mock("../../warehouses/api/useWarehouses", () => ({
  useWarehouses: useWarehousesMock,
}));
vi.mock("../api/useInventory", () => ({
  useInventoryOverview: useInventoryOverviewMock,
}));

describe("InventoryOverviewPage", () => {
  beforeEach(async () => {
    await i18n.changeLanguage("en");
    useProductCategoriesMock.mockReturnValue({
      data: { items: [] },
      error: null,
      isLoading: false,
    });
    useWarehousesMock.mockReturnValue({
      data: { items: [] },
      error: null,
      isLoading: false,
    });
  });

  it("renders a localized empty state", () => {
    useInventoryOverviewMock.mockReturnValue({
      data: { items: [], page: 1, pageSize: 20, totalCount: 0 },
      error: null,
      isFetching: false,
      isLoading: false,
    });

    renderPage();

    expect(
      screen.getByText("No inventory balances match these filters."),
    ).toBeInTheDocument();
  });

  it("shows on-hand stock and links to the filtered movement ledger", () => {
    useInventoryOverviewMock.mockReturnValue({
      data: {
        items: [
          {
            productId: "product-1",
            productSku: "SKU-001",
            productName: "Sample product",
            productIsActive: true,
            warehouseId: "warehouse-1",
            warehouseCode: "MAIN",
            warehouseName: "Main warehouse",
            quantity: 12,
            reservedQuantity: 4,
            availableQuantity: 8,
            baseUnitOfMeasure: "EA",
            updatedAtUtc: "2026-07-29T12:00:00Z",
          },
        ],
        page: 1,
        pageSize: 20,
        totalCount: 1,
      },
      error: null,
      isFetching: false,
      isLoading: false,
    });

    renderPage();

    expect(screen.getByText("SKU-001 — Sample product")).toBeInTheDocument();
    expect(screen.getByText("12")).toBeInTheDocument();
    expect(screen.getByText("4")).toBeInTheDocument();
    expect(screen.getByText("8")).toBeInTheDocument();
    expect(screen.getByText("EA")).toBeInTheDocument();
    expect(screen.getByText("Active")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "View history" })).toHaveAttribute(
      "href",
      "/inventory/movements?productId=product-1&warehouseId=warehouse-1",
    );
  });

  it("totals stock by product and links to the product's lots", () => {
    useInventoryOverviewMock.mockReturnValue(
      overviewResult([
        overviewItem({
          quantity: 19,
          reservedQuantity: 2,
          expiredQuantity: 10,
          availableQuantity: 7,
          lotCount: 3,
        }),
      ]),
    );

    renderPage();

    expect(useInventoryOverviewMock).toHaveBeenLastCalledWith(
      expect.objectContaining({ view: "Product", expiryStatus: undefined }),
    );
    expect(
      screen.getByRole("columnheader", { name: "Expired" }),
    ).toBeInTheDocument();
    expect(screen.getByText("10")).toBeInTheDocument();
    expect(screen.getByText("7")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "View lots" })).toHaveAttribute(
      "href",
      "/inventory/overview?view=Lot&productId=product-1&warehouseId=warehouse-1",
    );
    expect(screen.queryByLabelText("Expiry status")).not.toBeInTheDocument();
  });

  it("shows lot expiry and the expiry filter in the lot view", () => {
    useInventoryOverviewMock.mockReturnValue(
      overviewResult([
        overviewItem({
          lotId: "lot-1",
          lotNumber: "LOT-A",
          lotExpiresOn: "2026-12-20",
          expiryStatus: "ExpiringSoon",
        }),
      ]),
    );

    renderPage("/inventory/overview?view=Lot&expiryStatus=ExpiringSoon");

    expect(useInventoryOverviewMock).toHaveBeenLastCalledWith(
      expect.objectContaining({ view: "Lot", expiryStatus: "ExpiringSoon" }),
    );
    expect(screen.getByText("LOT-A")).toBeInTheDocument();
    expect(screen.getByText("2026-12-20")).toBeInTheDocument();
    expect(screen.getAllByText("Expiring soon").length).toBeGreaterThan(0);
    expect(screen.getByLabelText("Expiry status")).toBeInTheDocument();
    expect(
      screen.queryByRole("link", { name: "View lots" }),
    ).not.toBeInTheDocument();
  });

  it("switches to the lot view and keeps it when filters are cleared", async () => {
    const user = userEvent.setup();
    useInventoryOverviewMock.mockReturnValue(overviewResult([overviewItem()]));

    renderPage("/inventory/overview?search=SKU");
    await user.click(screen.getByText("By lot"));

    expect(useInventoryOverviewMock).toHaveBeenLastCalledWith(
      expect.objectContaining({ view: "Lot", search: "SKU" }),
    );

    await user.click(screen.getByRole("button", { name: "Clear filters" }));

    expect(useInventoryOverviewMock).toHaveBeenLastCalledWith(
      expect.objectContaining({ view: "Lot", search: undefined }),
    );
  });
});

function overviewItem(overrides: Record<string, unknown> = {}) {
  return {
    productId: "product-1",
    productSku: "SKU-001",
    productName: "Sample product",
    productIsActive: true,
    warehouseId: "warehouse-1",
    warehouseCode: "MAIN",
    warehouseName: "Main warehouse",
    quantity: 12,
    reservedQuantity: 4,
    availableQuantity: 8,
    baseUnitOfMeasure: "EA",
    lotId: null,
    lotNumber: null,
    updatedAtUtc: "2026-07-29T12:00:00Z",
    expiredQuantity: 0,
    lotCount: null,
    lotExpiresOn: null,
    expiryStatus: null,
    ...overrides,
  };
}

function overviewResult(items: unknown[]) {
  return {
    data: { items, page: 1, pageSize: 20, totalCount: items.length },
    error: null,
    isFetching: false,
    isLoading: false,
  };
}

function renderPage(initialEntry = "/inventory/overview") {
  return render(
    <MemoryRouter initialEntries={[initialEntry]}>
      <InventoryOverviewPage />
    </MemoryRouter>,
  );
}
