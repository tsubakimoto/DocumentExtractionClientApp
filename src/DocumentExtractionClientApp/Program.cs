using CommunityToolkit.DocumentExtraction.PdfPig;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DocumentExtraction;
using Microsoft.Extensions.Documents;
using UglyToad.PdfPig.DocumentLayoutAnalysis.PageSegmenter;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: DocumentExtractionClientApp <path-to-pdf>");
    return 1;
}

string path = Path.GetFullPath(args[0]);
if (!File.Exists(path))
{
    Console.Error.WriteLine($"PDF file not found: {path}");
    return 1;
}

using DocumentExtractionClient extractor = new PdfPigDocumentExtractionClient(
    pageSegmenter: DocstrumBoundingBoxes.Instance,
    roleResolver: block =>
        block.TextLines[0].Words[0].Letters[0].PointSize >= 13 ? "heading" : null);

await using FileStream input = File.OpenRead(path);
ExtractionDocument document = await extractor.ExtractAsync(
    input,
    Path.GetFileName(path),
    "application/pdf");

Console.WriteLine($"{document.Identifier}: {document.Sections.Count} sections");
Console.WriteLine();

foreach (ExtractionDocumentSection section in document.Sections)
{
    int? pageNumber = section.Sources.FirstOrDefault()?.Page.PageNumber;
    Console.WriteLine($"Section (page {pageNumber?.ToString() ?? "?"}), {section.Elements.Count} elements");

    foreach (ExtractionDocumentElement element in section.Elements)
    {
        string text = element.Content is TextContent textContent
            ? textContent.Text.ReplaceLineEndings(" ")
            : string.Empty;

        if (text.Length > 70)
        {
            text = $"{text[..67]}...";
        }

        string kind = element switch
        {
            ExtractionDocumentTextElement { HeadingLevel: { } level } => $"heading {level}",
            ExtractionDocumentTextElement textElement => textElement.Role ?? "text",
            ExtractionDocumentTableElement table => $"table {table.Cells.RowCount}x{table.Cells.ColumnCount}",
            ExtractionDocumentImageElement => "image",
            _ => element.GetType().Name,
        };

        Console.WriteLine($"  [{kind}] {text}");
    }
}

return 0;
