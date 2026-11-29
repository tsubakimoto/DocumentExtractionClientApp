using System.IO.Packaging;
using System.Text.RegularExpressions;

using CommunityToolkit.DocumentExtraction.PdfPig;

using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.DocumentExtraction;
using Microsoft.Extensions.Documents;

using UglyToad.PdfPig.DocumentLayoutAnalysis.PageSegmenter;

namespace DocumentExtractionClientApp;

public static partial class DocumentOutlineExtractor
{
    public static bool IsSupportedFile(string fileName)
    {
        string extension = Path.GetExtension(fileName);
        return extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".docx", StringComparison.OrdinalIgnoreCase);
    }

    public static async Task<DocumentOutline> ExtractAsync(
        Stream input,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        string extension = Path.GetExtension(fileName);
        return extension.ToLowerInvariant() switch
        {
            ".pdf" => await ExtractPdfAsync(input, fileName, cancellationToken),
            ".docx" => ExtractDocx(input, fileName, cancellationToken),
            _ => throw new NotSupportedException(
                $"The file format '{extension}' is not supported. Use .pdf or .docx."),
        };
    }

    private static async Task<DocumentOutline> ExtractPdfAsync(
        Stream input,
        string fileName,
        CancellationToken cancellationToken)
    {
        using DocumentExtractionClient extractor = new PdfPigDocumentExtractionClient(
            pageSegmenter: DocstrumBoundingBoxes.Instance,
            roleResolver: block =>
                block.TextLines[0].Words[0].Letters[0].PointSize >= 13 ? "heading" : null);

        ExtractionDocument document = await extractor.ExtractAsync(
            input,
            fileName,
            "application/pdf",
            cancellationToken: cancellationToken);

        var sections = document.Sections
            .Select(section => new DocumentOutlineSection(
                section.Sources.FirstOrDefault()?.Page.PageNumber,
                section.Elements
                    .Select(element => new DocumentOutlineElement(
                        GetPdfElementKind(element),
                        element.Content is TextContent textContent
                            ? textContent.Text.ReplaceLineEndings(" ")
                            : string.Empty))
                    .ToArray()))
            .ToArray();

        return new DocumentOutline(document.Identifier, sections);
    }

    private static DocumentOutline ExtractDocx(
        Stream input,
        string fileName,
        CancellationToken cancellationToken)
    {
        try
        {
            using WordprocessingDocument wordDocument = WordprocessingDocument.Open(input, false);
            Body body = wordDocument.MainDocumentPart?.Document?.Body
                ?? throw new InvalidDataException(
                    $"'{fileName}' is not a valid WordprocessingML document.");

            IReadOnlyDictionary<string, Style> styles = BuildStyles(
                wordDocument.MainDocumentPart?.StyleDefinitionsPart?.Styles);
            var elements = new List<DocumentOutlineElement>();

            foreach (Paragraph paragraph in body.Descendants<Paragraph>()
                .Where(paragraph => !paragraph.Ancestors<Table>().Any()))
            {
                cancellationToken.ThrowIfCancellationRequested();

                string text = string.Concat(
                    paragraph.Descendants<Text>().Select(textElement => textElement.Text));
                if (string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }

                int? headingLevel = ResolveHeadingLevel(paragraph, styles);
                string kind = headingLevel.HasValue ? $"heading {headingLevel}" : "text";
                elements.Add(new DocumentOutlineElement(kind, text.Trim()));
            }

            return new DocumentOutline(
                fileName,
                [new DocumentOutlineSection(PageNumber: null, elements)]);
        }
        catch (OpenXmlPackageException exception)
        {
            throw new InvalidDataException($"'{fileName}' is not a valid .docx file.", exception);
        }
        catch (FileFormatException exception)
        {
            throw new InvalidDataException($"'{fileName}' is not a valid .docx file.", exception);
        }
    }

    private static IReadOnlyDictionary<string, Style> BuildStyles(Styles? styles)
    {
        if (styles is null)
        {
            return new Dictionary<string, Style>(StringComparer.OrdinalIgnoreCase);
        }

        return styles.Elements<Style>()
            .Where(style => !string.IsNullOrWhiteSpace(style.StyleId?.Value))
            .ToDictionary(
                style => style.StyleId!.Value!,
                StringComparer.OrdinalIgnoreCase);
    }

    private static int? ResolveHeadingLevel(
        Paragraph paragraph,
        IReadOnlyDictionary<string, Style> styles)
    {
        int? directLevel = paragraph.ParagraphProperties?.OutlineLevel?.Val?.Value;
        if (IsHeadingLevel(directLevel))
        {
            return directLevel + 1;
        }

        string? styleId = paragraph.ParagraphProperties?.ParagraphStyleId?.Val?.Value;
        return ResolveStyleHeadingLevel(styleId, styles, new HashSet<string>(
            StringComparer.OrdinalIgnoreCase));
    }

    private static int? ResolveStyleHeadingLevel(
        string? styleId,
        IReadOnlyDictionary<string, Style> styles,
        HashSet<string> visitedStyleIds)
    {
        if (string.IsNullOrWhiteSpace(styleId) || !visitedStyleIds.Add(styleId))
        {
            return null;
        }

        if (styles.TryGetValue(styleId, out Style? style))
        {
            int? outlineLevel = style.StyleParagraphProperties?.OutlineLevel?.Val?.Value;
            if (IsHeadingLevel(outlineLevel))
            {
                return outlineLevel + 1;
            }

            int? basedOnLevel = ResolveStyleHeadingLevel(
                style.BasedOn?.Val?.Value,
                styles,
                visitedStyleIds);
            if (basedOnLevel.HasValue)
            {
                return basedOnLevel;
            }
        }

        Match match = HeadingStylePattern().Match(styleId);
        return match.Success ? int.Parse(match.Groups[1].Value) : null;
    }

    private static bool IsHeadingLevel(int? level) => level is >= 0 and <= 8;

    private static string GetPdfElementKind(ExtractionDocumentElement element)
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

    [GeneratedRegex(
        "^Heading(?<level>[1-9])$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HeadingStylePattern();
}