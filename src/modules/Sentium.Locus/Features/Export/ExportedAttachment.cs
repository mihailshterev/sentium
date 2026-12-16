using Sentium.Locus.Entities;

namespace Sentium.Locus.Features.Export;

internal sealed record ExportedAttachment(
    string FileName,
    AttachmentKind Kind,
    string ContentType,
    long SizeBytes,
    DateTimeOffset CreatedAt);
