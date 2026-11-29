using CommunityToolkit.DocumentExtraction.PdfPig;

using Microsoft.Extensions.DocumentExtraction;

using UglyToad.PdfPig.DocumentLayoutAnalysis.PageSegmenter;

namespace DocumentExtractionClientApp;

public static class DocumentExtractionClientFactory
{
    public static bool IsSupportedFile(string fileName)
    {
        string extension = Path.GetExtension(fileName);
        return extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".docx", StringComparison.OrdinalIgnoreCase);
    }

    public static DocumentExtractionClient Create(string fileName)
    {
        return Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".pdf" => new PdfPigDocumentExtractionClient(
                pageSegmenter: DocstrumBoundingBoxes.Instance,
                roleResolver: block =>
                    block.TextLines[0].Words[0].Letters[0].PointSize >= 13 ? "heading" : null),
            ".docx" => new WordDocumentExtractionClient(),
            _ => throw new NotSupportedException(
                $"The file format '{Path.GetExtension(fileName)}' is not supported. " +
                "Use .pdf or .docx."),
        };
    }

    public static string GetMediaType(string fileName)
    {
        return Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".docx" => WordDocumentExtractionClient.MediaType,
            _ => throw new NotSupportedException(
                $"The file format '{Path.GetExtension(fileName)}' is not supported. " +
                "Use .pdf or .docx."),
        };
    }
}