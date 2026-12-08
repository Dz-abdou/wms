import { Button, ConfigProvider, Form, Input } from "antd";
import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";
import { applicationFormConfig } from "../../forms/formErrorVisibility";

describe("applicationFormConfig", () => {
  it("focuses the first invalid field when a form fails validation", async () => {
    const user = userEvent.setup();
    render(
      <ConfigProvider form={applicationFormConfig}>
        <Form>
          <Form.Item label="Visible" name="visible">
            <Input />
          </Form.Item>
          <Form.Item label="Lot" name="lot" rules={[{ required: true }]}>
            <Input />
          </Form.Item>
          <Form.Item label="Expiry" name="expiry" rules={[{ required: true }]}>
            <Input />
          </Form.Item>
          <Button htmlType="submit">Save</Button>
        </Form>
      </ConfigProvider>,
    );

    await user.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => {
      expect(screen.getByLabelText("Lot")).toHaveFocus();
    });
  });
});
