import { useEffect, useRef, useState } from 'react';
import { apiUrl, readJsonResponse } from '../api';

const tools = {
  merge: { title: 'Merge PDF', description: 'Combine PDFs in the order shown below.' },
  split: { title: 'Split PDF', description: 'Extract page ranges or download every page as a separate PDF.' },
  rotate: { title: 'Rotate PDF', description: 'Rotate every page clockwise by the same angle.' },
  organize: { title: 'Organize PDF', description: 'Reorder or remove pages, and add pages from other PDFs.' },
};
const maxBytes = 500 * 1024 * 1024;

export default function PdfOperationsPage({ operation }) {
  const [files, setFiles] = useState([]);
  const [pages, setPages] = useState([]);
  const [ranges, setRanges] = useState('');
  const [splitMode, setSplitMode] = useState('extract');
  const [degrees, setDegrees] = useState('90');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [result, setResult] = useState(null);
  const nextId = useRef(0);
  const resultUrl = useRef('');
  const request = useRef(null);
  const multiple = operation === 'merge' || operation === 'organize';

  useEffect(() => () => {
    request.current?.abort();
    if (resultUrl.current) URL.revokeObjectURL(resultUrl.current);
  }, []);

  function clearResult() {
    if (resultUrl.current) URL.revokeObjectURL(resultUrl.current);
    resultUrl.current = '';
    setResult(null);
  }

  async function addFiles(fileList) {
    const selected = Array.from(fileList);
    if (!selected.length || busy) return;
    const existingSize = multiple ? files.reduce((total, item) => total + item.file.size, 0) : 0;
    if ((!multiple && selected.length !== 1) ||
        selected.some((file) => !/\.pdf$/i.test(file.name) || file.size === 0) ||
        existingSize + selected.reduce((total, file) => total + file.size, 0) >= maxBytes) {
      setError('Select non-empty PDF files with a combined size under 500 MB.');
      return;
    }

    setBusy(true);
    setError('');
    const controller = new AbortController();
    request.current = controller;
    try {
      const form = new FormData();
      selected.forEach((file) => form.append('files', file));
      const response = await fetch(apiUrl('/api/PdfOperations/inspect'), { method: 'POST', body: form, signal: controller.signal });
      const data = await readJsonResponse(response);
      if (!Array.isArray(data.pageCounts) || data.pageCounts.length !== selected.length ||
          data.pageCounts.some((count) => !Number.isInteger(count) || count < 1)) {
        throw new Error('The server returned invalid PDF page counts.');
      }
      if (controller.signal.aborted) return;
      const added = selected.map((file, index) => ({ id: ++nextId.current, file, count: data.pageCounts[index] }));
      clearResult();
      setFiles((current) => multiple ? [...current, ...added] : added);
      if (operation === 'organize') {
        setPages((current) => [...current, ...added.flatMap((item) =>
          Array.from({ length: item.count }, (_, index) => ({ fileId: item.id, pageNumber: index + 1 })))]);
      }
    } catch (failure) {
      if (!controller.signal.aborted) setError(failure instanceof Error ? failure.message : 'Could not read the PDF.');
    } finally {
      if (!controller.signal.aborted) setBusy(false);
    }
  }

  function moveItem(items, setItems, index, step) {
    const next = index + step;
    if (next < 0 || next >= items.length) return;
    const reordered = [...items];
    [reordered[index], reordered[next]] = [reordered[next], reordered[index]];
    clearResult();
    setItems(reordered);
  }

  async function process() {
    if (busy) return;
    if ((operation === 'merge' && files.length < 2) || !files.length) {
      setError(operation === 'merge' ? 'Select at least two PDF files.' : 'Select a PDF file.');
      return;
    }
    if (operation === 'organize' && !pages.length) {
      setError('Keep at least one page.');
      return;
    }
    setBusy(true);
    setError('');
    clearResult();
    const controller = new AbortController();
    request.current = controller;
    try {
      const form = new FormData();
      const action = operation === 'split' ? splitMode : operation;
      if (multiple) files.forEach(({ file }) => form.append('files', file));
      else form.append('file', files[0].file);
      if (action === 'extract') form.append('ranges', ranges);
      if (action === 'rotate') form.append('degrees', degrees);
      if (action === 'organize') form.append('pages', JSON.stringify(pages.map((page) => ({
        fileIndex: files.findIndex((item) => item.id === page.fileId), pageNumber: page.pageNumber,
      }))));
      const response = await fetch(apiUrl(`/api/PdfOperations/${action}`), { method: 'POST', body: form, signal: controller.signal });
      if (!response.ok) await readJsonResponse(response);
      const zip = action === 'split';
      const expected = zip ? 'application/zip' : 'application/pdf';
      if ((response.headers.get('content-type') || '').split(';')[0].trim().toLowerCase() !== expected)
        throw new Error('The server returned an unexpected file type.');
      const blob = await response.blob();
      if (controller.signal.aborted) return;
      resultUrl.current = URL.createObjectURL(blob);
      setResult({ url: resultUrl.current, name: zip ? 'pages.zip' : `${action === 'extract' ? 'extracted' : action === 'organize' ? 'organized' : action === 'rotate' ? 'rotated' : 'merged'}.pdf` });
    } catch (failure) {
      if (!controller.signal.aborted) setError(failure instanceof Error ? failure.message : 'Could not process the PDF.');
    } finally {
      if (!controller.signal.aborted) setBusy(false);
    }
  }

  return <div className="jpg-page">
    <main className="jpg-workspace">
      <h1>{tools[operation].title}</h1>
      <p className="jpg-description">{tools[operation].description}</p>
      <label className={`jpg-select ${busy ? 'is-disabled' : ''}`}>
        {busy ? 'Please wait...' : files.length && multiple ? 'Add PDF files' : 'Select PDF files'}
        <input type="file" accept=".pdf,application/pdf" multiple={multiple} disabled={busy}
          onChange={(event) => { addFiles(event.target.files); event.target.value = ''; }} />
      </label>
      <p className="jpg-drop">PDF files only, combined size under 500 MB.</p>
      {files.length > 0 && <section className="pdf-operations" aria-label="PDF options">
        <h2>{operation === 'merge' ? 'Files in merge order' : 'Selected files'}</h2>
        <ol className="pdf-items">
          {files.map((item, index) => <li key={item.id}>
            <span>{item.file.name} <small>({item.count} {item.count === 1 ? 'page' : 'pages'})</small></span>
            {operation === 'merge' && <div className="pdf-item-actions">
              <button type="button" disabled={busy || index === 0} onClick={() => moveItem(files, setFiles, index, -1)} aria-label={`Move ${item.file.name} up`}>↑</button>
              <button type="button" disabled={busy || index === files.length - 1} onClick={() => moveItem(files, setFiles, index, 1)} aria-label={`Move ${item.file.name} down`}>↓</button>
              <button type="button" disabled={busy} onClick={() => { clearResult(); setFiles(files.filter((file) => file.id !== item.id)); }} aria-label={`Remove ${item.file.name}`}>Remove</button>
            </div>}
          </li>)}
        </ol>
        {operation === 'split' && <fieldset className="pdf-options" disabled={busy}>
          <legend>Split method</legend>
          <label><input type="radio" name="split-mode" checked={splitMode === 'extract'} onChange={() => { clearResult(); setSplitMode('extract'); }} /> Extract selected pages</label>
          <label><input type="radio" name="split-mode" checked={splitMode === 'split'} onChange={() => { clearResult(); setSplitMode('split'); }} /> Separate every page into a ZIP</label>
          {splitMode === 'extract' && <label>Pages or ranges, e.g. 1-3, 5
            <input type="text" value={ranges} placeholder="1-3, 5" onChange={(event) => { clearResult(); setRanges(event.target.value); }} />
          </label>}
        </fieldset>}
        {operation === 'rotate' && <label className="pdf-options">Clockwise rotation
          <select value={degrees} disabled={busy} onChange={(event) => { clearResult(); setDegrees(event.target.value); }}>
            <option value="90">90°</option><option value="180">180°</option><option value="270">270°</option>
          </select>
        </label>}
        {operation === 'organize' && <><h2>Pages in output order</h2>
          <ol className="pdf-items">{pages.map((page, index) => {
            const file = files.find((item) => item.id === page.fileId);
            return <li key={`${page.fileId}-${page.pageNumber}`}>
              <span>{file.file.name} — page {page.pageNumber}</span>
              <div className="pdf-item-actions">
                <button type="button" disabled={busy || index === 0} onClick={() => moveItem(pages, setPages, index, -1)} aria-label={`Move ${file.file.name} page ${page.pageNumber} up`}>↑</button>
                <button type="button" disabled={busy || index === pages.length - 1} onClick={() => moveItem(pages, setPages, index, 1)} aria-label={`Move ${file.file.name} page ${page.pageNumber} down`}>↓</button>
                <button type="button" disabled={busy} onClick={() => { clearResult(); setPages(pages.filter((_, position) => position !== index)); }} aria-label={`Remove ${file.file.name} page ${page.pageNumber}`}>Remove</button>
              </div>
            </li>;
          })}</ol></>}
        <button className="pdf-process" type="button" disabled={busy} onClick={process}>{busy ? 'Processing...' : tools[operation].title}</button>
      </section>}
      {error && <p className="jpg-message jpg-error" role="alert">{error}</p>}
      {result && <p className="pdf-result" role="status">Your file is ready. <a href={result.url} download={result.name}>Download {result.name}</a></p>}
    </main>
    <footer className="jpg-footer"><span>© Paperkit — Your PDF workspace</span><a href="/#tools">All tools</a></footer>
  </div>;
}
