import {
  Alert,
  Button,
  Card,
  Form,
  Input,
  InputNumber,
  Radio,
  Select,
  Spin,
} from "antd";
import type { ColumnsType } from "antd/es/table";
import { useTranslation } from "react-i18next";
import { useNavigate } from "react-router-dom";
import {
  EditableFormListTable,
  type EditableFormListTableRow,
} from "../../../shared/components/EditableFormListTable";
import { FormPageActions } from "../../../shared/components/FormPageActions";
import { FormPageLayout } from "../../../shared/components/PageLayouts";
import { getErrorMessage } from "../../../shared/errors/problemDetails";
import { applyServerFieldErrors } from "../../../shared/errors/serverFieldErrors";
import { useApiFeedback } from "../../../shared/feedback/ApiFeedbackProvider";
import { useReturnDestination } from "../../../shared/navigation/returnNavigation";
import { useProducts } from "../../products/api/useProducts";
import type { Product } from "../../products/api/productTypes";
import { useWarehouses } from "../../warehouses/api/useWarehouses";
import { useAdjustInventory } from "../api/useInventory";
import type {
  InventoryAdjustmentInput,
  InventoryAdjustmentLineInput,
} from "../api/inventoryTypes";
import {
  fractionalBaseUnitCodes,
  inventoryPageSize,
  inventoryRoutes,
} from "../inventoryConstants";

type AdjustmentRow = object;

