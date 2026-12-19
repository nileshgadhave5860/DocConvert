import DocumentConversionPage from '../DocumentConversionPage';

const config = {
  title: 'Word to PDF',
  description: 'Turn your DOC or DOCX document into a PDF file.',
  inputName: 'Word',
  accept: '.doc,.docx,application/msword,application/vnd.openxmlformats-officedocument.wordprocessingml.document',
  extension: /\.docx?$/i,
  fieldName: 'file',
  controller: 'WordToPdf',
  contentType: 'application/pdf',
  fileName: 'document.pdf',
  outputName: 'PDF',
  readyMessage: 'Your PDF is ready to download.',
  downloadLabel: 'Download PDF',
};

export default function WordToPdfPage() {
  return <DocumentConversionPage config={config} />;
}
