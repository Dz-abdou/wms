export type InventoryAdjustmentDirection = "Increase" | "Decrease";

export type InventoryLotInput = {
  lotId?: string;
  lotNumber?: string;
  expiresOn?: string;
};

export type InventoryLotStock = {
  id: string;
  number: string;
  expiresOn: string | null;
  onHandQuantityInBase: number;
  reservedQuantityInBase: number;
  availableQuantityInBase: number;
  balanceVersion: number;
};

export type InventoryAdjustmentInput = {
  reason:
    "StockCorrection" | "Damage" | "WriteOff" | "FoundStock" | "InitialBalance";
  reference?: string;
  note?: string;
  lines: InventoryAdjustmentLineInput[];
};

export type InventoryAdjustmentLineInput = {
  productId: string;
  warehouseId: string;
  quantity: number;
  direction: InventoryAdjustmentDirection;
  unitOfMeasure: string;
  lot?: InventoryLotInput;
};

export type InventoryAdjustment = {
  id: string;
  number: string;
  reason: InventoryAdjustmentInput["reason"];
  reference: string | null;
  note: string | null;
  createdAtUtc: string;
  lines: InventoryBalance[];
};

export type InventoryAdjustmentListItem = {
  id: string;
  number: string;
  reason: InventoryAdjustmentInput["reason"];
  reference: string | null;
  createdAtUtc: string;
  lineCount: number;
};

export type InventoryAdjustmentDetail = Omit<InventoryAdjustment, "lines"> & {
  lines: InventoryAdjustmentLine[];
};

export type InventoryAdjustmentLine = {
  lineNumber: number;
  movementId: string;
  productId: string;
  productSku: string;
  productName: string;
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  type: "ManualIncrease" | "ManualDecrease";
  unitOfMeasure: string;
  quantityDeltaInUnit: number;
  quantityDelta: number;
  balanceAfter: number;
  lotId: string | null;
  lotNumber: string | null;
  createdAtUtc: string;
};

export type InventoryBalance = {
  productId: string;
  warehouseId: string;
  quantity: number;
  updatedAtUtc: string;
  baseUnitOfMeasure: string;
};

export type InventoryOverviewItem = {
  productId: string;
  productSku: string;
  productName: string;
  productIsActive: boolean;
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  quantity: number;
  reservedQuantity: number;
  availableQuantity: number;
  baseUnitOfMeasure: string;
  lotId: string | null;
  lotNumber: string | null;
  updatedAtUtc: string;
  expiredQuantity: number;
  lotCount: number | null;
  lotExpiresOn: string | null;
  expiryStatus: InventoryExpiryStatus | null;
};

export type InventoryOverviewView = "Product" | "Lot";

export type InventoryExpiryStatus =
  "NoExpiry" | "Valid" | "ExpiringSoon" | "Expired";

export type InventoryMovement = {
  id: string;
  inventoryAdjustmentId: string | null;
  goodsReceiptId: string | null;
  cycleCountId: string | null;
  inventoryTransferId: string | null;
  productId: string;
  productSku: string;
  productName: string;
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  documentNumber: string | null;
  externalReference: string | null;
  adjustmentReference: string | null;
  goodsReceiptNumber: string | null;
  cycleCountReference: string | null;
  transferReference: string | null;
  type:
    | "ManualIncrease"
    | "ManualDecrease"
    | "GoodsReceipt"
    | "CycleCountIncrease"
    | "CycleCountDecrease"
    | "TransferOut"
    | "TransferIn";
  quantityDelta: number;
  unitOfMeasure: string;
  quantityDeltaInUnit: number;
  balanceAfter: number;
  lotId: string | null;
  lotNumber: string | null;
  createdAtUtc: string;
};

export type InventoryMovementFilter = {
  page: number;
  pageSize: number;
  productId?: string;
  warehouseId?: string;
  type?: InventoryMovement["type"];
  reference?: string;
  fromUtc?: string;
  toUtc?: string;
};

export type InventoryAdjustmentListQuery = {
  page: number;
  pageSize: number;
  reason?: InventoryAdjustmentInput["reason"];
  reference?: string;
  fromUtc?: string;
  toUtc?: string;
};

export type InventoryOverviewQuery = {
  page: number;
  pageSize: number;
  search?: string;
  warehouseId?: string;
  categoryId?: string;
  isActive?: boolean;
  view?: InventoryOverviewView;
  productId?: string;
  expiryStatus?: InventoryExpiryStatus;
};

export type PagedInventoryMovements = {
  items: InventoryMovement[];
  page: number;
  pageSize: number;
  totalCount: number;
};

export type PagedInventoryAdjustments = {
  items: InventoryAdjustmentListItem[];
  page: number;
  pageSize: number;
  totalCount: number;
};

