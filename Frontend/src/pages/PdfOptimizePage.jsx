import { useEffect, useRef, useState } from 'react';
import { apiUrl, readJsonResponse } from '../api';

const configs = {
  compress: { title: 'Compress PDF', description: 'Compress PDF structures without changing page content. Some files cannot be made smaller.', note: 'Requires qpdf configured on the backend. Password-protected PDFs are not supported.', endpoint: 'PdfOptimize/compress', filename: 'compressed.pdf' },
  repair: { title: 'Repair PDF', description: 'Attempt to recover a damaged PDF. Check the result; some content may be lost.', note: 'Requires qpdf configured on the backend. Password-protected PDFs are not supported.', endpoint: 'PdfOptimize/repair', filename: 'repaired.pdf' },
  ocr: { title: 'OCR PDF', description: 'Create a searchable PDF using English OCR. Pages are flattened to images and recognition may be inaccurate.', note: 'Requires English OCR data configured on the backend. Password-protected PDFs are not supported.', endpoint: 'PdfOcr/convert', filename: 'searchable.pdf' },
};

export default function PdfOptimizePage({ action }) {
  const [file, setFile] = useState(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [result, setResult] = useState('');
  const url = useRef('');
  const request = useRef(null);
  const config = configs[action];

  useEffect(() => () => {
    request.current?.abort();
    if (url.current) URL.revokeObjectURL(url.current);
  }, []);

  function selectFile(list) {
    const selected = Array.from(list);
    if (selected.length !== 1 || !/\.pdf$/i.test(selected[0].name) ||
        selected[0].size === 0 || selected[0].size >= 500 * 1024 * 1024) {
      setError('Select one non-empty PDF under 500 MB.');
      return;
    }
    if (url.current) URL.revokeObjectURL(url.current);
    url.current = '';
    setResult('');
    setFile(selected[0]);
    setError('');
  }

  async function submit(event) {
    event.preventDefault();
    if (busy) return;
    if (!file) { setError('Select a PDF file.'); return; }
    if (url.current) URL.revokeObjectURL(url.current);
    url.current = '';
    setResult('');
    setError('');
    setBusy(true);
    const controller = new AbortController();
    request.current = controller;
    try {
      const form = new FormData();
      form.append('file', file);
      const response = await fetch(apiUrl(`/api/${config.endpoint}`), { method: 'POST', body: form, signal: controller.signal });
      if (!response.ok) await readJsonResponse(response);
      if ((response.headers.get('content-type') || '').split(';')[0].trim().toLowerCase() !== 'application/pdf')
        throw new Error('The server did not return a PDF.');
      const blob = await response.blob();
      if (controller.signal.aborted) return;
      url.current = URL.createObjectURL(blob);
      setResult(url.current);
    } catch (failure) {
      if (!controller.signal.aborted) setError(failure instanceof Error ? failure.message : 'Could not process the PDF.');
    } finally {
      if (!controller.signal.aborted) setBusy(false);
    }
  }

  return <div className="jpg-page">
    <main className="jpg-workspace">
      <h1>{config.title}</h1>
      <p className="jpg-description">{config.description}</p>
      <p className="jpg-drop">{config.note}</p>
      <form className="pdf-operations" onSubmit={submit}>
        <label className="pdf-options">PDF file
          <input type="file" accept=".pdf,application/pdf" disabled={busy}
            onChange={(event) => { selectFile(event.target.files); event.target.value = ''; }} />
        </label>
        {file && <p className="jpg-drop">{file.name}</p>}
        <button className="pdf-process" type="submit" disabled={busy}>{busy ? 'Processing...' : config.title}</button>
      </form>
      {error && <p className="jpg-message jpg-error" role="alert">{error}</p>}
      {result && <p className="pdf-result" role="status">Your file is ready. <a href={result} download={config.filename}>Download PDF</a></p>}
    </main>
    <footer className="jpg-footer"><span>© Paperkit — Your PDF workspace</span><a href="/#tools">All tools</a></footer>
  </div>;
}
