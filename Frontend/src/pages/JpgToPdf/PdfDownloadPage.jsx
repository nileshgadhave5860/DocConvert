import { useEffect, useRef, useState } from 'react';
import { ArrowLeft, ArrowRight, Download, Files, Layers2, Minimize2, ShieldCheck } from 'lucide-react';
import { apiUrl, readJsonResponse } from '../../api';

export default function PdfDownloadPage({ upload, conversion, onBack }) {
  const [downloading, setDownloading] = useState(false);
  const [downloaded, setDownloaded] = useState(false);
  const [error, setError] = useState('');
  const pdfUrl = useRef('');
  const request = useRef(null);

  useEffect(() => () => {
    request.current?.abort();
    if (pdfUrl.current) URL.revokeObjectURL(pdfUrl.current);
  }, []);

  async function downloadPdf() {
    if (!upload || downloading) return;
    setDownloading(true);
    setError('');
    const controller = new AbortController();
    request.current = controller;
    try {
      if (!pdfUrl.current) {
        const response = await fetch(apiUrl(`/api/ImageToPdf/download/${encodeURIComponent(upload.id)}`), { signal: controller.signal });
        if (!response.ok) await readJsonResponse(response);
        if (!(response.headers.get('content-type') || '').toLowerCase().startsWith('application/pdf')) {
          throw new Error('The server did not return a PDF file.');
        }
        const blob = await response.blob();
        if (controller.signal.aborted) return;
        pdfUrl.current = URL.createObjectURL(blob);
      }
      const link = document.createElement('a');
      link.href = pdfUrl.current;
      link.download = 'images.pdf';
      document.body.appendChild(link);
      link.click();
      link.remove();
      setDownloaded(true);
    } catch (downloadError) {
      if (!controller.signal.aborted) setError(downloadError instanceof Error ? downloadError.message : 'Download failed. Please try again.');
    } finally {
      if (!controller.signal.aborted) setDownloading(false);
    }
  }

  if (!upload || conversion.phase !== 'completed') {
    return <main className="review-empty"><h1>No PDF ready to download</h1><p>Select images and complete a conversion first.</p><a href="/jpg_to_pdf">Select JPG images</a></main>;
  }

  return (
    <main className="download-page">
      <div className="download-content">
        <div className="download-action">
          <button type="button" className="download-back" onClick={onBack} aria-label="Back to image review"><ArrowLeft size={20} /></button>
          <button type="button" className="download-button" onClick={downloadPdf} disabled={downloading}><Download size={22} /> {downloading ? 'Downloading...' : 'Download PDF'}</button>
        </div>
        <p className="download-note" role="status">{downloaded ? 'Download started. You can download it again while this page is open.' : 'Your PDF is ready. The backend removes it after a successful download.'}</p>
        {error && <p className="download-error" role="alert">{error}</p>}
        <section className="download-card">
          <h1>What would you like to do next?</h1>
          <div className="download-tools">
            <a href="/?category=Optimize#tools"><span className="download-tool-icon green"><Minimize2 size={20} /></span><span>Optimize a PDF</span><ArrowRight size={16} /></a>
            <a href="/?category=Organize#tools"><span className="download-tool-icon coral"><Files size={20} /></span><span>Organize files</span><ArrowRight size={16} /></a>
            <a href="/?category=Convert#tools"><span className="download-tool-icon blue"><Layers2 size={20} /></span><span>Explore conversions</span><ArrowRight size={16} /></a>
          </div>
          <a className="download-more" href="/#tools">See all tools <ArrowRight size={14} /></a>
        </section>
        <section className="download-info"><span><ShieldCheck size={24} /></span><div><h2>You're all set</h2><p>Keep working with your documents using the tools in your workspace.</p></div></section>
      </div>
    </main>
  );
}