export function InventoryAdjustmentPage() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const [form] = Form.useForm<InventoryAdjustmentInput>();
  const products = useProducts({ page: 1, pageSize: inventoryPageSize });
  const warehouses = useWarehouses({ page: 1, pageSize: inventoryPageSize });
  const feedback = useApiFeedback();
  const adjustment = useAdjustInventory();
  const { goBack, returnTo } = useReturnDestination(
    inventoryRoutes.adjustments,
  );
  const lines = Form.useWatch("lines", form) ?? [];
  const productOptions = products.data?.items
    .filter((product) => product.isActive)
    .map((product) => ({
      value: product.id,
      label: `${product.sku} — ${product.name}`,
    }));
  const warehouseOptions = warehouses.data?.items
    .filter((warehouse) => warehouse.isActive)
    .map((warehouse) => ({
      value: warehouse.id,
      label: `${warehouse.code} — ${warehouse.name}`,
    }));

  const lineColumns = (
    remove: (fieldName: number) => void,
  ): ColumnsType<AdjustmentRow & EditableFormListTableRow> => [
    {
      title: t("inventory.form.product"),
      key: "product",
      width: 250,
      render: (_, row) => (
        <Form.Item
          name={[row.fieldName, "productId"]}
          rules={[
            { required: true, message: t("inventory.form.productRequired") },
          ]}
          style={{ marginBottom: 0 }}
        >
          <Select
            aria-label={t("inventory.form.product")}
            options={productOptions}
            showSearch
            optionFilterProp="label"
          />
        </Form.Item>
      ),
    },
    {
      title: t("inventory.form.warehouse"),
      key: "warehouse",
      width: 220,
      render: (_, row) => (
        <Form.Item
          name={[row.fieldName, "warehouseId"]}
          rules={[
            { required: true, message: t("inventory.form.warehouseRequired") },
          ]}
          style={{ marginBottom: 0 }}
        >
          <Select
            aria-label={t("inventory.form.warehouse")}
            options={warehouseOptions}
            showSearch
            optionFilterProp="label"
          />
        </Form.Item>
      ),
    },
    {
      title: t("inventory.form.direction"),
      key: "direction",
      render: (_, row) => (
        <Form.Item
          name={[row.fieldName, "direction"]}
          initialValue="Increase"
          style={{ marginBottom: 0 }}
        >
          <Radio.Group
            options={[
              { value: "Increase", label: t("inventory.types.increase") },
              { value: "Decrease", label: t("inventory.types.decrease") },
            ]}
          />
        </Form.Item>
      ),
    },
    {
      title: t("inventory.form.unitOfMeasure"),
      key: "unit",
      render: (_, row) => {
        const product = products.data?.items.find(
          (item) => item.id === lines[row.fieldName]?.productId,
        );
        return (
          <Form.Item
            name={[row.fieldName, "unitOfMeasure"]}
            rules={[
              {
                required: true,
                message: t("inventory.form.unitOfMeasureRequired"),
              },
            ]}
            style={{ marginBottom: 0 }}
          >
            <Select
              aria-label={t("inventory.form.unitOfMeasure")}
              disabled={!product}
              options={unitOptions(product).map((unit) => ({
                value: unit.value,
                label: unit.value,
              }))}
            />
          </Form.Item>
        );
      },
    },
    {
      title: t("inventory.form.quantity"),
      key: "quantity",
      render: (_, row) => (
        <Form.Item
          name={[row.fieldName, "quantity"]}
          rules={[
            { required: true, message: t("inventory.form.quantityRequired") },
          ]}
          style={{ marginBottom: 0 }}
        >
          <InputNumber
            aria-label={t("inventory.form.quantity")}
            min={0.001}
            precision={3}
          />
        </Form.Item>
      ),
    },
    {
      title: t("inventory.form.lot"),
      key: "lot",
      width: 220,
      render: (_, row) => {
        const product = products.data?.items.find(
          (item) => item.id === lines[row.fieldName]?.productId,
        );
        if (!product || product.lotControlMode === "None") return "—";
        return (
          <div>
            <Form.Item
              name={[row.fieldName, "lot", "lotNumber"]}
              rules={[
                { required: true, message: t("inventory.form.lotRequired") },
              ]}
              style={{ marginBottom: 4 }}
            >
              <Input
                aria-label={t("inventory.form.lot")}
                placeholder={t("inventory.form.lotNumber")}
              />
            </Form.Item>
            {product.lotControlMode === "LotAndExpiry" ? (
              <Form.Item
                name={[row.fieldName, "lot", "expiresOn"]}
                rules={[
                  {
                    required: true,
                    message: t("inventory.form.lotExpiryRequired"),
                  },
                ]}
                style={{ marginBottom: 0 }}
              >
                <Input aria-label={t("inventory.form.lotExpiry")} type="date" />
              </Form.Item>
            ) : null}
          </div>
        );
      },
    },
    {
      title: t("inventory.table.actions"),
      key: "actions",
      render: (_, row) => (
        <Button danger onClick={() => remove(row.fieldName)} type="text">
          {t("inventory.removeLine")}
        </Button>
      ),
    },
  ];

  async function submit(input: InventoryAdjustmentInput) {
    try {
      const result = await adjustment.mutateAsync(input);
      navigate(inventoryRoutes.adjustmentDetail(result.id));
    } catch (error) {
      if (!applyServerFieldErrors(form, error, t, "errors.validationFailed")) {
        feedback.notifyError(error, "inventory.errors.adjust");
      }
    }
  }

  if (products.isLoading || warehouses.isLoading) {
    return (
      <Spin
        className="page-spinner"
        size="large"
        tip={t("inventory.loadingSources")}
      />
    );
  }

  if (products.error || warehouses.error) {
    return (
      <Alert
        message={getErrorMessage(
          t,
          products.error ?? warehouses.error,
          "inventory.errors.loadSources",
        )}
        showIcon
        type="error"
      />
    );
  }

  return (
    <FormPageLayout
      backLabel={t("inventory.adjustmentsTitle")}
      backTo={returnTo}
      subtitle={t("inventory.adjustSubtitle")}
      title={t("inventory.adjustTitle")}
    >
      <Card>
        <Form
          form={form}
          initialValues={{ reason: "StockCorrection", lines: [] }}
          layout="vertical"
          onFinish={submit}
          onValuesChange={(changedValues) => {
            const changedLines = changedValues.lines as
              Array<Partial<InventoryAdjustmentLineInput>> | undefined;
            changedLines?.forEach((line, index) => {
              if (!line?.productId) return;
              const product = products.data?.items.find(
                (candidate) => candidate.id === line.productId,
              );
              if (product) {
                form.setFieldValue(
                  ["lines", index, "unitOfMeasure"],
                  product.baseUnitOfMeasure,
                );
              }
            });
          }}
        >
          <Form.Item
            label={t("inventory.form.reason")}
            name="reason"
            rules={[{ required: true }]}
          >
            <Select
              options={[
                "StockCorrection",
                "Damage",
                "WriteOff",
                "FoundStock",
                "InitialBalance",
              ].map((value) => ({
                value,
                label: t(`inventory.reasons.${value}`),
              }))}
            />
          </Form.Item>
          <Form.Item label={t("inventory.form.reference")} name="reference">
            <Input maxLength={100} />
          </Form.Item>
          <Form.Item label={t("inventory.form.note")} name="note">
            <Input.TextArea maxLength={1000} />
          </Form.Item>
          <EditableFormListTable<AdjustmentRow>
            addInitialValue={{ direction: "Increase" }}
            addLabel={t("inventory.addLine")}
            columns={lineColumns}
            createRow={() => ({})}
            name="lines"
            scroll={{ x: 1420 }}
          />
          <FormPageActions
            cancelLabel={t("inventory.cancel")}
            isSubmitting={adjustment.isPending}
            onCancel={goBack}
            submitLabel={t("inventory.adjust")}
          />
        </Form>
      </Card>
    </FormPageLayout>
  );
}

function unitOptions(product: Product | undefined) {
  if (!product) return [];

  return [
    { value: product.baseUnitOfMeasure },
    ...product.unitConversions.map((conversion) => ({
      value: conversion.unitOfMeasure,
    })),
  ].filter((unit) => fractionalBaseUnitCodes.has(unit.value) || unit.value);
}