export type PagedInventoryOverview = {
  items: InventoryOverviewItem[];
  page: number;
  pageSize: number;
  totalCount: number;
};

export type InventoryAllocationListQuery = {
  page: number;
  pageSize: number;
  warehouseId?: string;
  productId?: string;
  customerId?: string;
};

export type InventoryAllocation = {
  reservationId: string;
  productId: string;
  productSku: string;
  productName: string;
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  allocatedQuantityInBase: number;
  baseUnitOfMeasure: string;
  customerId: string;
  customerCode: string;
  customerName: string;
  lotId: string | null;
  lotNumber: string | null;
  businessObjectType: "SalesOrder";
  businessObjectId: string;
  businessObjectCode: string;
  allocatedAtUtc: string;
};

export type PagedInventoryAllocations = {
  items: InventoryAllocation[];
  page: number;
  pageSize: number;
  totalCount: number;
};

export type CycleCountLineInput = {
  productId: string;
  systemQuantityInBase: number;
  systemBalanceVersion: number;
  countedUnitOfMeasure: string;
  countedQuantityInUnit: number;
  lotId?: string;
};

export type CycleCountInput = {
  warehouseId: string;
  reference?: string;
  note?: string;
  lines: CycleCountLineInput[];
};

export type CycleCountCandidate = {
  productId: string;
  productSku: string;
  productName: string;
  baseUnitOfMeasure: string;
  systemQuantityInBase: number;
  systemBalanceVersion: number;
  lots: InventoryLotStock[];
};

export type CycleCountListQuery = {
  page: number;
  pageSize: number;
  warehouseId?: string;
  reference?: string;
  fromUtc?: string;
  toUtc?: string;
};

export type CycleCountListItem = {
  id: string;
  number: string;
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  reference: string | null;
  countedAtUtc: string;
  lineCount: number;
  varianceLineCount: number;
};

export type CycleCountLine = CycleCountLineInput & {
  id: string;
  lineNumber: number;
  productSku: string;
  productName: string;
  baseUnitOfMeasure: string;
  countedQuantityInBase: number;
  varianceQuantityInBase: number;
  inventoryMovementId: string | null;
  lotId: string | null;
  lotNumber: string | null;
};

export type CycleCountDetail = Omit<CycleCountInput, "lines"> & {
  id: string;
  number: string;
  warehouseCode: string;
  warehouseName: string;
  countedAtUtc: string;
  lines: CycleCountLine[];
};

export type PagedCycleCounts = {
  items: CycleCountListItem[];
  page: number;
  pageSize: number;
  totalCount: number;
};

export type InventoryTransferLineInput = {
  productId: string;
  quantity: number;
  unitOfMeasure: string;
  sourceQuantityInBase: number;
  sourceBalanceVersion: number;
  lotId?: string;
};

export type InventoryTransferInput = {
  sourceWarehouseId: string;
  destinationWarehouseId: string;
  reference?: string;
  note?: string;
  lines: InventoryTransferLineInput[];
};

export type InventoryTransferCandidate = {
  productId: string;
  baseUnitOfMeasure: string;
  availableQuantityInBase: number;
  sourceBalanceVersion: number;
  lots: InventoryLotStock[];
};

export type InventoryTransferListQuery = {
  page: number;
  pageSize: number;
  sourceWarehouseId?: string;
  destinationWarehouseId?: string;
  reference?: string;
  fromUtc?: string;
  toUtc?: string;
};

export type InventoryTransferListItem = {
  id: string;
  number: string;
  sourceWarehouseId: string;
  sourceWarehouseCode: string;
  sourceWarehouseName: string;
  destinationWarehouseId: string;
  destinationWarehouseCode: string;
  destinationWarehouseName: string;
  reference: string | null;
  transferredAtUtc: string;
  lineCount: number;
};

export type InventoryTransferLine = {
  id: string;
  lineNumber: number;
  productId: string;
  productSku: string;
  productName: string;
  unitOfMeasure: string;
  quantityInUnit: number;
  quantityInBaseUnit: number;
  lotId: string | null;
  lotNumber: string | null;
  transferOutMovementId: string;
  sourceBalanceAfter: number;
  transferInMovementId: string;
  destinationBalanceAfter: number;
};

export type InventoryTransferDetail = Omit<InventoryTransferInput, "lines"> & {
  id: string;
  number: string;
  sourceWarehouseCode: string;
  sourceWarehouseName: string;
  destinationWarehouseCode: string;
  destinationWarehouseName: string;
  transferredAtUtc: string;
  lines: InventoryTransferLine[];
};

export type PagedInventoryTransfers = {
  items: InventoryTransferListItem[];
  page: number;
  pageSize: number;
  totalCount: number;
};
