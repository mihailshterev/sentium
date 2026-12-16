namespace Sentium.Locus.Features.Export;

/// <summary>
/// One column of a tabular export. <see cref="Value"/> returns a <see cref="string"/>, a
/// <see cref="DateOnly"/>, a <see cref="DateTimeOffset"/> or <see langword="null"/>; each writer formats
/// those itself (real date cells in Excel, ISO text in CSV). A <see cref="IsPrivate"/> column is left out
/// entirely, header included, unless the export includes private fields.
/// </summary>
internal sealed record ExportColumn<T>(string Header, Func<T, object?> Value, double Width, bool IsPrivate = false);
