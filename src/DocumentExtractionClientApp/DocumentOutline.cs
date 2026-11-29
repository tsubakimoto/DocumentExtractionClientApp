namespace DocumentExtractionClientApp;

public sealed record DocumentOutline(
    string Identifier,
    IReadOnlyList<DocumentOutlineSection> Sections);

public sealed record DocumentOutlineSection(
    int? PageNumber,
    IReadOnlyList<DocumentOutlineElement> Elements);

public sealed record DocumentOutlineElement(string Kind, string Text);