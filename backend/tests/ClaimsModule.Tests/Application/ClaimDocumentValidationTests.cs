using ClaimsModule.Application.Claims;
using FluentValidation;
using Xunit;

namespace ClaimsModule.Tests.Application;

public sealed class ClaimDocumentValidationTests
{
    private readonly UploadClaimDocumentValidator _validator = new();

    [Theory]
    [InlineData("report.pdf", "application/pdf", 1, true)]
    [InlineData("report.pdf", "application/pdf", 52428800, true)]
    [InlineData("report.pdf", "application/pdf", 52428801, false)]
    [InlineData("report.exe", "application/pdf", 1, false)]
    [InlineData("../report.pdf", "application/pdf", 1, false)]
    [InlineData("report.pdf", "application/x-msdownload", 1, false)]
    public void Validates_file_type_size_and_name(string fileName, string contentType, long size, bool expectedValid)
    {
        var command = new UploadClaimDocumentCommand(Guid.NewGuid(), Stream.Null, fileName, contentType, size, null);
        Assert.Equal(expectedValid, _validator.Validate(command).IsValid);
    }
}
