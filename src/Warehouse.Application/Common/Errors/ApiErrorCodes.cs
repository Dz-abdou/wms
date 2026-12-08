namespace Warehouse.Application.Common.Errors;

public static class ApiErrorCodes
{
    #region Cross-cutting

    public const string DocumentNumberDefinitionUnavailable = "document_number.definition_unavailable";
    public const string DocumentNumberCapacityExceeded = "document_number.capacity_exceeded";
    public const string SystemUnexpected = "system.unexpected";
    public const string ValidationFailed = "validation.failed";
    public const string ValidationMaxLength = "validation.max_length";
    public const string ValidationInvalid = "validation.invalid";
    public const string ValidationRequired = "validation.required";

    #endregion

    #region Warehouses

    public const string WarehouseNotFound = "warehouse.not_found";
    public const string WarehouseCodeConflict = "warehouse.code_conflict";

    #endregion

    #region Products

    public const string ProductNotFound = "product.not_found";
    public const string ProductSkuConflict = "product.sku_conflict";
    public const string ProductMeasurementWeightUnitRequired = "product.measurement_weight_unit_required";
    public const string ProductMeasurementWeightRequired = "product.measurement_weight_required";
    public const string ProductMeasurementWeightInvalid = "product.measurement_weight_invalid";
    public const string ProductMeasurementGrossWeightInvalid = "product.measurement_gross_weight_invalid";
    public const string ProductMeasurementWeightUnitInvalid = "product.measurement_weight_unit_invalid";
    public const string ProductMeasurementDimensionRequired = "product.measurement_dimension_required";
    public const string ProductMeasurementDimensionUnitRequired = "product.measurement_dimension_unit_required";
    public const string ProductMeasurementDimensionInvalid = "product.measurement_dimension_invalid";
    public const string ProductMeasurementDimensionUnitInvalid = "product.measurement_dimension_unit_invalid";

    #endregion

    #region Suppliers

    public const string SupplierNotFound = "supplier.not_found";
    public const string SupplierCodeConflict = "supplier.code_conflict";
    public const string SupplierDefaultCurrencyNotSupported = "supplier.default_currency_not_supported";

    #endregion

    #region Customers

    public const string CustomerNotFound = "customer.not_found";
    public const string CustomerCodeConflict = "customer.code_conflict";
    public const string CustomerDefaultCurrencyNotSupported = "customer.default_currency_not_supported";
    public const string CustomerContactNotFound = "customer.contact_not_found";
    public const string CustomerAddressNotFound = "customer.address_not_found";

    #endregion

    #region Supplier catalogue

    public const string SupplierProductNotFound = "supplier_product.not_found";
    public const string SupplierProductConflict = "supplier_product.conflict";
    public const string SupplierProductCurrencyNotSupported = "supplier_product.currency_not_supported";
    public const string SupplierProductSupplierUnavailable = "supplier_product.supplier_unavailable";
    public const string SupplierProductProductUnavailable = "supplier_product.product_unavailable";
    public const string SupplierProductPurchaseUnitUnavailable = "supplier_product.purchase_unit_unavailable";
    public const string SupplierProductMinimumOrderQuantityInvalid = "supplier_product.minimum_order_quantity_invalid";

    #endregion

    #region Currencies

    public const string CurrencyNotFound = "currency.not_found";
    public const string CurrencyCodeConflict = "currency.code_conflict";
    public const string CurrencyDefaultRequired = "currency.default_required";
    public const string CurrencyInactive = "currency.inactive";

    #endregion

    #region Product categories

    public const string ProductCategoryNotFound = "product_category.not_found";
    public const string ProductCategoryCodeConflict = "product_category.code_conflict";
    public const string ProductCategoryInvalidParent = "product_category.invalid_parent";

    #endregion

    #region Inventory

