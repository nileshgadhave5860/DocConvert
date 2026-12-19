const apiBaseUrl = (import.meta.env.REACT_APP_API_BASE_URL || '/api').replace(/\/+$/, '');

export function apiUrl(path) {
  const endpoint = path.replace(/^\/?api\/?/, '').replace(/^\/+/, '');
  return `${apiBaseUrl}/${endpoint}`;
}

export async function readJsonResponse(response) {
  if (!response.ok) {
    const contentType = response.headers.get('content-type') || '';
    const problem = contentType.includes('json') ? await response.json() : null;
    throw new Error(problem?.detail || problem?.title || `Request failed (HTTP ${response.status}).`);
  }
  return response.json();
}
