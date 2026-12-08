import type { FormProps } from "antd";

type FieldErrorScrollOptions = Exclude<
  NonNullable<FormProps["scrollToFirstError"]>,
  boolean
>;

/**
 * How every form brings its first invalid field into view, including fields in
 * table columns hidden behind a horizontal scroll bar.
 */
export const fieldErrorScrollOptions: FieldErrorScrollOptions = {
  behavior: "smooth",
  block: "center",
  inline: "center",
  focus: true,
};

/** Application-wide Ant Design form defaults, applied through ConfigProvider. */
export const applicationFormConfig = {
  scrollToFirstError: fieldErrorScrollOptions,
};
