using Azure.Identity;
using Azure.Storage;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using ClaimsModule.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.Infrastructure;

public static class DocumentStorageRegistration
{
    public static IServiceCollection AddDocumentStorage(this IServiceCollection services, IConfiguration configuration)
    {
        var provider = configuration["Documents:Provider"] ?? "AzureBlob";
        if (provider.Equals("LocalFileSystem", StringComparison.OrdinalIgnoreCase))
            services.AddSingleton<IStorageService>(_ => new LocalFileSystemStorageService(
                configuration["Documents:Local:RootPath"] ?? Path.Combine(AppContext.BaseDirectory, "App_Data", "uploads")));
        else if (provider.Equals("AzureBlob", StringComparison.OrdinalIgnoreCase))
            services.AddSingleton<IStorageService>(_ => new AzureBlobStorageService(configuration));
        else
            throw new InvalidOperationException("Documents:Provider must be AzureBlob or LocalFileSystem.");
        return services;
    }
}

public sealed class LocalFileSystemStorageService : IStorageService
{
    private readonly string _root;
    public LocalFileSystemStorageService(string root)
    {
        _root = Path.GetFullPath(root);
        Directory.CreateDirectory(_root);
    }
    public string Provider => "LocalFileSystem";
    public async Task StoreAsync(string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        var path = Resolve(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
        await content.CopyToAsync(target, cancellationToken);
    }
    public Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        var path = Resolve(key);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }
    public Task<string?> GetDownloadUrlAsync(string key, CancellationToken cancellationToken) => Task.FromResult<string?>(null);
    public Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken) =>
        Task.FromResult<Stream>(new FileStream(Resolve(key), FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true));
    private string Resolve(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || Path.IsPathRooted(key) || key.Contains('\\')) throw new InvalidOperationException("Invalid document storage key.");
        var fullPath = Path.GetFullPath(Path.Combine(_root, key.Replace('/', Path.DirectorySeparatorChar)));
        if (!fullPath.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Invalid document storage key.");
        return fullPath;
    }
}

public sealed class AzureBlobStorageService : IStorageService
{
    private readonly BlobServiceClient _service;
    private readonly string _containerName;
    private readonly bool _useManagedIdentity;
    public AzureBlobStorageService(IConfiguration configuration)
    {
        _containerName = configuration["Documents:Azure:Container"] ?? "claim-documents";
        var connectionString = configuration["Documents:Azure:ConnectionString"];
        var serviceUri = configuration["Documents:Azure:ServiceUri"];
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            _service = new BlobServiceClient(connectionString);
        }
        else if (Uri.TryCreate(serviceUri, UriKind.Absolute, out var uri))
        {
            _service = new BlobServiceClient(uri, new DefaultAzureCredential());
            _useManagedIdentity = true;
        }
        else
        {
            throw new InvalidOperationException("Configure Documents:Azure:ConnectionString or Documents:Azure:ServiceUri.");
        }
    }
    public string Provider => "AzureBlob";
    public async Task StoreAsync(string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        var container = _service.GetBlobContainerClient(_containerName);
        await container.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken);
        await container.GetBlobClient(key).UploadAsync(content, new BlobHttpHeaders { ContentType = contentType }, cancellationToken: cancellationToken);
    }
    public async Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        await _service.GetBlobContainerClient(_containerName).DeleteBlobIfExistsAsync(key, cancellationToken: cancellationToken);
    }
    public async Task<string?> GetDownloadUrlAsync(string key, CancellationToken cancellationToken)
    {
        var blob = _service.GetBlobContainerClient(_containerName).GetBlobClient(key);
        var expires = DateTimeOffset.UtcNow.AddHours(1);
        if (!_useManagedIdentity && blob.CanGenerateSasUri)
            return blob.GenerateSasUri(BlobSasPermissions.Read, expires).ToString();
        var keyResult = await _service.GetUserDelegationKeyAsync(DateTimeOffset.UtcNow.AddMinutes(-5), expires, cancellationToken);
        var sas = new BlobSasBuilder(BlobSasPermissions.Read, expires) { BlobContainerName = _containerName, BlobName = key, Resource = "b" };
        var query = sas.ToSasQueryParameters(keyResult, _service.AccountName);
        return new UriBuilder(blob.Uri) { Query = query.ToString() }.Uri.ToString();
    }
    public async Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken) =>
        await _service.GetBlobContainerClient(_containerName).GetBlobClient(key).OpenReadAsync(cancellationToken: cancellationToken);
}
