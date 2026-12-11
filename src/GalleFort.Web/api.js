export class ApiError extends Error {
  constructor(response, problem) {
    super(problem?.title ?? 'The request could not be completed. Please try again.');
    this.status = response.status;
    this.fields = problem?.errors ?? {};
  }
}

export async function request(path, options) {
  let response;
  try {
    response = await fetch('/api' + path, options);
  } catch (error) {
    if (error.name === 'AbortError') throw error;
    throw new Error('Could not connect. Check your connection and try again.');
  }

  if (!response.ok) {
    const problem = await response.json().catch(() => null);
    throw new ApiError(response, problem);
  }
  if (response.headers.get('content-type')?.includes('application/json')) {
    return response.json();
  }
}

export function browse(filters, signal) {
  const query = new URLSearchParams();
  for (const [key, value] of Object.entries(filters)) {
    if (value !== '' && value != null && value !== false) query.set(key, value);
  }
  return request('/listings?' + query, { signal });
}

export function sendEnquiry(input) {
  return request('/enquiries', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(input),
  });
}
