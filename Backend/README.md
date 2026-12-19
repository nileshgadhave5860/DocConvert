# Document conversion APIs

Word-to-PDF, PowerPoint-to-PDF, Excel-to-PDF, and PDF-to-PowerPoint require
LibreOffice on the server. On Windows the default
executable is `C:\Program Files\LibreOffice\program\soffice.exe`; on other systems
it is `soffice` on `PATH`. Override it with the `LibreOffice:Executable`
configuration setting (or the `LibreOffice__Executable` environment variable).
Run LibreOffice with appropriate OS-level isolation when processing untrusted files.

For `WordToPdf`, `PdfToWord`, `PowerPointToPdf`, `ExcelToPdf`,
`PdfToPowerPoint`, `PdfToExcel`, or `PdfToMarkdown`, upload a file using
`POST /api/{controller}/upload` as multipart form field `file`, poll
`GET /api/{controller}/status/{id}`, and download the result from
`GET /api/{controller}/download/{id}` after completion. Word-to-PDF accepts
DOC and DOCX and produces PDF. PDF-to-Word produces DOCX containing one PNG
image per PDF page: text and images are not editable, and page sizes may differ.
PowerPoint-to-PDF accepts PPT and PPTX; Excel-to-PDF accepts XLS and XLSX.
PDF-to-PowerPoint produces PPTX with one non-editable page image per slide.
PDF-to-Excel extracts detected tables into editable XLSX sheets; layout and
values can be inaccurate, and no OCR is performed. PDF-to-Markdown extracts
selectable text only, not formatting or OCR from scanned pages. A PDF with no
extractable tables or selectable text fails the corresponding conversion.
The server removes the job after a successful download. The upload limit is
500 MB including multipart overhead. See [api.http](api/api.http) for examples.

## PDF page operations

`PdfOperations` provides multipart POST endpoints `inspect`, `merge`, `extract`,
`split`, `rotate`, and `organize`; see [api.http](api/api.http). They return the
result directly, rather than creating a status job. Merge follows file upload
order. Extract accepts comma-separated page numbers and ranges in the requested
order; split returns one PDF per page in a ZIP. Rotate applies a clockwise
90, 180, or 270 degree rotation to all pages. Organize accepts an ordered JSON
array of zero-based `fileIndex` and one-based `pageNumber` values and can
combine pages from multiple files. Duplicate pages and overlapping ranges are
rejected.

Password-protected PDFs are not supported. PDF pages are imported rather than
rendered; document-level features such as forms, bookmarks, and digital
signatures may not be retained. Verify important output before use. The 500 MB
limit includes multipart overhead; PDFs are processed in server memory.

## PDF password protection

`POST /api/PdfSecurity/protect` accepts a PDF and password as multipart fields
`file` and `password`, and returns an AES-256 encrypted PDF. The supplied
password is used as both the user and owner password. `POST /api/PdfSecurity/unlock`
accepts the same fields and requires the owner password; it does not bypass a
forgotten password. Results are returned directly. Use HTTPS between the
browser and server, as the password and document are sent to the server.
Changing a PDF may invalidate existing digital signatures.

## PDF compression and repair

Install [qpdf](https://qpdf.readthedocs.io/en/stable/installation.html) on the
backend and put `qpdf` on `PATH`, or set `Qpdf:Executable` (environment variable
`Qpdf__Executable`) to its executable. `POST /api/PdfOptimize/compress` and
`POST /api/PdfOptimize/repair` accept multipart field `file` and return a PDF
directly. Compression recompresses streams without changing page content; it
fails if the output is not smaller. Repair is best-effort and may lose content;
always inspect the result. Encrypted PDFs are not supported. Both operations
rewrite the file and can invalidate digital signatures. Uploaded files are
temporarily written to the server's temporary directory and removed afterward.

Set `QPDF_EXECUTABLE` to the qpdf executable when running the
`Testcase/PdfOptimize.Tests` integration tests.

## English OCR

The OCR tool uses Tesseract locally. Download
[`eng.traineddata`](https://github.com/tesseract-ocr/tessdata_fast/raw/main/eng.traineddata)
and [`pdf.ttf`](https://github.com/tesseract-ocr/tessconfigs/raw/main/pdf.ttf)
into the same directory. Configure its path with `Tesseract:DataPath` or
`Tesseract__DataPath`; the default is `tessdata` under the API content root.
The NuGet package supplies Windows native libraries; other systems need
compatible Tesseract 5.2 and Leptonica 1.82 native libraries available.
`POST /api/PdfOcr/convert` accepts multipart field `file` and returns a PDF.
Pages are rendered as images with an English searchable text layer; formatting,
interactive features, and existing signatures are not preserved. OCR can be
inaccurate or miss text. Password-protected PDFs are not supported. Intermediate
PDF output is temporarily written to the server's temporary directory.

Set `TESSDATA_PATH` to the language-data directory when running
`Testcase/PdfOcr.Tests` integration tests.

## Run in Docker

Build and run the API from this directory. The image includes LibreOffice,
qpdf, and English Tesseract data.

```sh
docker build -t docconvert-backend .
docker network create docconvert
docker run -d --name backend --network docconvert -p 7006:8080 -v docconvert-storage:/app/storage docconvert-backend
```

The API is available at `http://localhost:7006`. Keep the storage volume if
converted files should persist across container restarts.

The host-level Nginx example is in [`../nginx/backend`](../nginx/backend).
Replace its example hostname and Certbot certificate paths before enabling it.
For automated deployment of both containers, see the
[GitHub Actions deployment guide](../DEPLOYMENT.md).
