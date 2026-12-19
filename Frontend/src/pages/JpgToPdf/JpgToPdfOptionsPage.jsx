import { useCallback, useEffect, useState } from 'react';
import { ArrowRight, Image, Plus, RectangleHorizontal, RectangleVertical } from 'lucide-react';
import { apiUrl, readJsonResponse } from '../../api';
import { areValidJpgFiles, uploadImageFiles } from '../../imageUpload';

async function getProgress(response) {
  const result = await readJsonResponse(response);
  if (!['uploaded', 'processing', 'completed', 'failed'].includes(result.status) ||
      !Number.isInteger(result.percentage) || result.percentage < 0 || result.percentage > 100) {
    throw new Error('The server returned an invalid conversion status.');
  }
  return { phase: result.status, percentage: result.percentage };
}

export default function JpgToPdfOptionsPage({ upload, onImagesAdded, conversion, setConversion, onDownload }) {
  const [previews, setPreviews] = useState([]);
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState('');
  const [conversionError, setConversionError] = useState('');
  const [statusError, setStatusError] = useState('');
  const uploadLocked = !['idle', 'uploaded', 'failed'].includes(conversion.phase);
  const updateConversion = useCallback((progress) => {
    setConversion((current) => current.id === upload?.id ? { ...progress, id: current.id } : current);
  }, [setConversion, upload?.id]);

  useEffect(() => {
    if (!upload) return;
    const images = upload.files.map((file) => ({ file, url: URL.createObjectURL(file) }));
    setPreviews(images);
    return () => images.forEach(({ url }) => URL.revokeObjectURL(url));
  }, [upload]);

  useEffect(() => {
    if (!upload || conversion.phase !== 'processing' || statusError) return;
    const controller = new AbortController();
    const timer = setTimeout(async () => {
      try {
        const response = await fetch(apiUrl(`/api/ImageToPdf/status/${encodeURIComponent(upload.id)}`), { signal: controller.signal });
        const progress = await getProgress(response);
        if (!controller.signal.aborted) updateConversion(progress);
      } catch (statusFailure) {
        if (!controller.signal.aborted) setStatusError(statusFailure instanceof Error ? statusFailure.message : 'Could not check conversion status.');
      }
    }, 1000);
    return () => { clearTimeout(timer); controller.abort(); };
  }, [upload, conversion, updateConversion, statusError]);

  async function convertToPdf() {
    if (!upload || uploading || !['idle', 'uploaded', 'failed', 'unknown'].includes(conversion.phase)) return;
    setConversionError('');
    setStatusError('');
    updateConversion({ phase: 'starting', percentage: 0 });
    try {
      const response = await fetch(apiUrl(`/api/ImageToPdf/convert/${encodeURIComponent(upload.id)}`), { method: 'POST' });
      updateConversion(await getProgress(response));
    } catch (conversionFailure) {
      updateConversion({ phase: 'unknown', percentage: 0 });
      setConversionError(conversionFailure instanceof Error ? conversionFailure.message : 'Could not start conversion.');
    }
  }

  async function addImages(fileList) {
    const selected = Array.from(fileList);
    if (!selected.length || uploading || uploadLocked) return;
    if (!areValidJpgFiles(selected)) {
      setError('Please select non-empty JPG or JPEG images only.');
      return;
    }

    setError('');
    setUploading(true);
    try {
      await uploadImageFiles(selected, upload.id);
      onImagesAdded(upload.id, selected);
      updateConversion({ phase: 'idle', percentage: 0 });
    } catch (uploadError) {
      setError(uploadError instanceof Error ? uploadError.message : 'Upload failed. Please try again.');
    } finally {
      setUploading(false);
    }
  }

  if (!upload) {
    return <main className="review-empty"><h1>No images to review</h1><p>Your image previews are only available in this browser session. Please select your images again.</p><a href="/jpg_to_pdf">Select JPG images</a></main>;
  }

  return (
    <main className="review-layout">
      <section className="review-workspace" aria-label="Uploaded images" tabIndex={0}>
        <div className="review-heading"><div><span className="section-kicker"><span /> YOUR IMAGES</span><h1>Ready to review</h1><p>{upload.files.length} {upload.files.length === 1 ? 'image' : 'images'} uploaded</p></div><label className={`review-add ${uploading || uploadLocked ? 'is-disabled' : ''}`}><Plus size={16} /> {uploading ? 'Uploading...' : 'Add images'}<input type="file" accept=".jpg,.jpeg,image/jpeg" multiple disabled={uploading || uploadLocked} onChange={(event) => { addImages(event.target.files); event.target.value = ''; }} /></label></div>
        {error && <p className="review-upload-error" role="alert">{error}</p>}
        <div className="review-images">
          {previews.map(({ file, url }, index) => (
            <figure className="review-image" key={url}>
              <span className="review-image-size">{(file.size / 1024).toFixed(1)} KB</span>
              <div className="review-image-paper"><img src={url} alt={`Preview of ${file.name}`} /></div>
              <figcaption title={file.name}><span>{index + 1}.</span> {file.name}</figcaption>
            </figure>
          ))}
        </div>
      </section>
      <aside className="review-sidebar">
        <h2>Image to PDF options</h2>
        <div className="review-options">
          <p className="review-notice">Layout options are a design preview and are not applied to the PDF.</p>
          <fieldset disabled>
            <legend>Page orientation</legend>
            <div className="review-choice-row">
              <label className="review-choice selected"><input type="radio" name="orientation" defaultChecked /><RectangleVertical size={30} />Portrait</label>
              <label className="review-choice"><input type="radio" name="orientation" /><RectangleHorizontal size={30} />Landscape</label>
            </div>
          </fieldset>
          <fieldset disabled>
            <legend>Page size</legend>
            <select aria-label="Page size" defaultValue="a4"><option value="a4">A4 (297 × 210 mm)</option></select>
          </fieldset>
          <fieldset disabled>
            <legend>Margin</legend>
            <div className="review-choice-row">
              <label className="review-choice selected"><input type="radio" name="margin" defaultChecked /><Image size={26} />No margin</label>
              <label className="review-choice"><input type="radio" name="margin" /><Image size={22} />Small</label>
              <label className="review-choice"><input type="radio" name="margin" /><Image size={18} />Big</label>
            </div>
          </fieldset>
          <label className="review-merge"><input type="checkbox" checked disabled readOnly /> Merge all images in one PDF file</label>
          <div className="review-conversion" aria-live="polite">
            {conversion.phase === 'starting' && <p>Starting conversion...</p>}
            {conversion.phase === 'processing' && <p>Converting: {conversion.percentage}%</p>}
            {conversion.phase === 'completed' && <p>Your PDF is ready. The download is available once.</p>}
            {conversion.phase === 'failed' && <p className="review-conversion-error">Conversion failed. Check your images and try again.</p>}
            {conversion.phase === 'uploaded' && <p>Conversion is not running. Please start it again.</p>}
            {conversionError && <p className="review-conversion-error" role="alert">{conversionError}</p>}
            {statusError && <><p className="review-conversion-error" role="alert">Could not check conversion status: {statusError}</p><button className="jpg-retry" type="button" onClick={() => setStatusError('')}>Retry status check</button></>}
          </div>
          {conversion.phase === 'completed'
            ? <button className="review-convert" type="button" onClick={onDownload}>Download PDF <ArrowRight size={20} /></button>
            : <button className="review-convert" type="button" onClick={convertToPdf} disabled={uploading || !['idle', 'uploaded', 'failed', 'unknown'].includes(conversion.phase)}>{conversion.phase === 'failed' || conversion.phase === 'unknown' ? 'Retry conversion' : 'Convert to PDF'} <ArrowRight size={20} /></button>}
        </div>
      </aside>
    </main>
  );
}
