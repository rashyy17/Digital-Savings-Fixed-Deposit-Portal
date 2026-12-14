// One helper for every call to the backend.
// GET when there is no body; POST with a fresh CSRF token when there is one.

const statusMessages: Record<number, string> = {
  401: 'Incorrect credentials or session expired.',
  403: 'You are not authorised.',
  429: 'Too many attempts; try again later.',
};

async function csrfToken(): Promise<string> {
  const response = await fetch('/api/csrf');
  if (!response.ok) throw new Error('Cannot obtain security token.');
  const { token } = await response.json();
  return token;
}

export async function api<T>(path: string, body?: unknown): Promise<T> {
  const isPost = body !== undefined;
  const headers: Record<string, string> = isPost
    ? { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': await csrfToken() }
    : {};

  const response = await fetch('/api' + path, {
    method: isPost ? 'POST' : 'GET',
    headers,
    body: isPost ? JSON.stringify(body) : undefined,
  });

  if (!response.ok) {
    const problem = await response.json().catch(() => ({}));
    throw new Error(
      problem.detail || statusMessages[response.status] || `Request failed (${response.status})`,
    );
  }
  return response.status === 204 ? (undefined as T) : await response.json();
}
