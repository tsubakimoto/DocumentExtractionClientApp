using System.Text;

namespace DocumentExtractionHostedAgent.Tests;

public sealed class PdfDocumentExtractorTests : IDisposable
{
    private readonly string sessionRoot = Path.Combine(
        Path.GetTempPath(),
        "DocumentExtractionHostedAgent.Tests",
        Guid.NewGuid().ToString("N"));

    public PdfDocumentExtractorTests()
    {
        Directory.CreateDirectory(sessionRoot);
    }

    [Fact]
    public async Task ExtractAsync_ReadsTextLayerPdf()
    {
        string pdfPath = Path.Combine(sessionRoot, "sample.pdf");
        await File.WriteAllBytesAsync(pdfPath, CreatePdf("Hello PdfPig"));

        var extractor = new PdfDocumentExtractor(sessionRoot);

        string result = await extractor.ExtractAsync("sample.pdf");

        Assert.Contains("sample.pdf: 1 section", result);
        Assert.Contains("Hello PdfPig", result);
    }

    [Fact]
    public async Task ExtractAsync_RejectsPathOutsideSessionRoot()
    {
        string outsidePath = Path.Combine(Path.GetDirectoryName(sessionRoot)!, "outside.pdf");
        await File.WriteAllBytesAsync(outsidePath, CreatePdf("Outside"));

        try
        {
            var extractor = new PdfDocumentExtractor(sessionRoot);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => extractor.ExtractAsync(outsidePath));
        }
        finally
        {
            File.Delete(outsidePath);
        }
    }

    [Fact]
    public async Task ExtractAsync_RejectsNonPdf()
    {
        string textPath = Path.Combine(sessionRoot, "sample.txt");
        await File.WriteAllTextAsync(textPath, "not a PDF");

        var extractor = new PdfDocumentExtractor(sessionRoot);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => extractor.ExtractAsync("sample.txt"));
    }

    [Fact]
    public async Task ExtractAsync_RejectsMissingFile()
    {
        var extractor = new PdfDocumentExtractor(sessionRoot);

        await Assert.ThrowsAsync<FileNotFoundException>(
            () => extractor.ExtractAsync("missing.pdf"));
    }

    [Fact]
    public async Task ExtractAsync_RejectsFilesAboveSessionLimit()
    {
        string pdfPath = Path.Combine(sessionRoot, "large.pdf");
        await using (var stream = File.Create(pdfPath))
        {
            stream.SetLength(PdfDocumentExtractor.MaximumFileSizeBytes + 1);
        }

        var extractor = new PdfDocumentExtractor(sessionRoot);

        await Assert.ThrowsAsync<InvalidDataException>(
            () => extractor.ExtractAsync("large.pdf"));
    }

    public void Dispose()
    {
        if (Directory.Exists(sessionRoot))
        {
            Directory.Delete(sessionRoot, recursive: true);
        }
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
}
