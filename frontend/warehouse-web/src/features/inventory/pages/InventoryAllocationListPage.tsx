import { Alert, Empty, Spin, Table } from "antd";
import type { ColumnsType } from "antd/es/table";
import { useTranslation } from "react-i18next";
import {
  ListPageLayout,
  ReturnAwareLink,
} from "../../../shared/components/PageLayouts";
import { getErrorMessage } from "../../../shared/errors/problemDetails";
import { formatDateTime } from "../../../shared/formatting/dateTime";
import { toAppLanguage } from "../../../shared/i18n/constants";
import { useUrlListQuery } from "../../../shared/pagination/pagination";
import { salesRoutes } from "../../sales/salesConstants";
import { useInventoryAllocations } from "../api/useInventory";
import type { InventoryAllocation } from "../api/inventoryTypes";

export function InventoryAllocationListPage() {
  const { i18n, t } = useTranslation();
  const listQuery = useUrlListQuery();
  const allocations = useInventoryAllocations(listQuery.request);
  const columns: ColumnsType<InventoryAllocation> = [
    {
      title: t("inventory.allocations.table.warehouse"),
      key: "warehouse",
      width: 230,
      render: (_, item) => item.warehouseCode + " — " + item.warehouseName,
    },
    {
      title: t("inventory.allocations.table.product"),
      key: "product",
      width: 260,
      render: (_, item) => item.productSku + " — " + item.productName,
    },
    {
      title: t("inventory.allocations.table.allocatedQuantity"),
      key: "allocatedQuantity",
      width: 170,
      render: (_, item) =>
        item.allocatedQuantityInBase + " " + item.baseUnitOfMeasure,
    },
    {
      title: t("inventory.table.lot"),
      key: "lot",
      width: 140,
      render: (_, item) => item.lotNumber ?? "—",
    },
    {
      title: t("inventory.allocations.table.customer"),
      key: "customer",
      width: 260,
      render: (_, item) => item.customerCode + " — " + item.customerName,
    },
    {
      title: t("inventory.allocations.table.businessObject"),
      key: "businessObject",
      width: 190,
      render: (_, item) => (
        <ReturnAwareLink to={salesRoutes.detail(item.businessObjectId)}>
          {t(
            "inventory.allocations.businessObjects." + item.businessObjectType,
          )}{" "}
          {item.businessObjectCode}
        </ReturnAwareLink>
      ),
    },
    {
      title: t("inventory.allocations.table.allocatedAt"),
      dataIndex: "allocatedAtUtc",
      key: "allocatedAtUtc",
      width: 190,
      render: (value) =>
        formatDateTime(value, toAppLanguage(i18n.resolvedLanguage)),
    },
  ];

  return (
    <ListPageLayout
      subtitle={t("inventory.allocations.subtitle")}
      title={t("inventory.allocations.title")}
    >
      {allocations.isLoading ? (
        <Spin
          className="page-spinner"
          size="large"
          tip={t("inventory.allocations.loading")}
        />
      ) : allocations.error ? (
        <Alert
          message={getErrorMessage(
            t,
            allocations.error,
            "inventory.allocations.errors.load",
          )}
          showIcon
          type="error"
        />
      ) : allocations.data?.items.length === 0 ? (
        <Empty description={t("inventory.allocations.empty")} />
      ) : (
        <Table
          columns={columns}
          dataSource={allocations.data?.items}
          loading={allocations.isFetching}
          pagination={
            allocations.data
              ? listQuery.toTablePagination(allocations.data)
              : false
          }
          rowKey="reservationId"
          scroll={{ x: 1300 }}
        />
      )}
    </ListPageLayout>
  );
}
