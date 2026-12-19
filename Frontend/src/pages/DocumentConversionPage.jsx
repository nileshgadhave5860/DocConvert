import { useEffect, useRef, useState } from 'react';
import { apiUrl, readJsonResponse } from '../api';

const maxFileBytes = 500 * 1024 * 1024;

export default function DocumentConversionPage({ config }) {
  const [file, setFile] = useState(null);
  const [job, setJob] = useState(null);
  const [phase, setPhase] = useState('idle');
  const [percentage, setPercentage] = useState(0);
  const [error, setError] = useState('');
  const [statusError, setStatusError] = useState('');
  const [statusRetry, setStatusRetry] = useState(0);
  const [dragging, setDragging] = useState(false);
  const [downloading, setDownloading] = useState(false);
  const [downloaded, setDownloaded] = useState(false);
  const request = useRef(null);
  const archiveUrl = useRef('');
  const busy = phase === 'uploading' || phase === 'processing' || downloading;

  useEffect(() => () => {
    request.current?.abort();
    if (archiveUrl.current) URL.revokeObjectURL(archiveUrl.current);
  }, []);

  useEffect(() => {
    if (!job || phase !== 'processing' || statusError) return;
    const controller = new AbortController();
    let timer;

    async function checkStatus() {
      try {
        const response = await fetch(apiUrl(`/api/${config.controller}/status/${encodeURIComponent(job)}`), { signal: controller.signal });
        const result = await readJsonResponse(response);
        if (!['processing', 'completed', 'failed'].includes(result.status) ||
            !Number.isInteger(result.percentage) || result.percentage < 0 || result.percentage > 100 ||
            (result.status === 'completed' && result.percentage !== 100)) {
          throw new Error('The server returned an invalid conversion status.');
        }
        if (controller.signal.aborted) return;
        setPercentage(result.percentage);
        if (result.status === 'failed') {
          setError(result.error || `Conversion failed. Please try another ${config.inputName}.`);
          setPhase('failed');
        } else if (result.status === 'completed') {
          setPhase('completed');
        } else {
          timer = setTimeout(checkStatus, 1000);
        }
      } catch (statusFailure) {
        if (!controller.signal.aborted) {
          setStatusError(statusFailure instanceof Error ? statusFailure.message : 'Could not check conversion status.');
        }
      }
    }

    checkStatus();
    return () => { controller.abort(); clearTimeout(timer); };
  }, [config, job, phase, statusError, statusRetry]);

  async function selectFile(fileList) {
    const selected = Array.from(fileList);
    if (selected.length === 0 || busy) return;
    if (selected.length !== 1 || !config.extension.test(selected[0].name) ||
        selected[0].size === 0 || selected[0].size >= maxFileBytes) {
      setError(`Please select one non-empty ${config.inputName} under 500 MB.`);
      return;
    }

    if (archiveUrl.current) URL.revokeObjectURL(archiveUrl.current);
    archiveUrl.current = '';
    setDownloaded(false);
    setFile(selected[0]);
    setJob(null);
    setPercentage(0);
    setError('');
    setStatusError('');
    setPhase('uploading');
    const controller = new AbortController();
    request.current = controller;
    try {
      const form = new FormData();
      form.append(config.fieldName, selected[0]);
      const response = await fetch(apiUrl(`/api/${config.controller}/upload`), {
        method: 'POST', body: form, signal: controller.signal,
      });
      const result = await readJsonResponse(response);
      if (typeof result.id !== 'string' || !result.id) {
        throw new Error('The server returned an invalid upload response.');
      }
      if (!controller.signal.aborted) {
        setJob(result.id);
        setPhase('processing');
      }
    } catch (uploadError) {
      if (!controller.signal.aborted) {
        setError(uploadError instanceof Error ? uploadError.message : 'Upload failed. Please try again.');
        setPhase('failed');
      }
    }
  }

  async function downloadResult() {
    if (!job || downloading) return;
    setDownloading(true);
    setError('');
    const controller = new AbortController();
    request.current = controller;
    try {
      if (!archiveUrl.current) {
        const response = await fetch(apiUrl(`/api/${config.controller}/download/${encodeURIComponent(job)}`), { signal: controller.signal });
        if (!response.ok) await readJsonResponse(response);
        if ((response.headers.get('content-type') || '').split(';')[0].trim().toLowerCase() !== config.contentType) {
          throw new Error(`The server did not return a ${config.outputName} file.`);
        }
        const blob = await response.blob();
        if (controller.signal.aborted) return;
        archiveUrl.current = URL.createObjectURL(blob);
      }
      const link = document.createElement('a');
      link.href = archiveUrl.current;
      link.download = config.fileName;
      document.body.appendChild(link);
      link.click();
      link.remove();
      setDownloaded(true);
    } catch (downloadError) {
      if (!controller.signal.aborted) {
        setError(downloadError instanceof Error ? downloadError.message : 'Download failed. Please try again.');
      }
    } finally {
      if (!controller.signal.aborted) setDownloading(false);
    }
  }

  return (
    <div className="jpg-page">
      <main
        className={`jpg-workspace ${dragging ? 'is-dragging' : ''}`}
        onDragOver={(event) => { event.preventDefault(); if (!busy) setDragging(true); }}
        onDragLeave={(event) => { if (!event.currentTarget.contains(event.relatedTarget)) setDragging(false); }}
        onDrop={(event) => { event.preventDefault(); setDragging(false); selectFile(event.dataTransfer.files); }}
      >
        <h1>{config.title}</h1>
        <p className="jpg-description">{config.description}</p>
        {phase !== 'completed' && (
          <>
            <label className={`jpg-select ${busy ? 'is-disabled' : ''}`}>
              {phase === 'uploading' ? 'Uploading...' : `Select ${config.inputName} file`}
              <input type="file" accept={config.accept} disabled={busy} onChange={(event) => { selectFile(event.target.files); event.target.value = ''; }} />
            </label>
            <p className="jpg-drop">or drop one {config.inputName} file here</p>
          </>
        )}
        {file && <div className="jpg-selection" role="status">
          <strong>{file.name}</strong>
          {phase === 'uploading' && <span>Uploading {config.inputName}...</span>}
          {phase === 'processing' && !statusError && <span>Converting {config.inputName}: {percentage}%</span>}
          {phase === 'completed' && <span>{config.readyMessage}</span>}
        </div>}
        {statusError && <div className="jpg-message jpg-error" role="alert">
          <p>Could not check conversion status: {statusError}</p>
          <button className="jpg-retry" type="button" onClick={() => { setStatusError(''); setStatusRetry((value) => value + 1); }}>Retry status check</button>
        </div>}
        {error && <p className="jpg-message jpg-error" role="alert">{error}</p>}
        {phase === 'completed' && <>
          <div className="download-action"><button className="download-button document-download" type="button" disabled={downloading} onClick={downloadResult}>{downloading ? 'Downloading...' : config.downloadLabel}</button></div>
          <p className="jpg-drop">{downloaded ? `You can download the ${config.outputName} again while this page is open.` : 'The server removes the files after a successful download.'}</p>
          <button className="jpg-retry" type="button" disabled={downloading} onClick={() => {
            if (archiveUrl.current) URL.revokeObjectURL(archiveUrl.current);
            archiveUrl.current = '';
            setFile(null);
            setJob(null);
            setError('');
            setPhase('idle');
          }}>Convert another {config.inputName}</button>
        </>}
      </main>
      <footer className="jpg-footer"><span>© Paperkit — Your PDF workspace</span><a href="/#tools">All tools</a></footer>
    </div>
  );
}
