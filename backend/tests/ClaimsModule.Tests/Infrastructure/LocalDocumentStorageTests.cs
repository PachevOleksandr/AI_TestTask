using ClaimsModule.Infrastructure;
using Xunit;

namespace ClaimsModule.Tests.Infrastructure;

public sealed class LocalDocumentStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "claims-doc-tests", Guid.NewGuid().ToString("N"));
    private readonly LocalFileSystemStorageService _storage;

    public LocalDocumentStorageTests() => _storage = new LocalFileSystemStorageService(_root);

    [Fact]
    public async Task Stores_and_reads_under_configured_root()
    {
        await using var input = new MemoryStream("content"u8.ToArray());
        await _storage.StoreAsync("org/claim/file.pdf", input, "application/pdf", CancellationToken.None);
        await using var output = await _storage.OpenReadAsync("org/claim/file.pdf", CancellationToken.None);
        using var reader = new StreamReader(output);
        Assert.Equal("content", await reader.ReadToEndAsync(TestContext.Current.CancellationToken));
        Assert.StartsWith(Path.GetFullPath(_root), Directory.GetFiles(_root, "file.pdf", SearchOption.AllDirectories).Single());
    }

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("C:/outside.txt")]
    [InlineData("org\\..\\outside.txt")]
    public async Task Rejects_keys_that_can_escape_root(string key)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _storage.OpenReadAsync(key, CancellationToken.None));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
