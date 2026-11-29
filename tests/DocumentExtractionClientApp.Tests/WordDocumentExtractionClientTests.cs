using System.Text;

using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Documents;

namespace DocumentExtractionClientApp.Tests;

public sealed class WordDocumentExtractionClientTests
{
    [Fact]
    public async Task ExtractAsync_ReadsDocxBodyTextAndHeadings()
    {
        await using var input = CreateDocx(
            new ParagraphSpec("Introduction", "CustomHeading"),
            new ParagraphSpec("The first paragraph."),
            new ParagraphSpec("A deeper heading", "Heading2"));

        using var extractor = new WordDocumentExtractionClient();
        ExtractionDocument result = await extractor.ExtractAsync(
            input,
            "sample.docx",
            WordDocumentExtractionClient.MediaType);

        Assert.True(input.CanRead);
        Assert.Equal("sample.docx", result.Identifier);
        ExtractionDocumentSection section = Assert.Single(result.Sections);
        Assert.Collection(
            section.Elements,
            element =>
            {
                ExtractionDocumentTextElement textElement =
                    Assert.IsType<ExtractionDocumentTextElement>(element);
                Assert.Equal("heading", textElement.Role);
                Assert.Equal(1, textElement.HeadingLevel);
                Assert.Equal(
                    "Introduction",
                    Assert.IsType<TextContent>(textElement.Content).Text);
            },
            element =>
            {
                ExtractionDocumentTextElement textElement =
                    Assert.IsType<ExtractionDocumentTextElement>(element);
                Assert.Null(textElement.Role);
                Assert.Null(textElement.HeadingLevel);
                Assert.Equal(
                    "The first paragraph.",
                    Assert.IsType<TextContent>(textElement.Content).Text);
            },
            element =>
            {
                ExtractionDocumentTextElement textElement =
                    Assert.IsType<ExtractionDocumentTextElement>(element);
                Assert.Equal("heading", textElement.Role);
                Assert.Equal(2, textElement.HeadingLevel);
                Assert.Equal(
                    "A deeper heading",
                    Assert.IsType<TextContent>(textElement.Content).Text);
            });
    }

    [Fact]
    public async Task ExtractAsync_ReadsTextAcrossWordRuns()
    {
        await using var input = CreateDocx(
            new Paragraph(
                new Run(new Text("Hello ")),
                new Run(new Text("Word"))));

        using var extractor = new WordDocumentExtractionClient();
        ExtractionDocument result = await extractor.ExtractAsync(
            input,
            "runs.docx",
            WordDocumentExtractionClient.MediaType);

        ExtractionDocumentTextElement element =
            Assert.IsType<ExtractionDocumentTextElement>(
                Assert.Single(Assert.Single(result.Sections).Elements));
        Assert.Null(element.Role);
        Assert.Equal("Hello Word", Assert.IsType<TextContent>(element.Content).Text);
    }

    [Fact]
    public async Task ExtractAsync_ReadsExistingPdfFormat()
    {
        await using var input = new MemoryStream(CreatePdf("Hello PdfPig"));

        using var extractor = DocumentExtractionClientFactory.Create("sample.pdf");
        ExtractionDocument result = await extractor.ExtractAsync(
            input,
            "sample.pdf",
            DocumentExtractionClientFactory.GetMediaType("sample.pdf"));

        Assert.Equal("sample.pdf", result.Identifier);
        Assert.Contains(
            Assert.Single(result.Sections).Elements,
            element => element.Content is TextContent textContent &&
                textContent.Text.Contains("Hello PdfPig", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExtractAsync_RejectsUnsupportedExtension()
    {
        await using var input = new MemoryStream([1, 2, 3]);

        NotSupportedException exception = Assert.Throws<NotSupportedException>(
            () => DocumentExtractionClientFactory.Create("sample.doc"));

        Assert.Contains(".docx", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExtractAsync_RejectsMalformedDocx()
    {
        await using var input = new MemoryStream(Encoding.UTF8.GetBytes("not a word document"));

        using var extractor = new WordDocumentExtractionClient();
        await Assert.ThrowsAsync<InvalidDataException>(
            () => extractor.ExtractAsync(
                input,
                "broken.docx",
                WordDocumentExtractionClient.MediaType));
    }

    private static MemoryStream CreateDocx(params ParagraphSpec[] paragraphs)
    {
        var stream = new MemoryStream();
        using (WordprocessingDocument document =
            WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            MainDocumentPart mainPart = document.AddMainDocumentPart();
            mainPart.Document = new Document(
                new Body(paragraphs.Select(spec => spec.CreateParagraph())));

            StyleDefinitionsPart stylesPart = mainPart.AddNewPart<StyleDefinitionsPart>();
            stylesPart.Styles = new Styles(
                new Style(
                    new StyleName { Val = "Heading 1" },
                    new StyleParagraphProperties(new OutlineLevel { Val = 0 }))
                {
                    Type = StyleValues.Paragraph,
                    StyleId = "CustomHeading",
                },
                new Style(
                    new StyleName { Val = "Heading 2" },
                    new StyleParagraphProperties(new OutlineLevel { Val = 1 }))
                {
                    Type = StyleValues.Paragraph,
                    StyleId = "Heading2",
                });

            mainPart.Document.Save();
            stylesPart.Styles.Save();
        }

        stream.Position = 0;
        return stream;
    }

    private static byte[] CreatePdf(string text)
    {
        string stream = $"BT /F1 16 Tf 72 720 Td ({text}) Tj ET";
        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] " +
            "/Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
            $"<< /Length {Encoding.ASCII.GetByteCount(stream)} >>\nstream\n{stream}\nendstream",
        ];

        var pdf = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int> { 0 };

        for (int index = 0; index < objects.Length; index++)
        {
            offsets.Add(Encoding.ASCII.GetByteCount(pdf.ToString()));
            pdf.Append($"{index + 1} 0 obj\n{objects[index]}\nendobj\n");
        }

        int xrefOffset = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append($"xref\n0 {objects.Length + 1}\n");
        pdf.Append("0000000000 65535 f \n");
        foreach (int offset in offsets.Skip(1))
        {
            pdf.Append($"{offset:D10} 00000 n \n");
        }

        pdf.Append($"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\n");
        pdf.Append($"startxref\n{xrefOffset}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(pdf.ToString());
    }

    private sealed record ParagraphSpec(
        IReadOnlyList<Run> Runs,
        string? StyleId = null,
        int? OutlineLevel = null)
    {
        public ParagraphSpec(string text, string? styleId = null, int? outlineLevel = null)
            : this([new Run(new Text(text))], styleId, outlineLevel)
        {
        }

        public static implicit operator ParagraphSpec(Paragraph text) =>
            new(
                text.Descendants<Run>().ToList(),
                text.ParagraphProperties?.ParagraphStyleId?.Val?.Value,
                text.ParagraphProperties?.OutlineLevel?.Val?.Value);

        public Paragraph CreateParagraph()
        {
            var properties = new ParagraphProperties();
            if (!string.IsNullOrWhiteSpace(StyleId))
            {
                properties.ParagraphStyleId = new ParagraphStyleId { Val = StyleId };
            }

            if (OutlineLevel.HasValue)
            {
                properties.OutlineLevel = new OutlineLevel { Val = OutlineLevel.Value };
            }

            var paragraph = new Paragraph(properties);
            foreach (Run run in Runs)
            {
                paragraph.AppendChild(run.CloneNode(true));
            }

            return paragraph;
        }
    }
}