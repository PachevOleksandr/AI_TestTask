using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Claims;
using FluentValidation;
using MediatR;

namespace ClaimsModule.Application.Claims;

public sealed record UploadClaimDocumentCommand(
    Guid ClaimId, Stream Content, string FileName, string ContentType, long FileSizeBytes, string? DocumentType)
    : IRequest<ClaimDocumentDto>;

public sealed record ListClaimDocumentsQuery(Guid ClaimId) : IRequest<IReadOnlyList<ClaimDocumentDownloadDto>>;
public sealed record GetClaimDocumentQuery(Guid ClaimId, Guid DocumentId) : IRequest<ClaimDocumentDownload>;
public sealed record ClaimDocumentDownloadDto(
    Guid Id, string FileName, string ContentType, long FileSizeBytes, string? DocumentType, string? DownloadUrl);
public sealed record ClaimDocumentDownload(ClaimDocumentDto Metadata, string? DownloadUrl, Stream? Content);

public sealed class UploadClaimDocumentValidator : AbstractValidator<UploadClaimDocumentCommand>
{
    public const long MaxFileSizeBytes = 50 * 1024 * 1024;
    private static readonly IReadOnlyDictionary<string, string[]> AllowedTypes = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["application/pdf"] = [".pdf"], ["image/jpeg"] = [".jpg", ".jpeg"], ["image/png"] = [".png"],
        ["application/vnd.openxmlformats-officedocument.wordprocessingml.document"] = [".docx"],
        ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"] = [".xlsx"],
        ["text/plain"] = [".txt"], ["text/csv"] = [".csv"]
    };

    public UploadClaimDocumentValidator()
    {
        RuleFor(command => command.ClaimId).NotEmpty();
        RuleFor(command => command.FileSizeBytes).GreaterThan(0).LessThanOrEqualTo(MaxFileSizeBytes);
        RuleFor(command => command.ContentType).Must(AllowedTypes.ContainsKey).WithMessage("The document MIME type is not allowed.");
        RuleFor(command => command.FileName).Must(IsSafeFileName).WithMessage("A valid file name is required.");
        RuleFor(command => command).Must(command => AllowedTypes.TryGetValue(command.ContentType, out var extensions) &&
            extensions.Contains(Path.GetExtension(command.FileName), StringComparer.OrdinalIgnoreCase))
            .WithMessage("The file extension does not match the document MIME type.");
        RuleFor(command => command.DocumentType).MaximumLength(50);
    }

    public static bool IsSafeFileName(string? name) => !string.IsNullOrWhiteSpace(name) &&
        name.Length <= 255 && Path.GetFileName(name) == name && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
        !name.Contains('/') && !name.Contains('\\') && name is not "." and not "..";
}

public sealed class UploadClaimDocumentHandler(
    IClaimDocumentStore documents, IStorageService storage, IOrganisationContext organisation,
    ICurrentUser currentUser)
    : IRequestHandler<UploadClaimDocumentCommand, ClaimDocumentDto>
{
    public async Task<ClaimDocumentDto> Handle(UploadClaimDocumentCommand request, CancellationToken cancellationToken)
    {
        if (!await documents.ClaimExistsAsync(request.ClaimId, cancellationToken)) throw new KeyNotFoundException();
        var id = Guid.NewGuid();
        var safeName = Path.GetFileName(request.FileName);
        var key = $"{organisation.OrganisationId:D}/{request.ClaimId:D}/{id:N}_{safeName}";
        await storage.StoreAsync(key, request.Content, request.ContentType, cancellationToken);
        var document = new ClaimDocument
        {
            Id = id, ClaimId = request.ClaimId, FileName = safeName, StorageProvider = storage.Provider,
            StorageKey = key, ContentType = request.ContentType, FileSizeBytes = request.FileSizeBytes,
            DocumentType = request.DocumentType?.Trim()
        };
        try
        {
            await documents.AddAsync(document, new ClaimAuditEvent(request.ClaimId, "DOCUMENT_UPLOADED",
                $"Document '{safeName}' uploaded.", currentUser.UserId, id), cancellationToken);
        }
        catch
        {
            try { await storage.DeleteAsync(key, CancellationToken.None); }
            catch { /* Preserve the persistence failure; orphan cleanup is an operational concern. */ }
            throw;
        }
        return new ClaimDocumentDto(id, safeName, request.ContentType, request.FileSizeBytes, request.DocumentType);
    }
}

public sealed class ListClaimDocumentsHandler(IClaimDocumentStore documents, IStorageService storage)
    : IRequestHandler<ListClaimDocumentsQuery, IReadOnlyList<ClaimDocumentDownloadDto>>
{
    public async Task<IReadOnlyList<ClaimDocumentDownloadDto>> Handle(ListClaimDocumentsQuery request, CancellationToken cancellationToken)
    {
        var list = await documents.ListAsync(request.ClaimId, cancellationToken);
        return await Task.WhenAll(list.Select(async document => new ClaimDocumentDownloadDto(
            document.Id, document.FileName, document.ContentType, document.FileSizeBytes, document.DocumentType,
            await storage.GetDownloadUrlAsync(document.StorageKey, cancellationToken) ??
                $"/api/claims/{request.ClaimId:D}/documents/{document.Id:D}")));
    }
}

public sealed class GetClaimDocumentHandler(IClaimDocumentStore documents, IStorageService storage)
    : IRequestHandler<GetClaimDocumentQuery, ClaimDocumentDownload>
{
    public async Task<ClaimDocumentDownload> Handle(GetClaimDocumentQuery request, CancellationToken cancellationToken)
    {
        var document = await documents.GetAsync(request.ClaimId, request.DocumentId, cancellationToken)
            ?? throw new KeyNotFoundException();
        if (document.StorageProvider != storage.Provider) throw new InvalidOperationException("Document storage provider is unavailable.");
        var metadata = new ClaimDocumentDto(document.Id, document.FileName, document.ContentType, document.FileSizeBytes, document.DocumentType);
        var url = await storage.GetDownloadUrlAsync(document.StorageKey, cancellationToken);
        return new ClaimDocumentDownload(metadata, url, url is null
            ? await storage.OpenReadAsync(document.StorageKey, cancellationToken)
            : null);
    }
}
