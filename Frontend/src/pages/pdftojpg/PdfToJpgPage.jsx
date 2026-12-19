import DocumentConversionPage from '../DocumentConversionPage';

const config = {
  title: 'PDF to images',
  description: 'Convert each PDF page into a PNG image, packaged in a ZIP file.',
  inputName: 'PDF',
  accept: '.pdf,application/pdf',
  extension: /\.pdf$/i,
  fieldName: 'pdf',
  controller: 'PdfToImage',
  contentType: 'application/zip',
  fileName: 'images.zip',
  outputName: 'ZIP',
  readyMessage: 'Your PNG images are ready to download.',
  downloadLabel: 'Download images ZIP',
};

export default function PdfToJpgPage() {
  return <DocumentConversionPage config={config} />;
}
