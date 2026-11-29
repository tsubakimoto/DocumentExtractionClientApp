using System.Text;
using CommunityToolkit.DocumentExtraction.PdfPig;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DocumentExtraction;
using Microsoft.Extensions.Documents;
using UglyToad.PdfPig.DocumentLayoutAnalysis;
using UglyToad.PdfPig.DocumentLayoutAnalysis.PageSegmenter;

namespace DocumentExtractionHostedAgent;

public sealed class PdfDocumentExtractor
{
    public const long MaximumFileSizeBytes = 50 * 1024 * 1024;

    private readonly string sessionRoot;
    private readonly StringComparison pathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public PdfDocumentExtractor(string sessionRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionRoot);
        this.sessionRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(sessionRoot));
    }

    public async Task<string> ExtractAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        string resolvedPath = ResolvePdfPath(filePath);

        await using FileStream input = File.OpenRead(resolvedPath);
        using DocumentExtractionClient extractor = new PdfPigDocumentExtractionClient(
            pageSegmenter: DocstrumBoundingBoxes.Instance,
            roleResolver: ResolveRole);

        ExtractionDocument document = await extractor.ExtractAsync(
            input,
            Path.GetFileName(resolvedPath),
            "application/pdf",
            cancellationToken: cancellationToken);

        return FormatDocument(document);
    }

    private string ResolvePdfPath(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        string fullPath = Path.GetFullPath(filePath, sessionRoot);
        if (!IsWithinSessionRoot(fullPath))
        {
            throw new InvalidOperationException(
                $"PDF path must be within the hosted session root '{sessionRoot}'.");
        }

        if (!string.Equals(Path.GetExtension(fullPath), ".pdf", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The extraction target must be a PDF file.");
        }

        var file = new FileInfo(fullPath);
        if (!file.Exists)
        {
            throw new FileNotFoundException("PDF file was not found in the hosted session.", fullPath);
        }

        if (file.Length > MaximumFileSizeBytes)
        {
            throw new InvalidDataException(
                $"PDF file exceeds the hosted session upload limit of {MaximumFileSizeBytes} bytes.");
        }

        return fullPath;
    }

    private bool IsWithinSessionRoot(string fullPath)
    {
        string rootPrefix = $"{sessionRoot}{Path.DirectorySeparatorChar}";
        return fullPath.StartsWith(rootPrefix, pathComparison) ||
            string.Equals(fullPath, sessionRoot, pathComparison);
    }

    private static string? ResolveRole(TextBlock block)
    {
        double? pointSize = block.TextLines
            .FirstOrDefault()?
            .Words
            .FirstOrDefault()?
            .Letters
            .FirstOrDefault()?
            .PointSize;

        return pointSize >= 13 ? "heading" : null;
    }

    private static string FormatDocument(ExtractionDocument document)
    {
        var output = new StringBuilder();
        output.Append(document.Identifier);
        output.Append(": ");
        output.Append(document.Sections.Count);
        output.Append(document.Sections.Count == 1 ? " section" : " sections");
        output.AppendLine();
        output.AppendLine();

        foreach (ExtractionDocumentSection section in document.Sections)
        {
            int? pageNumber = section.Sources.FirstOrDefault()?.Page.PageNumber;
            output.AppendLine(
                $"Section (page {pageNumber?.ToString() ?? "?"}), {section.Elements.Count} elements");

            foreach (ExtractionDocumentElement element in section.Elements)
            {
                string text = element.Content is TextContent textContent
                    ? textContent.Text.ReplaceLineEndings(" ")
                    : string.Empty;

                output.AppendLine($"  [{GetElementKind(element)}] {text}");
            }
        }

        return output.ToString().TrimEnd();
    }

    private static string GetElementKind(ExtractionDocumentElement element)
    {
        return element switch
        {
            ExtractionDocumentTextElement { HeadingLevel: { } level } => $"heading {level}",
            ExtractionDocumentTextElement textElement => textElement.Role ?? "text",
            ExtractionDocumentTableElement table =>
                $"table {table.Cells.RowCount}x{table.Cells.ColumnCount}",
            ExtractionDocumentImageElement => "image",
            _ => element.GetType().Name,
        };
    }
}
