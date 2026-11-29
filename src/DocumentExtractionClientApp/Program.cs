using DocumentExtractionClientApp;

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

if (!DocumentOutlineExtractor.IsSupportedFile(path))
{
    Console.Error.WriteLine(
        $"Unsupported document format '{Path.GetExtension(path)}'. Use .pdf or .docx.");
    return 1;
}

DocumentOutline document;
try
{
    await using FileStream input = File.OpenRead(path);
    document = await DocumentOutlineExtractor.ExtractAsync(input, Path.GetFileName(path));
}
catch (InvalidDataException exception)
{
    Console.Error.WriteLine($"Unable to extract '{path}': {exception.Message}");
    return 1;
}

Console.WriteLine($"{document.Identifier}: {document.Sections.Count} sections");
Console.WriteLine();

foreach (DocumentOutlineSection section in document.Sections)
{
    int? pageNumber = section.PageNumber;
    Console.WriteLine($"Section (page {pageNumber?.ToString() ?? "?"}), {section.Elements.Count} elements");

    foreach (DocumentOutlineElement element in section.Elements)
    {
        string text = element.Text.ReplaceLineEndings(" ");

        if (text.Length > 70)
        {
            text = $"{text[..67]}...";
        }

        Console.WriteLine($"  [{element.Kind}] {text}");
    }
}

return 0;