export class ApiError extends Error {
  constructor(status, message) {
    super(message);
    this.status = status;
  }
}

// Общий запрос к API: JSON туда и обратно, понятная ошибка с текстом от сервера.
// Возвращает { data, total }, где total берётся из заголовка X-Total-Count (для списков со страницами).
export async function apiRequest(url, options = {}) {
  const request = { credentials: "same-origin", ...options };
  if (request.body && !(request.body instanceof FormData)) {
    request.headers = { ...request.headers, "Content-Type": "application/json" };
    if (typeof request.body !== "string") request.body = JSON.stringify(request.body);
  }
  const response = await fetch(url, request);
  const headerTotal = Number(response.headers.get("X-Total-Count"));
  if (response.status === 204) return { data: null, total: 0, status: 204 };

  const text = await response.text();
  let data = null;
  if (text) {
    try {
      data = JSON.parse(text);
    } catch {
      data = null;
    }
  }
  if (!response.ok) {
    const message = data?.message || data?.title || (data ? "" : text);
    throw new ApiError(response.status, message || "");
  }
  const total = Number.isFinite(headerTotal) && headerTotal > 0 ? headerTotal : (Array.isArray(data) ? data.length : 0);
  return { data, total, status: response.status };
}

// То же, но сразу данные и текст ошибки по умолчанию.
export async function api(url, options) {
  try {
    return (await apiRequest(url, options)).data;
  } catch (error) {
    if (error instanceof ApiError && !error.message) error.message = `Ошибка запроса (${error.status})`;
    throw error;
  }
}
