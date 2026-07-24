const BASE_URL = 'http://localhost:8000'

async function handleResponse(res) {
  if (!res.ok) {
    const body = await res.json().catch(() => ({}))
    throw new Error(body.detail || `Request failed: ${res.status}`)
  }
  if (res.status === 204) return null // no body to parse (DELETE)
  return res.json()
}

export function listSeries(query, status) {
  var url = `${BASE_URL}/series`;

  var params = [];
  if(query)
    params.push(`query_string=${encodeURIComponent(query)}`);

  if(status)
    params.push(`status=${encodeURIComponent(status)}`);

  url = params.length
    ? `${url}?${params.join('&')}`
    : url;

  // const url = query
  //   ? `${BASE_URL}/series?query_string=${encodeURIComponent(query)}`
  //   : `${BASE_URL}/series`
  return fetch(url).then(handleResponse)
}

export function createSeries(payload) {
  return fetch(`${BASE_URL}/series`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(payload),
  }).then(handleResponse)
}

export function updateSeries(id, payload) {
  return fetch(`${BASE_URL}/series/${id}`, {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(payload),
  }).then(handleResponse)
}

export function deleteSeries(id) {
  return fetch(`${BASE_URL}/series/${id}`, { method: 'DELETE' }).then(handleResponse)
}
