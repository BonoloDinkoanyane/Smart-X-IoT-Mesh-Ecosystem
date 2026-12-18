const API_BASE_URL=import.meta.env.VITE_API_BASE_URL;

/**
 * wraps around every fetch for every call this app makes to the API.
 * Centralises the base URL and error handling so components don't repeat
 * try/catch and response.ok checks everywhere they need data
 */
export async function apiRequest(path, options = {}) {
  const isFormData = options.body instanceof FormData;

  const response = await fetch(`${API_BASE_URL}${path}`, {
    headers: isFormData ? undefined : { "Content-Type": "application/json" },
    ...options,
  });

   if (!response.ok) {
    const text = await response.text();
    let message = text; 
    try { 
      message = JSON.parse(text); 
    } catch  {
      
    }

    throw new Error(typeof message === "string" 
        && message ? message : `Request to ${path} failed with ${response.status}`);
  }

  const contentType = response.headers.get("content-type");
  return contentType?.includes("application/json") ? response.json() : null;
}