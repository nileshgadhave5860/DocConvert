# Paperkit dashboard

A responsive React dashboard inspired by online PDF tool directories. The JPG to PDF page uploads images, allows adding more, and converts them using the backend. Once complete, the download screen provides the PDF. The layout options are only a preview and are not applied. Image previews are kept in memory and must be selected again after a page refresh. The backend deletes the job after a successful PDF download.

The PDF to images page uploads one PDF and checks the conversion status until its PNG pages are ready as a ZIP download. The backend deletes the job after a successful download; the ZIP remains available for another download while the page stays open. Refreshing the page starts a new session.

Word to PDF accepts DOC or DOCX files. PDF to Word creates a DOCX containing non-editable page images. Both pages poll the backend for conversion status and allow the result to be downloaded again while the page remains open. Word-to-PDF conversion requires LibreOffice on the backend; see the [backend README](../Backend/README.md) for configuration.

PowerPoint to PDF accepts PPT or PPTX; Excel to PDF accepts XLS or XLSX.
PDF to PowerPoint creates non-editable page-image slides. PDF to Excel extracts
detected tables into editable sheets, but results may be inaccurate and scanned
pages are not supported. PDF to Markdown extracts selectable text only, without
OCR or formatting. These tools use the same upload, status, and download flow;
the Office-to-PDF and PDF-to-PowerPoint tools require LibreOffice on the backend.

Merge PDF lets you reorder files. Split PDF extracts selected page ranges or
downloads individual pages in a ZIP. Rotate PDF rotates all pages, and Organize
PDF lets you reorder or remove pages and add pages from other PDFs. These tools
inspect uploaded files and return the result directly; page lists use labels
rather than thumbnails. Password-protected PDFs are not supported.

Protect PDF encrypts a file with a password; Unlock PDF requires the owner
password and returns an unencrypted file. Use HTTPS when accessing the backend
over a network. PDF changes may invalidate existing digital signatures.

Compress PDF and Repair PDF require qpdf configured on the backend; see the
[backend README](../Backend/README.md). Compression may not reduce every file,
and repaired PDFs should be checked for lost content.

OCR PDF adds an English searchable text layer to rendered page images. It
requires OCR language data configured on the backend, flattens pages, and can
make recognition errors; see the [backend README](../Backend/README.md).

## Run locally

```sh
npm install
npm run dev
```

Start the backend at `http://localhost:5158` before uploading files. The Vite development and preview servers proxy `/api` requests to that address. A production deployment must proxy `/api` to the backend as well.

Run `npm run build` to create a production build.

## Run in Docker

Build and run the frontend on the same Docker network as the backend. The
frontend's Nginx server serves the Vite build and forwards `/api` requests to
the container named `backend` on port 8080.

```sh
docker build -t docconvert-frontend .
docker run --name frontend --network docconvert -p 7005:80 docconvert-frontend
```

Open `http://localhost:7005`. The host-level Nginx example is in
[`../nginx/frontend`](../nginx/frontend); replace its example hostname and
Certbot certificate paths before enabling it.

For automated deployment of both containers, see the
[GitHub Actions deployment guide](../DEPLOYMENT.md).
