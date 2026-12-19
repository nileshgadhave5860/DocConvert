import { useEffect, useRef, useState } from 'react';
import { apiUrl, readJsonResponse } from '../api';

export default function PdfSecurityPage({ action }) {
  const [file, setFile] = useState(null);
  const [password, setPassword] = useState('');
  const [confirmation, setConfirmation] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [result, setResult] = useState('');
  const url = useRef('');
  const request = useRef(null);
  const protect = action === 'protect';

  useEffect(() => () => {
    request.current?.abort();
    if (url.current) URL.revokeObjectURL(url.current);
  }, []);

  function clearResult() {
    if (url.current) URL.revokeObjectURL(url.current);
    url.current = '';
    setResult('');
  }

  function selectFile(list) {
    const selected = Array.from(list);
    if (selected.length !== 1 || !/\.pdf$/i.test(selected[0].name) ||
        selected[0].size === 0 || selected[0].size >= 500 * 1024 * 1024) {
      setError('Select one non-empty PDF under 500 MB.');
      return;
    }
    clearResult();
    setFile(selected[0]);
    setError('');
  }

  async function submit(event) {
    event.preventDefault();
    if (busy) return;
    if (!file || !password.trim()) { setError('Select a PDF and enter its password.'); return; }
    if (protect && password !== confirmation) { setError('Passwords do not match.'); return; }
    clearResult();
    setError('');
    setBusy(true);
    const controller = new AbortController();
    request.current = controller;
    try {
      const form = new FormData();
      form.append('file', file);
      form.append('password', password);
      const response = await fetch(apiUrl(`/api/PdfSecurity/${action}`), { method: 'POST', body: form, signal: controller.signal });
      if (!response.ok) await readJsonResponse(response);
      if ((response.headers.get('content-type') || '').split(';')[0].trim().toLowerCase() !== 'application/pdf')
        throw new Error('The server did not return a PDF.');
      const blob = await response.blob();
      if (controller.signal.aborted) return;
      url.current = URL.createObjectURL(blob);
      setResult(url.current);
      setPassword('');
      setConfirmation('');
    } catch (failure) {
      if (!controller.signal.aborted) setError(failure instanceof Error ? failure.message : 'Could not process the PDF.');
    } finally {
      if (!controller.signal.aborted) setBusy(false);
    }
  }

  return <div className="jpg-page">
    <main className="jpg-workspace">
      <h1>{protect ? 'Protect PDF' : 'Unlock PDF'}</h1>
      <p className="jpg-description">{protect ? 'Encrypt a PDF with a password.' : 'Remove PDF protection using its owner password.'}</p>
      <form className="pdf-operations" onSubmit={submit}>
        <label className="pdf-options">PDF file
          <input type="file" accept=".pdf,application/pdf" disabled={busy}
            onChange={(event) => { selectFile(event.target.files); event.target.value = ''; }} />
        </label>
        {file && <p className="jpg-drop">{file.name}</p>}
        <label className="pdf-options">{protect ? 'New password' : 'Owner password'}
          <input type="password" value={password} autoComplete={protect ? 'new-password' : 'current-password'} disabled={busy}
            onChange={(event) => { clearResult(); setPassword(event.target.value); }} />
        </label>
        {protect && <label className="pdf-options">Confirm password
          <input type="password" value={confirmation} autoComplete="new-password" disabled={busy}
            onChange={(event) => { clearResult(); setConfirmation(event.target.value); }} />
        </label>}
        <button className="pdf-process" type="submit" disabled={busy}>{busy ? 'Processing...' : protect ? 'Protect PDF' : 'Unlock PDF'}</button>
      </form>
      {error && <p className="jpg-message jpg-error" role="alert">{error}</p>}
      {result && <p className="pdf-result" role="status">Your file is ready. <a href={result} download={protect ? 'protected.pdf' : 'unlocked.pdf'}>Download PDF</a></p>}
    </main>
    <footer className="jpg-footer"><span>© Paperkit — Your PDF workspace</span><a href="/#tools">All tools</a></footer>
  </div>;
}
