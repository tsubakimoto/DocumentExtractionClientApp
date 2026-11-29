using System.IO.Packaging;
using System.Text.RegularExpressions;

using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.DocumentExtraction;
using Microsoft.Extensions.Documents;

namespace DocumentExtractionClientApp;

public sealed partial class WordDocumentExtractionClient : DocumentExtractionClient
{
    public const string MediaType =
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    public override Task<ExtractionDocument> ExtractAsync(
        Stream document,
        string identifier,
        string mediaType,
        DocumentExtractionOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(identifier);
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaType);

        if (!mediaType.Equals(MediaType, StringComparison.OrdinalIgnoreCase))
        {
            throw new NotSupportedException(
                $"The media type '{mediaType}' is not supported. Use '{MediaType}'.");
        }

        if (options is not null &&
            (options.ExtractorName is not null || options.AdditionalProperties.Count > 0))
        {
            throw new NotSupportedException(
                "WordDocumentExtractionClient does not support extraction options.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            using WordprocessingDocument wordDocument = WordprocessingDocument.Open(document, false);
            Body body = wordDocument.MainDocumentPart?.Document?.Body
                ?? throw new InvalidDataException(
                    $"'{identifier}' is not a valid WordprocessingML document.");

            IReadOnlyDictionary<string, Style> styles = BuildStyles(
                wordDocument.MainDocumentPart?.StyleDefinitionsPart?.Styles);
            var section = new ExtractionDocumentSection(content: null);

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
                var element = new ExtractionDocumentTextElement(
                    new TextContent(text.Trim()),
                    headingLevel.HasValue ? "heading" : null)
                {
                    HeadingLevel = headingLevel,
                };
                section.Elements.Add(element);
            }

            var result = new ExtractionDocument(identifier, content: null);
            result.Sections.Add(section);
            return Task.FromResult(result);
        }
        catch (OpenXmlPackageException exception)
        {
            throw new InvalidDataException($"'{identifier}' is not a valid .docx file.", exception);
        }
        catch (FileFormatException exception)
        {
            throw new InvalidDataException($"'{identifier}' is not a valid .docx file.", exception);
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

    [GeneratedRegex(
        "^Heading(?<level>[1-9])$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HeadingStylePattern();
}