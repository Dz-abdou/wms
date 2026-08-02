import { render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { i18n } from "../../../shared/i18n/i18n";
import { InventoryAllocationListPage } from "../pages/InventoryAllocationListPage";

const useInventoryAllocationsMock = vi.hoisted(() => vi.fn());

vi.mock("../api/useInventory", () => ({
  useInventoryAllocations: useInventoryAllocationsMock,
}));

describe("InventoryAllocationListPage", () => {
  beforeEach(async () => {
    await i18n.changeLanguage("en");
  });

  it("shows allocation context and links to its sales order", () => {
    useInventoryAllocationsMock.mockReturnValue({
      data: {
        items: [
          {
            reservationId: "reservation-1",
            productId: "product-1",
            productSku: "SKU-001",
            productName: "Sample product",
            warehouseId: "warehouse-1",
            warehouseCode: "MAIN",
            warehouseName: "Main warehouse",
            allocatedQuantityInBase: 5,
            baseUnitOfMeasure: "EA",
            customerId: "customer-1",
            customerCode: "CUS-001",
            customerName: "Sample customer",
            businessObjectType: "SalesOrder",
            businessObjectId: "order-1",
            businessObjectCode: "SO-2026-000001",
            allocatedAtUtc: "2026-08-02T12:00:00Z",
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

    render(
      <MemoryRouter>
        <InventoryAllocationListPage />
      </MemoryRouter>,
    );

    expect(screen.getByText("MAIN — Main warehouse")).toBeInTheDocument();
    expect(screen.getByText("SKU-001 — Sample product")).toBeInTheDocument();
    expect(screen.getByText("5 EA")).toBeInTheDocument();
    expect(screen.getByText("CUS-001 — Sample customer")).toBeInTheDocument();
    expect(
      screen.getByRole("link", { name: "Sales order SO-2026-000001" }),
    ).toHaveAttribute("href", "/sales-orders/order-1");
  });
});
