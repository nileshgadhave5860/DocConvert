using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Tabula;
using Tabula.Detectors;
using Tabula.Extractors;
using UglyToad.PdfPig;

namespace Backend.Tools.PdfToExcel;

public sealed class PdfToExcelConvert
{
    public byte[] Convert(byte[] pdf)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        if (pdf.Length == 0) throw new ArgumentException("PDF data cannot be empty.", nameof(pdf));
        using var document = PdfDocument.Open(pdf, new ParsingOptions { ClipPaths = true });
        using var output = new MemoryStream();
        using (var workbook = SpreadsheetDocument.Create(output, SpreadsheetDocumentType.Workbook))
        {
            var workbookPart = workbook.AddWorkbookPart();
            workbookPart.Workbook = new Workbook(new Sheets());
            var sheets = workbookPart.Workbook.GetFirstChild<Sheets>()!;
            uint sheetId = 0;
            for (int pageNumber = 1; pageNumber <= document.NumberOfPages; pageNumber++)
            {
                PageArea page = ObjectExtractor.Extract(document, pageNumber);
                IReadOnlyList<Tabula.Table> tables = new SpreadsheetExtractionAlgorithm().Extract(page);
                if (tables.Count == 0)
                {
                    var detector = new SimpleNurminenDetectionAlgorithm();
                    var extractor = new BasicExtractionAlgorithm();
                    tables = detector.Detect(page).SelectMany(region =>
                        extractor.Extract(page.GetArea(region.BoundingBox))).ToList();
                }

                foreach (var table in tables)
                {
                    if (table.RowCount == 0 || table.ColumnCount == 0 ||
                        !table.Rows.SelectMany(row => row).Any(cell => !string.IsNullOrWhiteSpace(cell.GetText())))
                        continue;
                    var sheetPart = workbookPart.AddNewPart<WorksheetPart>();
                    var data = new SheetData();
                    foreach (var row in table.Rows)
                    {
                        var sheetRow = new Row();
                        foreach (var cell in row)
                        {
                            sheetRow.Append(new DocumentFormat.OpenXml.Spreadsheet.Cell
                            {
                                DataType = CellValues.InlineString,
                                InlineString = new InlineString(new Text(cell.GetText()) { Space = SpaceProcessingModeValues.Preserve })
                            });
                        }
                        data.Append(sheetRow);
                    }
                    sheetPart.Worksheet = new Worksheet(data);
                    sheetId++;
                    sheets.Append(new Sheet { Id = workbookPart.GetIdOfPart(sheetPart), SheetId = sheetId, Name = $"Table {sheetId}" });
                }
            }
            if (sheetId == 0) throw new InvalidOperationException("No extractable tables were found in the PDF.");
            workbookPart.Workbook.Save();
        }
        return output.ToArray();
    }
}
