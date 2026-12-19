import DocumentConversionPage from '../DocumentConversionPage';

const config = {
  title: 'PDF to Word',
  description: 'Convert your PDF into a DOCX containing page images. The content is not editable or searchable.',
  inputName: 'PDF',
  accept: '.pdf,application/pdf',
  extension: /\.pdf$/i,
  fieldName: 'file',
  controller: 'PdfToWord',
  contentType: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
  fileName: 'document.docx',
  outputName: 'Word document',
  readyMessage: 'Your Word document is ready to download.',
  downloadLabel: 'Download Word',
};

export default function PdfToWordPage() {
  return <DocumentConversionPage config={config} />;
}
