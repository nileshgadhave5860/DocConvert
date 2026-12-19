import { apiUrl, readJsonResponse } from './api';

export function areValidJpgFiles(files) {
  return files.every((file) => /\.jpe?g$/i.test(file.name) && file.size > 0);
}

export async function uploadImageFiles(files, id) {
  const formData = new FormData();
  files.forEach((file) => formData.append('images', file));
  const suffix = id ? `/${encodeURIComponent(id)}` : '';
  const response = await fetch(apiUrl(`/api/ImageToPdf/upload${suffix}`), { method: 'POST', body: formData });

  const result = await readJsonResponse(response);
  if (typeof result.id !== 'string' || !result.id || (id && result.id.toLowerCase() !== id.toLowerCase())) {
    throw new Error('The server returned an invalid upload response.');
  }
  return result;
}

