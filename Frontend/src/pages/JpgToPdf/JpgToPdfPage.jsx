import { useState } from 'react';
import { areValidJpgFiles, uploadImageFiles } from '../../imageUpload';

export default function JpgToPdfPage({ onUploaded }) {
  const [files, setFiles] = useState([]);
  const [error, setError] = useState('');
  const [dragging, setDragging] = useState(false);
  const [uploading, setUploading] = useState(false);

  function selectFiles(fileList) {
    const selected = Array.from(fileList);
    if (selected.length === 0 || uploading) return;
    if (!areValidJpgFiles(selected)) {
      setError('Please select non-empty JPG or JPEG images only.');
      setFiles([]);
      return;
    }
    setError('');
    setFiles(selected);
    uploadImages(selected);
  }

  async function uploadImages(selected) {
    setUploading(true);
    setError('');
    try {
      const result = await uploadImageFiles(selected);
      onUploaded(selected, result.id);
    } catch (uploadError) {
      setError(uploadError instanceof Error ? uploadError.message : 'Upload failed. Please try again.');
    } finally {
      setUploading(false);
    }
  }

  return (
    <div className="jpg-page">
      <main
        className={`jpg-workspace ${dragging ? 'is-dragging' : ''}`}
        onDragOver={(event) => { event.preventDefault(); if (!uploading) setDragging(true); }}
        onDragLeave={(event) => { if (!event.currentTarget.contains(event.relatedTarget)) setDragging(false); }}
        onDrop={(event) => { event.preventDefault(); setDragging(false); selectFiles(event.dataTransfer.files); }}
      >
        <h1>JPG to PDF</h1>
        <p className="jpg-description">Turn your JPG images into a PDF, all in one place.</p>
        <label className={`jpg-select ${uploading ? 'is-disabled' : ''}`}>
          {uploading ? 'Uploading...' : 'Select JPG images'}
          <input type="file" accept=".jpg,.jpeg,image/jpeg" multiple disabled={uploading} onChange={(event) => { selectFiles(event.target.files); event.target.value = ''; }} />
        </label>
        <p className="jpg-drop">or drop JPG images here</p>
        {error && <p className="jpg-message jpg-error" role="alert">{error}</p>}
        {files.length > 0 && <div className="jpg-selection" role="status"><strong>{files.length} {files.length === 1 ? 'image' : 'images'} selected</strong><span>{files.map((file) => file.name).join(', ')}</span>{uploading && <small>Uploading images...</small>}{error && <button className="jpg-retry" type="button" onClick={() => uploadImages(files)}>Retry upload</button>}</div>}
      </main>
      <footer className="jpg-footer"><span>© Paperkit — Your PDF workspace</span><a href="/#tools">All tools</a></footer>
    </div>
  );
}
