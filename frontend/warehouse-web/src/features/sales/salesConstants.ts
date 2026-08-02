export const salesApiPaths = {
  orders: "/api/sales-orders",
  orderById: (id: string) => `/api/sales-orders/${id}`,
  submit: (id: string) => `/api/sales-orders/${id}/submit`,
  allocate: (id: string) => `/api/sales-orders/${id}/allocate`,
  deallocate: (id: string) => `/api/sales-orders/${id}/deallocate`,
  cancel: (id: string) => `/api/sales-orders/${id}/cancel`,
  availability: "/api/sales-orders/availability",
} as const;

export const salesRoutes = {
  orders: "/sales-orders",
  ordersPattern: "sales-orders",
  create: "/sales-orders/new",
  createPattern: "sales-orders/new",
  detail: (id: string) => `/sales-orders/${id}`,
  detailPattern: "sales-orders/:id",
  edit: (id: string) => `/sales-orders/${id}/edit`,
  editPattern: "sales-orders/:id/edit",
} as const;
