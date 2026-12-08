import {
  Alert,
  Empty,
  Input,
  Segmented,
  Select,
  Space,
  Spin,
  Table,
  Tag,
} from "antd";
import type { ColumnsType } from "antd/es/table";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { useProductCategories } from "../../products/api/useProductCategories";
import { useWarehouses } from "../../warehouses/api/useWarehouses";
import {
  ListFilter,
  ListPageLayout,
  ReturnAwareLink,
} from "../../../shared/components/PageLayouts";
import { getErrorMessage } from "../../../shared/errors/problemDetails";
import { formatDateTime } from "../../../shared/formatting/dateTime";
import { toAppLanguage } from "../../../shared/i18n/constants";
import { useUrlListQuery } from "../../../shared/pagination/pagination";
import { useInventoryOverview } from "../api/useInventory";
import type {
  InventoryExpiryStatus,
  InventoryOverviewItem,
  InventoryOverviewView,
} from "../api/inventoryTypes";
import {
  defaultOverviewView,
  expiryStatusColors,
  expiryStatuses,
  inventoryPageSize,
  inventoryRoutes,
  overviewLotsRoute,
  overviewPreservedKeys,
  overviewQueryKeys,
  overviewViews,
} from "../inventoryConstants";

function toOverviewView(value: string | undefined): InventoryOverviewView {
  return overviewViews.find((view) => view === value) ?? defaultOverviewView;
}

function toExpiryStatus(
  value: string | undefined,
): InventoryExpiryStatus | undefined {
  return expiryStatuses.find((status) => status === value);
}

