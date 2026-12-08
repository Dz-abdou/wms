import type { FormInstance } from "antd";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { ApiError } from "../../api/apiClient";
import { i18n } from "../../i18n/i18n";
import { applyServerFieldErrors } from "../../errors/serverFieldErrors";
import { fieldErrorScrollOptions } from "../../forms/formErrorVisibility";

describe("applyServerFieldErrors", () => {
  beforeEach(async () => {
    await i18n.changeLanguage("en");
  });

  it("maps an insufficient-stock response to the exact quantity cell", () => {
    const setFields = vi.fn();
    const form = { setFields, scrollToField: vi.fn() } as unknown as FormInstance;
    const error = new ApiError(422, {
      code: "inventory.insufficient_stock",
      errors: { "Lines[0].Quantity": ["diagnostic only"] },
      errorCodes: {
        "Lines[0].Quantity": ["inventory.insufficient_stock"],
      },
      errorParameters: {
        "Lines[0].Quantity": [
          {
            onHandQuantity: 5,
            reservedQuantity: 2,
            availableQuantity: 3,
            baseUnitOfMeasure: "EA",
            warehouse: "MAIN — Main warehouse",
          },
        ],
      },
    });

    const handled = applyServerFieldErrors(
      form,
      error,
      i18n.t.bind(i18n),
      "errors.validationFailed",
    );

    expect(handled).toBe(true);
    expect(setFields).toHaveBeenCalledWith([
      {
        name: ["lines", 0, "quantity"],
        errors: [
          "The quantity exceeds available stock in MAIN — Main warehouse. On hand: 5 EA; reserved: 2 EA; available: 3 EA.",
        ],
      },
    ]);
  });

  it("maps a stale transfer response to the available-source cell", () => {
    const setFields = vi.fn();
    const form = { setFields, scrollToField: vi.fn() } as unknown as FormInstance;
    const error = new ApiError(422, {
      code: "inventory.transfer_stale_balance",
      errors: {
        "Lines[0].SourceQuantityInBase": ["diagnostic only"],
      },
      errorCodes: {
        "Lines[0].SourceQuantityInBase": ["inventory.transfer_stale_balance"],
      },
      errorParameters: {
        "Lines[0].SourceQuantityInBase": [
          {
            baseUnitOfMeasure: "EA",
            currentQuantityInBase: 8,
            warehouse: "MAIN — Main warehouse",
          },
        ],
      },
    });

    const handled = applyServerFieldErrors(
      form,
      error,
      i18n.t.bind(i18n),
      "errors.validationFailed",
    );

    expect(handled).toBe(true);
    expect(setFields).toHaveBeenCalledWith([
      {
        name: ["lines", 0, "sourceQuantityInBase"],
        errors: [
          "Source stock changed. Current availability is 8 EA in MAIN — Main warehouse. Reload this line.",
        ],
      },
    ]);
  });

  it("scrolls to the first field that received a server error", () => {
    const scrollToField = vi.fn();
    const form = {
      setFields: vi.fn(),
      scrollToField,
    } as unknown as FormInstance;
    const error = new ApiError(422, {
      code: "validation.failed",
      errors: {
        "Lines[2].Quantity": ["diagnostic only"],
        "Lines[3].Quantity": ["diagnostic only"],
      },
      errorCodes: {
        "Lines[2].Quantity": ["validation.required"],
        "Lines[3].Quantity": ["validation.required"],
      },
    });

    applyServerFieldErrors(
      form,
      error,
      i18n.t.bind(i18n),
      "errors.validationFailed",
    );

    expect(scrollToField).toHaveBeenCalledTimes(1);
    expect(scrollToField).toHaveBeenCalledWith(
      ["lines", 2, "quantity"],
      fieldErrorScrollOptions,
    );
  });

  it("does not scroll when the error has no field errors", () => {
    const scrollToField = vi.fn();
    const form = {
      setFields: vi.fn(),
      scrollToField,
    } as unknown as FormInstance;

    const handled = applyServerFieldErrors(
      form,
      new ApiError(500, { code: "server.error" }),
      i18n.t.bind(i18n),
      "errors.validationFailed",
    );

    expect(handled).toBe(false);
    expect(scrollToField).not.toHaveBeenCalled();
  });
});
