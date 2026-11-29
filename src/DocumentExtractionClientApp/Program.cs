using DocumentExtractionClientApp;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.DocumentExtraction;
using Microsoft.Extensions.Documents;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: DocumentExtractionClientApp <path-to-document.pdf-or-docx>");
    return 1;
}

string path = Path.GetFullPath(args[0]);
if (!File.Exists(path))
{
    Console.Error.WriteLine($"Document file not found: {path}");
    return 1;
}

if (!DocumentExtractionClientFactory.IsSupportedFile(path))
{
    Console.Error.WriteLine(
        $"Unsupported document format '{Path.GetExtension(path)}'. Use .pdf or .docx.");
    return 1;
}

ExtractionDocument document;
try
{
    using DocumentExtractionClient extractor = DocumentExtractionClientFactory.Create(path);
    await using FileStream input = File.OpenRead(path);
    document = await extractor.ExtractAsync(
        input,
        Path.GetFileName(path),
        DocumentExtractionClientFactory.GetMediaType(path));
}
catch (InvalidDataException exception)
{
    Console.Error.WriteLine($"Unable to extract '{path}': {exception.Message}");
    return 1;
}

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
            ExtractionDocumentTableElement table =>
                $"table {table.Cells.RowCount}x{table.Cells.ColumnCount}",
            ExtractionDocumentImageElement => "image",
            _ => element.GetType().Name,
        };

        Console.WriteLine($"  [{kind}] {text}");
    }
}

return 0;