export function InventoryOverviewPage() {
  const { i18n, t } = useTranslation();
  const listQuery = useUrlListQuery({ preservedKeys: overviewPreservedKeys });
  const [warehouseSearch, setWarehouseSearch] = useState("");
  const [categorySearch, setCategorySearch] = useState("");
  const warehouses = useWarehouses({
    page: 1,
    pageSize: inventoryPageSize,
    search: warehouseSearch,
  });
  const categories = useProductCategories({
    page: 1,
    pageSize: inventoryPageSize,
    search: categorySearch,
  });
  const activeValue = listQuery.get("isActive");
  const view = toOverviewView(listQuery.get(overviewQueryKeys.view));
  const isLotView = view === "Lot";
  const expiryStatus = isLotView
    ? toExpiryStatus(listQuery.get(overviewQueryKeys.expiryStatus))
    : undefined;
  const overview = useInventoryOverview({
    ...listQuery.request,
    search: listQuery.get("search"),
    warehouseId: listQuery.get(overviewQueryKeys.warehouseId),
    productId: listQuery.get(overviewQueryKeys.productId),
    categoryId: listQuery.get("categoryId"),
    isActive: activeValue === undefined ? undefined : activeValue === "true",
    view,
    expiryStatus,
  });
  const searchLabel = t(
    isLotView ? "inventory.filters.lotSearch" : "inventory.filters.search",
  );
  const columns: ColumnsType<InventoryOverviewItem> = [
    {
      title: t("inventory.table.product"),
      key: "product",
      width: 290,
      render: (_, item) => `${item.productSku} — ${item.productName}`,
    },
    {
      title: t("inventory.table.warehouse"),
      key: "warehouse",
      width: 260,
      render: (_, item) => `${item.warehouseCode} — ${item.warehouseName}`,
    },
    ...(isLotView
      ? ([
          {
            title: t("inventory.table.lot"),
            key: "lot",
            width: 150,
            render: (_, item) => item.lotNumber ?? "—",
          },
          {
            title: t("inventory.table.expiresOn"),
            dataIndex: "lotExpiresOn",
            width: 140,
            render: (value: string | null) => value ?? "—",
          },
          {
            title: t("inventory.table.expiryStatus"),
            dataIndex: "expiryStatus",
            width: 150,
            render: (status: InventoryExpiryStatus | null) =>
              status ? (
                <Tag color={expiryStatusColors[status]}>
                  {t(`inventory.expiryStatuses.${status}`)}
                </Tag>
              ) : (
                "—"
              ),
          },
        ] satisfies ColumnsType<InventoryOverviewItem>)
      : ([
          {
            title: t("inventory.table.lots"),
            dataIndex: "lotCount",
            width: 90,
            render: (value: number | null) => (value ? value : "—"),
          },
        ] satisfies ColumnsType<InventoryOverviewItem>)),
    {
      title: t("inventory.table.onHand"),
      dataIndex: "quantity",
      width: 130,
    },
    {
      title: t("inventory.table.reserved"),
      dataIndex: "reservedQuantity",
      width: 130,
    },
    ...(isLotView
      ? []
      : ([
          {
            title: t("inventory.table.expired"),
            dataIndex: "expiredQuantity",
            width: 120,
          },
        ] satisfies ColumnsType<InventoryOverviewItem>)),
    {
      title: t("inventory.table.available"),
      dataIndex: "availableQuantity",
      width: 130,
    },
    {
      title: t("inventory.form.unitOfMeasure"),
      dataIndex: "baseUnitOfMeasure",
      width: 100,
    },
    {
      title: t("inventory.table.status"),
      dataIndex: "productIsActive",
      width: 120,
      render: (isActive) => (
        <Tag color={isActive ? "green" : "default"}>
          {t(isActive ? "products.status.active" : "products.status.inactive")}
        </Tag>
      ),
    },
    {
      title: t("inventory.table.updated"),
      dataIndex: "updatedAtUtc",
      width: 190,
      render: (value) =>
        formatDateTime(value, toAppLanguage(i18n.resolvedLanguage)),
    },
    {
      title: t("inventory.table.actions"),
      key: "actions",
      fixed: "right",
      width: isLotView ? 130 : 220,
      render: (_, item) => (
        <Space size="middle">
          {!isLotView && item.lotCount ? (
            <ReturnAwareLink
              to={overviewLotsRoute(item.productId, item.warehouseId)}
            >
              {t("inventory.viewLots")}
            </ReturnAwareLink>
          ) : null}
          <ReturnAwareLink
            to={`${inventoryRoutes.movementHistory}?productId=${item.productId}&warehouseId=${item.warehouseId}`}
          >
            {t("inventory.viewHistory")}
          </ReturnAwareLink>
        </Space>
      ),
    },
  ];

  if (warehouses.isLoading || categories.isLoading) {
    return (
      <Spin
        className="page-spinner"
        size="large"
        tip={t("inventory.loadingSources")}
      />
    );
  }

  if (warehouses.error || categories.error) {
    return (
      <Alert
        message={getErrorMessage(
          t,
          warehouses.error ?? categories.error,
          "inventory.errors.loadSources",
        )}
        showIcon
        type="error"
      />
    );
  }

  return (
    <ListPageLayout
      hasActiveFilters={listQuery.hasFilters}
      onClearFilters={listQuery.clearFilters}
      filters={
        <>
          <ListFilter
            label={t("inventory.overviewViews.label")}
            width="regular"
          >
            <Segmented<InventoryOverviewView>
              aria-label={t("inventory.overviewViews.label")}
              onChange={(value) =>
                listQuery.update({
                  [overviewQueryKeys.view]:
                    value === defaultOverviewView ? null : value,
                  [overviewQueryKeys.expiryStatus]: null,
                })
              }
              options={overviewViews.map((option) => ({
                value: option,
                label: t(`inventory.overviewViews.${option}`),
              }))}
              value={view}
            />
          </ListFilter>
          <ListFilter label={searchLabel} width="search">
            <Input.Search
              allowClear
              aria-label={searchLabel}
              defaultValue={listQuery.get("search")}
              key={listQuery.get("search") ?? "search"}
              onSearch={(value) => listQuery.update({ search: value })}
              placeholder={searchLabel}
            />
          </ListFilter>
          <ListFilter label={t("inventory.form.warehouse")} width="regular">
            <Select
              allowClear
              aria-label={t("inventory.form.warehouse")}
              filterOption={false}
              onChange={(value) =>
                listQuery.update({ [overviewQueryKeys.warehouseId]: value })
              }
              onSearch={setWarehouseSearch}
              options={warehouses.data?.items.map((warehouse) => ({
                value: warehouse.id,
                label: `${warehouse.code} — ${warehouse.name}`,
              }))}
              placeholder={t("inventory.form.warehouse")}
              showSearch
              value={listQuery.get(overviewQueryKeys.warehouseId)}
            />
          </ListFilter>
          <ListFilter label={t("inventory.filters.category")} width="regular">
            <Select
              allowClear
              aria-label={t("inventory.filters.category")}
              filterOption={false}
              onChange={(value) => listQuery.update({ categoryId: value })}
              onSearch={setCategorySearch}
              options={categories.data?.items.map((category) => ({
                value: category.id,
                label: `${category.code} — ${category.name}`,
              }))}
              placeholder={t("inventory.filters.category")}
              showSearch
              value={listQuery.get("categoryId")}
            />
          </ListFilter>
          <ListFilter label={t("inventory.filters.status")} width="compact">
            <Select
              allowClear
              aria-label={t("inventory.filters.status")}
              onChange={(value) => listQuery.update({ isActive: value })}
              options={[
                { value: "true", label: t("products.status.active") },
                { value: "false", label: t("products.status.inactive") },
              ]}
              placeholder={t("inventory.filters.status")}
              value={activeValue}
            />
          </ListFilter>
          {isLotView ? (
            <ListFilter
              label={t("inventory.filters.expiryStatus")}
              width="regular"
            >
              <Select
                allowClear
                aria-label={t("inventory.filters.expiryStatus")}
                onChange={(value) =>
                  listQuery.update({ [overviewQueryKeys.expiryStatus]: value })
                }
                options={expiryStatuses.map((status) => ({
                  value: status,
                  label: t(`inventory.expiryStatuses.${status}`),
                }))}
                placeholder={t("inventory.filters.expiryStatus")}
                value={expiryStatus}
              />
            </ListFilter>
          ) : null}
        </>
      }
      subtitle={t("inventory.overviewSubtitle")}
      title={t("inventory.overviewTitle")}
    >
      {overview.isLoading ? (
        <Spin
          className="page-spinner"
          size="large"
          tip={t("inventory.loadingOverview")}
        />
      ) : overview.error ? (
        <Alert
          message={getErrorMessage(
            t,
            overview.error,
            "inventory.errors.loadOverview",
          )}
          showIcon
          type="error"
        />
      ) : overview.data?.items.length === 0 ? (
        <Empty description={t("inventory.emptyOverview")} />
      ) : (
        <Table
          columns={columns}
          dataSource={overview.data?.items}
          loading={overview.isFetching}
          pagination={
            overview.data ? listQuery.toTablePagination(overview.data) : false
          }
          rowKey={(item) =>
            `${item.productId}-${item.warehouseId}-${item.lotId ?? "none"}`
          }
          scroll={{ x: isLotView ? 1760 : 1600 }}
        />
      )}
    </ListPageLayout>
  );
}