    public const string InventoryProductNotFound = "inventory.product_not_found";
    public const string InventoryWarehouseNotFound = "inventory.warehouse_not_found";
    public const string InventoryInsufficientStock = "inventory.insufficient_stock";
    public const string InventoryConcurrencyConflict = "inventory.concurrency_conflict";
    public const string InventoryInvalidUnitOfMeasure = "inventory.invalid_unit_of_measure";
    public const string InventoryAdjustmentNotFound = "inventory.adjustment_not_found";
    public const string InventoryCycleCountNotFound = "inventory.cycle_count_not_found";
    public const string InventoryCycleCountStaleBalance = "inventory.cycle_count_stale_balance";
    public const string InventoryTransferNotFound = "inventory.transfer_not_found";
    public const string InventoryTransferStaleBalance = "inventory.transfer_stale_balance";
    public const string InventoryLotRequired = "inventory.lot_required";
    public const string InventoryLotExpiryRequired = "inventory.lot_expiry_required";
    public const string InventoryLotUnavailable = "inventory.lot_unavailable";
    public const string InventoryLotNotAllowed = "inventory.lot_not_allowed";

    #endregion

    #region Purchase orders

    public const string PurchaseOrderNotFound = "purchase_order.not_found";
    public const string PurchaseOrderImmutable = "purchase_order.immutable";
    public const string PurchaseOrderCatalogueInvalid = "purchase_order.catalogue_invalid";
    public const string PurchaseOrderSupplierUnavailable = "purchase_order.supplier_unavailable";
    public const string PurchaseOrderWarehouseUnavailable = "purchase_order.warehouse_unavailable";
    public const string PurchaseOrderCatalogueItemUnavailable = "purchase_order.catalogue_item_unavailable";
    public const string PurchaseOrderDuplicateCatalogueItem = "purchase_order.duplicate_catalogue_item";
    public const string PurchaseOrderCurrencyMismatch = "purchase_order.currency_mismatch";
    public const string PurchaseOrderCurrencyNotAvailable = "purchase_order.currency_not_available";
    public const string PurchaseOrderCurrencyLocked = "purchase_order.currency_locked";
    public const string PurchaseOrderMinimumOrderQuantity = "purchase_order.minimum_order_quantity";
    public const string PurchaseOrderQuantityUnitInvalid = "purchase_order.quantity_unit_invalid";
    public const string PurchaseOrderSubmissionInvalid = "purchase_order.submission_invalid";
    public const string PurchaseOrderConcurrencyConflict = "purchase_order.concurrency_conflict";
    public const string PurchaseOrderInvalidTransition = "purchase_order.invalid_transition";

    #endregion

    #region Sales orders

    public const string SalesOrderNotFound = "sales_order.not_found";
    public const string SalesOrderCustomerUnavailable = "sales_order.customer_unavailable";
    public const string SalesOrderShippingAddressUnavailable = "sales_order.shipping_address_unavailable";
    public const string SalesOrderFulfillmentWarehouseUnavailable = "sales_order.fulfillment_warehouse_unavailable";
    public const string SalesOrderCurrencyUnavailable = "sales_order.currency_unavailable";
    public const string SalesOrderProductUnavailable = "sales_order.product_unavailable";
    public const string SalesOrderDuplicateProduct = "sales_order.duplicate_product";
    public const string SalesOrderQuantityUnitInvalid = "sales_order.quantity_unit_invalid";
    public const string SalesOrderImmutable = "sales_order.immutable";
    public const string SalesOrderConcurrencyConflict = "sales_order.concurrency_conflict";
    public const string SalesOrderInvalidTransition = "sales_order.invalid_transition";
    public const string SalesOrderAllocationUnavailable = "sales_order.allocation_unavailable";

    #endregion

    #region Goods receipts

    public const string GoodsReceiptPurchaseOrderUnavailable = "goods_receipt.purchase_order_unavailable";
    public const string GoodsReceiptNotFound = "goods_receipt.not_found";
    public const string GoodsReceiptPurchaseOrderConcurrencyConflict = "goods_receipt.purchase_order_concurrency_conflict";
    public const string GoodsReceiptOverReceipt = "goods_receipt.over_receipt";
    public const string GoodsReceiptPurchaseOrderLineUnavailable = "goods_receipt.purchase_order_line_unavailable";
    public const string GoodsReceiptDuplicatePurchaseOrderLine = "goods_receipt.duplicate_purchase_order_line";

    #endregion
}
